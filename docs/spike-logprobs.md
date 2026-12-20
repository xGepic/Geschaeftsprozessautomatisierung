# Spike: Logprobs bei Schema-Zwang und Bild (Ticket 01)

Stand 2026-12-17 · RTX 4090 (24 GB) · Ollama 0.40.23 nativ unter Windows

> Überholt durch [ADR 0003](adr/0003-bildabgleich-statt-confidence-schwellwert.md): Die Wahrscheinlichkeiten werden nur noch gespeichert und entscheiden nichts; Eskalation und Schwellwerte gibt es nicht. Gültig bleiben die Befunde 1–3 und die Messwerte.

## Ergebnis

**Fallback-Stufe 1 (Ollama-Logprobs) gilt.** Ollama liefert über die OpenAI-kompatible API mit Schema-Zwang, Bild und abgeschaltetem Thinking Logprobs pro Token. Die kleinste Token-Wahrscheinlichkeit im Feldwert trennt zufällige Lesefehler gut. Systematische Fehler, die das Modell mit hoher Sicherheit macht, trennt sie nicht. Die fängt aber nicht das Modellsignal, sondern die auslesebedingten Prüfregeln.

## Befunde

1. **`think: false` wirkt über `/v1` nicht.** Ollama ignoriert das Feld dort, das Modell denkt hunderte Tokens lang, und die Logprobs enthalten die Denk-Tokens. Wirksam ist `reasoning_effort: "none"` (oder `reasoning: {effort: "none"}`). Der Extraktionsdienst setzt das seither.
2. **Die Logprobs kommen vor der Schema-Maske** (Rohverteilung). Vom Schema erzwungene Strukturtokens haben sehr kleine Werte (`{` −13, Schlüssel bis −12). Deshalb zählen für die Feld-Wahrscheinlichkeit nur Tokens innerhalb des Werts, so wie der Dienst es rechnet. Damit ist das offene Risiko aus der SPEC geklärt.
3. **Ollama 0.40 nutzt intern `llama-server`** (`ollama ps` → Runner `llamacpp`). Eine eigene Prüfung mit llama.cpp (Stufe 2) liefert dieselbe Rohverteilung und entfällt.
4. **Trennung richtig/falsch** (Anteil der Paare aus falschem und richtigem Feld, bei denen das falsche die kleinere Wahrscheinlichkeit hat; 26 Felder je Seite):

   | Seite | `qwen3.5:4b` falsch / Trennung | `qwen3.6:27b` falsch / Trennung |
   |---|---|---|
   | scharf | 1 / 0,88 | 0 / – |
   | unscharf (Blur 2,8) | 1 / 1,00 | 0 / – |
   | sehr unscharf (Blur 3,6) | 6 / 0,68 | 5 / 0,65 |

   Auf der sehr unscharfen Seite lesen **beide** Modelle alle Jahreszahlen als 2024 statt 2026, mit Wahrscheinlichkeiten bis 0,99. Das ist ein Vorwissen des Modells, kein Lesezweifel. Auch Stufe 3 (Übereinstimmung klein/groß) hätte das nicht erkannt, weil beide Modelle denselben Fehler machen. Die Regel „Datum nicht älter als 12 Monate“ erkennt es: Sie ist auslesebedingt und führt zur Eskalation bzw. zum Prüffall.
5. **Konvention Leistungsdatum:** `qwen3.5:4b` setzt bei einem einzelnen Leistungsdatum eine der beiden Grenzen auf null. Ein Hinweis im Prompt vertauschte nur `von` und `bis` und wurde wieder entfernt. Das leere Feld bekommt aber eine niedrige Wahrscheinlichkeit (0,2–0,35). Der Kern sollte einen halb leeren Zeitraum zu einem Leistungsdatum ergänzen. Kritisch ist das Feld nicht.
6. **Fehlende Steuerzeile:** Im Wiederholungslauf lieferte `qwen3.5:4b` auf der sehr unscharfen Seite gar keine Steuerzeile (leeres Array). Fehlende Werte haben keine Wahrscheinlichkeit, dagegen helfen nur die Summen- und Pflichtangabenregeln.

## Messwerte

| | `qwen3.5:4b` | `qwen3.6:27b` |
|---|---|---|
| Digest | `d8b0f5e9760c…` | `bcbdbd4bcf86…` |
| Laufzeit pro Rechnung (1 Seite, geladen) | 7,3 s | 11,4–12,2 s |
| Ladezeit beim Modellwechsel (kalt − warm) | ≈ 6 s | ≈ 10 s, beim allerersten Laden von Platte ≈ 20 s |
| VRAM | ≈ 5 GB (nvidia-smi-Differenz) | 16 GB laut `ollama ps`, 100 % GPU, Kontext 32 768 |
| Bildtokens pro A4-Seite (150 dpi) | 2 059 | 2 059 |
| Ein-/Ausgabetokens | 2 159 / ≈ 450 | 2 159 / ≈ 475 |

Volle Digests: `qwen3.5:4b` `d8b0f5e9760cd1682034f292d7ef72ec46f432149be0df7574bf2d6e92e38c04`, `qwen3.6:27b` `bcbdbd4bcf86f2c4a56cd1698fb31f9434f7dd99752f71b636c750aaa67a49a5`.

## Grenzen

- Drei synthetische Seiten mit Unschärfe, 26 Felder je Seite. Das zeigt, dass das Signal funktioniert, ist aber keine Kalibrierung.
- Während der Messung liefen andere GPU-Programme. Die Laufzeiten sind deshalb eher zu hoch.
- Die kleine Stichprobe stützt den Befund der ConfBench-Studie (arXiv 2608.01792, AUROC 0,62 für Logprobs bei Qwen 3.6-27B): Das Modellsignal allein reicht nicht, erst mit Formatprüfung und Regeln wird daraus eine brauchbare Confidence.
