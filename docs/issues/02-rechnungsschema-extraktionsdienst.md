# 02: Rechnungsschema und Extraktionsdienst (Vision-Pfad)

**What to build:** Das fachliche Rechnungsschema (Dokumenttyp, Kopfdaten, Positionen) liegt einmal als JSON-Schema vor. Der zustandslose Python-Extraktionsdienst nimmt ein Dokument entgegen und gibt Dokumenttyp, Felder und Positionen zurück. Er nutzt dafür den Vision-Pfad: Die Seite wird als Bild an das lokale Modell geschickt. Zu jedem Feld liefert er Wert und Modell-Wahrscheinlichkeit, dazu Laufzeit, Token-Zahlen und GPU-Sekunden. Vorführbar ist das per Swagger: PDF hochladen, strukturiertes Ergebnis ansehen.

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

- [ ] Das JSON-Schema enthält alle Felder aus der SPEC (Abschnitt „Rechnungsschema“) und kennzeichnet die kritischen Felder
- [ ] Die Pydantic-Modelle des Dienstes werden gegen das JSON-Schema getestet
- [ ] Der Auslese-Endpunkt nimmt Dokument, Pipeline, Modellname und optional bis zu 2 Few-Shot-Beispiele an. Die Beispiele werden in den Prompt übernommen.
- [ ] Der Vision-Pfad rendert die Seiten mit 150–200 dpi und ruft Ollama über die OpenAI-kompatible API auf, mit Schema-Zwang, `think: false`, `temperature: 0` und Logprobs
- [ ] Die Modell-Wahrscheinlichkeit pro Feld ist die kleinste Token-Wahrscheinlichkeit innerhalb des Feldwerts
- [ ] Die Antwort enthält die genutzte Pipeline, das Modell, die Laufzeit, die Ein- und Ausgabetokens und die GPU-Sekunden
- [ ] Der Dienst hält keinen Zustand und kennt weder Regeln noch Stammdaten (ADR 0001)
- [ ] Der Dienst exportiert OpenTelemetry
- [ ] Tests an der HTTP-Schnittstelle laufen mit einer Attrappe der Modell-API: Antwortform gegen das Schema, Weitergabe der Beispiele, Berechnung der Wahrscheinlichkeit, Fehlerverhalten
