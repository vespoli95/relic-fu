"""Changes to the fighters' models in Assets/Resources/Scenery/Rigs/, which are packed files that no art tool opens.

    python factory/fighters/edit_fighters.py            (needs numpy)

- The Ranger (1) and the Dwarf (5) get lighter skin.
- The Bandit (4) gets a hood with a cape in place of his hat, feather and neckerchief, and a bare, bearded face.
It can run again: it starts from the models as they were in commit b500363, so change the numbers here and run it.
"""
import gzip
import json
import math
import struct
import subprocess
from pathlib import Path
import numpy as np

REPO = Path(__file__).resolve().parents[2]
RIGS = "Assets/Resources/Scenery/Rigs"
BEFORE = "b500363"
OUTLINE = .022  # How far the dark line stands out, like the other parts.


class Mesh:
    """Triangles whose front is where cross(b - a, c - a) points. A head faces -Z."""
    def __init__(self, v, t): self.v, self.t = v, t  # v: position, normal, uv, colour


def read(fighter):
    b = gzip.decompress(subprocess.run(["git", "show", f"{BEFORE}:{RIGS}/{fighter}.bytes"], cwd=REPO, capture_output=True, check=True).stdout)
    n = struct.unpack("<i", b[4:8])[0]
    data, at, meshes = b[8:8 + n], 8 + n, []
    for _ in range(json.loads(data)["meshes"]):
        count, indices = struct.unpack("<ii", b[at:at + 8]); at += 8
        v = np.frombuffer(b, "<f4", count * 11, at).reshape(count, 11).copy(); at += count * 44
        meshes.append(Mesh(v, np.frombuffer(b, "<i4", indices, at).reshape(-1, 3)[:, ::-1].copy())); at += indices * 4
    return data, meshes


def write(fighter, data, meshes):
    out = [b"RF01", struct.pack("<i", len(data)), data]
    for m in meshes: out += [struct.pack("<ii", len(m.v), m.t.size), m.v.astype("<f4").tobytes(), m.t[:, ::-1].astype("<i4").tobytes()]
    (REPO / RIGS / f"{fighter}.bytes").write_bytes(gzip.compress(b"".join(out), 9, mtime=0))


def is_colour(v, colour): return np.abs(v[:, 8:11] - colour).max(1) < .006


def paint(meshes, old, new):
    found = 0
    for m in meshes:
        hit = is_colour(m.v, old)
        m.v[hit, 8:11] = new
        found += hit.sum()
    assert found, f"nothing has the colour {old}"


def faces(polygons, colour):
    """Flat faces, each with its own corners, in triangles."""
    v, t = [], []
    for p in polygons:
        p = np.array(p, float)
        n = sum(np.cross(p[i] - p[0], p[i + 1] - p[0]) for i in range(1, len(p) - 1))
        n /= np.linalg.norm(n)
        first = len(v)
        # The paint's texture is soft noise, so any even spread of it will do.
        for q in p: v.append([*q, *n, .5 * (q[0] + q[2]) + .5, .5 * (q[1] - .3 * q[2]) + .5, *colour])
        t += [[first, first + i, first + i + 1] for i in range(1, len(p) - 1)]
    return Mesh(np.array(v), np.array(t))


def loft(rings, colour, closed=False):
    """A skin from each row of points to the next. Seen from outside, the rows go to the right and each next one is above."""
    out = []
    for a, b in zip(rings, rings[1:]):
        for i in range(len(a) - (0 if closed else 1)):
            k = (i + 1) % len(a)
            for f in ((a[i], b[i], b[k]), (a[i], b[k], a[k])):
                if np.linalg.norm(np.cross(np.subtract(f[1], f[0]), np.subtract(f[2], f[0]))) > 1e-7: out.append(f)
    return faces(out, colour)


def flip(m): return Mesh(np.concatenate([m.v[:, :3], -m.v[:, 3:6], m.v[:, 6:]], 1), m.t[:, ::-1])


def join(*parts):
    v, t, first = [], [], 0
    for m in parts:
        v.append(m.v); t.append(m.t + first)
        first += len(m.v)
    return Mesh(np.concatenate(v), np.concatenate(t))


def without(m, colours):
    gone = np.any([is_colour(m.v, c) for c in colours], 0)
    keep = ~gone[m.t[:, 0]]
    used = np.unique(m.t[keep])
    place = np.zeros(len(m.v), int)
    place[used] = np.arange(len(used))
    return Mesh(m.v[used], place[m.t[keep]])


def outline(m):
    """The same shape, a little larger. The game draws only its far side."""
    keys, where = np.unique(m.v[:, :3].round(4), axis=0, return_inverse=True)
    normal = np.zeros((len(keys), 3))
    np.add.at(normal, where.ravel(), m.v[:, 3:6])
    normal /= np.maximum(1e-6, np.linalg.norm(normal, axis=1, keepdims=True))
    v = np.zeros((len(keys), 11))
    v[:, :3], v[:, 3:6], v[:, 8:] = keys + normal * OUTLINE, normal, 1
    return Mesh(v, where.ravel()[m.t])


# ---- The Bandit's clothes. Colours are linear, as in the files.

HAT, HAIR, LEATHER, GOLD, RED = (.018, .014, .025), (.089, .021, .014), (.188, .056, .02), (.761, .376, .072), (.565, .016, .022)
CLOTH, CAPE, LINING, BEARD, LIPS = (.050, .122, .220), (.021, .053, .108), (.008, .016, .034), (.085, .030, .017), (.42, .11, .07)


def hood():
    """Arches from the rim in front to the point at the back, which hangs down."""
    def arch(z, w, top, low, fall=0.):
        side = [(.86, low), (1., low * .45), (1.02, top * .30), (.86, top * .68), (.50, top * .93)]
        right = [(w * x, y - fall * abs(x), z + .05 * (1 - abs(x))) for x, y in side]
        return [*[(-x, y, q) for x, y, q in right], (0, top, z - .03), *right[::-1]]
    shape = [(-.37, .375, .41, -.36), (-.22, .42, .475, -.36), (.02, .44, .51, -.36), (.26, .415, .49, -.36), (.45, .30, .41, -.32)]
    point = [[(.11 * (i - 5) / 5, .20 - .03 * abs(i - 5) / 5, .63) for i in range(11)], [(0, -.02, .74)] * 11]
    outside = [arch(*a) for a in shape] + point
    inside = [arch(-.385, .335, .355, -.36)] + [arch(z, w - .03, top - .03, low) for z, w, top, low in shape[1:]]
    rim = [outside[0], inside[0]]
    back = [inside[-1], [(0, .1, .46)] * 11]
    # The arch is open below the point.
    last = outside[len(shape) - 1]
    panel = faces([(last[i], last[i + 1], (0, last[0][1], last[0][2])) for i in range(len(last) - 1)], CLOTH)
    if panel.v[:, 5].sum() < 0: panel = flip(panel)
    return join(loft(outside, CLOTH), panel, flip(loft(rim, LEATHER)), flip(loft(inside + back[1:], LINING)))


def cape():
    """A short shoulder cape with a cut edge, as sewn to medieval hoods."""
    def ring(rx, rz, y, z, points, cut=0.):
        return [(rx * math.sin(a), y - (cut if i % 2 else 0), z - rz * math.cos(a)) for i, a in enumerate(2 * math.pi * k / points for k in range(points))]
    n = 22
    rings = [ring(.71, .50, .53, .0, n, .15), ring(.69, .48, .66, .0, n), ring(.56, .42, .835, -.01, n), ring(.30, .29, .93, -.05, n)]
    skin = loft(rings, CAPE, closed=True)
    hem = [ring(.718, .508, .60, .0, n), ring(.706, .496, .655, .0, n)]
    # A brooch in front, which stands out like a small pyramid.
    y, z, r = .735, -.455, .085
    edge, tip = [(-r, y, z), (0, y + r * 1.2, z + .03), (r, y, z), (0, y - r * 1.2, z - .03)], (0, y, z - .06)
    brooch = faces([(edge[i], edge[(i + 1) % 4], tip) for i in range(4)], GOLD)
    return join(skin, flip(skin), loft(hem, LEATHER, closed=True), brooch)


def face():
    """What the neckerchief hid: a short beard, a moustache and a mouth."""
    beard = [[(-.255, -.02, -.20), (-.235, -.10, -.30), (-.10, -.135, -.375), (.10, -.135, -.375), (.235, -.10, -.30), (.255, -.02, -.20)],
             [(-.27, -.16, -.20), (-.20, -.24, -.33), (-.09, -.285, -.40), (.09, -.285, -.40), (.20, -.24, -.33), (.27, -.16, -.20)],
             [(-.17, -.29, -.16), (-.13, -.325, -.27), (-.05, -.375, -.345), (.05, -.375, -.345), (.13, -.325, -.27), (.17, -.29, -.16)]]
    mouth = [[(-.055, -.155, -.392), (.055, -.155, -.392), (.045, -.185, -.40), (-.045, -.185, -.40)]]
    nose = [[(-.035, -.07, -.365), (.035, -.07, -.365), (0, -.06, -.43)], [(0, -.06, -.43), (.022, .035, -.365), (-.022, .035, -.365)],
            [(-.035, -.07, -.365), (0, -.06, -.43), (-.022, .035, -.365)], [(.035, -.07, -.365), (.022, .035, -.365), (0, -.06, -.43)]]
    def outward(polygons):
        """Turns every face away from the middle of the head."""
        good = []
        for p in polygons:
            n = np.cross(np.subtract(p[1], p[0]), np.subtract(p[2], p[0]))
            good.append(p if n @ (np.mean(p, 0) - (0, -.1, 0)) > 0 else p[::-1])
        return good
    strips = [(a[i], a[i + 1], b[i + 1], b[i]) for a, b in zip(beard, beard[1:]) for i in range(5)]
    return join(faces(outward(strips), BEARD), faces(outward(mouth), LIPS), faces(outward(nose), (.92, .50, .29)))


def main():
    data, m = read(1)
    paint(m, (.578, .191, .080), (.96, .55, .335))  # Skin
    paint(m, (.231, .028, .020), (.56, .15, .10))   # Mouth
    write(1, data, m)

    data, m = read(5)
    paint(m, (.485, .125, .051), (.95, .47, .29))   # Skin
    paint(m, (1.0, .309, .095), (1.0, .37, .22))    # Nose
    write(5, data, m)

    data, m = read(4)
    nodes = {n["name"]: n["mesh"] for n in json.loads(data)["nodes"]}
    head, coat = nodes["Head"], nodes["Costume"]
    bare = m[head]
    brows = is_colour(bare.v, HAT) & (bare.v[:, 1] < .175) & (bare.v[:, 2] > -.41) & (bare.v[:, 2] < -.2) & (np.abs(bare.v[:, 0]) < .25)
    bare.v[brows, 8:11] = BEARD  # The same colour as the hat's, which goes.
    hair = is_colour(bare.v, HAIR)
    bare.v[hair, 2] = np.minimum(bare.v[hair, 2], .05 + .3 * bare.v[hair, 2])  # It would stick out at the back of the hood.
    m[head] = join(without(bare, [HAT, LEATHER, RED, GOLD]), face(), hood())
    m[head + 1] = outline(m[head])
    m[coat] = join(m[coat], cape())
    m[coat + 1] = outline(m[coat])
    for name in ("Scarf-1", "Scarf1"): m[nodes[name]].v[:, 8:11] = CLOTH
    write(4, data, m)
    # Two pieces of the neckerchief fly off when he is knocked out.
    path = REPO / "Assets/Resources/Scenery/Effects/4.bytes"
    b = gzip.decompress(path.read_bytes())
    n = struct.unpack("<i", b[4:8])[0]
    red, cloth = b'"color":[0.72,0.025,0.035]', b'"color":[0.06,0.15,0.27]'
    assert (red in b[:8 + n]) != (cloth in b[:8 + n])
    text = b[8:8 + n].replace(red, cloth)
    path.write_bytes(gzip.compress(b"RF01" + struct.pack("<i", len(text)) + text + b[8 + n:], 9, mtime=0))


if __name__ == "__main__": main()
