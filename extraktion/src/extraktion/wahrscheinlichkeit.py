"""Modell-Wahrscheinlichkeit pro Feld: kleinste Token-Wahrscheinlichkeit innerhalb des Feldwerts."""

import json
import logging
import math
from collections.abc import Generator

_DECODER = json.JSONDecoder()


def _ohne_leerraum(text: str, i: int) -> int:
    """Überspringt JSON-Leerraum ab i."""
    while i < len(text) and text[i] in " \t\n\r":
        i += 1
    return i


def _werte(text: str, i: int, pfad: str) -> Generator[tuple[str, int, int], None, int]:
    """Liefert (JSON-Pointer, Start, Ende) jedes skalaren Werts; das Ende des Elements kommt als Rückgabewert."""
    i = _ohne_leerraum(text, i)
    if text[i] in "{[":
        objekt = text[i] == "{"
        schluss = "}" if objekt else "]"
        i = _ohne_leerraum(text, i + 1)
        index = 0
        while text[i] != schluss:
            if objekt:
                schluessel, i = _DECODER.raw_decode(text, i)
                i = _ohne_leerraum(text, i) + 1  # ":"
            else:
                schluessel, index = str(index), index + 1
            i = yield from _werte(text, i, f"{pfad}/{schluessel}")
            i = _ohne_leerraum(text, i)
            if text[i] == ",":
                i = _ohne_leerraum(text, i + 1)
        return i + 1
    _, ende = _DECODER.raw_decode(text, i)
    if text[i] == '"' and ende - i > 2:
        yield pfad, i + 1, ende - 1  # nur der Inhalt, die Anführungszeichen teilt sich das Token oft mit ":"
    else:
        yield pfad, i, ende
    return ende


def feldwahrscheinlichkeiten(inhalt: str, logprobs: list[dict] | None) -> dict[str, float]:
    """JSON-Pointer jedes Blattfelds → kleinste Token-Wahrscheinlichkeit im Wert. Leer ohne passende Logprobs."""
    if not logprobs:
        return {}
    spannen, pos = [], 0  # Byte-Spannen der Tokens, denn Tokens können UTF-8-Zeichen zerteilen
    for t in logprobs:
        laenge = len(bytes(t["bytes"])) if t.get("bytes") is not None else len(t["token"].encode())
        spannen.append((pos, pos + laenge, t["logprob"]))
        pos += laenge
    if pos != len(inhalt.encode()):
        logging.getLogger(__name__).warning("Logprobs decken die Modellantwort nicht ab (%d von %d Bytes), keine Wahrscheinlichkeiten.", pos, len(inhalt.encode()))
        return {}  # Tokens decken die Antwort nicht ab: lieber kein Signal als ein falsches

    def byte(i: int) -> int:
        return len(inhalt[:i].encode())

    ergebnis = {}
    for pfad, start, ende in _werte(inhalt, 0, ""):
        von, bis = byte(start), byte(ende)
        ergebnis[pfad] = math.exp(min(lp for a, b, lp in spannen if a < bis and b > von))
    return ergebnis
