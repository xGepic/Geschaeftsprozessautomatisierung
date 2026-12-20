# 27: Messung mit Bildabgleich

**What to build:** Der neue Weg wird gemessen: ein Lauf über eine Stichprobe des Testteils (rund 80 Dokumente, digital und Scans) und der ZUGFeRD-Realitätscheck mit `fastPath: false`. Ziel: höchstens 1 % falsche Felder in der Dunkelverarbeitung. Das Ergebnis wird dokumentiert, auch wenn das Ziel verfehlt wird. Danach misst der Entwickler die Prüfminuten an rund 30 selbst bearbeiteten Prüffällen.

**Blocked by:** 26 (Prüfoberfläche, Kennzahlen und Dashboard zum Bildabgleich)

**Status:** erledigt (20.12.2026)

- [x] Lauf über den Testteil: Automatisierungsquote, falsche Felder in der Dunkelverarbeitung, Erkennungsrate und Fehlalarmquote des Bildabgleichs, Laufzeit, je Dokumentform
- [x] ZUGFeRD-Realitätscheck mit `fastPath: false`
- [x] Ergebnis mit Bewertung in diesem Ticket und im README; Abweichungen vom Ziel begründet
- [x] Prüfminuten aus rund 30 Prüffällen im Dashboard hinterlegt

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

**Prompt V5 mit Feldlänge, Messung (18.12.).** Ursache der Wiederholungsschleife: Das Modell hängt an
`lieferant.anschrift` die Adresse des Empfängers und danach endlos dieselbe Adresse oder „null“ an. Zwei Änderungen:
Der Prompt sagt zusätzlich, dass eine Anschrift genau eine Adresse einer Partei ist (V5), und das Schema, das Ollama
beim Erzeugen erzwingt, begrenzt jedes Textfeld auf 300 Zeichen (nur in der Anfrage; das geteilte Rechnungsschema
bleibt unverändert). Allein mit dem Prompt hingen noch 2 von 10 Schleifen-Dokumenten, mit der Grenze keines.

Kalibrierungsteil, alle 200 Dokumente: V3 14 Schleifen, V5 mit Grenze keine. Auf den 186 Dokumenten, die bei beiden
durchliefen, sind beide gleich gut (265 gegen 264 falsche Kopffelder).

Testteil im Kern, dieselben 80 Dokumente wie oben, Kern mit V5:

| | alter Prompt | V5 mit Feldlänge |
|---|---|---|
| Dunkelverarbeitung | 22 (27,5 %) | **35 (43,8 %)** |
| davon digital / Scan leicht / Scan stark | 19 / 2 / 1 | 28 / 4 / 3 |
| Falsche Felder in der Dunkelverarbeitung | 0 von 751 | **8 von 1280 (0,62 %)** |
| Vorgänge mit mindestens einem falschen Feld | 0 von 22 | 3 von 35 |
| Zu Unrecht Prüffall (laut Ground Truth dunkel) | 27 | 14 |
| Verstoß `ust_idnr_abweichend` | 25 | 2 |
| Fehlgeschlagen | 0 | 0 |
| Bildabgleich: Vorgänge / bestätigt / Fehlalarm / erkannt | 22 / 216 / 0 / 0 | 35 / 349 / 0 / 0 |

**Bewertung.** Die Automatisierungsquote steigt von 27,5 % auf 43,8 %; das Ziel „höchstens 1 % falsche Felder in der
Dunkelverarbeitung“ bleibt mit 0,62 % eingehalten. Die 8 falschen Felder sind alle nicht kritisch: Mengen und
Beschreibungen von Positionen, eine Lieferantenanschrift, eine Empfänger-UID, alle in Scans. Die kritischen Felder
(Lieferant, USt-IdNr., Rechnungsnummer und -datum, Brutto, IBAN, Bestellnummer, Steuerbeträge) waren in keinem
gebuchten Vorgang falsch. Die Erkennungsrate des Bildabgleichs bleibt offen:
Auch diesmal erreichte kein Lesefehler eines kritischen Felds den Abgleich, die Prüfregeln fingen 85 vorher ab.
Vertauschte Rechnungs- und Bestellnummern (Scans) wurden in keinem Fall gebucht. Häufigste Prüffall-Gründe sind jetzt
`pflichtangaben` (26) und `summe` (16), überwiegend Lesefehler in Scans.

Offene Beobachtung: Der Lauf brauchte 53 Minuten Wanduhr bei 22 Minuten summierter Dienstlaufzeit, ohne einen einzigen
fehlgeschlagenen Versuch (gestern 18 Minuten). Die Ursache ist nicht untersucht.

Die Läufe stehen in der Datenbank: `01a28895…` (V3, nach 72 Dokumenten abgebrochen, die übrigen Jobs entfernt) und
`01a289cc…` (V5 mit Feldlänge, vollständig).

## Prüfminuten (20.12.2026)

Der Entwickler hat in der neu gestalteten Prüfoberfläche (Kern `ffce76d`) 36 Prüffälle hintereinander entschieden:
34 aus 56 Dokumenten des Testteils (`daten/pruefminuten/`, Index mod 5 = 2, also nicht die Stichprobe oben) und zwei
ältere Einzelvorgänge. Gemessen wird vom Öffnen des Prüffalls bis zur Entscheidung.

| | Anzahl | Bearbeitungszeit |
|---|---|---|
| Alle | 36 | **Ø 39,7 s (0,66 min)**, Median 21,8 s, Spanne 4,5–165,2 s |
| Freigegeben (davon ein Teil mit Korrektur) | 14 | |
| Abgelehnt | 22 | |

Ablehnungsgründe: kein Rechnungsdokument (Lieferschein, Gutschrift, Zahlungserinnerung; 8), Scan unlesbar (6), IBAN
weicht ab (3), Pflichtangabe fehlt (4, darunter zweimal die fehlende UID des Lieferanten), Dublette (1). Fälle, die
schon auf den ersten Blick entschieden sind, dauern 5–20 s; die langen (über 2 Minuten) sind Korrekturen mehrerer Felder
am Beleg und unlesbare Scans, bei denen erst versucht wurde zu korrigieren.

**Bewertung.** Das Dashboard rechnet mit diesen Werten: Prüfkosten rund 0,28 € je Rechnung (56,3 % Prüffälle ×
0,66 min × 45 €/h). Die Zahl ist eine Untergrenze: Der Entwickler kennt die Testdaten und musste nicht bei
Fachabteilung oder Lieferant nachfragen. Rückfragen, Unterbrechungen und Einarbeitung eines echten Sachbearbeiters
fehlen.

Beobachtung: Fehlt die UID des Lieferanten (Fehler `pflichtangabe_fehlt`), trägt das Auslesemodell die UID des
Empfängers ins Feld ein. Der Vorgang wird trotzdem Prüffall, aber mit dem irreführenden Grund `ust_idnr_abweichend`
statt „Pflichtangabe fehlt“. Wie oft das vorkommt, ist nicht gezählt.
