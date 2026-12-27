"""Pixelify Sans has no Cyrillic «О» and «П». The same shapes exist as Latin O and Greek Π, so they are given these codes too.
Run once after replacing the font: python design/add-letters.py"""
from pathlib import Path
from fontTools.ttLib import TTFont

path = Path(__file__).parent.parent / "src/FocusRocket.App/Fonts/PixelifySans-SemiBold.ttf"
font = TTFont(path, recalcTimestamp=False)
for table in font["cmap"].tables:
    if table.isUnicode():
        table.cmap[0x041E] = table.cmap[ord("O")]
        table.cmap[0x041F] = table.cmap[0x03A0]
font.save(path)
