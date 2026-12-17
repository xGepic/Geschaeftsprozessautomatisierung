"""OCR-Pfad: Docling liest das Dokument (Textschicht, sonst Tesseract) und liefert Markdown und Fundstellen der Felder."""

import functools
import io
import mimetypes
import os
import re
import shutil
import threading
from collections.abc import Iterator
from pathlib import Path

from docling.datamodel.accelerator_options import AcceleratorDevice, AcceleratorOptions
from docling.datamodel.base_models import DocumentStream, InputFormat
from docling.datamodel.pipeline_options import (
    PdfPipelineOptions,
    TableFormerMode,
    TableStructureOptions,
    TesseractCliOcrOptions,
)
from docling.document_converter import DocumentConverter, ImageFormatOption, PdfFormatOption
from docling_core.types.doc.base import BoundingBox
from docling_core.types.doc.common.content_layer import ContentLayer
from docling_core.types.doc.document import DoclingDocument
from pydantic import BaseModel

# Tesseract liest TESSDATA_PREFIX selbst. shortcut: Der Pfad muss ASCII sein, weil Docling die Ausgabe von
# `tesseract --list-langs` als UTF-8 liest und Windows sie in der ANSI-Codepage schreibt; mit Docling-Fix aufheben.
os.environ.setdefault("TESSDATA_PREFIX", str(Path(os.getenv("LOCALAPPDATA", Path.home())) / "Eingangsrechnungen" / "tessdata"))
TESSERACT_CMD = (
    os.getenv("TESSERACT_CMD") or shutil.which("tesseract") or r"C:\Program Files\Tesseract-OCR\tesseract.exe"
)

_SPERRE = threading.Lock()  # ein Konverter, eine GPU: Dokumente nacheinander


class Fundstelle(BaseModel):
    """Fundstelle eines Felds als Anteil der Seite (0–1), Ursprung oben links."""

    seite: int
    links: float
    oben: float
    rechts: float
    unten: float


@functools.cache
def _konverter() -> DocumentConverter:
    optionen = PdfPipelineOptions(
        do_ocr=True,  # nur Bildbereiche und Seiten ohne Textschicht; digitale PDFs nutzen ihre Textschicht
        do_table_structure=True,
        table_structure_options=TableStructureOptions(mode=TableFormerMode.ACCURATE),
        ocr_options=TesseractCliOcrOptions(lang=["deu"], tesseract_cmd=TESSERACT_CMD),
        accelerator_options=AcceleratorOptions(device=AcceleratorDevice.CUDA),
    )
    return DocumentConverter(
        allowed_formats=[InputFormat.PDF, InputFormat.IMAGE],
        format_options={
            InputFormat.PDF: PdfFormatOption(pipeline_options=optionen),
            InputFormat.IMAGE: ImageFormatOption(pipeline_options=optionen),
        },
    )


def lesen(dokument: bytes, mime: str) -> DoclingDocument:
    """Wirft docling.exceptions.ConversionError, wenn Docling das Dokument nicht lesen kann."""
    name = "dokument" + (mimetypes.guess_extension(mime) or "")
    with _SPERRE:
        return _konverter().convert(DocumentStream(name=name, stream=io.BytesIO(dokument))).document


def markdown(dok: DoclingDocument) -> str:
    # Kopf- und Fußzeilen gehören zur Rechnung: Dort stehen Absender, USt-IdNr. und IBAN.
    return dok.export_to_markdown(included_content_layers={ContentLayer.BODY, ContentLayer.FURNITURE})


def _textstuecke(dok: DoclingDocument) -> Iterator[tuple[str, int, BoundingBox]]:
    """Text, Seite und Box jedes Textelements und jeder Tabellenzelle, in Dokumentreihenfolge."""
    for element in dok.texts:
        for prov in element.prov:
            yield element.text, prov.page_no, prov.bbox
    for tabelle in dok.tables:
        if tabelle.prov:  # Docling legt je Seite eine eigene Tabelle an (SPEC: keine Zusammenführung), prov[0] ist ihre Seite
            for zelle in tabelle.data.table_cells:
                if zelle.bbox is not None:
                    yield zelle.text, tabelle.prov[0].page_no, zelle.bbox


def _blaetter(wert, pfad: str = "") -> Iterator[tuple[str, object]]:
    if isinstance(wert, dict):
        for k, v in wert.items():
            yield from _blaetter(v, f"{pfad}/{k}")
    elif isinstance(wert, list):
        for i, v in enumerate(wert):
            yield from _blaetter(v, f"{pfad}/{i}")
    else:
        yield pfad, wert


def _norm(text: str) -> str:
    return re.sub(r"[\s€%]", "", text).casefold()


def _schreibweisen(wert: object) -> list[str]:
    """Wie ein ausgelesener Wert auf einer deutschen Rechnung gedruckt sein kann."""
    if wert is None or isinstance(wert, bool):
        return []
    if isinstance(wert, (int, float)):
        deutsch = f"{wert:,.2f}".translate(str.maketrans(",.", ".,"))  # 1246.46 → 1.246,46
        return [deutsch, deutsch.replace(".", ""), f"{wert:g}".replace(".", ",")]  # 1.246,46 · 1246,46 · 2,5 oder 13
    text = str(wert)
    if datum := re.fullmatch(r"(\d{4})-(\d{2})-(\d{2})", text):
        j, m, t = datum.groups()
        return [f"{t}.{m}.{j}", text]
    return [text]


def _passt(schreibweise: str, stueck: str) -> bool:
    # Kurze Werte wie Menge 13 oder Steuersatz 19 nur als ganze Zelle, sonst treffen sie jede Zahl mit 13 darin.
    # Längere auch im Text, aber nicht mitten in einer Zahl: 10,00 steht nicht in 110,00.
    return stueck == schreibweise or (
        len(schreibweise) >= 4 and re.search(rf"(?<![\d.,]){re.escape(schreibweise)}(?!\d)", stueck) is not None
    )


def fundstellen(dok: DoclingDocument, rechnung: dict) -> dict[str, Fundstelle]:
    """JSON-Pointer → kleinstes Textstück, das den Wert enthält. Werte, die nirgends stehen, fehlen."""
    stuecke = [(_norm(text), seite, box) for text, seite, box in _textstuecke(dok)]
    ergebnis = {}
    for zeiger, wert in _blaetter(rechnung):
        gesucht = [_norm(s) for s in _schreibweisen(wert)]
        # shortcut: Gleiche Werte (etwa Einzelpreis = Betrag) landen auf derselben ersten Fundstelle; Positionsfelder
        # erst bei Bedarf über die Tabellenzeile zuordnen.
        treffer = [(len(t), seite, box) for t, seite, box in stuecke if any(_passt(g, t) for g in gesucht if g)]
        if not treffer:
            continue
        _, seite, box = min(treffer, key=lambda t: t[0])  # min ist stabil: bei Gleichstand das erste im Dokument
        groesse = dok.pages[seite].size
        b = box.to_top_left_origin(page_height=groesse.height)
        ergebnis[zeiger] = Fundstelle(
            seite=seite,
            links=round(max(0.0, b.l / groesse.width), 4),
            oben=round(max(0.0, b.t / groesse.height), 4),
            rechts=round(min(1.0, b.r / groesse.width), 4),
            unten=round(min(1.0, b.b / groesse.height), 4),
        )
    return ergebnis
