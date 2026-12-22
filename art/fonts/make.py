"""The game's letters: Alegreya Sans (SIL Open Font License 1.1) with upright digits of one width.

Its own digits hang like small letters (a 0 is an o), good in a book and bad on a health bar. The font also holds
upright ones of one width, behind the OpenType features lnum and tnum, which Unity's panels cannot ask for: here they
become the digits. The changed font gets its own name. Run in this folder, after downloading the two originals:

  uv run --with fonttools python make.py AlegreyaSans-Medium.ttf AlegreyaSans-Bold.ttf OUT_FOLDER
"""
import os
import sys

from fontTools.ttLib import TTFont


def feature(font, tag):
    """What each glyph becomes under a feature of single substitutions."""
    gsub, found = font["GSUB"].table, {}
    for record in gsub.FeatureList.FeatureRecord:
        if record.FeatureTag != tag:
            continue
        for index in record.Feature.LookupListIndex:
            for sub in gsub.LookupList.Lookup[index].SubTable:
                sub = getattr(sub, "ExtSubTable", sub)
                found.update(getattr(sub, "mapping", {}))
    return found


def make(source, folder):
    font = TTFont(source)
    upright, even = feature(font, "lnum"), feature(font, "tnum")
    order = set(font.getGlyphOrder())
    widths = set()
    chosen = {}
    for digit in map(ord, "0123456789"):
        own = font.getBestCmap()[digit]
        chosen[digit] = even[upright[own]]
        assert chosen[digit] in order, chosen[digit]
        widths.add(font["hmtx"][chosen[digit]][0])
    for table in font["cmap"].tables:
        for digit in chosen:
            if digit in table.cmap:
                table.cmap[digit] = chosen[digit]
    assert len(widths) == 1, widths
    style = "Bold" if "Bold" in os.path.basename(source) else "Medium"
    for record in font["name"].names:
        text = {1: "Hollow Crown Sans", 3: "Hollow Crown Sans " + style, 4: "Hollow Crown Sans " + style,
                6: "HollowCrownSans-" + style, 16: "Hollow Crown Sans"}.get(record.nameID)
        if text:
            record.string = text
    out = os.path.join(folder, "HollowCrownSans-" + style + ".ttf")
    font.save(out)
    print(out, "digits", widths, "wide of", font["head"].unitsPerEm)


for name in sys.argv[1:-1]:
    make(name, sys.argv[-1])
