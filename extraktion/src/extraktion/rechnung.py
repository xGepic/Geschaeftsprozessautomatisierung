"""Pydantic-Abbild von schema/rechnung.schema.json, das die Quelle der Wahrheit ist (Tests halten beide gleich)."""

import json
from datetime import date
from pathlib import Path
from typing import Literal

from pydantic import BaseModel, ConfigDict

# shortcut: Schema wird relativ zum Quellbaum geladen, bei Auslieferung als Paket stattdessen mitkopieren.
SCHEMA = json.loads(
    (Path(__file__).parents[3] / "schema" / "rechnung.schema.json").read_text(encoding="utf-8")
)


class _Streng(BaseModel):
    model_config = ConfigDict(extra="forbid")


class Partei(_Streng):
    name: str | None
    anschrift: str | None


class Empfaenger(Partei):
    uid: str | None


class Zeitraum(_Streng):
    von: date | None
    bis: date | None


class Steuer(_Streng):
    steuersatz: float | None
    nettobetrag: float | None
    steuerbetrag: float | None


class Kopfdaten(_Streng):
    lieferant: Partei
    ust_idnr: str | None
    steuernummer: str | None
    empfaenger: Empfaenger
    rechnungsnummer: str | None
    rechnungsdatum: date | None
    leistungszeitraum: Zeitraum
    bestellnummer: str | None
    waehrung: str | None
    steuern: list[Steuer]
    bruttobetrag: float | None
    iban: str | None
    faelligkeitsdatum: date | None


class Position(_Streng):
    beschreibung: str | None
    menge: float | None
    einheit: str | None
    einzelpreis_netto: float | None
    steuersatz: float | None
    betrag_netto: float | None


class Rechnung(_Streng):
    dokumenttyp: Literal["Rechnung", "Gutschrift", "Mahnung", "Sonstiges"]
    kopfdaten: Kopfdaten
    positionen: list[Position]
