"""Seitenbilder für den statischen Rundgang: dieselbe Funktion wie für die Prüfoberfläche, dazu ein sichtbarer Hinweis,
dass die Rechnung erfunden ist (Namen aus dem Generator können echten Firmen ähneln).

Aufruf (aus Eingangsrechnungen.Demo): uv run --directory extraktion python seitenbilder.py <original> <mime> <ziel-präfix>
Gibt je Seite den Dateinamen aus."""

import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

from extraktion.app import seitenbilder

BREITE = 1000  # Pixel; die Fundstellen sind Anteile der Seite und passen bei jeder Größe
HINWEIS = "TESTDATEN · TEST DATA"

original, mime, praefix = sys.argv[1], sys.argv[2], Path(sys.argv[3])
for nummer, bild in enumerate(seitenbilder(Path(original).read_bytes(), mime), start=1):
    if bild.width > BREITE:
        bild = bild.resize((BREITE, round(bild.height * BREITE / bild.width)))
    # Diagonal und halb durchsichtig, damit er keinen Wert verdeckt, den das Modell gelesen hat.
    schrift = ImageFont.load_default(size=bild.width // 14)
    ebene = Image.new("RGBA", bild.size)
    ImageDraw.Draw(ebene).text((bild.width / 2, bild.height / 2), HINWEIS, font=schrift, fill=(196, 49, 75, 70), anchor="mm")
    bild = Image.alpha_composite(bild.convert("RGBA"), ebene.rotate(35, center=(bild.width / 2, bild.height / 2))).convert("RGB")
    ziel = praefix.with_name(f"{praefix.name}-{nummer}.webp")
    bild.save(ziel, "WEBP", quality=80)
    print(ziel.name)
