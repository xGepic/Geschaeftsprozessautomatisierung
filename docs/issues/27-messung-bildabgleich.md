# 27: Messung mit Bildabgleich

**What to build:** Der neue Weg wird gemessen: ein Lauf über eine Stichprobe des Testteils (rund 80 Dokumente, digital und Scans) und der ZUGFeRD-Realitätscheck mit `fastPath: false`. Ziel: höchstens 1 % falsche Felder in der Dunkelverarbeitung. Das Ergebnis wird dokumentiert, auch wenn das Ziel verfehlt wird. Danach misst der Entwickler die Prüfminuten an rund 30 selbst bearbeiteten Prüffällen.

**Blocked by:** 26 (Prüfoberfläche, Kennzahlen und Dashboard zum Bildabgleich)

**Status:** gemessen; offen sind nur die Prüfminuten (Entwickler)

- [x] Lauf über den Testteil: Automatisierungsquote, falsche Felder in der Dunkelverarbeitung, Erkennungsrate und Fehlalarmquote des Bildabgleichs, Laufzeit, je Dokumentform
- [x] ZUGFeRD-Realitätscheck mit `fastPath: false`
- [x] Ergebnis mit Bewertung in diesem Ticket und im README; Abweichungen vom Ziel begründet
- [ ] Prüfminuten aus rund 30 Prüffällen im Dashboard hinterlegt

## Ergebnis (18.12.2026)

Kern `73dbf1b`, `qwen3.6:27b` (`bcbdbd4bcf86…`) und `deepseek-ocr:latest` (`0e7b018b8a22…`), GPU mit 24 GB, ein Dokument
zur Zeit. Der Digest des Prüfmodells fehlt in diesen Läufen (Ollama führt das Modell als `deepseek-ocr:latest`, gefragt
war `deepseek-ocr`); seit `extraktion` den Tag `:latest` ergänzt, wird er gespeichert.

**Testteil, jedes 5. Dokument (80: 52 digital, 15 Scan leicht, 13 Scan stark), 18 Minuten Wanduhr**

| | Alle | Digital | Scan leicht | Scan stark |
|---|---|---|---|---|
| Dunkelverarbeitung | 22 (27,5 %) | 19 (36,5 %) | 2 (13,3 %) | 1 (7,7 %) |
| Prüffall | 58 | 33 | 13 | 12 |
| Falsche Felder in der Dunkelverarbeitung | **0 %** (0 von 22 Vorgängen) | 0 % | 0 % | 0 % |
| Bildabgleich: Vorgänge / bestätigte Felder | 22 / 216 | 19 / 187 | 2 / 18 | 1 / 11 |
| Erkannt / übersehen / Fehlalarm | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| Lesefehler kritischer Felder, von den Regeln abgefangen | 137 | 46 | 32 | 59 |

Laufzeit je Dokument (Dienst): 19,4 s mit Bildabgleich, davon 7,4 s Umladen der Modelle; 10,9 s bei einem Prüffall ohne
Abgleich. Die gemessene Durchlaufzeit der Dunkelverarbeitung (Median 9 min) ist Wartezeit in der Warteschlange, weil der
Lauf alle 80 Dokumente auf einmal einreicht.

**Bewertung.** Das Ziel „höchstens 1 % falsche Felder in der Dunkelverarbeitung“ ist erreicht: Keiner der 22 gebuchten
Vorgänge hat ein falsches Feld, der Bildabgleich hat kein richtiges Feld fälschlich gemeldet. Die Erkennungsrate bleibt
offen: Kein Lesefehler kam bis zum Bildabgleich, alle 137 fingen vorher die Prüfregeln (Summe, USt-IdNr., Bestellung,
Pflichtangaben). 22 Vorgänge sind zu wenig, um eine Fehlerquote unter 1 % zu belegen; sie zeigen nur, dass nichts
Auffälliges durchgeht.

**Verfehlt: Automatisierungsquote.** 27 Dokumente, die laut Ground Truth dunkel laufen sollten, wurden Prüffall. 25 davon
mit `ust_idnr_abweichend`: Das Auslesemodell liest die USt-IdNr. des Empfängers (die eigene, DE143321819) als die des
Lieferanten. Das ist ein Auslesefehler, keine Schwäche des Bildabgleichs; die Regel fängt ihn richtig ab. Nächster
Schritt: den Auslese-Prompt am Kalibrierungsteil schärfen (Lieferant gegen Empfänger), dann neu messen. Ein Dokument
wurde gebucht, obwohl die Ground Truth eine Dublette erwartet: Die Stichprobe (jedes 5.) enthält das Original nicht.

**ZUGFeRD-Realitätscheck, 25 PDFs, `fastPath: false`, 5 Minuten.** Alle 25 werden Prüffall, also läuft kein Bildabgleich:
`lieferant_unbekannt` (die Corpus-Lieferanten stehen nicht in den Stammdaten) und `datum_plausibel` (Rechnungen
2018–2021) bei allen. Ausgelesen werden Bruttobetrag, Rechnungsnummer und Rechnungsdatum zu 100 % richtig, Lieferant
und USt-IdNr. zu 96 %, Bestellnummer zu 75 %, IBAN zu 64 %. Für Zahlen zum Bildabgleich an echten PDFs bräuchte der
Realitätscheck Stammdaten für die Corpus-Lieferanten und einen Stichtag je Rechnung.

Hinweis: Die Messung lief vor dem Review-Fix `62a8b8b` (Betrag ohne führende Ziffern). Keine der 84 bestätigten
Betragszeilen wäre nach der neuen Regel anders ausgefallen.

**Prompt-Schärfung, Zwischenstand (18.12.).** Am Kalibrierungsteil (jedes 4., 50 Dokumente, nur Auslesen) wurden vier
Prompt-Fassungen verglichen. Ursache der Verwechslung: Docling gibt den Adressblock des Empfängers oft vor dem Briefkopf
aus. Die beste Fassung („V3“: die Textreihenfolge sagt nichts über den Lieferanten, Lieferant ist die Partei mit der
Bankverbindung, die USt-IdNr. beim Empfänger ist `empfaenger.uid`) senkte die falsche `ust_idnr` von 18 auf 4 (alle
Scan stark) und den falschen Lieferantennamen von 7 auf 4. Vertauschte Rechnungs- und Bestellnummern in Scans (Docling
hängt einen Wert an die falsche Bezeichnung) ließen sich per Prompt nicht beheben.

Der Testteil-Lauf mit V3 (dieselben 80 Dokumente) wurde nach 72 Dokumenten angehalten:

| Dieselben 72 Dokumente | alter Prompt | V3 |
|---|---|---|
| Dunkelverarbeitung | 22 | 33 (46 %) |
| Falsche Felder in der Dunkelverarbeitung | 0 von 751 | 8 von 1188 (0,67 %), alle nicht kritisch (Positionen, Lieferantenanschrift) |
| Verstoß `ust_idnr_abweichend` | 18 | 2 |
| Bildabgleich: bestätigt / Fehlalarm / erkannt | 216 / 0 / 0 | 327 / 0 / 0 |

Die übrigen 8 Dokumente (gestern alle Prüffall, überwiegend digital) führen mit V3 zu einer Wiederholungsschleife des
Modells: Ollama bricht ab („token repeat limit reached“) oder die Antwort läuft ins neue Tokenlimit von 4096. Bei
Temperatur 0 scheitert jede Hangfire-Wiederholung gleich, die Vorgänge würden erst nach Stunden Fehlgeschlagen. Am
Kalibrierungsteil trat die Schleife in 50 Dokumenten nicht auf. V3 ist deshalb noch nicht übernommen; nächster Schritt:
die Schleife am ganzen Kalibrierungsteil nachstellen und eine Fassung ohne Schleife finden, dann den Testteil neu messen.
Das Tokenlimit selbst ist übernommen: Schon mit dem alten Prompt gab es Antworten mit 34 000 und 51 000 Tokens.
