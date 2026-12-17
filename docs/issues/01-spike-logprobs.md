# 01: Spike: Logprobs bei Schema-Zwang und Bild

**What to build:** Ein kurzes Experiment auf der RTX 4090 klärt, ob Ollama mit erzwungenem JSON-Schema, Bild-Eingabe und abgeschaltetem Thinking Logprobs liefert, mit denen sich richtig und falsch ausgelesene Feldwerte unterscheiden lassen. Das Ergebnis legt fest, welche Stufe der Fallback-Kette für die Confidence gilt (siehe SPEC, Abschnitt „Confidence und Routing“). Es ist eine Messung, kein Produktivcode.

**Blocked by:** None (can start immediately)

**Status:** done · Ergebnis: [spike-logprobs.md](../spike-logprobs.md)

- [x] Ollama ist nativ unter Windows installiert, die Modelle `qwen3.5:4b` und `qwen3.6:27b` sind geladen und ihre Digests notiert
- [x] Mit ein bis zwei Testrechnungen (Bild) und erzwungenem Schema, `think: false`, `temperature: 0` und `logprobs: true` werden Logprobs pro Feldwert ausgewertet
- [x] Es ist festgehalten, ob sich die kleinste Token-Wahrscheinlichkeit bei richtigen und falschen Feldwerten erkennbar unterscheidet
- [x] Taugen die Werte nicht, ist dasselbe mit llama.cpp `llama-server` geprüft (entfällt: Die Werte taugen, und Ollama 0.40 nutzt intern selbst `llama-server`)
- [x] Laufzeit pro Rechnung, VRAM-Bedarf, Bildtokens pro A4-Seite und die Ladezeit beim Modellwechsel sind für beide Modelle gemessen
- [x] Das Ergebnis ist als kurze Notiz in `docs/` abgelegt, und die SPEC nennt die gewählte Fallback-Stufe
