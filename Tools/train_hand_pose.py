"""Trains the hand pose recogniser (HandPose.cs) and writes its weights (HandPoseWeights.cs).

It learns from HaGRIDv2, over a million photos of labelled hands, by the 21 landmarks MediaPipe found in each photo: the same
that the app has for the hand it tracks, so the photos themselves aren't needed. Those are of other people's hands, so it also learns
from made-up ones seen from their owner's eyes (owner_hands.py). Get annotations.zip (719 MB), from "annotations" in
https://github.com/hukenovs/hagrid, then, with numpy installed:

    python Tools/train_hand_pose.py annotations.zip

The weights are under the dataset's licence (THIRD_PARTY_NOTICES.md).
"""
import base64, json, os, sys, time, zipfile
from concurrent.futures import ProcessPoolExecutor
import numpy as np
import owner_hands

POSES = ["Other", "OpenPalm", "OpenPinch", "ClosedPinch", "Thumb"]
OF = {"palm": 1, "stop": 1, "stop_inverted": 1, "ok": 2, "grip": 3, "like": 4, "dislike": 4}
# Two hands held flat together: each is an open palm, but isn't called one.
SKIP = {"holy", "timeout", "hand_heart", "hand_heart2"}
PALM = [0, 5, 9, 13, 17]
SIZES = [42, 96, 48, 5]
SECONDS = 150
# How many made-up hands, and how many of them go with each step's photos.
OWN = 400_000
OWN_SHARE = 768
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Assets/_Project/Scripts/Hands/Gestures/HandPoseWeights.cs")


def read(job):
    path, name = job
    points, labels = [], []
    for photo in json.loads(zipfile.ZipFile(path).read(name)).values():
        for label, hand in zip(photo["labels"], photo.get("hand_landmarks") or []):
            if hand and len(hand) == 21 and label not in SKIP:
                points.append(hand)
                labels.append(label)
    return name.split("/")[1], np.array(points, np.float32).reshape(-1, 21, 2), labels


def span(p):
    return sum(np.linalg.norm(p[:, a] - p[:, b], axis=1) for i, a in enumerate(PALM) for b in PALM[i + 1:]) / 10


def normal(p):
    """As HandPose.Fill: from the wrist, with the middle knuckle straight up, in palm widths."""
    p = p - p[:, :1]
    up = p[:, 9] / np.maximum(1e-6, np.linalg.norm(p[:, 9], axis=1, keepdims=True))
    x = p[..., 0] * -up[:, None, 1] + p[..., 1] * up[:, None, 0]
    y = p[..., 0] * up[:, None, 0] + p[..., 1] * up[:, None, 1]
    return np.stack([x, y], -1) / np.maximum(1e-6, span(p))[:, None, None]


def square(p):
    """The landmarks are in shares of the photo, 3:4 or 4:3: whichever makes the palm more like one seen from the front."""
    both = [normal(p * np.array([a, 1], np.float32)) for a in (0.75, 4 / 3)]
    usual = np.median(both[0][:, PALM], 0)
    miss = [np.minimum(np.abs(b[:, PALM] - usual).sum((1, 2)), np.abs(b[:, PALM] * [-1, 1] - usual).sum((1, 2))) for b in both]
    return np.where((miss[1] < miss[0])[:, None, None], both[1], both[0]).astype(np.float32)


def vary(p, rng, least=0.4):
    """As seen from another side, which squeezes a hand one way; either hand; and landmarks a little off."""
    n = len(p)
    a, s = rng.uniform(0, np.pi, n), np.where(rng.random(n) < 0.75, rng.uniform(least, 1, n), 1)
    d = np.stack([np.cos(a), np.sin(a)], 1)
    p = p + ((p * d[:, None]).sum(-1) * (s - 1)[:, None])[..., None] * d[:, None]
    p = p * np.stack([rng.choice([-1, 1], n), np.ones(n)], 1)[:, None]
    return normal((p + rng.normal(0, 0.03, p.shape)).astype(np.float32)).astype(np.float32)


def forward(net, x):
    seen = [x]
    for i, (w, b) in enumerate(net):
        x = x @ w + b
        if i < len(net) - 1:
            x = np.maximum(x, 0)
        seen.append(x)
    e = np.exp(x - x.max(1, keepdims=True))
    return e / e.sum(1, keepdims=True), seen


def train(p, y, rng):
    own, own_y = owner_hands.hands(OWN, rng)
    own = normal(own).astype(np.float32)
    net = [[rng.normal(0, np.sqrt(2 / a), (a, b)).astype(np.float32), np.zeros(b, np.float32)] for a, b in zip(SIZES, SIZES[1:])]
    m = [[np.zeros_like(v) for v in layer] for layer in net]
    v2 = [[np.zeros_like(v) for v in layer] for layer in net]
    by = [np.flatnonzero(y == c) for c in range(5)]
    share = [512, 160, 160, 160, 160]
    begun, step = time.time(), 0
    while (done := (time.time() - begun) / SECONDS) < 1:
        pick = np.concatenate([rng.choice(b, k) for b, k in zip(by, share)])
        mine = rng.integers(0, len(own), OWN_SHARE)
        x = np.concatenate([vary(p[pick], rng), own[mine] * np.stack([rng.choice([-1, 1], OWN_SHARE), np.ones(OWN_SHARE)], 1)[:, None].astype(np.float32)])
        x, t = x.reshape(len(x), -1), np.concatenate([y[pick], own_y[mine]])
        out, seen = forward(net, x)
        g = out.copy()
        g[np.arange(len(t)), t] -= 1
        g /= len(t)
        step += 1
        rate = 3e-3 * (1 - done) + 1e-5
        for i in range(len(net) - 1, -1, -1):
            grads = [seen[i].T @ g + 1e-5 * net[i][0], g.sum(0)]
            g = (g @ net[i][0].T) * (seen[i] > 0)
            for j in (0, 1):
                m[i][j] = 0.9 * m[i][j] + 0.1 * grads[j]
                v2[i][j] = 0.999 * v2[i][j] + 0.001 * grads[j] ** 2
                net[i][j] -= rate * (m[i][j] / (1 - 0.9 ** step)) / (np.sqrt(v2[i][j] / (1 - 0.999 ** step)) + 1e-8)
    print(f"{step} steps")
    return net


def report(net, p, y, labels, what):
    out = forward(net, p.reshape(len(p), -1))[0]
    print(f"\n{what}: {len(p)} hands")
    for c in range(1, 5):
        sure = out[:, c] > 0.8
        wrong = [f"{n} {np.mean(sure[labels == n]):.1%}" for n in sorted(set(labels), key=lambda n: -np.mean(sure[labels == n])) if OF.get(n, 0) != c][:3]
        print(f"  {POSES[c]:12s} found {np.mean(sure[y == c]):.1%}, wrongly {np.mean(sure[y != c]):.2%} (most: {', '.join(wrong)})")
    gap = np.linalg.norm(p[:, 4] - p[:, 8], axis=1)
    pinch = (y == 2) | (y == 3)
    s = out[:, 2] + out[:, 3] > 0.8
    print(f"  Any pinch    found {np.mean(s[pinch]):.1%}, wrongly {np.mean(s[~pinch]):.2%}; by the gap alone (0.55) {np.mean(gap[pinch] < .55):.1%}, wrongly {np.mean(gap[~pinch] < .55):.2%}")


def write(net, p):
    data = np.concatenate([v.ravel() for layer in net for v in layer]).astype("<f2").tobytes()
    text = base64.b64encode(data).decode()
    lines = "\" +\n            \"".join(text[i:i + 120] for i in range(0, len(text), 120))
    # A hand of each pose with what the network makes of it, for the test that HandPose.cs does the same.
    small = [[v.astype("<f2").astype(np.float32) for v in layer] for layer in net]
    hands = [np.round(h, 3) for h in p]
    checks = ",\n".join("            new[] { " + ", ".join(f"{v:.3f}f" for v in h.ravel()) + " }" for h in hands)
    outs = ",\n".join("            new[] { " + ", ".join(f"{v:.4f}f" for v in forward(small, normal(h[None]).reshape(1, -1))[0][0]) + " }" for h in hands)
    with open(OUT, "w", newline="\n") as f:
        f.write(f"""namespace CardboardXR.Hands
{{
    // Made by Tools/train_hand_pose.py from HaGRIDv2 (https://github.com/hukenovs/hagrid) and made-up hands. Unlike the rest of the app, these numbers
    // are under that dataset's licence, a variant of CC BY-SA 4.0: see THIRD_PARTY_NOTICES.md.
    public static class HandPoseWeights
    {{
        // Each layer's weights, input by input, and then its biases, as 16-bit floats.
        public const string k_Layers =
            "{lines}";

        // A hand of each pose from the photos nobody trained on, and what the network makes of it.
        public static readonly float[][] Hands =
        {{
{checks},
        }};

        public static readonly float[][] Poses =
        {{
{outs},
        }};
    }}
}}
""")
    print(f"\n{len(data)} bytes in {OUT}")


def main():
    rng = np.random.default_rng(1)
    names = [n for n in zipfile.ZipFile(sys.argv[1]).namelist() if n.endswith(".json") and "checkpoint" not in n and os.path.basename(n)[:-5] not in SKIP]
    sets = {}
    with ProcessPoolExecutor(5) as pool:
        for part, points, labels in pool.map(read, [(sys.argv[1], n) for n in names]):
            sets.setdefault(part, []).append((points, labels))
    ready = {}
    for part in ("train", "test"):
        labels = np.array(sum((l for _, l in sets[part]), []))
        ready[part] = square(np.concatenate([p for p, _ in sets[part]])), np.array([OF.get(l, 0) for l in labels]), labels
    p, y, _ = ready["train"]
    print("training on", {n: int((y == c).sum()) for c, n in enumerate(POSES)})
    net = train(p, y, rng)
    p, y, labels = ready["test"]
    report(net, p, y, labels, "People it never saw")
    report(net, vary(p, rng, 0.5), y, labels, "The same, seen from other sides")
    own, own_y = owner_hands.hands(40_000, rng)
    report(net, normal(own), own_y, own_y.astype(str), "Made-up hands from their owner's eyes")
    sure = forward(net, p.reshape(len(p), -1))[0]
    write(net, [p[np.flatnonzero((y == c) & (sure[:, c] > 0.9))[0]] for c in range(5)])


if __name__ == "__main__":
    main()
