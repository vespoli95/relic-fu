"""Draws the title backdrop: the lobby's engraved castle over a walled courtyard.

    python factory/engraving/make_title.py      (needs pillow, numpy and scipy)

Positions are in 720ths of the screen height, like TitleScreen.cs: 1280 wide, 1920 tall.
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd

ROOT = Path(__file__).resolve().parents[2] / "Assets/Resources"
W, H = 1672, 2508
S = W / 1280
HORIZON, WALL_TOP, WALL_FOOT = 1017, 1052, 1186   # The horizon is the title camera's.
INK = np.array([38, 27, 20], float)
rng = np.random.default_rng(7)


def noise(shape, size, seed):
    r = np.random.default_rng(seed).normal(size=(int(shape[0] / size) + 3, int(shape[1] / size) + 3))
    z = nd.zoom(r, (shape[0] / (r.shape[0] - 2), shape[1] / (r.shape[1] - 2)), order=3)
    return z[:shape[0], :shape[1]]


def parchment():
    art = np.asarray(Image.open(ROOT / "Scenery/Menus/Hillside.png").convert("RGB"), float)
    patch = art[40:560, 20:620]
    tile = np.concatenate([np.concatenate([patch, patch[:, ::-1]], 1), np.concatenate([patch[::-1], patch[::-1, ::-1]], 1)], 0)
    reps = (H // tile.shape[0] + 1, W // tile.shape[1] + 1, 1)
    return np.tile(tile, reps)[:H, :W], art


def ink(page, amount, colour=INK):
    a = np.clip(amount, 0, 1)[..., None]
    return page * (1 - a) + colour * a


def castle(page, art):
    """The castle, with grass where the lobby has its dark hill."""
    h, w = art.shape[:2]
    dark = (art.sum(2) < 120) & (art[..., 2] > art[..., 0] + 8)
    lab, n = nd.label(dark)
    sizes = nd.sum(dark, lab, range(1, n + 1))
    hill = nd.binary_closing(lab == 1 + int(np.argmax(sizes)), iterations=2)
    hill = nd.binary_fill_holes(hill)
    soft = nd.gaussian_filter(hill.astype(float), .8)[..., None]
    grass = np.array([203, 184, 122.])
    yy, xx = np.mgrid[0:h, 0:w]
    tone = grass + noise((h, w), 70, 3)[..., None] * 5 + noise((h, w), 2, 4)[..., None] * 2.5
    # Short, sloping pen strokes, as on the castle's own meadow.
    strokes = np.zeros((h, w))
    im = Image.new("L", (w * 2, h * 2)); d = ImageDraw.Draw(im)
    for _ in range(2600):
        x, y = rng.uniform(640, w), rng.uniform(640, h)
        n_ = rng.integers(2, 6)
        for k in range(n_):
            a, l = rng.uniform(-.32, -.1), rng.uniform(5, 15)
            px, py = x + k * 4, y + k * 1.2
            d.line([(px * 2, py * 2), ((px + l) * 2, (py + a * l) * 2)], fill=int(rng.uniform(90, 170)), width=2)
    strokes = np.asarray(im.resize((w, h), Image.LANCZOS), float) / 255
    tone = ink(tone, strokes * .5, np.array([92, 74, 40.]))
    out = art * (1 - soft) + tone * soft
    k = 1.6
    big = Image.fromarray(out.clip(0, 255).astype("uint8")).resize((int(w * k), int(h * k)), Image.LANCZOS)
    left, top = int(500 * S), int(20 * S)
    big = np.asarray(big, float)[top:, left:left + W]
    ph = min(H, big.shape[0])
    fade = np.ones((ph, W))
    fade *= np.clip(np.arange(ph) / 60, 0, 1)[:, None]
    # Below the castle's vignette its paper gives way to the hills.
    drawn = np.zeros((ph, W), bool)
    solid = np.asarray(Image.fromarray((hill * 255).astype("uint8")).resize((int(w * k), int(h * k)), Image.LANCZOS))[top:, left:left + W]
    drawn[:solid.shape[0]] = solid[:ph] > 127
    y, x = np.mgrid[0:ph, 0:W] / S
    near = nd.binary_dilation(drawn, iterations=int(14 * S)) & (np.abs(big[:ph] - np.array([252, 224, 172])).sum(2) > 105)
    edge = nd.gaussian_filter((nd.binary_closing(near, iterations=2) | drawn).astype(float), 1)
    fade *= np.maximum(np.clip((890 - y) / 25, 0, 1), edge)
    page[:ph] = page[:ph] * (1 - fade[..., None]) + big[:ph] * fade[..., None]
    page[ph:int(1200 * S)] = grass
    return page


def meadow(page):
    """Low hills on the left, behind the castle's own."""
    yy, xx = np.mgrid[0:H, 0:W] / S
    for crest, tone in ((905 + 34 * np.sin(xx / 150 + .4) + xx * .10, (214, 197, 138.)), (968 + 20 * np.sin(xx / 95 + 2) + xx * .05, (203, 184, 122.))):
        under = yy > crest
        fall = yy - crest
        base = np.array(tone) + noise((H, W), 80, 41)[..., None] * 5 + noise((H, W), 2.2, 42)[..., None] * 2.2
        pen = np.clip((np.abs(((xx * .35 + yy) / 5.5 + noise((H, W), 30, 43) * .35) % 1 - .5) * 2 - .7) * 4, 0, 1)
        pen *= np.clip(1 - fall / 34, 0, 1) * np.clip(.5 + noise((H, W), 34, 44), 0, 1) * .6
        pen = np.maximum(pen, np.clip(1.6 - fall, 0, 1) * .8)
        page = np.where(under[..., None], ink(base, pen, np.array([72, 58, 34.])), page)
    return page


def stones(page):
    yy, xx = np.mgrid[0:H, 0:W].astype(float)
    wob = noise((H, W), 26, 11) * 1.5
    wob2 = noise((H, W), 26, 12) * 1.5
    x, y = (xx + wob) / S, (yy + wob2) / S
    grain = noise((H, W), 2.2, 5)
    press = np.clip(.86 + .16 * noise((H, W), 9, 6), .5, 1)   # Ink that took unevenly.

    def block(u, v, seed):
        """A steady random number for each stone."""
        q = np.sin(u * 127.1 + v * 311.7 + seed * 17.3) * 43758.5453
        return q - np.floor(q)

    # ---- Courtyard: flagstones that run to the title camera's horizon.
    floor = y > WALL_FOOT
    dy = np.maximum(y - HORIZON, 1)
    depth = 9000 / dy                      # 53 at the wall, 10 at the bottom.
    gx = (x - 640) * depth / 100
    row_z = depth / 1.9
    row = np.floor(row_z)
    width = 15 + 6 * block(row, 3, 1)
    col_x = gx / width + block(row, 7, 2)
    col = np.floor(col_x)
    fz, fx = row_z - row, col_x - col
    px_z = dy * dy / 9000 * 1.9            # Units on screen per row and per stone.
    px_x = width * 100 / depth
    edge = np.minimum(np.minimum(fz, 1 - fz) * px_z, np.minimum(fx, 1 - fx) * px_x)
    near = np.clip((y - WALL_FOOT) / 500, 0, 1)
    line = np.clip((.8 + 1.1 * near) - edge + .5, 0, 1) * np.clip(px_z / 9, .3, 1)
    r = block(col, row, 5)
    base = np.array([226, 201, 153.]) + ((r - .5) * 26)[..., None] * np.array([1, 1, .9]) + grain[..., None] * 2.2
    warm = (block(col, row, 9) > .82)[..., None]
    base = np.where(warm, base * np.array([.97, .93, .86]), base)
    # Shade the lower right of each stone with pen strokes. Some stones get more.
    shade = np.clip(1 - np.minimum((1 - fx) * px_x, fz * px_z) / (4 + 12 * near), 0, 1)
    hatch = np.abs(((x * .62 + y) / (3.1 + 1.5 * near)) % 1 - .5) * 2
    hatch = np.clip((hatch - .62) * 5, 0, 1)
    more = (block(col, row, 13) > .72) * .55
    amount = np.maximum(line * .92, hatch * np.maximum(shade * .75, more * np.clip(1 - fx * 1.5, 0, 1))) * press
    # The wall's shadow, drawn as longer strokes.
    under = np.clip(1 - (y - WALL_FOOT) / 26, 0, 1)
    amount = np.maximum(amount, np.clip((np.abs((x / 4.2 + y * .16) % 1 - .5) * 2 - .25) * 3, 0, 1) * under * .8)
    ground = ink(base, amount)
    page = np.where(floor[..., None], ground, page)

    # ---- The low wall around it with its merlons.
    span = 92.
    mx = (x + 18) % span
    merlon = mx < 56
    top = np.where(merlon, WALL_TOP, WALL_TOP + 34)
    wall = (y > top) & (y <= WALL_FOOT)
    course = 22.
    row = np.floor((y - WALL_TOP) / course); fy = (y - WALL_TOP) / course - row
    width = 34 + 12 * block(row, 1, 21)
    cx = x / width + .5 * (row % 2) + block(row, 2, 22) * .3
    col = np.floor(cx); fx = cx - col
    edge = np.minimum(np.minimum(fy, 1 - fy) * course, np.minimum(fx, 1 - fx) * width)
    line = np.clip(.75 - edge + .5, 0, 1) * .75
    # Not every joint is drawn, or it would look like brick.
    line *= np.where(block(col, row, 31) > .28, 1, .25)
    base = np.array([205, 177, 130.]) + ((block(col, row, 25) - .5) * 26)[..., None] + grain[..., None] * 2.2
    low = np.clip((y - WALL_TOP - 40) / 95, 0, 1)
    hatch = np.clip((np.abs(((x * .8 + y) / 4.3) % 1 - .5) * 2 - .6) * 4, 0, 1)
    dark = hatch * np.clip(low * .8 + (block(col, row, 27) > .8) * .35, 0, .8)
    # Edges of merlons, and a coping stone on top of each.
    rim = np.minimum(np.abs(y - top), 99)
    side = np.minimum(np.minimum(mx, np.abs(mx - 56)), span - mx)
    side = np.where((y < WALL_TOP + 34), side, 99)
    outline = np.clip(2.3 - np.minimum(rim, side) + .5, 0, 1)
    cope = np.clip(1.0 - np.abs(y - top - 8) + .5, 0, 1)
    foot = np.clip(2.4 - np.abs(y - WALL_FOOT) + .5, 0, 1)
    face = ink(base, np.maximum.reduce([line, dark, outline, cope * .9, foot]) * press)
    # The gaps' inner sides fall in shadow.
    page = np.where(wall[..., None], face, page)
    halo = (np.abs(y - top) < 1.7) & (y <= WALL_FOOT)
    return np.where((halo & ~wall)[..., None], ink(page, np.full((H, W), .9) * press), page)


def trees(page, art):
    """The lobby's two trees again, behind the wall."""
    for (x0, y0, x1, y1), at, foot, k, flip in (((1255, 540, 1378, 634), 96, 1068, 3.0, False), ((1165, 562, 1250, 622), 1196, 1066, 3.3, True)):
        t = Image.fromarray(art[y0:y1, x0:x1].astype("uint8"))
        t = t.resize((int(t.width * k), int(t.height * k)), Image.LANCZOS)
        a = np.asarray(t, float)[:, ::-1] if flip else np.asarray(t, float)
        paper = art[y0:y0 + 6, x0:x0 + 6].mean((0, 1))
        far = np.abs(a - paper).sum(2)
        solid = nd.binary_fill_holes(nd.binary_closing(far > 95, iterations=5))
        lab, n = nd.label(solid)
        solid = lab == 1 + int(np.argmax(nd.sum(solid, lab, range(1, n + 1))))
        m = nd.gaussian_filter(solid.astype(float), 1.2)[..., None]
        x, y = int(at * S - a.shape[1] / 2), int(foot * S - a.shape[0])
        sx = max(0, -x); ex = min(a.shape[1], W - x)
        part = page[y:y + a.shape[0], x + sx:x + ex]
        page[y:y + a.shape[0], x + sx:x + ex] = part * (1 - m[:, sx:ex]) + a[:, sx:ex] * m[:, sx:ex]
    return page


if __name__ == "__main__":
    page, art = parchment()
    page = stones(trees(castle(meadow(page.copy()), art), art))
    out = Image.fromarray(page.clip(0, 255).astype("uint8"))
    out.save(ROOT / "Media/citadel.jpg", quality=90, subsampling=0)
    print(out.size)
