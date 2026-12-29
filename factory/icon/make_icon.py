"""Draws the game's icon into Assets/Icon: a castle tower at sunset with a crossed sword and fire staff.

Run it from the repo with: python factory/icon/make_icon.py   (needs Pillow)
It is drawn on a 32-pixel grid and enlarged without blur. 16 px has its own simpler drawing.
"""
import math
import pathlib
from PIL import Image

INK = dict(o="090B12", G="F2C23D", g="B57F1E", Y="FFE58A", E="F07A1E", I="FFF6CE", O="8A5A2E", b="5A371B",
           M="7F8798", N="4A505E", n="2E3340", S="B9C0CC", K="15131C", H="C8461E", W="7A1F1A", w="4C1214")
SKY = [(0, "w"), (.22, "W"), (.42, "H"), (.6, "E"), (.78, "K")]


class Drawing:
    def __init__(self, n):
        self.n, self.at = n, {}

    def rect(self, x0, y0, x1, y1, ink):
        self.at.update({(x, y): ink for x in range(x0, x1 + 1) for y in range(y0, y1 + 1)})
        return self

    def dots(self, ink, *cells):
        self.at.update({cell: ink for cell in cells})

    def outline(self):
        around = {(x + a, y + b) for x, y in self.at for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))}
        self.at.update({cell: "o" for cell in around - self.at.keys()})
        return self

    def add(self, other, edge):
        self.at.update({(x, y): ink for (x, y), ink in other.at.items()
                        if edge <= x < self.n - edge and edge <= y < self.n - edge})

    def image(self):
        image = Image.new("RGBA", (self.n, self.n))
        for (x, y), ink in self.at.items():
            image.putpixel((x, y), tuple(bytes.fromhex(INK[ink])) + (255,))
        return image


def sky(n, edge):
    p, size = Drawing(n), n - 2 * edge
    ink = lambda f: [c for start, c in SKY if f >= start][-1]
    for y in range(size):
        now, after = ink(y / size), ink((y + 1) / size)
        for x in range(size):
            mix = after != now and after != "K" and (x + y) % 2
            p.at[x + edge, y + edge] = after if mix else now
    return p


def frame(p):
    m = p.n - 1
    p.rect(1, 1, m - 1, 1, "G").rect(1, 1, 1, m - 1, "G").rect(2, m - 1, m - 1, m - 1, "g").rect(m - 1, 2, m - 1, m - 1, "g")
    p.rect(0, 0, m, 0, "o").rect(0, m, m, m, "o").rect(0, 0, 0, m, "o").rect(m, 0, m, m, "o")
    for cx, sx in ((0, 1), (m, -1)):
        for cy, sy in ((0, 1), (m, -1)):
            for a, b in ((0, 0), (1, 0), (0, 1)):
                del p.at[cx + sx * a, cy + sy * b]
            p.dots("o", (cx + sx, cy + sy), (cx + 2 * sx, cy), (cx, cy + 2 * sy))
            p.dots("G", (cx + 2 * sx, cy + sy), (cx + sx, cy + 2 * sy), (cx + 2 * sx, cy + 2 * sy))


def tower_32():
    p = Drawing(32)
    for x in (8, 14, 20):
        p.rect(x, 3, x + 3, 6, "M")
    p.rect(8, 6, 23, 8, "M").rect(8, 9, 23, 9, "n").rect(9, 10, 22, 29, "M")
    for (x, y), ink in list(p.at.items()):
        if ink == "M" and x >= 19 and (x >= 20 or (x + y) % 2 == 0):
            p.at[x, y] = "N"
    for x, y in ((10, 7), (15, 7), (11, 12), (17, 11), (14, 28)):
        p.dots("N", (x, y), (x + 1, y))
    p.dots("N", (10, 18), (10, 19))
    for x, y in ((21, 7), (20, 18), (20, 28)):
        p.dots("n", (x, y), (x + 1, y))
    for x in (8, 14, 20):
        p.rect(x, 3, x, 6, "S")
    return p.rect(8, 6, 8, 8, "S").rect(9, 10, 9, 29, "S").outline()


def weapons_32():
    """Each is the same on both sides of its centre line, and they cross at the middle of the tower."""
    staff, sword = Drawing(32), Drawing(32)
    for y in range(32):
        for x in range(32):
            off, along = x + y - 34, x - y
            if abs(off) <= 1 and -21 <= along <= 10:
                staff.dots("b" if off else "O", (x, y))
            if abs(off) <= 3 and 7 <= along <= 8:
                staff.dots("G" if along == 8 else "g", (x, y))
            far = math.hypot(x - 24, y - 10)
            if far <= 3.2:
                staff.dots("I" if far <= 1 else "Y" if far <= 2 else "E", (x, y))
            off, along = x - y + 3, x + y
            if abs(off) <= 1 and 13 + abs(off) * 2 <= along <= 42:
                sword.dots("S" if off else "I", (x, y))
            if abs(off) <= 6 and 43 <= along <= 44:
                sword.dots("G" if along == 43 else "g", (x, y))
            if abs(off) <= 1 and 45 <= along <= 50:
                sword.dots("b" if off else "O", (x, y))
    staff.dots("E", (24, 6), (28, 10), (27, 7), (28, 6))
    sword.dots("G", (25, 28), (24, 28), (26, 28), (25, 27), (25, 29))
    return staff.outline(), sword.outline()


def tower_16():
    p = Drawing(16)
    for x in (4, 7, 10):
        p.rect(x, 1, x + 1, 2, "M")
    p.rect(4, 3, 11, 4, "M").rect(5, 5, 10, 15, "M")
    p.at.update({(x, y): "N" for x, y in p.at if x >= 10})
    return p.outline()


def weapons_16():
    staff, sword = Drawing(16), Drawing(16)
    for y in range(16):
        for x in range(16):
            off, along = x - y + 1, x + y
            if along == 16 and x <= 11 and y <= 13:
                staff.dots("O", (x, y))
            if abs(off) <= 1 and 5 + abs(off) <= along <= 19:
                sword.dots("S" if off else "I", (x, y))
            if abs(off) <= 3 and 20 <= along <= 21:
                sword.dots("G", (x, y))
    staff.rect(11, 3, 13, 5, "E").dots("E", (12, 2), (14, 4))
    staff.dots("Y", (11, 4), (12, 5), (12, 3), (13, 4))
    staff.dots("I", (12, 4))
    sword.dots("O", (11, 12))
    sword.dots("G", (12, 13))
    return staff.outline(), sword.outline()


def icon(n):
    edge = 2 if n == 32 else 0
    p = sky(n, edge)
    if n == 32:
        frame(p)
    else:
        for corner in ((0, 0), (15, 0), (0, 15), (15, 15)):
            del p.at[corner]
    for part in ((tower_32(),) + weapons_32() if n == 32 else (tower_16(),) + weapons_16()):
        p.add(part, edge)
    return p.image()


if __name__ == "__main__":
    folder = pathlib.Path(__file__).resolve().parents[2] / "Assets" / "Icon"
    folder.mkdir(exist_ok=True)
    big = icon(32)
    icon(16).save(folder / "16.png")
    big.resize((96, 96), Image.NEAREST).resize((48, 48), Image.BOX).save(folder / "48.png")
    for size in (32, 64, 128, 256, 512, 1024):
        big.resize((size, size), Image.NEAREST).save(folder / f"{size}.png")
