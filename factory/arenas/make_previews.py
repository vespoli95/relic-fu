"""Draws the arena picker's pictures without Unity, from the game's own models, colours and layouts.

    python factory/arenas/make_previews.py            (needs numpy, pillow, playwright and Chrome)

It writes Assets/Resources/Scenery/Menus/Realm1.jpg to Realm10.jpg. Run it again when an arena changes.
Realm11 to Realm14 are captures from Unity. `--check` draws those four into a folder, to compare with the captures.
"""
import base64
import io
import math
import os
import sys
from pathlib import Path
import numpy as np
from PIL import Image
from playwright.sync_api import sync_playwright
import scene

HERE = Path(__file__).resolve().parent
MENUS = scene.RES / "Scenery/Menus"
SS = 3  # Drawn this much larger, then reduced.
BACK = 1.05  # CameraRig stands further back when fighters are far apart. This is how far it was in the captures.


def camera(w, d, aspect=16 / 9, near=.3, far=220.):
    """CameraRig, with nobody to follow."""
    tilt, half = math.radians(scene.CONFIG["cameraTiltDegrees"]), math.radians(21)
    hw, hd = w / 2 + 1.3, d / 2 + 1.3
    deep = hd / max(.15, math.sin(half) / math.sin(min(tilt + half, math.radians(86))))
    wide = hw / (math.tan(half) * aspect) + hd * math.cos(tilt)
    far_off = min(80, max(18, max(deep, wide) + scene.CONFIG["cameraZoomPadding"] * .7) * BACK)
    r = scene.euler(math.degrees(tilt))
    eye = -r @ (0, 0, far_off)
    view = np.eye(4)
    view[:3, :3], view[:3, 3] = r.T, -r.T @ eye
    f = 1 / math.tan(half)
    lens = np.array([[f / aspect, 0, 0, 0], [0, f, 0, 0], [0, 0, (far + near) / (far - near), -2 * far * near / (far - near)], [0, 0, 1, 0]])
    return lens @ view, eye


def sun_view(points):
    r = scene.look((24, -25, 12))
    q = points @ r
    low, high = q.min(0) - 1, q.max(0) + 1
    m = np.eye(4)
    m[:3, :3] = (r * (2 / (high - low))).T
    m[:3, 3] = -(high + low) / (high - low)
    return m


def job(arena, width, height):
    view, eye = camera(arena.w, arena.d)
    groups, seen = {}, []
    for node, m in arena.draws():
        k = node.mesh
        a = m[:3, :3]
        p = k.points @ a.T + m[:3, 3]
        n = k.normals @ np.linalg.inv(a)
        n = n / np.maximum(1e-9, np.linalg.norm(n, axis=1, keepdims=True))
        t = k.triangles[:, ::-1] if np.linalg.det(a) < 0 else k.triangles
        v = np.concatenate([p, n, k.uv, k.colors, k.points], 1)[t.ravel()].astype("<f4")
        clear = node.paint.get("transparent") or node.paint["kind"] == "Portal"
        # See-through pieces go last, from far to near.
        key = (1, -float(np.linalg.norm(p.mean(0) - eye)), len(seen)) if clear else (0, id(node.paint), node.cast, node.receive)
        groups.setdefault(key, (node, []))[1].append(v)
        if node.cast: seen.append(p)
    out, data, first = [], [], 0
    order = sorted((k for k in groups if k[0] == 0), key=str) + sorted(k for k in groups if k[0] == 1)
    for key in order:
        node, vs = groups[key]
        q, count = node.paint, sum(len(v) for v in vs)
        art, wrap, st = "Scenery/white", "repeat", [1, 1, 0, 0]
        if q.get("texture"):
            name = q["texture"]
            floor = name.startswith("Floor")
            art = f"Props/{arena.id}/inks.png" if name == "inks" else f"Arenas/{arena.id}.jpg" if floor else f"Arenas/{name}.png" if name.startswith("Bare/") else f"Scenery/{name}.jpg"
            wrap = "mirror" if name == "Patina" else "clamp" if floor or name.startswith("Bare/") or name == "inks" else "repeat"
            st = [*q["repeat"], *q["offset"]]
        values = dict(base=q["color"], alpha=q.get("alpha", 1), metal=q.get("metal", 0), rough=q.get("rough", 1), unlit=float(bool(q.get("unlit"))), useTint=float(bool(q.get("vertex"))),
                      emission=q["emission"] if len(q.get("emission") or []) == 3 else [0, 0, 0], st=st)
        if q["kind"] == "Water":
            values.update(size=q["size"][:2], foam=q["foam"], glowColor=q["glow"], deepColor=q.get("deep", [0, 0, 0, 0]), speed=q.get("speed", 1), band=q.get("band", 0), phase=q.get("phase", 0))
        out.append(dict(kind=q["kind"], first=first, count=count, cast=node.cast and key[0] == 0, receive=node.receive, double=bool(q.get("doubleSided")) or q["kind"] == "Current" and False, clear=key[0] == 1, art=art, wrap=wrap, values=values))
        data += vs
        first += count
    l, at = arena.lights, arena.bp["Atmosphere"]
    rgb = lambda c: [c["r"], c["g"], c["b"]]
    near = np.concatenate(seen)
    near = near[(np.abs(near[:, 0]) < arena.w) & (np.abs(near[:, 2]) < arena.d * 1.2)]
    return dict(width=width, height=height, view=view.T.ravel().tolist(), sunView=sun_view(near).T.ravel().tolist(), time=scene.TIME, back=rgb(at["SkyColor"]), groups=out,
                light=dict(eye=eye.tolist(), sun=l[0:3], ambient=l[3:6], sky=l[6:9], ground=l[9:12], fog=rgb(at["FogColor"]) + [at["FogDensity"] * .72 if at["HasFog"] else 0]),
                data=base64.b64encode(np.concatenate(data).tobytes()).decode())


class Painter:
    def __enter__(self):
        self.play = sync_playwright().start()
        chrome = os.environ.get("CHROME", "/usr/bin/google-chrome")
        self.browser = self.play.chromium.launch(executable_path=chrome if Path(chrome).exists() else None, args=["--no-sandbox", "--use-angle=swiftshader", "--enable-unsafe-swiftshader", "--ignore-gpu-blocklist"])
        self.page = self.browser.new_page()
        self.page.route("http://arena/**", self.serve)
        self.page.goto("http://arena/render.html")
        return self

    def __exit__(self, *_):
        self.browser.close()
        self.play.stop()

    def serve(self, route):
        path = route.request.url[len("http://arena/"):]
        if path == "render.html": return route.fulfill(body=(HERE / "render.html").read_text(), content_type="text/html")
        if path == "Scenery/white":
            b = io.BytesIO()
            Image.new("RGB", (4, 4), "white").save(b, "PNG")
            return route.fulfill(body=b.getvalue(), content_type="image/png")
        route.fulfill(path=scene.RES / path)

    def paint(self, arena, width=800, height=450):
        url = self.page.evaluate("job => draw(job)", job(arena, width * SS, height * SS))
        return Image.open(io.BytesIO(base64.b64decode(url.split(",")[1]))).convert("RGB").resize((width, height), Image.BOX)


if __name__ == "__main__":
    check = "--check" in sys.argv
    folder = Path(sys.argv[-1]) if check else MENUS
    with Painter() as painter:
        for i in range(11, 15) if check else range(1, 11):
            painter.paint(scene.Arena(i)).save(folder / f"Realm{i}.jpg", quality=92, subsampling=0)
            print("arena", i)
