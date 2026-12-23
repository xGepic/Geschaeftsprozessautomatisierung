# Spike: Prüfmodell DeepSeek-OCR (Ticket 22)

Frage: Kann DeepSeek-OCR über Ollama den Bildabgleich leisten, also bestätigen, dass ein ausgelesener Wert so im Dokument
steht? Gemessen am 18.12.2026 auf einer RTX-Karte mit 24 GB.

## Aufbau

- Modell: `deepseek-ocr:latest`, Digest `0e7b018b8a22373167ee79c9a852821235488cbd2a2a5a93495558627423278c` (F16, 3,3 B,
  6,7 GB), Ollama 0.40.23.
- 10 Rechnungen des Kalibrierungsteils: 4 digital, 3 Scan leicht, 3 Scan stark (doc-0001 bis doc-0010), Seiten mit
  150 dpi gerendert.
- Je Rechnung die richtigen Werte der kritischen Felder aus der Ground Truth (100 Werte) und vier verfälschte (40 Werte):
  Rechnungsnummer und IBAN mit einer geänderten Ziffer, Bruttobetrag mit zwei vertauschten Ziffern, die UID des
  Empfängers als UID des Lieferanten.
- Bestätigt nach der Vergleichsregel der SPEC: eine Schreibweise des Werts (`1.266,88`, `1266,88`, `1,266.88`;
  `09.12.2026`, `9.12.2026`, `2026-12-09`) zusammenhängend an Wortgrenzen, ohne Leerraum, ohne Unterschied in
  Groß- und Kleinschreibung.

## Antworten auf die Fragen des Tickets

**Grounding über Ollama:** funktioniert nur über die native API `/api/generate` mit `images`. Über die OpenAI-kompatible
API (`/v1/chat/completions`) gehen die Steuerzeichen verloren, die Antwort ist unbrauchbar. Prompt
`Locate <|ref|>WERT<|/ref|> in the image.` liefert `WERT[[x1, y1, x2, y2]]`, Koordinaten 0–999 relativ zur Seite,
danach weitere Blöcke der Seite. `<|grounding|>Convert the document to markdown.` liefert Textblöcke mit Rechtecken.

**Wie der abgeschriebene Text zustande kommt:** Fünf Varianten gemessen.

| Variante | Vorgehen | Aufrufe je Seite |
|---|---|---|
| A | Wert vorgeben (Locate), Rechteck ausschneiden, Ausschnitt abschreiben lassen | 2 je Feld |
| B | ganze Seite mit Rechtecken abschreiben (`<|grounding|>`) | 1 |
| C | ganze Seite ohne Rechtecke abschreiben (`Free OCR.`) | 1 |
| D | wie C, je Seite drei überlappende Streifen | 3 |
| E | wie C, je Seite fünf überlappende Streifen (je 30 % der Seitenhöhe, versetzt um 17,5 %), höchstens 800 Tokens je Streifen | 5 |

| Variante | richtige Werte bestätigt | verfälschte nicht bestätigt | Sekunden je Rechnung |
|---|---|---|---|
| A | 35/100 | 35/40 | 67 |
| B | 63/100 | 32/40 | 6 |
| C | 59/100 | 37/40 | 5 |
| D | 83/100 | 31/40 | 11 |
| **E** | **90/100** | **31/40** | **17** |

Variante E nach Dokumentform:

| Form | richtige bestätigt | Ziffer geändert / vertauscht nicht bestätigt |
|---|---|---|
| digital | 39/39 | 12/12 |
| Scan leicht | 29/29 | 9/9 |
| Scan stark | 22/32 | 9/9 |

Beobachtungen:

- **Wert vorgeben (A) taugt nicht.** Locate liefert oft das Rechteck einer anderen Zeile (Datum in der Zeile der
  Rechnungsnummer, IBAN im Adressblock) oder bei Beträgen gar keins. Es „findet“ auch verfälschte Werte, etwa eine IBAN
  mit geänderter Ziffer im Adressblock. Abgefangen hat das nur das Abschreiben des Ausschnitts.
- **Die ganze Seite auf einmal (B, C) lässt Bereiche aus:** mal den Kopf mit Rechnungsnummer und Datum, mal die Summen.
  Welcher Bereich fehlt, hängt von der Variante ab.
- **Streifen (D, E) lösen das.** Bleibt ein Fehlerbild: Das Modell gerät in eine Schleife (leere Tabellenzeilen) und
  füllt das Token-Limit. Kurze Streifen mit 800 Tokens begrenzen den Schaden auf einen Streifen, die Überlappung
  liefert den Inhalt aus dem Nachbarstreifen.
- **Starke Scans:** Das Modell verliest oder halluziniert (Ortsname „Melk“ als „Mühl“, Bankverbindung als Zeichensalat).
  Das führt zu Fehlalarmen (Prüffall), nicht zu falsch Bestätigtem.
- **Verfälschte Ziffern:** keine einzige bestätigt (30/30 in jeder Variante). Das ist der Lesefehler, den der Bildabgleich
  finden soll.
- **UID des Empfängers:** Sie steht auf der Rechnung, also bestätigt sie der Bildabgleich (9/10 in E). Das kann ein
  Abgleich „steht der Wert im Dokument?“ grundsätzlich nicht erkennen. Abgefangen wird der Fall vorher von der Prüfregel
  `ust_idnr_abweichend` (UID passt nicht zu den Stammdaten des Lieferanten); ein Vorgang mit Verstoß erreicht den
  Bildabgleich gar nicht.

**Ein Aufruf je Feld oder je Seite:** je Streifen, also fünf je Seite, unabhängig von der Zahl der Felder.

**Laufzeit und Grafikspeicher:** rund 3 s je Streifen, 17 s je einseitiger Rechnung. DeepSeek-OCR belegt geladen
7,4 GB, `qwen3.6:27b` mit 32k Kontext 16 GB; beide zusammen passen nicht in 24 GB. Ollama lädt um: DeepSeek-OCR in
rund 4,5 s, `qwen3.6:27b` in rund 7,5 s (aus dem Dateicache). Im Betrieb kostet ein Vorgang damit rund 12 s Umladen.

## Entscheidung

**DeepSeek-OCR wird Prüfmodell, aber es bekommt den Wert nicht vorgegeben.** Es schreibt jede Seite in fünf
überlappenden Streifen ab (Variante E); der Kern sucht die Schreibweisen jedes kritischen Werts in diesem Text und
entscheidet nach der Vergleichsregel. Damit fällt auch das Risiko weg, dass ein zustimmendes Modell einen vorgegebenen
Wert „findet“: Es sieht den Wert nie.

Das weicht von der Absprache „Wert vorgeben, finden lassen“ ab. Begründung: Mit vorgegebenem Wert bestätigt das Modell
nur ein Drittel der richtigen Werte und braucht viermal so lange; der Kern-Vergleich nach festen Regeln bleibt gleich.
Nicht übernommen: Rechtecke je Wert. Die Fundstelle eines bestätigten Werts ist der Streifen (Seite, oben, unten); die
genaue Fundstelle für die Prüfoberfläche liefert weiter Docling.

Beantwortet in [Ticket 27 und 28](TICKETS.md#27-messung-mit-bildabgleich): Auf dem Testteil gab es keinen Fehlalarm (338 bestätigte
Felder), von 150 absichtlich verfälschten Rechnungsnummern und -daten erkannte der Abgleich 148 (Messlauf vom 23.12.2026). Echte Lesefehler des
Auslesemodells erreichten den Abgleich nicht, die Prüfregeln fingen sie vorher ab.
