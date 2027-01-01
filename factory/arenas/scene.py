"""Puts an arena together outside Unity, the way ArenaBuilder, ArenaScenery, ArenaProps, ArenaCastle, ArenaMoat and Drawbridge do.

Used by make_previews.py. Each part below names the C# it follows, so a change there has to be made here too.
Coordinates are Unity's: X right, Y up, Z away from the camera. Nothing here changes the game.
"""
import gzip
import json
import math
import struct
from pathlib import Path
import numpy as np

RES = Path(__file__).resolve().parents[2] / "Assets/Resources"
CONFIG = json.loads((RES.parent / "StreamingAssets/game_config.json").read_text())["arena"]
LAYOUTS = json.loads((RES / "Arenas/Layouts.json").read_text(encoding="utf-8"))["layouts"]
TIME = 2.  # Seconds, for everything that moves.


def euler(x=0, y=0, z=0):
    """Unity's order: around Z, then X, then Y."""
    x, y, z = np.radians([x, y, z])
    rx = np.array([[1, 0, 0], [0, np.cos(x), -np.sin(x)], [0, np.sin(x), np.cos(x)]])
    ry = np.array([[np.cos(y), 0, np.sin(y)], [0, 1, 0], [-np.sin(y), 0, np.cos(y)]])
    rz = np.array([[np.cos(z), -np.sin(z), 0], [np.sin(z), np.cos(z), 0], [0, 0, 1]])
    return ry @ rx @ rz


def from_quaternion(q):
    x, y, z, w = np.array(q, float) / np.linalg.norm(q)
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def look(forward, up=(0, 1, 0)):
    f = np.array(forward, float) / np.linalg.norm(forward)
    r = np.cross(up, f)
    r = np.array([1., 0, 0]) if np.linalg.norm(r) < 1e-6 else r / np.linalg.norm(r)
    return np.stack([r, np.cross(f, r), f], 1)


class Mesh:
    """Triangles whose front is where cross(b - a, c - a) points, as in Unity."""
    def __init__(self, points, normals, uv, colors, triangles):
        self.points, self.normals, self.uv, self.colors, self.triangles = points, normals, uv, colors, triangles
        self.low, self.high = points.min(0), points.max(0)


class Node:
    def __init__(self, name, parent=None, p=(0, 0, 0), r=None, s=(1, 1, 1)):
        self.name, self.p, self.r, self.s = name, np.array(p, float), np.eye(3) if r is None else r, np.array(s, float)
        self.parent, self.children, self.active, self.mesh, self.paint = None, [], True, None, None
        self.cast, self.receive = True, True
        if parent is not None: self.move_to(parent)

    def move_to(self, parent):
        self.parent = parent
        parent.children.append(self)

    def matrix(self):
        m = np.eye(4)
        m[:3, :3], m[:3, 3] = self.r * self.s, self.p
        return m if self.parent is None else self.parent.matrix() @ m

    def scale(self):
        return self.s if self.parent is None else self.s * self.parent.scale()

    def all(self, inactive=True):
        if not inactive and not self.active: return
        yield self
        for c in self.children: yield from c.all(inactive)

    def find(self, name): return next((c for c in self.children if c.name == name), None)

    def show(self, mesh, paint, cast=True):
        self.mesh, self.paint, self.cast, self.receive = mesh, paint, cast, True

    def bounds(self):
        m = self.matrix()
        c = np.array([[x, y, z] for x in (0, 1) for y in (0, 1) for z in (0, 1)]) * (self.mesh.high - self.mesh.low) + self.mesh.low
        c = c @ m[:3, :3].T + m[:3, 3]
        return c.min(0), c.max(0)


def starts(name, some): return any(name.startswith(s) for s in some)


def ears(p):
    """Cuts a flat outline into triangles. Swallow-tailed merlons have notched ones."""
    n = sum(np.cross(p[i] - p[0], p[(i + 1) % len(p)] - p[0]) for i in range(1, len(p)))
    left, out = list(range(len(p))), []
    side = lambda a, b, c: np.cross(p[b] - p[a], p[c] - p[a]) @ n
    while len(left) > 3:
        for k in range(len(left)):
            a, b, c = left[k - 1], left[k], left[(k + 1) % len(left)]
            if side(a, b, c) <= 1e-12: continue
            if any(min(side(a, b, q), side(b, c, q), side(c, a, q)) >= 0 for q in left if q not in (a, b, c)): continue
            break
        else: k = 1; a, b, c = left[0], left[1], left[2]
        out.append((a, b, c))
        left.pop(k)
    return out + [tuple(left)]


_models = {}
def model(arena, name):
    """An .obj as Unity reads it, with X mirrored."""
    key = (arena, name)
    if key not in _models:
        v, vt, vn, points, normals, uv, tris = [], [], [], [], [], [], []
        for line in (RES / f"Props/{arena}/{name}.obj").read_text().splitlines():
            w = line.split()
            if not w: continue
            if w[0] == "v": v.append([-float(w[1]), float(w[2]), float(w[3])])
            elif w[0] == "vn": vn.append([-float(w[1]), float(w[2]), float(w[3])])
            elif w[0] == "vt": vt.append([float(w[1]), float(w[2])])
            elif w[0] == "f":
                first = len(points)
                for c in w[1:]:
                    a, b, n = (int(q) - 1 for q in c.split("/"))
                    points.append(v[a]); uv.append(vt[b]); normals.append(vn[n])
                # Mirroring turns every face around, so the order is reversed to keep its front.
                tris += [[first + a, first + c, first + b] for a, b, c in ears(np.array(points[first:]))]
        _models[key] = Mesh(np.array(points), np.array(normals), np.array(uv), np.ones((len(points), 3)), np.array(tris))
    return _models[key]


def read(arena):
    """ArenaScenery.Read"""
    b = gzip.open(RES / f"Scenery/{arena}.bytes").read()
    assert b[:4] == b"RF01"
    n = struct.unpack("<i", b[4:8])[0]
    data, at, meshes = json.loads(b[8:8 + n]), 8 + n, []
    for _ in range(data["meshes"]):
        count, indices = struct.unpack("<ii", b[at:at + 8]); at += 8
        v = np.frombuffer(b, "<f4", count * 11, at).reshape(count, 11).astype(float); at += count * 44
        t = np.frombuffer(b, "<i4", indices, at).reshape(-1, 3)[:, ::-1]; at += indices * 4
        meshes.append(Mesh(v[:, :3], v[:, 3:6], v[:, 6:8], v[:, 8:11], t))
    return data, meshes


class Arena:
    def __init__(self, id, small=False):
        self.bp = bp = LAYOUTS[id - 1]
        self.id, self.small = id, small
        self.w, self.d = (CONFIG["smallArenaWidth"], CONFIG["smallArenaDepth"]) if small else (CONFIG["arenaWidth"], CONFIG["arenaDepth"])
        g = bp["Gate"]
        self.gate = np.array([g["x"] * self.w, 0, -g["y"] * self.d])
        self.root = Node("MysticalArena")
        self.platforms, self.ramps = [], []
        self.elevated()
        out = self.left_out()
        self.walls(out)
        for i, t in enumerate(bp.get("Traps") or []):
            if f"SpikeTrap_{i}" not in out: Node(f"SpikeTrap_{i}", self.root, (t["x"] * self.w, 0, -t["y"] * self.d))
        self.load(out)

    # ---- ArenaBuilder

    def elevated(self):
        for e in self.bp.get("ElevatedStructures") or []:
            x, z, w, d = e["Nx"] * self.w, -e["Nz"] * self.d, e["Width"], e["Depth"]
            side = {2: 3, 3: 2}.get(e["StairsSide"], e["StairsSide"])
            n, b = e["StairsLength"], e["StairsWidth"]
            self.platforms.append((x - w / 2, z - d / 2, x + w / 2, z + d / 2))
            sx, sz, sw, sd = {0: (x + w / 2 + n / 2, z, n, b), 1: (x - w / 2 - n / 2, z, n, b), 2: (x, z + d / 2 + n / 2, b, n), 3: (x, z - d / 2 - n / 2, b, n)}[side]
            self.ramps.append((sx - sw / 2, sz - sd / 2, sx + sw / 2, sz + sd / 2))

    def on_emblem(self, box):
        x = min(max(0, box[0]), box[2]) / self.w * 41
        z = min(max(0, box[1]), box[3]) / self.d * 26
        return x * x + z * z < 4.55 ** 2

    def wall_ground(self, wall):
        for s in wall["Sections"]:
            length = 2.7 if s.get("Short") else 4.5
            x, z = (.9, length) if s.get("AlongZ") else (length, .9)
            cx, cz = wall["Nx"] * self.w + s["X"], -wall["Nz"] * self.d + s["Z"]
            box = (cx - x / 2, cz - z / 2, cx + x / 2, cz + z / 2)
            if not self.on_emblem(box): yield box, s

    def left_out(self):
        bp, cfg, out = self.bp, CONFIG, set(self.bp.get("LeftOut") or [])
        taken = self.platforms + self.ramps
        far = lambda a, b: math.hypot(max(0, a[0] - b[2], b[0] - a[2]), max(0, a[1] - b[3], b[1] - a[3]))
        fits = lambda box: not self.on_emblem(box) and all(far(box, o) >= 1.1 for o in taken)

        def place(name, nx, nz, size, wanted):
            if name in out: return
            x, z = nx * self.w, -nz * self.d
            box = (x - size / 2, z - size / 2, x + size / 2, z + size / 2)
            if wanted and fits(box): taken.append(box)
            else: out.add(name)

        walls = min(cfg["wallCount"], 2 if self.small else 4)
        for i, wall in enumerate(bp["Walls"]):
            parts = [box for box, _ in self.wall_ground(wall)]
            if i < walls and all(fits(p) for p in parts): taken.extend(parts)
            else: out.add(f"BreakableWall_{i}")
        layout = bp["PillarLayout"]
        out.update(f"RunePillar_{i}" for i in range(len(layout)))
        for k in bp["KeepPillars"][:min(cfg["pillarCount"], 2 if self.small else 3)]:
            out.discard(f"RunePillar_{k}")
            width = max(1, bp["PillarScale"][k]) * {1: 1.65, 2: 1.45}.get(bp["PillarStyle"], 1.55)
            place(f"RunePillar_{k}", layout[k]["x"], layout[k]["y"], width, True)
        for i, b in enumerate(bp["Barrels"]): place(f"AlchemistBarrel_{i}", b["Nx"], b["Nz"], 1.25, True)
        for i, c in enumerate(bp["CrateLayout"]): place(f"Crate_{i}", c["x"], c["y"], 1.25, i < cfg["destructibleCrateCount"])
        for i, t in enumerate(bp.get("Traps") or []): place(f"SpikeTrap_{i}", t["x"], t["y"], 2.4, i < min(cfg["trapCount"], 2 if self.small else 3))
        return out

    def walls(self, out):
        for i, wall in enumerate(self.bp["Walls"]):
            if f"BreakableWall_{i}" in out: continue
            for k, (box, s) in enumerate(self.wall_ground(wall)):
                n = Node(f"BreakableWall_{i}_{k}", self.root, ((box[0] + box[2]) / 2, 0, (box[1] + box[3]) / 2), euler(y=90 if s.get("AlongZ") else 0))
                n.short = bool(s.get("Short"))

    # ---- ArenaScenery

    def keeps_size(self, name):
        return starts(name, ("RunePillar_", "Crate_", "AlchemistBarrel_", "ArenaFoliage_")) or name == "SunstoneFountain" or \
            any(e["Name"] == name for e in self.bp.get("ElevatedStructures") or []) or any(name in (p["Name"] + "_A", p["Name"] + "_B") for p in self.bp["Portals"])

    def load(self, out):
        bp, w, d = self.bp, self.w, self.d
        data, meshes = read(self.id)
        self.lights = data["lights"]
        paints = [dict(p, arena=self.id) for p in data["paints"]]
        sx, sz = w / data["width"], d / data["depth"]
        self.sx, self.sz = sx, sz
        self.stretched = Node("Stretched", self.root, s=(sx, 1, sz))
        nodes = []
        for n in data["nodes"]:
            name, pos, scale = n["name"], np.array(n["p"], float), np.array(n["s"], float)
            parent, active = self.stretched if n["parent"] < 0 else nodes[n["parent"]], True
            if n["parent"] < 0:
                if name in out: active = False
                if self.keeps_size(name):
                    parent = self.root
                    pos *= (sx, 1, sz)
                    for e in bp.get("ElevatedStructures") or []:
                        if e["Name"] == name: pos += (e["Nx"] * (w - data["width"]), 0, -e["Nz"] * (d - data["depth"]))
                    for p in bp["Portals"]:
                        if name == p["Name"] + "_A": pos[[0, 2]] = p["Ax"] * w, -p["Az"] * d
                        if name == p["Name"] + "_B": pos[[0, 2]] = p["Bx"] * w, -p["Bz"] * d
                elif any(m["Name"] == name for m in bp["Moats"]):
                    parent = self.root
                    pos *= (sx, 1, sz)
                    scale *= (min(1, w / 36), 1, sz)
            t = Node(name, parent, pos, from_quaternion(n["q"]), scale)
            t.active = active and not n.get("hidden")
            self.moving(t, n.get("anim"))
            nodes.append(t)
            if n["mesh"] < 0: continue
            t.mesh, t.paint, t.cast, t.receive = meshes[n["mesh"]], paints[n["paint"]], bool(n.get("cast")), bool(n.get("receive"))
        for m in bp["Moats"]:  # MoatWaterHazard.Bind
            pool = self.root.find(m["Name"])
            if pool: pool.find("MoatWater").paint["phase"] = pool.p[0]
        for t in self.root.children:  # AlchemistBarrel.Bind
            if t.name.startswith("AlchemistBarrel_") and t.find("Warning"): t.find("Warning").active = False
        for name in out: self.cover_ring(data, name)
        self.inks = dict(kind="Surface", color=[1, 1, 1], alpha=1, metal=0, rough=1, texture="inks", arena=self.id, repeat=[1, 1], offset=[0, 0])
        self.props()
        self.castle()
        if (bp.get("Moat") or {}).get("Speed", 0) > 0: Moat(self)
        self.drawbridge()

    def moving(self, t, a):
        if not a: return
        phase = a[1]
        if a[0] == 1:
            t.p = t.p + (0, math.sin(TIME * a[2] + phase) * a[3], 0)
            t.r = t.r @ euler(y=-math.degrees(TIME * a[4]))
        elif a[0] == 2:
            u = TIME * a[2] + phase
            t.p = t.p + (math.sin(u * .9) * 1.1, math.sin(u * 1.5) * .25, -math.cos(u * .8) * 1.1)
        elif a[0] == 3: t.r = t.r @ euler(math.degrees(-.08 - math.sin(TIME * 3.1 + phase) * .12), 0, math.degrees(math.cos(TIME * 2.3 + phase) * .06))
        elif a[0] == 5: t.r = euler(90) @ euler(y=TIME * 64)
        elif a[0] == 4:
            f = 1 + math.sin(TIME * 11 + phase) * .12
            t.s = np.array([.72 * f, .85 * (2 - f * .85), .72 * f])
            t.p = t.p + (0, math.sin(TIME * 8 + phase) * .05, 0)

    def cover_ring(self, data, name):
        if not name.startswith("RunePillar_"): return
        pillar = name[len("RunePillar_"):]
        file = RES / f"Arenas/Bare/{self.id}_{pillar}.png"
        if not file.exists(): return
        from PIL import Image
        size, floor = Image.open(file).size, Image.open(RES / f"Arenas/{self.id}.jpg").size
        paint = data["paints"][next(n for n in data["nodes"] if n["name"] == "CourtyardFloor")["paint"]]
        at = next(n for n in data["nodes"] if n["name"] == name)["p"]
        rep, off = paint["repeat"], paint["offset"]
        middle = lambda m, k: (round((m * rep[k] + off[k]) * floor[k]) / floor[k] - off[k]) / rep[k]
        x, z, w, d = middle(at[0], 0), middle(at[2], 1), .5 * size[0] / floor[0] / rep[0], .5 * size[1] / floor[1] / rep[1]
        mesh = Mesh(np.array([[-w, 0, -d], [-w, 0, d], [w, 0, d], [w, 0, -d]]), np.array([[0, 1., 0]] * 4), np.array([[0, 0], [0, 1], [1, 1], [1, 0.]]), np.ones((4, 3)), np.array([[0, 1, 2], [0, 2, 3]]))
        Node("BareFloor_" + pillar, self.stretched, (x, .01, z)).show(mesh, dict(paint, arena=self.id, texture=f"Bare/{self.id}_{pillar}", repeat=[1, 1], offset=[0, 0]), False)

    # ---- ArenaProps

    def props(self):
        def clear(t):
            for c in t.all(): c.mesh = None
        for t in list(self.root.all()):
            if t.name.startswith("ArenaFoliage_"):
                clear(t)
                Node("Plant", t.find("Sway")).show(model(self.id, "foliage" + str(int(t.name.split("_")[1]) % 2)), self.inks)
            elif t.name.startswith("BreakableWall_"): t.show(model(self.id, "short0" if t.short else "wall0"), self.inks)
            elif t.name.startswith("SpikeTrap_"): t.show(model(self.id, "grate"), self.inks)
            elif t.name.startswith("Spout_"):
                t.s, t.r = np.ones(3), look((-t.p[0], 0, -t.p[2]))
                t.show(model(self.id, "spout"), self.inks)
            elif t.name == "SunstoneFountain": t.find("Crystal").active = False
            elif t.name == "Battlements":
                if (t.matrix()[:3, :3] @ (0, 0, 1))[2] < -.3: t.r = t.r @ euler(y=180)
                t.show(model(self.id, "merlon"), self.inks)
            elif any(t.name in (p["Name"] + "_A", p["Name"] + "_B") for p in self.bp["Portals"]):
                light = next(c.paint for c in t.all() if c.mesh is not None and c.paint["kind"] == "Portal")
                for c in t.children: c.active = False
                Node("Arch", t).show(model(self.id, "portal"), self.inks)
                Node("Veil", t, r=euler(24)).show(model("Portal", "veil"), dict(light, doubleSided=True), False)
            elif t.name in ("BannerCloth", "VineBlossom") and t.mesh is not None:
                hanger = t.parent
                clear(hanger)
                Node("Cloth", hanger, r=euler(11.5)).show(model(self.id, "banner"), self.inks)

    # ---- ArenaCastle

    def castle(self):
        bp, w, d, s = self.bp, self.w, self.d, self.stretched.s
        root = Node("Castle", self.root)
        old = list(self.stretched.children)
        def part(name, at, turn, size=(1, 1, 1)):
            n = Node(name, root, at, turn, size)
            n.show(model(self.id, name), self.inks)
            return n
        for t in old:
            if t.name.startswith("CornerTower_"):
                t.active = False
                part("corner", (t.p[0] * s[0], 0, t.p[2] * s[2]), np.eye(3))
        openings = [(self.gate, 1.5 + 1.1)]
        for b in bp["Castle"]:
            at = np.array([b["Nx"] * w + b["X"], 0, -b["Nz"] * d + b["Z"]])
            n = part(b["Model"], at, euler(y=b["Turn"]))
            if b["Model"] == "gatehouse":
                openings.append((at, 3.3))
                for t in old:
                    x, z = abs(t.p[0] * s[0] - at[0]), t.p[2] * s[2] - at[2]
                    if abs(z) < 3 and (x < 3.8 and (starts(t.name, OLD_GATEHOUSE) or z > 1 and starts(t.name, BRICKS)) or x < 4.2 and starts(t.name, ORNAMENTS)): t.active = False
                self.cut_wall(at[0], at[2] + .57 * s[2], 2.2, 3)
            elif b["Model"] not in ("barbican", "bartizan"):
                low, high = n.bounds()
                for t in old:
                    x, z = t.p[0] * s[0], t.p[2] * s[2]
                    if starts(t.name, OUTSIDE) and low[0] - 2 < x < high[0] + 2 and low[2] - 2 < z < high[2] + 2: t.active = False
        for at, outward, length, deep, second in self.battlements(openings):
            part("curtain1" if second else "curtain0", at, look(outward), (length / 2.4, 1, deep))

    def battlements(self, openings):
        poly, s = self.bp["Polygon"], self.stretched.s
        count = len(poly)
        point = lambda i: np.array([poly[i % count]["x"] * self.w / s[0], 0, -poly[i % count]["y"] * self.d / s[2]])
        unit = lambda v: v / np.linalg.norm(v)
        outward = lambda a, b: np.cross(unit(b - a), (0, 1, 0))
        def corner(i):
            before, after = outward(point(i - 1), point(i)), outward(point(i), point(i + 1))
            return (point(i) + (before + after) * (.57 / (1 + before @ after))) * s
        for i in range(count):
            a, b = corner(i), corner(i + 1)
            along, out, flat, length = unit(b - a), outward(a, b), outward(point(i), point(i + 1)), np.linalg.norm(b - a)
            deep = s[0] * abs(flat[0]) + s[2] * abs(flat[2])
            gaps = []
            for at, side in openings:
                m = (at - a) @ along
                if abs((at - a) @ out) < 1.6 and -side < m < length + side: gaps.append((m - side, m + side))
            start = 0
            for g in sorted(gaps) + [(length, length)]:
                room = g[0] - start
                pieces = max(1, round(room / 2.4))
                for k in range(pieces if room > .6 else 0):
                    yield a + along * (start + (k + .5) * room / pieces), out, room / pieces, deep, k % 2 == 1 and out[2] >= -.5
                start = max(start, g[1])

    # ---- Drawbridge

    def cut_wall(self, middle, wall, reach, coping):
        s = self.stretched.s
        for t in list(self.stretched.children):
            if t.name != "" and not starts(t.name, BRICKS): continue
            x, half, hole = t.p[0] * s[0], t.s[0] * s[0] * .5, coping if t.s[1] < .2 else reach
            if abs(t.p[2] * s[2] - wall) > 1.25 or abs(x - middle) > hole + half - .02: continue
            if half > 2:
                for a, b in ((x - half, middle - hole), (middle + hole, x + half)):
                    if b - a < .05: continue
                    n = Node(t.name, self.stretched, ((a + b) / 2 / s[0], t.p[1], t.p[2]), t.r, ((b - a) / s[0], t.s[1], t.s[2]))
                    n.mesh, n.paint, n.cast, n.receive, n.active = t.mesh, t.paint, t.cast, t.receive, t.active
            t.active = False

    def drawbridge(self):
        at, s = self.gate, self.stretched.s
        wall = at[2] - .57 * s[2]
        self.cut_wall(at[0], wall, 1.5, 1.5)
        for t in self.stretched.children:
            x, z = t.p[0] * s[0], t.p[2] * s[2]
            if starts(t.name, ORNAMENTS) and abs(z - wall) <= 1.25 and abs(x - at[0]) <= 1.5 + 1.1 + .58: t.active = False
            elif not starts(t.name, ORNAMENTS) and z < at[2] - 1 and abs(x - at[0]) < 4 and starts(t.name, BRIDGE_OUTSIDE): t.active = False
        root = Node("Drawbridge", self.root, at)
        def part(name, p, r=None, size=(1, 1, 1)): Node(name, root, p, r, size).show(model(self.id, name), self.inks)
        part("step", (0, 0, 0))
        part("road", (0, 0, -1.45 - 2.6))
        up = euler(88)
        part("bridge", (0, 0, -1.45), up)
        for side in (-1, 1):
            part("tower", (side * (1.5 + .55), 0, -.75))
            ring = np.array([side * 1.62, 2.2, -1.75])
            way = np.array([0, 0, -1.45]) + up @ (side * 1.2, .03, .2 - 2.6) - ring
            part("chain", ring, look(-way), (1, 1, np.linalg.norm(way)))

    # ---- What to draw

    def draws(self):
        """Every visible piece, in the world."""
        def visit(n, m):
            if not n.active: return
            own = np.eye(4)
            own[:3, :3], own[:3, 3] = n.r * n.s, n.p
            m = m @ own
            if n.mesh is not None: yield n, m
            for c in n.children: yield from visit(c, m)
        yield from visit(self.root, np.eye(4))


OLD_GATEHOUSE = ("GateRecess", "CrestOuter", "CrestInner", "Roof_", "Druid")
BRICKS = ("Wall_Edge_", "WallCornice_")
ORNAMENTS = ("Battlements", "Relief_", "WallDraping_", "Brazier", "Standard")
OUTSIDE = ("Horizon_", "OuterTree_", "AncientOak_", "Flowers_", "OuterShroom", "CoastalReef_", "FloatingIsland_", "TimberPier_", "PierPiling_", "HarborBuoy_")
BRIDGE_OUTSIDE = ("OuterTree_", "AncientOak_", "Flowers_", "OuterShroom", "CoastalReef_", "Horizon_")


class Moat:
    """ArenaMoat"""
    SHORE, WIDTH, BEHIND, BANK, CELL = 1.6, 2.4, 4., .36, .5
    WATER, TOP, GROUND, FOOT, CHANNEL, GLOW, GLOW_WIDTH = -.38, -.13, -.19, -.55, -1.15, -.78, .4

    def __init__(self, arena):
        self.a, bp = arena, arena.bp
        self.road = (arena.gate[0], arena.gate[2] - 1.45 - 2.6)
        self.floor = np.array([[p["x"] * arena.w, -p["y"] * arena.d] for p in bp["Polygon"]])
        self.rooms = []
        for c in arena.root.find("Castle").children:
            if starts(c.name, ("curtain", "corner", "gatehouse", "bartizan", "barbican")): continue
            low, high = c.bounds()
            self.rooms.append((low[0], low[2], high[0], high[2]))
        self.node = Node("Moat", arena.root)
        self.make_way()
        self.draw()

    def from_floor(self, x, z):
        x, z = np.asarray(x, float), np.asarray(z, float)
        near, inside, f = np.full(x.shape, 1e18), np.zeros(x.shape, bool), self.floor
        for i in range(len(f)):
            a, b = f[i - 1], f[i]
            v = b - a
            t = np.clip(((x - a[0]) * v[0] + (z - a[1]) * v[1]) / (v @ v), 0, 1)
            near = np.minimum(near, (x - a[0] - v[0] * t) ** 2 + (z - a[1] - v[1] * t) ** 2)
            crosses = (b[1] > z) != (a[1] > z)
            if v[1] != 0: inside ^= crosses & (x < v[0] * (z - a[1]) / v[1] + a[0])
        return np.where(inside, -np.sqrt(near), np.sqrt(near))

    def width_at(self, z): return self.WIDTH + (self.BEHIND - self.WIDTH) * np.clip(np.asarray(z) / (self.a.d * .5), 0, 1)

    def from_bank(self, x, z):
        beyond = self.from_floor(x, z) - self.SHORE
        for r in self.rooms:
            dx, dz = np.maximum(r[0] - x, x - r[2]), np.maximum(r[1] - z, z - r[3])
            out = np.hypot(np.maximum(dx, 0), np.maximum(dz, 0))
            beyond = np.minimum(beyond, np.where(out > 0, out, np.maximum(dx, dz)) - .3)
        return beyond

    def beyond(self, x, z):
        b = self.from_bank(x, z)
        b = np.where(b > 0, b * self.WIDTH / self.width_at(z), b)
        beside = np.maximum(np.maximum(np.abs(x - self.road[0]) - 1.65, z - self.road[1]), 0)
        return np.maximum(b, self.WIDTH - 4 * beside)

    def make_way(self):
        s, standing = self.a.stretched.s, []
        for t in self.a.stretched.children:
            if not t.active or not starts(t.name, OUTSIDE): continue
            at, size = np.array([t.p[0] * s[0], t.p[2] * s[2]]), 0
            for part in t.all(False):
                if part.mesh is None: continue
                room, where = (part.mesh.high - part.mesh.low) / 2 * np.abs(part.scale()), part.matrix()[:3, 3]
                size = max(size, max(room[0], room[2]) + math.hypot(where[0] - at[0], where[2] - at[1]))
            standing.append([t, at, size])
        dist = lambda a, b: float(np.linalg.norm(a - b))
        free = lambda p: float(self.from_bank(np.array(p[0]), np.array(p[1])) - self.width_at(p[1]))
        for i, (t, at, size) in enumerate(standing):
            for o in standing:
                if dist(o[1], at) < .2: size = max(size, o[2])
            clear, to = self.BANK + size * .9, at.copy()
            for _ in range(12):
                if free(to) >= clear: break
                away = np.array([free(to + (.05, 0)) - free(to - (.05, 0)), free(to + (0, .05)) - free(to - (0, .05))])
                if away @ away < 1e-8: break
                to = to + away / np.linalg.norm(away) * (clear - free(to) + .01)
            if (to == at).all(): continue
            taken = any(o[0] is not t and o[0].active and dist(o[1], at) >= .2 and dist(o[1], to) < (o[2] + size) * .8 for o in standing)
            if taken or dist(to, at) > 6 or free(to) < clear: t.active = False
            else:
                t.p = t.p + ((to[0] - at[0]) / s[0], 0, (to[1] - at[1]) / s[2])
                if not any(o[0] is not t and dist(o[1], at) < .2 for o in standing): standing[i] = [t, to, size]

    def draw(self):
        a, ground, glow = self.a, None, None
        for t in a.stretched.children:
            if t.name in ("CastleTerraceStep", "RuinMossTerrace", "HarborSeaWallBase", "SanctumPlinth"): ground = t.paint
            elif t.name == "LeylineHaloOuter": glow = t.paint
            else: continue
            t.active = False
        x = np.concatenate([self.floor[:, 0]] + [[r[0], r[2]] for r in self.rooms])
        z = np.concatenate([self.floor[:, 1]] + [[r[1], r[3]] for r in self.rooms])
        margin = self.SHORE + (self.WIDTH + self.BANK + self.GLOW_WIDTH) * self.BEHIND / self.WIDTH + self.CELL + .013
        self.left, self.bottom = x.min() - margin, z.min() - margin
        self.cols = math.ceil((x.max() + margin - self.left) / self.CELL) + 1
        self.rows = math.ceil((z.max() + margin - self.bottom) / self.CELL) + 1
        gz, gx = np.mgrid[0:self.rows, 0:self.cols]
        self.px, self.pz = (self.left + gx * self.CELL).ravel(), (self.bottom + gz * self.CELL).ravel()
        self.b, self.under = self.beyond(self.px, self.pz), self.from_floor(self.px, self.pz) < -.1
        i = (gz[:-1, :-1] * self.cols + gx[:-1, :-1]).ravel()
        self.tris = np.stack([np.stack([i, i + 1, i + self.cols + 1], 1), np.stack([i, i + self.cols + 1, i + self.cols], 1)], 1).reshape(-1, 3)

        m = a.bp["Moat"]
        rgb = lambda c: [c["r"], c["g"], c["b"]]
        water = dict(kind="Water", color=rgb(m["Water"]), deep=rgb(m["Deep"]) + [m["Deep"]["a"]], glow=rgb(m["Glow"]), foam=rgb(m["Foam"]), speed=m["Speed"], band=self.WIDTH, size=[1, 1], alpha=1, arena=a.id)
        self.show("Water", self.fill(0, self.WIDTH, self.WATER, lambda x, z, b: (b, 0)), water)
        land = self.fill(-1e18 if not a.bp.get("Fall") else -self.SHORE, 0, self.GROUND, lambda x, z, b: (x, z))
        stones = Shape()
        for line in self.trace(0): self.lay(stones, line, -self.BANK, 0)
        for line in self.trace(self.WIDTH): self.lay(stones, line, 0, self.BANK)
        if glow is not None:
            for side in self.trace(self.WIDTH + self.BANK * .5):
                for k in range(len(side)):
                    p, q = side[k], side[(k + 1) % len(side)]
                    n = np.linalg.norm(q - p)
                    land.quad((p[0], self.TOP - .1, p[1]), (q[0], self.TOP - .1, q[1]), (q[0], self.CHANNEL, q[1]), (p[0], self.CHANNEL, p[1]), out3(p, q), ((0, 0), (n, 0), (n, 1), (0, 1)))
            self.show("Glow", self.fill(self.WIDTH, self.WIDTH + self.BANK + self.GLOW_WIDTH, self.GLOW, lambda x, z, b: (x, z)), glow)
        self.show("Ground", land, ground)
        self.show("Banks", stones, a.inks)

    def show(self, name, shape, paint): Node(name, self.node).show(shape.mesh(), paint, False)

    def fill(self, low, high, y, uv):
        shape = Shape()
        for t in self.tris:
            b = self.b[t]
            if self.under[t].all() or (b < low).all() or (b > high).all(): continue
            cut = [((self.px[i], self.pz[i]), self.b[i]) for i in t]
            for level, above in ((low, 1), (high, -1)):
                if all((p[1] - level) * above >= 0 for p in cut): continue
                kept = []
                for k in range(len(cut)):
                    p, q = cut[k], cut[(k + 1) % len(cut)]
                    stays = (p[1] - level) * above >= 0
                    if stays: kept.append(p)
                    if stays != ((q[1] - level) * above >= 0):
                        f = (level - p[1]) / (q[1] - p[1])
                        kept.append(((p[0][0] + (q[0][0] - p[0][0]) * f, p[0][1] + (q[0][1] - p[0][1]) * f), level))
                cut = kept
            if len(cut) < 3: continue
            ids = [shape.add((p[0], y, p[1]), (0, 1, 0), uv(p[0], p[1], b)) for p, b in cut]
            for k in range(2, len(ids)): shape.triangle(ids[0], ids[k - 1], ids[k])
        return shape

    def trace(self, level):
        step = {}
        key = lambda a, b: (a, b) if a < b else (b, a)
        inside = self.b < level
        for a, b, c in self.tris:
            ia, ib, ic = inside[a], inside[b], inside[c]
            if ia == ib == ic: continue
            one, then, last, own = (a, b, c, ia) if ib == ic else (b, c, a, ib) if ia == ic else (c, a, b, ic)
            f, t = key(one, then), key(one, last)
            if own: step[f] = t
            else: step[t] = f
        def on(k):
            a, b = k
            f = (level - self.b[a]) / (self.b[b] - self.b[a])
            return np.array([self.px[a] + (self.px[b] - self.px[a]) * f, self.pz[a] + (self.pz[b] - self.pz[a]) * f])
        lines = []
        while step:
            at, line = next(iter(step)), []
            while at in step:
                line.append(on(at))
                at = step.pop(at)
            line = straighten(line)
            if len(line) > 2: lines.append(line)
        return lines

    def lay(self, shape, bank, inner, outer):
        count, stone, dark = len(bank), 0, .045
        side = lambda i: out2(bank[i % count], bank[(i + 1) % count])
        def joint(i):
            p, q = side(i - 1), side(i)
            return (p + q) / max(.6, 1 + p @ q)
        for i in range(count):
            p, q, n, s, e = bank[i], bank[(i + 1) % count], side(i), joint(i), joint(i + 1)
            length = np.linalg.norm(q - p)
            shape.block(p + s * (inner - dark), q + e * (inner - dark), q + e * (outer + dark), p + s * (outer + dark), self.TOP - .05, self.FOOT, 9, 9)
            stones = max(1, round(length / 1.3))
            gap = min(.03, length * .1) / length
            for k in range(stones):
                kind = (stone * 7 + stone * stone * 3) % 11
                a, b = k / stones + gap, (k + 1) / stones - gap
                sa, sb, pa, pb = s if k == 0 else n, e if k == stones - 1 else n, p + (q - p) * a, p + (q - p) * b
                shape.block(pa + sa * inner, pb + sb * inner, pb + sb * outer, pa + sa * outer, self.TOP - kind % 3 * .012, self.FOOT, 12 if kind < 3 else 10 if kind < 8 else 11, 11)
                stone += 1


def out2(a, b):
    v = np.array([b[1] - a[1], a[0] - b[0]])
    return v / max(1e-9, np.linalg.norm(v))
def out3(a, b): return np.array([out2(a, b)[0], 0, out2(a, b)[1]])


def straighten(line):
    line = [np.array(p) for p in line]
    far = max(range(len(line)), key=lambda i: ((line[i] - line[0]) ** 2).sum())
    kept = {0, far}
    def keep(a, b):
        v = line[b % len(line)] - line[a]
        v = v / max(1e-9, np.linalg.norm(v))
        worst, off = -1, .03
        for i in range(a + 1, b):
            w = line[i] - line[a]
            side = abs(w[0] * v[1] - w[1] * v[0])
            if side > off: worst, off = i, side
        if worst < 0: return
        kept.add(worst)
        keep(a, worst); keep(worst, b)
    keep(0, far); keep(far, len(line))
    out = []
    for i in sorted(kept):
        if not out or np.linalg.norm(line[i] - out[-1]) > .1: out.append(line[i])
    return out


class Shape:
    def __init__(self): self.p, self.n, self.uv, self.t = [], [], [], []
    def add(self, p, n, uv):
        self.p.append(p); self.n.append(n); self.uv.append(uv)
        return len(self.p) - 1
    def triangle(self, a, b, c):
        p, q, r = (np.array(self.p[i]) for i in (a, b, c))
        self.t.append((a, c, b) if np.cross(q - p, r - p) @ np.array(self.n[a]) < 0 else (a, b, c))
    def quad(self, a, b, c, d, n, uv):
        i = [self.add(p, n, u) for p, u in zip((a, b, c, d), uv)]
        self.triangle(i[0], i[1], i[2]); self.triangle(i[0], i[2], i[3])
    def block(self, a, b, c, d, top, foot, ink, sides):
        at = lambda p, y: (p[0], y, p[1])
        self.quad(at(a, top), at(b, top), at(c, top), at(d, top), (0, 1, 0), [((ink + .5) / 16, .5)] * 4)
        middle = (a + b + c + d) / 4
        for p, q in ((a, b), (b, c), (c, d), (d, a)):
            n, m = out3(p, q), (p + q) / 2 - middle
            if n[0] * m[0] + n[2] * m[1] < 0: n = -n
            self.quad(at(p, top), at(q, top), at(q, foot), at(p, foot), n, [((sides + .5) / 16, .5)] * 4)
    def mesh(self): return Mesh(np.array(self.p, float), np.array(self.n, float), np.array(self.uv, float), np.ones((len(self.p), 3)), np.array(self.t))
