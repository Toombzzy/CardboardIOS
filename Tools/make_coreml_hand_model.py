#!/usr/bin/env python3
"""Writes the hand landmark model as Core ML, for the iPhone's Neural Engine (CardboardXRHandLandmarker.mm).

The same weights as hand_landmarks_detector.onnx, layer for layer, as 16-bit floats. Input: image, 3 x 224 x 224,
RGB from 0 to 1. Outputs: landmarks (63, crop pixels), presence, handedness and shape (63, meters).

    pip install onnx numpy coremltools        (add onnxruntime for --check)
    python Tools/make_coreml_hand_model.py [--check photo.jpg ...]

--check builds a network back from the written file and compares it with the original on photos and noise.
"""
import argparse
import pathlib
import sys

import numpy as np
import onnx
from onnx import helper, numpy_helper

from coremltools.proto import FeatureTypes_pb2, Model_pb2, NeuralNetwork_pb2

MODELS = pathlib.Path(__file__).resolve().parent.parent / "Assets/_Project/Hands/Models"
SOURCE = MODELS / "hand_landmarks_detector.onnx"
TARGET = MODELS / "hand_landmarks_detector.mlmodel"
SIZE = 224
# ONNX name, Core ML name, length.
OUTPUTS = [("Identity", "landmarks", 63), ("Identity_1", "presence", 1), ("Identity_2", "handedness", 1), ("Identity_3", "shape", 63)]


def set_weights(target, values):
    target.float16Value = np.ascontiguousarray(values, dtype="<f2").tobytes()


def convert(source):
    graph = source.graph
    weights = {i.name: numpy_helper.to_array(i) for i in graph.initializer}
    model = Model_pb2.Model()
    # 4 is iOS 13, the first with a clip layer.
    model.specificationVersion = 4
    model.description.metadata.shortDescription = "MediaPipe hand landmarks (full), converted from ONNX"
    model.description.metadata.license = "Apache License 2.0"
    array = FeatureTypes_pb2.ArrayFeatureType
    image = model.description.input.add(name="image")
    image.type.multiArrayType.shape.extend([3, SIZE, SIZE])
    image.type.multiArrayType.dataType = array.FLOAT32
    for _, name, length in OUTPUTS:
        output = model.description.output.add(name=name)
        output.type.multiArrayType.shape.append(length)
        output.type.multiArrayType.dataType = array.FLOAT32

    network = model.neuralNetwork
    names = {o: n for o, n, _ in OUTPUTS}
    renamed = {}

    def name_of(value):
        value = renamed.get(value, value)
        return names.get(value, value)

    for node in graph.node:
        attributes = {a.name: helper.get_attribute_value(a) for a in node.attribute}
        # The input already comes as channels first, and Core ML keeps the pooled value's shape.
        if node.op_type == "Transpose":
            assert node.input[0] == graph.input[0].name and attributes["perm"] == [0, 3, 1, 2]
            renamed[node.output[0]] = "image"
            continue
        if node.op_type == "Squeeze":
            renamed[node.output[0]] = name_of(node.input[0])
            continue
        layer = network.layers.add(name=node.output[0])
        layer.input.extend(name_of(i) for i in node.input if i not in weights)
        layer.output.append(name_of(node.output[0]))
        if node.op_type == "Conv":
            kernel, bias = weights[node.input[1]], weights[node.input[2]]
            conv = layer.convolution
            conv.outputChannels, conv.kernelChannels = kernel.shape[:2]
            conv.nGroups = attributes["group"]
            conv.kernelSize.extend(attributes["kernel_shape"])
            conv.stride.extend(attributes["strides"])
            conv.dilationFactor.extend(attributes["dilations"])
            top, left, bottom, right = attributes["pads"]
            for start, end in ((top, bottom), (left, right)):
                conv.valid.paddingAmounts.borderAmounts.add(startEdgeSize=start, endEdgeSize=end)
            conv.hasBias = True
            set_weights(conv.weights, kernel)
            set_weights(conv.bias, bias)
        elif node.op_type == "Clip":
            layer.clip.minVal = float(weights[node.input[1]])
            layer.clip.maxVal = float(weights[node.input[2]])
        elif node.op_type == "Add":
            assert len(layer.input) == 2
            layer.add.SetInParent()
        elif node.op_type == "GlobalAveragePool":
            layer.pooling.type = NeuralNetwork_pb2.PoolingLayerParams.AVERAGE
            layer.pooling.valid.SetInParent()
            layer.pooling.globalPooling = True
        elif node.op_type == "Gemm":
            kernel, bias = weights[node.input[1]], weights[node.input[2]]
            assert not attributes.get("transB", 0) and attributes.get("alpha", 1) == 1 and attributes.get("beta", 1) == 1
            dense = layer.innerProduct
            dense.inputChannels, dense.outputChannels = kernel.shape
            dense.hasBias = True
            set_weights(dense.weights, kernel.T)
            set_weights(dense.bias, bias)
        elif node.op_type == "Sigmoid":
            layer.activation.sigmoid.SetInParent()
        else:
            raise ValueError(f"No conversion for {node.op_type}")
    return model


def to_onnx(model):
    """A network that does what the Core ML file says, using only what's in the file."""
    nodes, constants = [], []

    def constant(values, shape=None):
        name = f"c{len(constants)}"
        values = np.asarray(values, np.float32) if shape is None else np.frombuffer(values.float16Value, "<f2").astype(np.float32).reshape(shape)
        constants.append(numpy_helper.from_array(values, name))
        return name

    for layer in model.neuralNetwork.layers:
        inputs, kind = list(layer.input), layer.WhichOneof("layer")
        attributes = {}
        if kind == "convolution":
            c = layer.convolution
            rows, columns = c.valid.paddingAmounts.borderAmounts
            inputs += [constant(c.weights, (c.outputChannels, c.kernelChannels, *c.kernelSize)), constant(c.bias, (c.outputChannels,))]
            attributes = dict(group=c.nGroups, strides=list(c.stride), dilations=list(c.dilationFactor),
                              pads=[rows.startEdgeSize, columns.startEdgeSize, rows.endEdgeSize, columns.endEdgeSize])
            op = "Conv"
        elif kind == "clip":
            inputs += [constant(layer.clip.minVal), constant(layer.clip.maxVal)]
            op = "Clip"
        elif kind == "add":
            op = "Add"
        elif kind == "pooling":
            assert layer.pooling.globalPooling
            nodes.append(helper.make_node("GlobalAveragePool", inputs, [layer.output[0] + "/pooled"]))
            nodes.append(helper.make_node("Flatten", [layer.output[0] + "/pooled"], list(layer.output)))
            continue
        elif kind == "innerProduct":
            d = layer.innerProduct
            inputs += [constant(d.weights, (d.outputChannels, d.inputChannels)), constant(d.bias, (d.outputChannels,))]
            attributes = dict(transB=1)
            op = "Gemm"
        elif kind == "activation":
            assert layer.activation.WhichOneof("NonlinearityType") == "sigmoid"
            op = "Sigmoid"
        else:
            raise ValueError(kind)
        nodes.append(helper.make_node(op, inputs, list(layer.output), **attributes))
    tensor = lambda name, shape: helper.make_tensor_value_info(name, onnx.TensorProto.FLOAT, shape)
    graph = helper.make_graph(nodes, "check", [tensor("image", [1, 3, SIZE, SIZE])],
                              [tensor(name, [1, length]) for _, name, length in OUTPUTS], constants)
    built = helper.make_model(graph, opset_imports=[helper.make_opsetid("", 13)], ir_version=8)
    onnx.checker.check_model(built)
    return built


def check(photos):
    import onnxruntime
    from PIL import Image, ImageOps

    model = Model_pb2.Model()
    model.ParseFromString(TARGET.read_bytes())
    before = onnxruntime.InferenceSession(str(SOURCE), providers=["CPUExecutionProvider"])
    after = onnxruntime.InferenceSession(to_onnx(model).SerializeToString(), providers=["CPUExecutionProvider"])
    cases = [("noise", np.random.default_rng(1).random((SIZE, SIZE, 3), np.float32))]
    for photo in photos:
        picture = ImageOps.pad(Image.open(photo).convert("RGB"), (SIZE, SIZE))
        for turn in (0, 90, 180):
            cases.append((f"{pathlib.Path(photo).name} {turn}", np.asarray(picture.rotate(turn), np.float32) / 255))
    worst_pixels = worst_shape = worst_share = 0.0
    for name, pixels in cases:
        old = before.run([o for o, _, _ in OUTPUTS], {graph_input(before): pixels[None]})
        new = after.run([n for _, n, _ in OUTPUTS], {"image": pixels.transpose(2, 0, 1)[None]})
        off = [float(np.abs(a.reshape(-1) - b.reshape(-1)).max()) for a, b in zip(old, new)]
        print(f"{name:24} presence {old[1].item():.3f} -> {new[1].item():.3f}; landmarks off by {off[0]:.3f} px, shape by {off[3] * 1000:.3f} mm")
        worst_pixels, worst_shape = max(worst_pixels, off[0]), max(worst_shape, off[3])
        worst_share = max(worst_share, off[1], off[2])
    good = worst_pixels < 0.5 and worst_shape < 0.001 and worst_share < 0.02
    print("The same" if good else "NOT the same")
    return good


def graph_input(session):
    return session.get_inputs()[0].name


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--check", nargs="*", metavar="PHOTO")
    options = parser.parse_args()
    TARGET.write_bytes(convert(onnx.load(str(SOURCE))).SerializeToString(deterministic=True))
    print(f"Wrote {TARGET} ({TARGET.stat().st_size / 1e6:.1f} MB)")
    if options.check is not None and not check(options.check):
        sys.exit(1)
