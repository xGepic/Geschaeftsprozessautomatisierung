"""Simuliert Scans: rastert digitale PDFs und verfremdet sie per Augraphy in zwei Stufen."""

import random
from pathlib import Path

import numpy as np
import pypdfium2
from augraphy import (AugraphyPipeline, BadPhotoCopy, Brightness, DirtyDrum, Jpeg, LowInkRandomLines, NoiseTexturize,
                      SubtleNoise)
from PIL import Image

DPI = 200
SCHRAEGLAGE = {"leicht": 0.8, "stark": 2.5}  # Grad, höchstens


def _verfremdung(stufe: str, zufall: random.Random) -> list:
    if stufe == "leicht":
        return [SubtleNoise(subtle_range=8, p=1), Brightness(brightness_range=(0.95, 1.05), p=1),
                Jpeg(quality_range=(80, 95), p=1)]
    return [
        # shortcut: Rauschtyp 4 (6-8 teils) bricht in Augraphy 8.2.6 unter Numba 0.68 ab, bei neuer Augraphy prüfen
        BadPhotoCopy(noise_type=zufall.choice([1, 2, 3, 5]), noise_value=(40, 90), p=1),
        DirtyDrum(p=0.7),  # pyright: ignore[reportArgumentType]  (Augraphy typisiert p als int)
        LowInkRandomLines(p=0.7),  # pyright: ignore[reportArgumentType]
        NoiseTexturize(sigma_range=(4, 8), p=1),
        Jpeg(quality_range=(45, 65), p=1),
    ]


def scannen(seite: Image.Image, stufe: str, seed: int) -> Image.Image:
    """Graustufen-Scan einer Seite, gleiche Größe; derselbe Seed liefert dieselben Pixel."""
    schraeglage = SCHRAEGLAGE[stufe]  # wirft bei unbekannter Stufe
    zufall = random.Random(seed)
    pipeline = AugraphyPipeline(post_phase=_verfremdung(stufe, zufall), random_seed=seed + 1)  # Augraphy ignoriert Seed 0
    bild = Image.fromarray(np.asarray(pipeline(np.asarray(seite.convert("RGB"))))).convert("L")
    if bild.size != seite.size:  # manche Verfremdungen ändern die Größe um wenige Pixel
        bild = bild.resize(seite.size)
    winkel = zufall.uniform(-schraeglage, schraeglage)
    return bild.rotate(winkel, resample=Image.Resampling.BICUBIC, fillcolor=255)


def pdf_scannen(pdf: Path, stufe: str, seed: int) -> None:
    """Ersetzt ein digitales PDF durch einen Bild-PDF-Scan ohne Textschicht."""
    dokument = pypdfium2.PdfDocument(pdf)
    skala = DPI / 72
    try:
        seiten = [scannen(s.render(scale=skala).to_pil(), stufe, seed * 100 + i)  # pyright: ignore[reportArgumentType]
                  for i, s in enumerate(dokument)]
    finally:
        dokument.close()
    # feste Datumsangaben, damit derselbe Seed byteidentische Scans liefert
    seiten[0].save(pdf, save_all=True, append_images=seiten[1:], resolution=DPI,
                   creationDate=None, modDate=None, producer="testdaten")
