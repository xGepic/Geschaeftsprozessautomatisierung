# 22: Spike Prüfmodell (DeepSeek-OCR)

**What to build:** Klären, ob DeepSeek-OCR über Ollama den Bildabgleich leisten kann: einen vorgegebenen Wert im Seitenbild finden (Rechteck) und abschreiben, was an der Stelle steht. Gemessen auf rund 10 Dokumenten des Kalibrierungsteils (digital, Scan leicht, Scan stark) mit den richtigen Werten der kritischen Felder aus der Ground Truth und mit absichtlich verfälschten Werten (eine Ziffer geändert; UID des Empfängers statt des Lieferanten; Betrag mit vertauschten Ziffern). Ergebnis als `docs/spike-pruefmodell.md`.

**Blocked by:** None - can start immediately

**Status:** done

- [x] DeepSeek-OCR ist in Ollama installiert, Tag und Digest stehen in der SPEC
- [x] Geklärt: Funktioniert Grounding (Wert suchen, Rechteck zurück) über die OpenAI-kompatible API von Ollama? Welches Prompt-Format, welches Antwortformat, welche Koordinaten?
- [x] Geklärt: Wie kommt der abgeschriebene Text zustande (Ausschnitt erneut lesen lassen, OCR der ganzen Seite mit Rechtecken, beides)? Ein Aufruf je Feld oder je Seite?
- [x] Gemessen: richtige Werte gefunden und richtig abgeschrieben; verfälschte Werte nicht bestätigt (nach der Vergleichsregel der SPEC); Laufzeit je Rechnung; Grafikspeicher neben `qwen3.6:27b`, ohne Umladen
- [x] Entscheidung mit Begründung: DeepSeek-OCR wird Prüfmodell, oder Ausweichen (GutenOCR, Florence-2 im Python-Dienst) – Letzteres nur nach Rücksprache

Ergebnis: [docs/spike-pruefmodell.md](../spike-pruefmodell.md). DeepSeek-OCR wird Prüfmodell, schreibt aber die Seite in Streifen ab, statt vorgegebene Werte zu suchen.
