"""Draws the score cards: a parchment card in two sizes, and each fighter's coat of arms.

    python factory/engraving/make_crests.py     (needs pillow, numpy and rsvg-convert)

The shields are drawn below as SVG, in a 100 x 116 box. The paper is the menus' own.
"""
import io
import math
import subprocess
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2] / "Assets/Resources/Scenery"
INK, GOLD, PALE, STEEL = "#1f1712", "#e0ab3c", "#f6e7c4", "#c3c8c8"
SHIELD = "M8 7 H92 V56 C92 84 72 101 50 111 C28 101 8 84 8 56 Z"


def rays(n, inner, outer, cx=50, cy=52):
    out = ""
    for i in range(n):
        a, h = 2 * math.pi * i / n - math.pi / 2, math.pi / n
        r = outer if i % 2 == 0 else outer * .84
        p = [(inner, a - h), (r, a), (inner, a + h)]
        out += "<path d='M" + " L".join(f"{cx + q * math.cos(t):.1f} {cy + q * math.sin(t):.1f}" for q, t in p) + " Z'/>"
    return out


def flake():
    arm = "<path d='M50 52 V19 M50 31 L41 23 M50 31 L59 23 M50 41 L43 35 M50 41 L57 35'/>"
    arms = "".join(f"<g transform='rotate({60 * i} 50 52)'>{arm}</g>" for i in range(6))
    return f"<g fill='none' stroke-linecap='round'><g stroke='{INK}' stroke-width='11'>{arms}</g><g stroke='{PALE}' stroke-width='5.6'>{arms}</g></g>"


DAGGER = (f"<path fill='{STEEL}' d='M50 14 L57 27 V66 H43 V27 Z'/><path d='M50 20 V64' stroke-width='1.8'/>"
          f"<path fill='{GOLD}' d='M32 66 H68 V73 H32 Z'/><path fill='#7a4a24' d='M45 73 H55 V89 H45 Z'/><circle cx='50' cy='92' r='5.4' fill='{GOLD}'/>")

ARMS = {
    # The Sun Citadel's sun.
    "Templar": ("#3a5a80", f"<g fill='{GOLD}'>{rays(12, 17, 39)}<circle cx='50' cy='52' r='18.5'/></g><circle cx='50' cy='52' r='11' fill='none' stroke-width='2'/>"),
    "Ranger": ("#3f6a35", f"<path d='M30 18 C72 26 72 80 30 88' fill='none' stroke='{INK}' stroke-width='12'/><path d='M30 18 C72 26 72 80 30 88' fill='none' stroke='#b67a3c' stroke-width='6'/>"
               f"<path d='M30 18 L30 88' stroke='{PALE}' stroke-width='2.4'/><path fill='{PALE}' d='M18 50 H70 V56 H18 Z'/><path fill='{STEEL}' d='M69 42 L87 53 L69 64 Z'/><path fill='{GOLD}' d='M14 43 L25 50 V56 L14 63 L18 53 Z'/>"),
    "Necromancer": ("#5b4470", f"<path fill='{PALE}' d='M50 20 C72 20 80 35 78 50 C77 59 72 62 69 65 V80 H31 V65 C28 62 23 59 22 50 C20 35 28 20 50 20 Z'/>"
                    f"<g fill='{INK}'><ellipse cx='38' cy='49' rx='8' ry='9'/><ellipse cx='62' cy='49' rx='8' ry='9'/><path d='M50 57 L55 67 H45 Z'/></g><path d='M41 71 V80 M50 71 V80 M59 71 V80' stroke-width='2.6'/>"),
    "Pyromancer": ("#97301f", f"<path fill='{GOLD}' d='M52 14 C56 32 78 42 76 65 C75 82 63 91 50 91 C36 91 25 82 25 65 C25 52 33 47 34 34 C41 38 43 43 43 48 C50 40 53 28 52 14 Z'/>"
                   f"<path fill='#e2702a' d='M52 48 C55 58 65 62 64 73 C63 82 57 86 50 86 C43 86 37 81 37 73 C37 66 42 63 43 57 C46 59 47 61 47 64 C50 60 52 54 52 48 Z' stroke-width='2.4'/>"),
    "Bandit": ("#2c3f63", f"<g transform='rotate(38 50 53)'>{DAGGER}</g><g transform='rotate(-38 50 53)'>{DAGGER}</g>"),
    "Warlord": ("#b0602f", f"<path fill='#7a4a24' d='M45 40 H55 V96 H45 Z'/><path fill='{STEEL}' d='M22 20 H78 L83 27 V43 L78 50 H22 L17 43 V27 Z'/><path d='M30 21 V49 M70 21 V49' stroke-width='2.4'/><path fill='{GOLD}' d='M42 50 H58 V57 H42 Z'/>"),
    "Witch": ("#4a8496", flake()),
    # The lantern of Lantern Grove.
    "Priest": ("#8d2130", f"<path d='M50 12 A7 7 0 1 1 49.9 12' fill='none' stroke='{INK}' stroke-width='8'/><path d='M50 12 A7 7 0 1 1 49.9 12' fill='none' stroke='{GOLD}' stroke-width='3'/>"
               f"<path fill='{GOLD}' d='M50 25 L72 40 H28 Z'/><path fill='{PALE}' d='M32 40 H68 L65 78 H35 Z'/><path fill='{GOLD}' d='M27 78 H73 V87 H27 Z'/>"
               f"<path fill='#e2702a' d='M50 47 C58 57 60 62 57 69 C55 74 45 74 43 69 C40 62 47 58 50 47 Z' stroke-width='2.2'/><path d='M41 40 L42 78 M59 40 L58 78' stroke-width='2'/>"),
}


def shield(name, height):
    """A woodcut print: uneven lines, a patterned field, pen strokes on the shaded side and worn colour."""
    field, charge = ARMS[name]
    pattern = "".join(f"<path d='M{x} {y - 4} L{x + 4} {y} L{x} {y + 4} L{x - 4} {y} Z'/>"
                      for r, y in enumerate(range(12, 112, 9)) for x in range(14 + 7 * (r % 2), 92, 14))
    strokes = "".join(f"<path d='M{x} 0 L{x - 52} 116'/>" for x in range(40, 170, 5))
    svg = f"""<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 100 116' width='{height * 400 // 116}' height='{height * 4}'>
      <defs><clipPath id='s'><path d='{SHIELD}'/></clipPath>
        <clipPath id='r'><path d='M68 0 H100 V116 H22 C60 100 80 84 77 52 C76 34 74 16 68 0 Z'/></clipPath>
        <filter id='w' x='0' y='0' width='1' height='1'><feTurbulence type='fractalNoise' baseFrequency='.055' numOctaves='2' seed='{sorted(ARMS).index(name) + 3}'/>
          <feDisplacementMap in='SourceGraphic' scale='3.4' xChannelSelector='R' yChannelSelector='G'/></filter></defs>
      <g filter='url(#w)'><path d='{SHIELD}' fill='{field}'/>
      <g clip-path='url(#s)'><g fill='{PALE}' opacity='.13'>{pattern}</g></g>
      <g stroke='{INK}' stroke-width='3' stroke-linejoin='round'>{charge}</g>
      <g clip-path='url(#s)'><g clip-path='url(#r)' stroke='{INK}' stroke-width='1.15' opacity='.62'>{strokes}</g></g>
      <path d='{SHIELD}' fill='none' stroke='{INK}' stroke-width='8.4'/><path d='{SHIELD}' fill='none' stroke='{GOLD}' stroke-width='3.4'/></g></svg>"""
    png = subprocess.run(["rsvg-convert"], input=svg.encode(), capture_output=True, check=True).stdout
    a = np.asarray(Image.open(io.BytesIO(png)).convert("RGBA"), float).copy()
    rng = np.random.default_rng(len(name))
    h, w = a.shape[:2]
    soft = lambda n: np.asarray(Image.fromarray(rng.uniform(0, 255, (h // n + 2, w // n + 2)).astype("uint8")).resize((w, h), Image.BICUBIC), float)[..., None] / 255
    worn = np.clip((soft(5) - .72) * 1.3, 0, .3) + .1 * soft(40)       # Paper shows through.
    a[..., :3] = (a[..., :3] * (1 - worn) + np.array([233, 208, 156]) * worn) * (.95 + .1 * soft(3))
    big = Image.fromarray(a.clip(0, 255).astype("uint8"), "RGBA")
    return big.resize((round(height * 100 / 116), height), Image.LANCZOS)


def card(w, h, paper):
    """w and h are the card's size in the HUD. The picture is twice that, with 16 units of room for the shadow."""
    W, H, m = w * 2, h * 2, 32
    out = Image.new("RGBA", (W + 64, H + 64))
    shadow = Image.new("L", out.size)
    ImageDraw.Draw(shadow).rounded_rectangle((m, m + 6, m + W, m + H + 6), 6, fill=150)
    out.putalpha(shadow.filter(ImageFilter.GaussianBlur(9)))
    a = np.asarray(paper.crop((40, 70, 40 + W, 70 + H)), float).copy()
    yy, xx = np.mgrid[0:H, 0:W]
    edge = np.minimum(np.minimum(xx, W - 1 - xx), np.minimum(yy, H - 1 - yy))
    a *= (.84 + .16 * np.clip(edge / 26, 0, 1))[..., None]
    face = Image.fromarray(a.astype("uint8"))
    d = ImageDraw.Draw(face)
    d.rectangle((0, 0, W - 1, H - 1), outline=INK, width=3)
    d.rectangle((6, 6, W - 7, H - 7), outline="#8a6a3f", width=1)
    out.paste(face, (m, m))
    return out


if __name__ == "__main__":
    paper = Image.open(ROOT / "Menus/Hillside.png").convert("RGB")
    card(185, 68, paper).save(ROOT / "Hud/Card.png", optimize=True)
    card(120, 72, paper).save(ROOT / "Hud/CardSmall.png", optimize=True)
    for name in ARMS:
        shield(name, 174).save(ROOT / f"Hud/Crest{name}.png", optimize=True)
