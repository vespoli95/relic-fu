"""Adds the letters that the translations use, and the game's fonts don't have yet.

Run it from the repo with: python factory/fonts/add_letters.py   (needs fonttools and the internet)
It reads the texts in Assets/Resources, takes missing letters from Google Fonts, and leaves every letter that is
already there alone. When nothing is missing, it changes nothing. Phones don't need it.
"""
import pathlib
import re
import sys
import tempfile
import unicodedata
import urllib.request

from fontTools.pens.recordingPen import DecomposingRecordingPen
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

REPO = pathlib.Path(__file__).resolve().parents[2]
RES = REPO / "Assets/Resources"
# This exact version of Google Fonts, so new letters match the old ones.
GOOGLE = "https://raw.githubusercontent.com/google/fonts/d50d12f162efc7bde4ce60f64b03949c56c9f317/ofl/"
ALEGREYA, ITALIC = "alegreya/Alegreya%5Bwght%5D.ttf", "alegreya/Alegreya-Italic%5Bwght%5D.ttf"
GRENZE, RUSLAN = "grenzegotisch/GrenzeGotisch%5Bwght%5D.ttf", "ruslandisplay/RuslanDisplay-Regular.ttf"
SC, JP, KR = ("notoserif%s/NotoSerif%s%%5Bwght%%5D.ttf" % (c.lower(), c) for c in ("SC", "JP", "KR"))
SMALLER = .92  # Chinese, Japanese and Korean characters look too large next to Alegreya at full size.

# Where each font gets its letters: file, weight, scale. The first file that has the letter is used.
LATIN = {"Alegreya": [(ALEGREYA, 700, 1)], "AlegreyaMedium": [(ALEGREYA, 500, 1)], "AlegreyaItalic": [(ITALIC, 500, 1)],
         "Grenze": [(GRENZE, 700, 1), (RUSLAN, None, .88), (ALEGREYA, 700, 1)]}
NOTO_WEIGHT = {"Alegreya": 700, "AlegreyaMedium": 500, "AlegreyaItalic": 500, "Grenze": 900}
OWN = {"zh-Hans": (SC, "mashanzheng/MaShanZheng-Regular.ttf"), "ja": (JP, "reggaeone/ReggaeOne-Regular.ttf"),
       "ko": (KR, "yeonsung/YeonSung-Regular.ttf")}


def sources(name, code):
    noto = [(file, NOTO_WEIGHT[name], SMALLER) for file in ([OWN[code][0]] if code else [SC, JP, KR])]
    heading = [(OWN[code][1], None, SMALLER)] if code and name == "Grenze" else []
    return LATIN[name] + heading + noto


opened = {}


def source(file, weight):
    if (file, weight) not in opened:
        saved = pathlib.Path(tempfile.gettempdir()) / "relic-rumble-fonts" / file.replace("/", "-")
        if not saved.exists():
            print("  getting", file)
            data = urllib.request.urlopen(GOOGLE + file).read()
            saved.parent.mkdir(exist_ok=True)
            saved.write_bytes(data)
        font = TTFont(saved)
        opened[file, weight] = instancer.instantiateVariableFont(font, {"wght": weight}) if weight else font
    return opened[file, weight]


def draw(font, letter, scale):
    """The letter's outline and width at 1000 units, or None if the font doesn't have it."""
    name = font.getBestCmap().get(ord(letter))
    if name is None:
        return None
    glyphs, k = font.getGlyphSet(), scale * 1000 / font["head"].unitsPerEm
    shape = DecomposingRecordingPen(glyphs)
    glyphs[name].draw(shape)
    if not shape.value and letter.strip():
        return None
    pen = TTGlyphPen(None)
    shape.replay(TransformPen(pen, (k, 0, 0, k, 0, 0)))
    return pen.glyph(), round(glyphs[name].width * k)


def letters(codes):
    """Every letter that these languages show, capitals included. All fonts show the names of all languages."""
    text = "".join(re.findall(r'new\("[\w-]+", "([^"]+)"\)', (REPO / "Assets/Scripts/Core/Words.cs").read_text("utf-8")))
    for code in codes:
        files = [*(RES / "Languages").glob(code + ".txt"), *(RES / "Legal" / code).glob("*.txt")]
        text += "".join(file.read_text("utf-8-sig") for file in files)
    return {c for c in text + text.upper() if unicodedata.category(c) != "Cc"}


def add(path, wanted, code=None):
    font = TTFont(path)
    missing = sorted(c for c in wanted if ord(c) not in font.getBestCmap())
    if not missing:
        return True
    order, lost = font.getGlyphOrder(), []
    for c in missing:
        found = next(filter(None, (draw(source(file, weight), c, scale) for file, weight, scale in sources(path.stem, code))), None)
        if not found or ord(c) > 0xFFFF:
            lost.append(c)
            continue
        glyph, width = found
        if glyph.numberOfContours:
            glyph.recalcBounds(font["glyf"])
        name = "u%04X" % ord(c)
        if name not in order:
            order = order + [name]
        font["glyf"].glyphs[name] = glyph
        font["hmtx"][name] = (width, getattr(glyph, "xMin", 0))
        for table in font["cmap"].tables:
            if table.isUnicode():
                table.cmap[ord(c)] = name
    font.setGlyphOrder(order)
    font["glyf"].glyphOrder = order
    added = "".join(c for c in missing if c not in lost)
    if added:
        font.save(path)
        print(path.relative_to(REPO), "got", added)
    if lost:
        print(path.relative_to(REPO), "CAN'T GET", "".join(lost), "- reword the text or add a font that has them")
    return not lost


def main():
    sys.stdout.reconfigure(encoding="utf-8")  # The Windows console may not know these letters.
    codes = [file.stem for file in (RES / "Languages").glob("*.txt")]
    shared = letters(["", *(code for code in codes if code not in OWN)])  # "" is English: its legal pages
    done = [add(RES / f"Scenery/{name}.ttf", shared) for name in LATIN]
    for code in OWN:
        done += [add(RES / f"Languages/Fonts/{code}/{name}.ttf", letters([code]), code) for name in LATIN]
    print("The fonts have every letter." if all(done) else "Some letters are still missing.")
    sys.exit(not all(done))


if __name__ == "__main__":
    main()
