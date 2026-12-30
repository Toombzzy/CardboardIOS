"""Made-up hands seen from their owner's eyes, for train_hand_pose.py: HaGRID's photos are all of someone else's hand, from the front.

In cm: the wrist at 0, the fingers along y, the palm facing z and the thumb on the x side.
"""
import numpy as np

KNUCKLES = np.array([[2.6, 9.0, 0], [0.4, 9.3, 0], [-1.6, 8.7, 0], [-3.4, 7.7, 0]])
# How far apart the fingertips of an almost-pinch are, in cm, and how many of the hands are held out level.
GAP = (3, 5.5)
LEVEL = 0.6
BONES = np.array([[4.4, 2.6, 2.1], [4.9, 3.0, 2.3], [4.5, 2.8, 2.3], [3.5, 2.1, 2.0]])


def unit(v):
    return v / np.maximum(1e-6, np.linalg.norm(v, axis=-1, keepdims=True))


def fingers(curl, spread, rng):
    """curl: n x 4, 0 straight to 1 in a fist."""
    n = len(curl)
    out = np.zeros((n, 4, 4, 3))
    out[:, :, 0] = KNUCKLES
    first = np.radians(curl * 75 + rng.normal(0, 10, (n, 4)))
    bend = np.radians(np.clip(curl * 100 + rng.normal(0, 9, (n, 4)), 0, 115))
    last = np.radians(np.clip(curl * 60 + rng.normal(0, 9, (n, 4)), 0, 80))
    aside = np.radians(np.array([8, 1, -6, -14]) * spread[:, None] * (1 - curl) + rng.normal(0, 3, (n, 4)))
    for i, a in enumerate((first, first + bend, first + bend + last)):
        way = np.stack([np.sin(aside) * np.cos(a), np.cos(aside) * np.cos(a), np.sin(a)], -1)
        out[:, :, i + 1] = out[:, :, i] + way * BONES[None, :, i, None]
    return out


def make(n, kind, rng):
    """n hands: thumb, fist, palm, openpinch, closedpinch, almostpinch (the fingertips near each other, but
    apart), point, partial (a thumb out with a finger or more out too)."""
    curl = np.clip(rng.normal(0.05, 0.08, (n, 4)), 0, 0.3)
    if kind in ("thumb", "fist"):
        curl = np.clip(rng.normal(0.95, 0.1, (n, 1)) + rng.normal(0, 0.06, (n, 4)), 0.72, 1.15)
    elif kind in ("point", "partial"):
        out = rng.random((n, 4)) < 0.5
        out[np.arange(n), rng.integers(0, 4, n)] = True
        curl = np.where(out, curl, rng.normal(0.95, 0.1, (n, 4)))
    elif kind == "relaxed":
        curl = np.clip(rng.uniform(0.35, 0.65, (n, 1)) + rng.normal(0, 0.08, (n, 4)), 0, 0.7)
    elif kind == "almostpinch":
        curl[:, 1:] = rng.uniform(0, 0.9, (n, 1)) + rng.normal(0, 0.08, (n, 3))
    elif kind == "closedpinch":
        curl[:, 1:] = rng.uniform(0.5, 1, (n, 1)) + rng.normal(0, 0.06, (n, 3))
    if "pinch" in kind:
        curl[:, 0] = rng.uniform(0.35, 0.65, n)
    f = fingers(curl, rng.uniform(0, 1.8, n), rng)
    base = np.array([1.6, 1.8, 0.8]) + rng.random((n, 3)) * [1.0, 1.4, 1.9]
    if kind in ("thumb", "partial"):
        # Out to the side of the hand, from along the fingers' knuckles to well back, and a little to either side of its plane.
        a, b = np.radians(rng.uniform(20, 105, n)), np.radians(rng.normal(0, 18, n))
        way = np.stack([np.sin(a) * np.cos(b), np.cos(a) * np.cos(b), np.sin(b)], 1)
        meta = unit(way * 0.6 + unit(np.array([0.75, 0.65, 0.15]) + rng.normal(0, 0.08, (n, 3))))
        bent = unit(way + np.stack([-np.cos(a), np.sin(a), 0 * a], 1) * rng.normal(-0.1, 0.22, (n, 1)))
        thumb = [base, base + meta * 4.4]
        thumb.append(thumb[1] + way * 3.2)
        thumb.append(thumb[2] + bent * 2.7)
    else:
        if "pinch" in kind:
            tip = f[:, 0, 3] + rng.normal(0, 0.4, (n, 3)) + [0.2, -0.5, 0.3]
            if kind == "almostpinch":
                tip += unit(rng.normal(size=(n, 3)) + [0.4, -0.8, 0]) * rng.uniform(*GAP, (n, 1))
        elif kind in ("fist", "point"):
            # Over the curled fingers, or along their side.
            over = rng.random((n, 1))
            tip = np.array([-1.0, 7.4, 5.6]) * over + np.array([3.6, 7.8, 2.6]) * (1 - over) + rng.normal(0, 0.6, (n, 3))
        else:
            tip = np.array([2.4, 8.2, 2.2]) + rng.random((n, 1)) * [5.8, -0.6, 0.0] + rng.normal(0, 0.8, (n, 3))
        meta = unit(np.array([0.7, 0.75, 0.35]) + 0.5 * unit(tip - base) + rng.normal(0, 0.08, (n, 3)))
        joint = base + meta * 4.2
        to = tip - joint
        length = np.linalg.norm(to, axis=1, keepdims=True)
        reach = np.minimum(length, 5.7)
        tip = joint + unit(to) * reach
        # The middle joint of two bones, 3.2 and 2.7, bent away from the palm.
        along = (reach ** 2 + 3.2 ** 2 - 2.7 ** 2) / (2 * np.maximum(reach, 0.6))
        out = np.sqrt(np.maximum(0, 3.2 ** 2 - along ** 2))
        side = np.array([1.0, 0.3, -0.2]) - unit(to) * (unit(to) @ np.array([1.0, 0.3, -0.2]))[:, None]
        thumb = [base, joint, joint + unit(to) * along + unit(side) * out, tip]
    hand = np.concatenate([np.zeros((n, 1, 3)), np.stack(thumb, 1), f.reshape(n, 16, 3)], 1)
    return hand * rng.normal(1, 0.07, (n, 1, 3)) * rng.normal(1, 0.08, (n, 1, 1))


def seen(hand, rng):
    """The image of hands held 22 to 65 cm from their owner's eyes. The arm comes from the owner, so the fingers never point back at them.

    Most are held out level, which the owner sees along the arm: the fingers hide behind the hand there, and it was known the least."""
    n = len(hand)
    away = unit(rng.normal(size=(n * 3 + 50, 3)))
    away = away[away[:, 1] < 0.3][:n]
    along = unit(np.stack([rng.uniform(-0.45, 0.8, n), np.full(n, -0.85), rng.uniform(-0.75, 0.75, n)], 1))
    away = np.where(rng.random((n, 1)) < LEVEL, along, away)
    span = np.linalg.norm(hand[:, 5] - hand[:, 17], axis=1)
    hand = hand - hand[:, [0, 5, 17]].mean(1, keepdims=True)
    side = unit(np.cross(away, rng.normal(size=(n, 3))))
    up = np.cross(away, side)
    x, y, near = (np.einsum("nij,nj->ni", hand, v) for v in (side, up, away))
    depth = rng.uniform(22, 65, (n, 1)) - near
    image = np.stack([x, y], -1) / depth[..., None] * depth.mean(1)[:, None, None]
    # The model guesses at what's behind the rest of the hand.
    hidden = np.clip((near.max(1, keepdims=True) - near) / 8, 0, 1)
    return (image + rng.normal(size=image.shape) * (span[:, None] * (0.03 + 0.07 * hidden))[..., None]).astype(np.float32)


# Each kind, the pose it is, and how much of the hands. None are "relaxed" as a palm: that's halfway to one.
KINDS = {"thumb": (4, 0.24), "fist": (0, 0.13), "partial": (0, 0.13), "point": (0, 0.08), "relaxed": (0, 0.1), "almostpinch": (0, 0.06),
         "palm": (1, 0.1), "openpinch": (2, 0.1), "closedpinch": (3, 0.1)}


def hands(n, rng):
    images, poses = [], []
    for kind, (pose, share) in KINDS.items():
        images.append(seen(make(int(n * share), kind, rng), rng))
        poses += [pose] * len(images[-1])
    return np.concatenate(images), np.array(poses)
