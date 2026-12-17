"""Rendert Dokumente über Jinja2-HTML-Vorlagen und Chromium (Playwright) zu PDFs."""

from datetime import date
from pathlib import Path

from jinja2 import Environment, PackageLoader, StrictUndefined
from playwright.sync_api import sync_playwright


def geld(wert: float) -> str:
    return f"{wert:,.2f}".replace(",", "X").replace(".", ",").replace("X", ".")


def datum(iso: str | None) -> str:
    return date.fromisoformat(iso).strftime("%d.%m.%Y") if iso else ""


def zahl(wert: float) -> str:
    return f"{wert:g}".replace(".", ",")


_umgebung = Environment(loader=PackageLoader("testdaten", "vorlagen"), autoescape=True, undefined=StrictUndefined)
_umgebung.filters |= {"geld": geld, "datum": datum, "zahl": zahl}


def html(dokument: dict) -> str:
    return _umgebung.get_template(f"{dokument['vorlage']}.html.j2").render(d=dokument, r=dokument["rechnung"],
                                                                           k=dokument["rechnung"]["kopfdaten"])


def pdfs_rendern(dokumente: list[dict], ziel: Path) -> None:
    with sync_playwright() as playwright:
        browser = playwright.chromium.launch()
        seite = browser.new_page()
        for dokument in dokumente:
            seite.set_content(html(dokument))
            seite.pdf(path=ziel / f"{dokument['id']}.pdf", format="A4", print_background=True,
                      margin={"top": "15mm", "bottom": "20mm", "left": "18mm", "right": "18mm"})
        browser.close()
