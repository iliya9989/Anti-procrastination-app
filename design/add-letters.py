"""Two things Pixelify Sans needs for the languages of the program.
Cyrillic «О» and «П» are missing: the same shapes exist as Latin O and Greek Π, so they are given these codes too.
The capital «Z» is drawn exactly like the figure 2, and Czech headings begin with it: it gets the diagonal of the small «z».
Run once after replacing the font: python design/add-letters.py"""
from pathlib import Path
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont

path = Path(__file__).parent.parent / "src/FocusRocket.App/Fonts/PixelifySans-SemiBold.ttf"
font = TTFont(path, recalcTimestamp=False)
for table in font["cmap"].tables:
    if table.isUnicode():
        table.cmap[0x041E] = table.cmap[ord("O")]
        table.cmap[0x041F] = table.cmap[0x03A0]

pen = TTGlyphPen(None)
points = [(61, -11), (61, 163), (150, 163), (150, 251), (238, 251), (238, 337), (328, 337), (328, 424), (417, 424), (417, 511), (61, 511), (61, 636),
          (536, 636), (536, 424), (446, 424), (446, 337), (358, 337), (358, 251), (268, 251), (268, 163), (179, 163), (179, 113), (536, 113), (536, -11)]
pen.moveTo(points[0])
for p in points[1:]:
    pen.lineTo(p)
pen.closePath()
font["glyf"]["Z"] = pen.glyph()  # «Ž» is made of it and a caron, so it changes as well
font.save(path)
