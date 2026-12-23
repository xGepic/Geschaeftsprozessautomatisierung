# Tickets

Alle Tickets, aus denen das Projekt entstanden ist, in der Reihenfolge ihrer Nummer. Alle sind erledigt oder durch spätere ersetzt (11, 20 und 21 durch [ADR 0003](adr/0003-bildabgleich-statt-confidence-schwellwert.md)). Ticket 17 gibt es nicht.

## 01: Spike: Logprobs bei Schema-Zwang und Bild

**What to build:** Ein kurzes Experiment auf der RTX 4090 klärt, ob Ollama mit erzwungenem JSON-Schema, Bild-Eingabe und abgeschaltetem Thinking Logprobs liefert, mit denen sich richtig und falsch ausgelesene Feldwerte unterscheiden lassen. Das Ergebnis legt fest, welche Stufe der Fallback-Kette für die Confidence gilt (siehe SPEC, Abschnitt „Confidence und Routing“). Es ist eine Messung, kein Produktivcode.

**Blocked by:** None (can start immediately)

**Status:** done · Ergebnis: [spike-logprobs.md](spike-logprobs.md)

- [x] Ollama ist nativ unter Windows installiert, die Modelle `qwen3.5:4b` und `qwen3.6:27b` sind geladen und ihre Digests notiert
- [x] Mit ein bis zwei Testrechnungen (Bild) und erzwungenem Schema, `think: false`, `temperature: 0` und `logprobs: true` werden Logprobs pro Feldwert ausgewertet
- [x] Es ist festgehalten, ob sich die kleinste Token-Wahrscheinlichkeit bei richtigen und falschen Feldwerten erkennbar unterscheidet
- [x] Taugen die Werte nicht, ist dasselbe mit llama.cpp `llama-server` geprüft (entfällt: Die Werte taugen, und Ollama 0.40 nutzt intern selbst `llama-server`)
- [x] Laufzeit pro Rechnung, VRAM-Bedarf, Bildtokens pro A4-Seite und die Ladezeit beim Modellwechsel sind für beide Modelle gemessen
- [x] Das Ergebnis ist als kurze Notiz in `docs/` abgelegt, und die SPEC nennt die gewählte Fallback-Stufe

## 02: Rechnungsschema und Extraktionsdienst (Vision-Pfad)

**What to build:** Das fachliche Rechnungsschema (Dokumenttyp, Kopfdaten, Positionen) liegt einmal als JSON-Schema vor. Der zustandslose Python-Extraktionsdienst nimmt ein Dokument entgegen und gibt Dokumenttyp, Felder und Positionen zurück. Er nutzt dafür den Vision-Pfad: Die Seite wird als Bild an das lokale Modell geschickt. Zu jedem Feld liefert er Wert und Modell-Wahrscheinlichkeit, dazu Laufzeit, Token-Zahlen und GPU-Sekunden. Vorführbar ist das per Swagger: PDF hochladen, strukturiertes Ergebnis ansehen.

**Blocked by:** None (can start immediately)

**Status:** done

- [x] Das JSON-Schema enthält alle Felder aus der SPEC (Abschnitt „Rechnungsschema“) und kennzeichnet die kritischen Felder
- [x] Die Pydantic-Modelle des Dienstes werden gegen das JSON-Schema getestet
- [x] Der Auslese-Endpunkt nimmt Dokument, Pipeline, Modellname und optional bis zu 2 Few-Shot-Beispiele an. Die Beispiele werden in den Prompt übernommen.
- [x] Der Vision-Pfad rendert die Seiten mit 150–200 dpi und ruft Ollama über die OpenAI-kompatible API auf, mit Schema-Zwang, `think: false`, `temperature: 0` und Logprobs
- [x] Die Modell-Wahrscheinlichkeit pro Feld ist die kleinste Token-Wahrscheinlichkeit innerhalb des Feldwerts
- [x] Die Antwort enthält die genutzte Pipeline, das Modell, die Laufzeit, die Ein- und Ausgabetokens und die GPU-Sekunden
- [x] Der Dienst hält keinen Zustand und kennt weder Regeln noch Stammdaten (ADR 0001)
- [x] Der Dienst exportiert OpenTelemetry
- [x] Tests an der HTTP-Schnittstelle laufen mit einer Attrappe der Modell-API: Antwortform gegen das Schema, Weitergabe der Beispiele, Berechnung der Wahrscheinlichkeit, Fehlerverhalten

## 03: Durchstich: Upload bis Buchung

**What to build:** Der erste durchgehende Weg durch das System. Ein Befehl startet über den Aspire-AppHost den .NET-Kern, den ERP-Mock, den Python-Dienst und SQL Server. Der Sachbearbeiter lädt in der Blazor-Oberfläche eine oder mehrere Rechnungen hoch. Für jede entsteht ein Vorgang, Hangfire führt das Auslesen aus, und der Vorgang wird mit Idempotenz-Key im ERP-Mock gebucht. Die Vorgangsliste zeigt den Zustand. Prüfregeln gibt es in diesem Ticket noch nicht.

**Blocked by:** 02 (Rechnungsschema und Extraktionsdienst)

**Status:** done (Traces im Aspire-Dashboard noch per Hand zu prüfen)

- [x] Der Aspire-AppHost startet Kern, ERP-Mock, Python-Dienst (`AddUvicornApp`, `WithUv`) und SQL Server. Ollama wird per URL eingebunden.
- [x] Die Zeitgrenzen für Aufrufe an den Python-Dienst sind auf mehrere Minuten angehoben, die Parallelität ist auf 1–2 begrenzt
- [x] Zustandsautomat des Vorgangs (`Eingegangen`, `Ausgelesen`, `Gebucht`, `Prüffall`, `Freigegeben`, `Abgelehnt`, `Fehlgeschlagen`), persistiert über EF Core, Schritte laufen als Hangfire-Jobs
- [x] Jeder Schritt schreibt ein Vorgangsereignis
- [x] Die Originale liegen per SHA-256-Hash auf einem Volume. Wird dieselbe Datei erneut hochgeladen, verweist das System auf den bestehenden Vorgang.
- [x] Der ERP-Mock bucht mit dem Header `Idempotency-Key` (Vorgangs-ID). Kommt ein bekannter Key erneut, liefert er die bestehende Buchung zurück.
- [x] Der Kern spricht das Zielsystem nur über eine Adapter-Schnittstelle an (Lieferanten, Bestellungen, buchen)
- [x] Die Blazor-Seite bietet Upload für mehrere Dateien und eine Vorgangsliste mit Zustand
- [ ] Logs und Traces von Kern und Python-Dienst erscheinen im Aspire-Dashboard, das Hangfire-Dashboard ist erreichbar (Dashboard erreichbar; Traces nicht geprüft, die Telemetrie-API verlangt Login)
- [x] Teststelle 1 ist eingerichtet: Integrationstests über die Vorgangs-Schnittstelle mit SQL Server per Testcontainers und einer Attrappe des Extraktionsdienstes. Abgedeckt sind Buchung, Dublette per Hash und Idempotenz.

## 04: Testdatengenerator für digitale Rechnungen

**What to build:** Ein eigenständiges Python-Werkzeug erzeugt reproduzierbar synthetische deutsche und österreichische Eingangsrechnungen als digitale PDFs, jeweils mit Ground Truth. Dazu erzeugt es passende Stammdaten, die der ERP-Mock importieren kann. Mit demselben Seed entstehen dieselben Dokumente.

**Blocked by:** 02 (Rechnungsschema und Extraktionsdienst)

**Status:** done

- [x] Faker (`de_DE`, `de_AT`) erzeugt Firmen, Adressen, USt-IdNr. und gültige IBANs
- [x] 8 Layout-Vorlagen (DE und AT, unterschiedliche Kopfbereiche und Tabellenstile) werden als HTML per Playwright/Chromium zu PDFs gerendert
- [x] Die Dokumenttypen Rechnung, Gutschrift, Mahnung und Sonstiges werden erzeugt
- [x] Erzeugte Stammdaten: 40 Lieferanten und 200 Bestellungen, exportiert in einem Format, das der ERP-Mock importieren kann
- [x] Eingebaute Fehlerfälle: falsche Summe, unbekannter Lieferant, abweichende IBAN, fehlende Pflichtangabe, Bestellabweichung über der Toleranz, Dublette, fehlende Bestellnummer
- [x] Zu jedem Dokument gibt es eine Ground-Truth-JSON mit den Feldern im Rechnungsschema, dem erwarteten Ergebnis (Dunkelverarbeitung oder Prüffall) und den erwarteten Regelverstößen
- [x] Ein Selbstcheck prüft jedes Dokument: Die Summen sind konsistent (außer bei absichtlichen Summenfehlern), und die erwarteten Verstöße passen zu den eingebauten Fehlern
- [x] Gleicher Seed erzeugt dieselbe Ground Truth und dieselben Stammdaten

## 05: Scans, Datensatz und ZUGFeRD-Realitätscheck

**What to build:** Der Generator erzeugt zusätzlich simulierte Scans und stellt den festgelegten Datensatz aus 600 Dokumenten zusammen, aufgeteilt in Kalibrierungsteil und Testteil. Ein Ladeskript holt 25 gültige ZUGFeRD-Hybrid-PDFs als Realitätscheck und zieht die Ground Truth aus deren eingebettetem XML.

**Blocked by:** 04 (Testdatengenerator für digitale Rechnungen)

**Status:** done

- [x] Augraphy simuliert Scans in zwei Stufen, leicht und stark (Rauschen, Schräglage, Kopierer-Artefakte). Die Ground Truth bleibt dabei unverändert.
- [x] Der Datensatz umfasst 600 Dokumente: 200 Kalibrierungsteil, 400 Testteil, 60 % digital, 40 % Scan, 80 % Rechnung, 8 % Gutschrift, 7 % Mahnung, 5 % Sonstiges, ca. 20 % Fehlerfälle
- [x] Das Ladeskript holt 25 gültige Hybrid-PDFs aus ZUGFeRD/corpus, festgelegt auf einen Commit. Die Dateien werden nicht ins Repo kopiert.
- [x] Vor der Auswahl ist geprüft, dass die Dateien keine echten Firmendaten enthalten. Das Ergebnis der Prüfung ist dokumentiert.
- [x] Die Ground Truth der ZUGFeRD-Dateien wird aus dem eingebetteten CII-XML auf das Rechnungsschema abgebildet
- [x] Eine Datei mit Drittanbieter-Hinweisen nennt alle Apache-2.0- und CC-BY-Quellen

## 06: Fachliche Prüfregeln und Stammdatenabgleich

**What to build:** Der ERP-Mock stellt die Stammdaten aus dem Generator bereit, und der Kern gleicht jeden Vorgang dagegen ab. Fachliche Verstöße machen den Vorgang zum Prüffall, mit verständlichem Grund am betroffenen Feld. Dazu gehören ein unbekannter Lieferant, eine abweichende USt-IdNr. oder IBAN, eine Bestellabweichung, eine fehlende Bestellnummer und eine Dublette. Die Gründe stehen in der Vorgangsliste.

**Blocked by:** 03 (Durchstich: Upload bis Buchung), 04 (Testdatengenerator für digitale Rechnungen)

**Status:** done

- [x] Der ERP-Mock importiert die Stammdaten des Generators und bietet Lieferanten- und Bestellabfragen an
- [x] Jede Regel hat eine Kennung, die Art „fachlich“, die betroffenen Felder und einen Meldungstext
- [x] Geprüft werden: Lieferant bekannt, USt-IdNr. stimmt, IBAN stimmt (bei Abweichung zusätzlich Kennzeichen Betrugsverdacht), Bestellung existiert und gehört zum Lieferanten, Betragsabweichung höchstens 2 % oder 5 € (der kleinere Wert zählt), Bestellnummer vorhanden, keine Dublette aus Lieferant plus Rechnungsnummer
- [x] Ist dieselbe Rechnung unter einem anderen Key schon gebucht, antwortet der ERP-Mock mit 409. Der Kern macht daraus einen Prüffall.
- [x] Das System lehnt nie selbst ab
- [x] Integrationstests an Teststelle 1 prüfen jede Regel in beide Richtungen, also mit Verstoß und ohne

## 07: Auslesebedingte Prüfregeln

**What to build:** Der Kern prüft jeden Vorgang auf Verstöße, die vermutlich durch falsches Auslesen entstehen: Summen, Steuersätze, gesetzliche Pflichtangaben, Formate und Datumsplausibilität. Ein Verstoß macht den Vorgang zum Prüffall, mit Grund am betroffenen Feld. Die Eskalation an das große Modell folgt erst in Ticket 11.

**Blocked by:** 03 (Durchstich: Upload bis Buchung)

**Status:** done

- [x] Jede Regel hat eine Kennung, die Art „auslesebedingt“, die betroffenen Felder und einen Meldungstext
- [x] Summen: Positionen ergeben Netto, Netto plus Steuer ergibt Brutto, Steuer entspricht Netto × Satz, jeweils mit Toleranz ±0,02 €
- [x] Zulässige Steuersätze: DE 19/7/0 %, AT 20/13/10/0 %
- [x] Pflichtangaben nach DE § 14 UStG und AT § 11 UStG. Kleinbetragsrechnungen (DE bis 250 €, AT bis 400 €) werden mit dem verkürzten Katalog geprüft. In AT ist über 10.000 € brutto die Empfänger-UID Pflicht; im vollen Katalog verlangt AT die UID des Lieferanten (Steuernummer genügt nicht).
- [x] Formatprüfung: IBAN-Prüfziffer, Aufbau der USt-IdNr., lesbares Datum
- [x] Datumsplausibilität: nicht in der Zukunft, nicht älter als 12 Monate
- [x] Integrationstests an Teststelle 1 prüfen jede Regel in beide Richtungen

## 08: Dokumenttypen Mahnung, Sonstiges, Gutschrift

**What to build:** Der Kern behandelt die klassifizierten Dokumenttypen jeweils passend. Mahnungen werden nie gebucht, sondern ein Prüffall mit dem Hinweis, ob die gemahnte Rechnung schon gebucht ist. „Sonstiges“ wird ein Prüffall mit dem Vermerk „kein Rechnungsdokument“. Gutschriften laufen wie Rechnungen bis zur Buchung.

**Blocked by:** 06 (Fachliche Prüfregeln und Stammdatenabgleich)

**Status:** done

- [x] Eine Mahnung wird immer ein Prüffall. Der Grund nennt, ob Lieferant plus Rechnungsnummer der gemahnten Rechnung bereits gebucht ist.
- [x] Ein Dokument vom Typ Sonstiges wird ein Prüffall mit dem Vermerk „kein Rechnungsdokument“
- [x] Eine Gutschrift wird geprüft und gebucht. Der ERP-Mock unterscheidet bei der Buchung zwischen Rechnung und Gutschrift.
- [x] Integrationstests an Teststelle 1 decken alle vier Dokumenttypen ab

## 09: ERP-Ausfälle simulieren und Buchung wiederholen

**What to build:** Der ERP-Mock kann per Einstellung zufällige Fehler und Verzögerungen erzeugen. Der Kern wiederholt fehlgeschlagene Buchungen über Hangfire, und die Idempotenz stellt sicher, dass trotzdem jede Rechnung genau einmal gebucht wird. So lassen sich Wiederholungen und Idempotenz in der Demo sichtbar vorführen.

**Blocked by:** 03 (Durchstich: Upload bis Buchung)

**Status:** done

- [x] Fehlerquote (5xx) und Verzögerung des ERP-Mocks sind einstellbar, auch der Fall „gebucht, aber Antwort verloren“
- [x] Hangfire wiederholt den Buchungsschritt. Bleibt er dauerhaft erfolglos, geht der Vorgang in `Fehlgeschlagen` und lässt sich im Hangfire-Dashboard erneut anstoßen.
- [x] Ein Integrationstest an Teststelle 1 zeigt: Auch bei erzwungenen Fehlern und verlorenen Antworten entsteht pro Vorgang genau eine Buchung

## 10: OCR-Pfad und Pipeline-Wahl

**What to build:** Der Python-Dienst kann Dokumente zusätzlich über OCR und Layout-Analyse auslesen. Docling erzeugt Markdown für das Modell, und zu jedem Feld werden die Koordinaten seiner Fundstelle auf der Seite zurückgegeben. Im Kern wählt eine Einstellung die Pipeline: `ocr`, `vision` oder `auto`. Bei `auto` nimmt ein Dokument mit Textschicht den OCR-Pfad, ein Scan den Vision-Pfad.

**Blocked by:** 03 (Durchstich: Upload bis Buchung)

**Status:** done; Vision-Pfad und Pipeline-Wahl entfernt mit 23 (ADR 0003), der OCR-Pfad ist der einzige Weg

- [x] Docling (Version festgelegt) mit Tabellenstruktur in TableFormer `ACCURATE` und Tesseract CLI `deu` aus `tessdata_best`. Das Layout-Modell läuft auf CUDA.
- [x] Bei digitalen PDFs wird die Textschicht genutzt, nur Scans und Bildbereiche gehen in die OCR
- [x] Das Modell bekommt Docling-Markdown, mit demselben Prompt und demselben Schema wie im Vision-Pfad
- [x] Die Antwort enthält zu den Feldern die Koordinaten aus dem DoclingDocument, soweit zuordenbar
- [x] Der Kern wählt die Pipeline per Einstellung, Voreinstellung ist `auto`. Die genutzte Pipeline wird am Vorgang gespeichert.
- [x] Tests an Teststelle 2 lassen Docling echt auf einigen festen Generator-Dokumenten laufen, mit einer Attrappe der Modell-API

## 11: Confidence und Eskalation

**What to build:** Sichere Vorgänge laufen ohne Zutun eines Menschen bis zur Buchung (Dunkelverarbeitung). Unsichere oder auslesebedingt auffällige Vorgänge liest das große Modell ein zweites Mal aus (Eskalation). Fachliche Verstöße werden sofort zum Prüffall. Die Confidence setzt sich zusammen aus der Modell-Wahrscheinlichkeit, der Formatprüfung und dem Regelergebnis. Welche Signalquelle gilt, legt das Ergebnis des Spikes fest.

**Blocked by:** 01 (Spike: Logprobs), 06 (Fachliche Prüfregeln und Stammdatenabgleich), 07 (Auslesebedingte Prüfregeln)

**Status:** ersetzt durch 25 (Bildabgleich statt Confidence und Eskalation, ADR 0003)

- [x] Die Feld-Confidence ist die Modell-Wahrscheinlichkeit. Scheitert die Formatprüfung, wird sie auf 0 gesetzt. Felder, die von einer verletzten Regel betroffen sind, werden markiert.
- [x] Die Vorgangs-Confidence ist der kleinste Wert unter den kritischen Feldern
- [x] Routing: über dem Schwellwert und ohne Verstoß folgt Dunkelverarbeitung. Bei fachlichem Verstoß folgt sofort ein Prüffall. Bei Unsicherheit oder auslesebedingtem Verstoß folgt die Eskalation, danach erneute Prüfung. Ist der Vorgang dann noch unsicher, wird er ein Prüffall.
- [x] Der Kern ruft den Extraktionsdienst für die Eskalation mit dem großen Modell auf. Die Ergebnisse beider Modelle werden am Vorgang gespeichert.
- [x] Die Schwellwerte stehen pro Modell in der Konfiguration
- [x] Die Fallback-Stufe aus Ticket 01 ist umgesetzt. Ist es die Übereinstimmung beider Modelle, laufen alle Dokumente durch beide.
- [x] Fast-Path-Vorgänge bekommen Confidence 1 (verschoben nach Ticket 14, den Fast-Path gibt es erst dort)
- [x] Bei einer Mahnung ist der Hinweis „gemahnte Rechnung gebucht/nicht gebucht“ nur so gut wie die ausgelesene Rechnungsnummer. Ist die Confidence von Lieferant oder Rechnungsnummer unsicher, wird vor dem Hinweis eskaliert.
- [x] Integrationstests an Teststelle 1 decken Dunkelverarbeitung, Eskalation mit Erfolg, Eskalation ohne Erfolg und fachlichen Verstoß ohne Eskalation ab

## 12: Prüfoberfläche: Liste, Detail, Freigeben, Ablehnen

**What to build:** Der Sachbearbeiter sieht in Blazor alle offenen Prüffälle mit ihrem Grund. Er öffnet einen Prüffall und sieht links das Original, rechts die ausgelesenen Kopfdaten und Positionen, mit rot markierten Regelverstößen. Er gibt den Prüffall frei, dann wird gebucht, oder lehnt ihn mit Begründung ab. Zu jedem Vorgang lässt sich der Audit-Trail ansehen.

**Blocked by:** 06 (Fachliche Prüfregeln und Stammdatenabgleich), 07 (Auslesebedingte Prüfregeln)

**Status:** done

- [x] Die Liste der offenen Prüffälle zeigt Grund und Eingangszeit, die ältesten zuerst
- [x] Die Detailansicht zeigt das Original (PDF oder Bild) neben einem Formular mit Kopfdaten und Positionstabelle
- [x] Regelverstöße sind rot am betroffenen Feld markiert, mit Meldungstext
- [x] Bei Betrugsverdacht erscheint ein auffälliger Warnbanner
- [x] „Freigeben“ führt zur Buchung, „Ablehnen“ verlangt eine Begründung
- [x] Mahnung und Sonstiges lassen sich nicht freigeben, nur ablehnen bzw. erledigen. Der ERP-Mock lehnt ihre Buchung ab (400), ein freigegebener Vorgang bliebe sonst hängen.
- [x] Freigeben und Ablehnen laufen über die Vorgangs-Schnittstelle und sind an Teststelle 1 getestet
- [x] Eine Ansicht zeigt den Audit-Trail eines Vorgangs mit allen Ereignissen
- [x] Kein Login

## 13: Prüfoberfläche: Korrigieren und Markieren

**What to build:** Der Sachbearbeiter korrigiert Felder und Positionen eines Prüffalls. Vor der Freigabe laufen die Prüfregeln erneut, und er sieht, ob seine Korrektur die Probleme behebt. Unsichere Felder sind gelb markiert. Fokussiert er ein Feld, wird dessen Fundstelle im Original hervorgehoben (im OCR-Pfad). Die Bearbeitungszeit jedes Prüffalls wird gemessen.

**Blocked by:** 10 (OCR-Pfad und Pipeline-Wahl), 11 (Confidence und Eskalation), 12 (Prüfoberfläche: Liste, Detail, Freigeben, Ablehnen)

**Status:** done

- [x] Kopfdaten und Positionen lassen sich bearbeiten, Positionen auch hinzufügen und entfernen
- [x] „Korrigieren und freigeben“ lässt die Regeln erneut laufen. Bleiben Verstöße, sieht der Sachbearbeiter sie vor der endgültigen Freigabe.
- [x] Felder unter dem Schwellwert sind gelb markiert
- [x] Bei Fokus auf ein Feld wird seine Fundstelle im Original hervorgehoben, sofern Koordinaten vorliegen
- [x] Die Bearbeitungszeit vom Öffnen bis zum Abschluss wird als Vorgangsereignis gespeichert
- [x] Die Korrektur, also ursprüngliche und korrigierte Werte, ist am Vorgang gespeichert
- [x] Korrigieren mit erneuter Regelprüfung ist an Teststelle 1 getestet

## 14: Fast-Path XRechnung und ZUGFeRD

**What to build:** XRechnungen (UBL und CII) und ZUGFeRD/Factur-X-PDFs werden ohne Modell erkannt und direkt aus dem XML ausgelesen. Sie durchlaufen danach dieselben Prüfregeln wie alle anderen Rechnungen. Ungültiges XML und unbekannte Versionen werden ein Prüffall, nicht verworfen.

**Blocked by:** 03 (Durchstich: Upload bis Buchung), 07 (Auslesebedingte Prüfregeln)

**Status:** done

- [x] XML-Dateien werden an Wurzelelement und Namespace erkannt (UBL Invoice/CreditNote, CII). Das Profil wird über `CustomizationID` bzw. `GuidelineSpecifiedDocumentContextParameter/ID` per Präfix bestimmt.
- [x] Bei PDFs werden die eingebetteten Dateien `factur-x.xml`, `zugferd-invoice.xml`, `ZUGFeRD-invoice.xml` und `xrechnung.xml` mit PdfPig gefunden
- [x] Ein eigenes XPath-Mapping bildet CII und UBL auf das Rechnungsschema ab
- [x] Geprüft wird gegen das XML-Schema (XSD). Ungültiges XML oder eine unbekannte Version führt zum Prüffall.
- [x] Rechnungen ohne Positionen (nur Summen je Steuersatz) werden akzeptiert, die Positionsregeln entfallen dann
- [x] Fast-Path-Vorgänge sind als solche gekennzeichnet und überspringen den Python-Dienst
- [x] Fast-Path-Vorgänge haben Confidence 1 (aus Ticket 11): keine Eskalation, aber dieselben Regeln
- [x] Integrationstests an Teststelle 1 laufen mit Dateien aus der KoSIT-Testsuite und aus ZUGFeRD/corpus, auch mit absichtlich fehlerhaften
- [x] Die BMF-Originale (Schreiben vom 15.10.2025 und 15.10.2026) sind gegengelesen. Abweichungen zur SPEC sind dort nachgetragen.

## 15: Fast-Path ebInterface, Teilprofile und XML-Ansicht

**What to build:** Österreichische ebInterface-Rechnungen laufen ebenfalls über den Fast-Path. Bei den ZUGFeRD-Profilen MINIMUM und BASIC WL übernimmt der Fast-Path nur die Kopfdaten, die Positionen kommen über den normalen Auslesepfad. Reine XML-Rechnungen kann der Sachbearbeiter in der Prüfoberfläche lesbar ansehen.

**Blocked by:** 12 (Prüfoberfläche: Liste, Detail, Freigeben, Ablehnen), 14 (Fast-Path XRechnung und ZUGFeRD)

**Status:** done

- [x] ebInterface 6.x wird am Namespace erkannt und auf das Rechnungsschema abgebildet
- [x] Bei MINIMUM und BASIC WL werden die Kopfdaten aus dem XML übernommen, die Positionen liest der Extraktionsdienst aus
- [x] Reine XML-Rechnungen werden in der Detailansicht aus den gemappten Feldern dargestellt
- [x] Integrationstests an Teststelle 1 decken ebInterface und beide Teilprofile ab

## 16: Evaluationslauf und Kennzahlen

**What to build:** Der Entwickler spielt einen Datensatz mit Ground Truth als Evaluationslauf per Batch-Import ein. Das System verarbeitet alle Dokumente, vergleicht die Ergebnisse mit der Ground Truth und berechnet daraus die Kennzahlen. Pro Lauf sind Konfiguration und Ergebnisse gespeichert, sodass sich Läufe vergleichen lassen.

**Blocked by:** 04 (Testdatengenerator für digitale Rechnungen), 11 (Confidence und Eskalation)

**Status:** done

- [x] Der Batch-Import aus einem Ordner ist über Oberfläche oder Endpunkt auslösbar und kann als Evaluationslauf mit Ground Truth markiert werden
- [x] Ein Lauf speichert Pipeline, Modelle samt Digest, Schwellwerte und Versionen
- [x] Vor dem Vergleich werden die Werte vereinheitlicht: Beträge als Dezimalzahl, Datum im ISO-Format, IBAN ohne Leerzeichen, Texte ohne Unterschied in Groß- und Kleinschreibung und Leerzeichen
- [x] Precision und Recall werden pro Feld berechnet, Positionen nach Reihenfolge zugeordnet und getrennt ausgewiesen
- [x] Automatisierungsquote, Verteilung auf Dunkelverarbeitung, Eskalation und Prüffall sowie Fehlerquote nachher (gebuchte Vorgänge mit mindestens einem falschen Feld, zusätzlich pro Feld)
- [x] Erwartetes und tatsächliches Ergebnis (Dunkelverarbeitung oder Prüffall, Regelverstöße) werden pro Dokument verglichen. Die Kennungen `mahnung`, `kein_rechnungsdokument`, `unsicher` und `e_rechnung_ungueltig` des Kerns stehen nicht in der Ground Truth und bleiben beim Vergleich der Verstöße außen vor.
- [x] Laufzeit, Tokens und GPU-Sekunden werden pro Vorgang gespeichert, Modell-Ladezeiten separat
- [x] Eine einfache Ansicht listet die Läufe und vergleicht zwei Läufe

## 18: Lernschleife: Korrekturen und Few-Shot

**What to build:** Korrekturen des Sachbearbeiters werden auf zwei Wegen genutzt. Sie bilden ein Korrektur-Testset mit eigener Ground Truth. Außerdem gehen bei der nächsten Rechnung desselben Lieferanten bis zu zwei korrigierte Beispiele als Few-Shot an den Extraktionsdienst, damit derselbe Fehler nicht wieder passiert. Der Python-Dienst bleibt dabei zustandslos: Die Beispiele wählt der Kern aus.

**Blocked by:** 13 (Prüfoberfläche: Korrigieren und Markieren)

**Status:** done; Few-Shot entfernt mit 23 (ADR 0003), Speichern der Korrekturen und Korrektur-Testset bleiben

- [x] Jede Korrektur ist mit Vorgang, Lieferant, ursprünglichen und korrigierten Werten, Pipeline und Modell abfragbar
- [x] Korrigierte Vorgänge lassen sich als Korrektur-Testset in einem Evaluationslauf verwenden. Die korrigierten Werte gelten dort als Ground Truth.
- [x] Vor jeder Extraktion wählt der Kern bis zu 2 Korrekturen desselben Lieferanten aus, die jüngsten zuerst, und schickt sie mit
- [x] Ist der Lieferant vor dem ersten Auslesen unbekannt, wird ohne Beispiele ausgelesen
- [x] Bei `Extraktion:Pipeline=auto` entscheidet erst der Dienst über OCR oder Vision: Beispiele gehen als Text (Docling-Markdown) oder Bild passend zur Pipeline, in der das Dokument gelesen wird (etwa beide Formen mitschicken und den Dienst wählen lassen)
- [x] Die Few-Shot-Auswahl ist an Teststelle 1 getestet, sichtbar an den Anfragen an die Attrappe des Extraktionsdienstes

## 19: Dashboard: Vorher-Nachher

**What to build:** Eine Blazor-Seite für das Demo-Publikum stellt die Ausgangslage aus Studien den gemessenen Werten nach der Automatisierung gegenüber: Durchlaufzeit, Kosten pro Vorgang, Fehlerquote und Automatisierungsquote. Jeder Vorher-Wert nennt seine Quelle, und für die Annahmen sind Spannen sichtbar.

**Blocked by:** 13 (Prüfoberfläche: Korrigieren und Markieren), 16 (Evaluationslauf und Kennzahlen)

**Status:** done

- [x] Vorher-Nachher-Kacheln für Durchlaufzeit, Kosten pro Vorgang, Fehlerquote und Automatisierungsquote, auf Grundlage eines wählbaren Evaluationslaufs
- [x] Die Ausgangslage zeigt die Werte aus der SPEC (Abschnitt „Ausgangslage“) mit Quelle. US-Werte sind als „US-Benchmark“ gekennzeichnet.
- [x] Durchlaufzeit nachher: bei Dunkelverarbeitung gemessen, bei Prüffällen 1 Arbeitstag Liegezeit (als Annahme gekennzeichnet) plus die gemessene Bearbeitungszeit
- [x] Kosten nachher bestehen aus drei Teilen. Personalkosten: Anteil der Prüffälle × mittlere gemessene Prüfminuten × 45 €/h. Rechenkosten: GPU-Sekunden × 450 W × 0,30 €/kWh. Dazu eine hochgerechnete Cloud-Vergleichsspalte (Tokens × Listenpreis).
- [x] Spannen für Stundensatz, Prüfminuten und Liegezeit werden angezeigt
- [x] Verteilung auf Dunkelverarbeitung, Eskalation und Prüffall, Precision und Recall pro Feld, Anteil Fast-Path
- [x] Die Prüfminuten beruhen auf rund 30 selbst bearbeiteten Prüffällen. Das ist in der Oberfläche vermerkt.

## 20: Pipeline-Vergleich

**What to build:** Evaluationsläufe vergleichen die beiden Pipelines (OCR+LLM und Vision) über digitale Dokumente und Scans, jeweils mit kleinem und großem Modell. Die ZUGFeRD-Dateien dienen dabei als Realitätscheck. Das Dashboard zeigt in einem eigenen Abschnitt, welcher Ansatz wann besser ist. Das Ergebnis entscheidet, ob die Voreinstellung `auto` bleibt.

**Blocked by:** 05 (Scans, Datensatz und ZUGFeRD-Realitätscheck), 10 (OCR-Pfad und Pipeline-Wahl), 19 (Dashboard: Vorher-Nachher)

**Status:** ersetzt durch 27 (es gibt nur noch einen Weg, ADR 0003)

- [ ] Läufe über den Testteil für jede Kombination aus Pipeline (`ocr` oder `vision`), Dokumentform (digital oder Scan) und Modell (klein oder groß)
- [ ] Der ZUGFeRD-Realitätscheck läuft über beide Pipelines und beide Modelle. Das eingebettete XML wird dabei ignoriert, die Dateien werden wie normale PDFs ausgelesen.
- [x] Der Dashboard-Abschnitt zeigt pro Kombination Precision und Recall der Felder, Laufzeit und Automatisierungsquote
- [ ] Die Entscheidung über die Voreinstellung der Pipeline ist mit Begründung in der SPEC nachgetragen
- [ ] Optional: dasselbe mit der Modellfamilie Gemma 4 (`gemma4:e4b → gemma4:26b`)

## 21: Lerneffekt messen

**What to build:** Das Dashboard zeigt, wie sich die Genauigkeit für einen Lieferanten vor und nach seiner ersten Korrektur verändert. Damit ist belegt, dass die Lernschleife wirkt.

**Blocked by:** 18 (Lernschleife: Korrekturen und Few-Shot), 19 (Dashboard: Vorher-Nachher)

**Status:** ersetzt; entfernt mit 23 (keine Lernschleife mehr, ADR 0003)

- [x] Precision und Recall werden pro Lieferant getrennt berechnet: für Rechnungen vor und nach seiner ersten Korrektur
- [x] Ein reproduzierbares Vorgehen (Skript oder Evaluationsmodus) erzeugt den Effekt: Lieferanten mit absichtlich schwierigem Layout, einige Korrekturen, danach weitere Rechnungen derselben Lieferanten
- [x] Ein eigener Dashboard-Abschnitt zeigt den Effekt pro Lieferant und gesamt

## 22: Spike Prüfmodell (DeepSeek-OCR)

**What to build:** Klären, ob DeepSeek-OCR über Ollama den Bildabgleich leisten kann: einen vorgegebenen Wert im Seitenbild finden (Rechteck) und abschreiben, was an der Stelle steht. Gemessen auf rund 10 Dokumenten des Kalibrierungsteils (digital, Scan leicht, Scan stark) mit den richtigen Werten der kritischen Felder aus der Ground Truth und mit absichtlich verfälschten Werten (eine Ziffer geändert; UID des Empfängers statt des Lieferanten; Betrag mit vertauschten Ziffern). Ergebnis als `docs/spike-pruefmodell.md`.

**Blocked by:** None - can start immediately

**Status:** done

- [x] DeepSeek-OCR ist in Ollama installiert, Tag und Digest stehen in der SPEC
- [x] Geklärt: Funktioniert Grounding (Wert suchen, Rechteck zurück) über die OpenAI-kompatible API von Ollama? Welches Prompt-Format, welches Antwortformat, welche Koordinaten?
- [x] Geklärt: Wie kommt der abgeschriebene Text zustande (Ausschnitt erneut lesen lassen, OCR der ganzen Seite mit Rechtecken, beides)? Ein Aufruf je Feld oder je Seite?
- [x] Gemessen: richtige Werte gefunden und richtig abgeschrieben; verfälschte Werte nicht bestätigt (nach der Vergleichsregel der SPEC); Laufzeit je Rechnung; Grafikspeicher neben `qwen3.6:27b`, ohne Umladen
- [x] Entscheidung mit Begründung: DeepSeek-OCR wird Prüfmodell, oder Ausweichen (GutenOCR, Florence-2 im Python-Dienst) – Letzteres nur nach Rücksprache

Ergebnis: [docs/spike-pruefmodell.md](spike-pruefmodell.md). DeepSeek-OCR wird Prüfmodell, schreibt aber die Seite in Streifen ab, statt vorgegebene Werte zu suchen.

## 23: Ein Auslese-Weg: Docling-Text und ein Modell

**What to build:** Alle PDFs und Scans nehmen denselben Weg: Docling (Textschicht oder Tesseract-OCR) → `qwen3.6:27b` liest aus. Entfernt wird alles, was ADR 0003 ersetzt: Vision-Pfad und `auto`-Auswahl, kleines und großes Modell mit Eskalation, Schwellwerte und Kalibrierung, Few-Shot-Beispiele und die Lerneffekt-Messung. Bis Ticket 25 den Bildabgleich bringt, entscheiden nur die Prüfregeln (Vorgänge ohne Verstoß werden gebucht).

**Blocked by:** None - can start immediately

**Status:** done

- [x] Eine Einstellung `Extraktion:Modell` statt `KleinesModell`, `GrossesModell`, `Pipeline` und `Schwellwerte`; Evaluationslauf mit Override `modell`
- [x] Extraktionsdienst: `/auslesen` ohne Pipeline-Wahl und ohne Beispiele; Scans laufen über Docling-OCR (Teststelle 2 mit einem gescannten Generator-Dokument)
- [x] Kern: kein Eskalationsschritt, keine Confidence-Entscheidung, keine Few-Shot-Auswahl; Modell-Wahrscheinlichkeiten bleiben gespeichert
- [x] Kalibrierung entfernt: Endpunkt `/api/laeufe/{id}/kalibrierung`, Code, Tests, Anzeige in `/laeufe`
- [x] Lerneffekt entfernt: Kennzahl, Dashboard-Abschnitt, Generator-Option `--lerneffekt`, Vorlage `schwierig`, Skript `lerneffekt`
- [x] Pipeline-Vergleich aus dem Dashboard entfernt
- [x] Die Evaluationsläufe der verworfenen Kalibrierung sind aus der Datenbank gelöscht
- [x] README beschreibt den neuen Weg; alle Tests grün

## 24: Bildabgleich im Extraktionsdienst

**What to build:** Neuer Endpunkt `POST /abschreiben`: Dokument und Prüfmodell rein; je Seite fünf überlappende Streifen (Seite, oben, unten, abgeschriebener Text) raus, dazu Modell, Digest, Laufzeit und GPU-Sekunden. Das Prüfmodell wird so angesprochen, wie der Spike (22) es festgelegt hat: native Ollama-API `/api/generate`, `Free OCR.`, höchstens 800 Tokens je Streifen, `temperature: 0`. Der Dienst kennt die ausgelesenen Werte nicht und entscheidet nicht, ob ein Feld bestätigt ist.

**Blocked by:** 22 (Spike Prüfmodell)

**Status:** done

- [x] `/abschreiben` mit Pydantic-Modell für die Antwort
- [x] Seiten mit 150 dpi wie `/seitenbilder`, fünf Streifen je Seite (30 % Höhe, versetzt um 17,5 %)
- [x] Teststelle 2 mit Attrappe der Ollama-API: Streifen und Text je Seite, mehrseitiges Dokument, Fehlerverhalten (Modell nicht erreichbar, unlesbare Antwort)
- [x] Laufzeit und GPU-Sekunden in der Antwort

## 25: Bildabgleich und Routing im Kern

**What to build:** Nach dem Auslesen laufen die Prüfregeln; bei einem Verstoß wird der Vorgang sofort Prüffall, ohne Bildabgleich. Sonst lässt der Kern das Dokument über `/abschreiben` abschreiben (nicht bei Mahnung und Sonstiges, nicht im Fast-Path) und entscheidet je vorhandenem kritischem Feld nach der Vergleichsregel der SPEC, ob es bestätigt ist. Gebucht wird nur mit allen vorhandenen kritischen Feldern bestätigt; sonst Prüffall mit dem auslesebedingten Verstoß `nicht_im_bild_bestaetigt` je unbestätigtem Feld.

**Blocked by:** 23 (Ein Auslese-Weg), 24 (Bildabgleich im Extraktionsdienst)

**Status:** done

- [x] Einstellung `Extraktion:Pruefmodell`; Evaluationslauf mit Override `pruefmodell`; Lauf speichert beide Modelle mit Digest
- [x] Ereignis „Abgeglichen“ mit Wert, abgeschriebener Zeile, Fundstelle (Seite, Streifen) und Ergebnis je Feld, dazu der abgeschriebene Text
- [x] Schreibweisen der Werte und Vergleichsregel: Schreibweise als zusammenhängende Zeichenfolge an Wortgrenzen, ohne Leerraum, ohne Unterschied in Groß- und Kleinschreibung
- [x] Teststelle 1 (Attrappe für `/abschreiben`): alle bestätigt → gebucht; ein Wert fehlt im Text → Prüffall; anders geschrieben (andere Ziffer, Teil einer längeren Zahl) → Prüffall; Betrag und Datum in deutscher Schreibweise bestätigt; Verstoß → Prüffall ohne Anfrage an `/abschreiben`; Mahnung und Fast-Path ohne Abgleich
- [x] Nach einer Korrektur laufen nur die Prüfregeln erneut, kein Bildabgleich
- [x] Fehlschlag des Abgleichs (Dienst nicht erreichbar) wird wie andere Schritte von Hangfire wiederholt

## 26: Prüfoberfläche, Kennzahlen und Dashboard zum Bildabgleich

**What to build:** Die Prüfoberfläche markiert im Bild nicht bestätigte Felder gelb, mit dem Hinweis, dass der Wert im abgeschriebenen Text des Prüfmodells nicht vorkommt. Der Evaluationslauf weist je kritischem Feld erkannte, übersehene und fälschlich gemeldete Lesefehler aus (Erkennungsrate, Fehlalarmquote) und alle Kennzahlen getrennt nach Dokumentform. Das Dashboard zeigt Verteilung (Dunkelverarbeitung, Prüffall), Bildabgleich und die Aufteilung nach Dokumentform.

**Blocked by:** 25 (Bildabgleich und Routing im Kern)

**Status:** done

- [x] Prüfoberfläche: gelbe Markierung der unbestätigten Felder mit Hinweis
- [x] Kennzahlen: erkannt, übersehen, Fehlalarm je kritischem Feld (nur Vorgänge mit Bildabgleich); Lesefehler, die die Prüfregeln abgefangen haben; Erkennungsrate, Fehlalarmquote; Anteil falscher Felder in der Dunkelverarbeitung
- [x] Kennzahlen nach Dokumentform (digital, Scan leicht, Scan stark)
- [x] Seiten `/laeufe` und Dashboard angepasst (Formular ohne Pipeline/Eskalation, Spalten für den Bildabgleich)
- [x] Teststelle 1 für die neuen Kennzahlen

## 27: Messung mit Bildabgleich

**What to build:** Der neue Weg wird gemessen: ein Lauf über eine Stichprobe des Testteils (rund 80 Dokumente, digital und Scans) und der ZUGFeRD-Realitätscheck mit `fastPath: false`. Ziel: höchstens 1 % falsche Felder in der Dunkelverarbeitung. Das Ergebnis wird dokumentiert, auch wenn das Ziel verfehlt wird. Danach misst der Entwickler die Prüfminuten an rund 30 selbst bearbeiteten Prüffällen.

**Blocked by:** 26 (Prüfoberfläche, Kennzahlen und Dashboard zum Bildabgleich)

**Status:** erledigt (20.12.2026)

- [x] Lauf über den Testteil: Automatisierungsquote, falsche Felder in der Dunkelverarbeitung, Erkennungsrate und Fehlalarmquote des Bildabgleichs, Laufzeit, je Dokumentform
- [x] ZUGFeRD-Realitätscheck mit `fastPath: false`
- [x] Ergebnis mit Bewertung in diesem Ticket und im README; Abweichungen vom Ziel begründet
- [x] Prüfminuten aus rund 30 Prüffällen im Dashboard hinterlegt

### Ergebnis (18.12.2026)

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

### Prüfminuten (20.12.2026)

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

## 28: Erkennungsrate des Bildabgleichs belegen

**What to build:** Ein Versuch, der zeigt, ob der Bildabgleich einen echten Lesefehler bei Rechnungsnummer oder Rechnungsdatum erkennt. Für diese beiden kritischen Felder ist er die einzige Absicherung. Die übrigen kritischen Felder sichern die Prüfregeln ab:

- Lieferantenname, USt-IdNr. und IBAN: Vergleich mit den Stammdaten
- Bestellnummer: Abgleich mit dem ERP
- Beträge: Summenregel und Abgleich mit der Bestellung

**Warum:** In der Messung (Ticket 27) kam nie ein Lesefehler eines kritischen Felds bis zum Bildabgleich: Die Prüfregeln haben alle abgefangen. Der Bildabgleich hat 349 Felder bestätigt und keinen Fehlalarm gemeldet. Ob er einen Fehler findet, ist aber unbewiesen. Bei den beiden ungesicherten Feldern hätte ein Fehler diese Folgen:

- **Rechnungsnummer** (wird nur bei der Dublettenprüfung verwendet): Liest das Modell RE-0147 als RE-0174, verstößt das gegen keine Regel. Die Rechnung wird mit falscher Nummer gebucht. Kommt dieselbe Rechnung später noch einmal und wird diesmal richtig gelesen, erkennt die Dublettenprüfung sie nicht, und sie wird doppelt bezahlt.
- **Rechnungsdatum** (geprüft werden nur Format und Plausibilität): Ein falsches, aber plausibles Datum wie der 08.12. statt dem 03.12. fällt nicht auf. Die Folge ist eine falsche Fälligkeit oder Skontofrist. Rutscht das Datum in einen anderen Monat, landet die Rechnung im falschen Zeitraum der Umsatzsteuervoranmeldung.

**Blocked by:** keines

**Status:** erledigt (19.12.2026)

- [x] Statt neu auszulesen: die 35 Vorgänge der Dunkelverarbeitung aus dem Messlauf `01a289cc-cb90-7256-9a5f-698ef057f3b5` (28 digital, 4 Scan leicht, 3 Scan stark) mit der gespeicherten Abschrift des Prüfmodells.
- [x] Je Vorgang Rechnungsnummer und Rechnungsdatum verfälscht und den Bildabgleich des Kerns erneut über die Abschrift laufen lassen (Skript `spike/bildabgleich_erkennung.cs`, nach der Messung gelöscht; in der Historie unter Commit `b512a87`).
- [x] Kontrolle ohne Verfälschung: kein Fehlalarm.
- [x] Ergebnis in diesem Ticket und im README.

### Ergebnis (19.12.2026)

| Verfälschung | erkannt |
|---|---|
| Rechnungsnummer: zwei Ziffern vertauscht | 35 von 35 |
| Rechnungsnummer: eine Ziffer falsch | 35 von 35 |
| Rechnungsdatum: 1 Tag später | 35 von 35 |
| Rechnungsdatum: 5 Tage früher | 33 von 35 |
| Rechnungsdatum: Tag und Monat vertauscht | 13 von 13 (nur wo möglich) |
| **Zusammen** | **171 von 173 (98,8 %)**, kein Fehlalarm |

**Übersehen:** doc-0381 (12.12. → 07.12.) und doc-0411 (13.11. → 08.11.). In beiden Fällen steht das falsche
Datum als Leistungsdatum auf derselben Rechnung. Der Bildabgleich prüft nur, *ob* ein Wert im Dokument steht, nicht *wo*.
Ein Lesefehler fällt also nur durch, wenn das Modell das Rechnungsdatum mit einem anderen Datum derselben Rechnung
verwechselt. In der Messung (Ticket 27) ist das nicht vorgekommen. Die Rechnungsnummer hat dieses Problem kaum, weil andere Nummern auf der Rechnung
anders aussehen.

**Bewertung:** Der Bildabgleich erkennt Lesefehler bei Rechnungsnummer und Rechnungsdatum zuverlässig. Eine
Gegenmaßnahme ist nicht nötig. Falls Verwechslungen mit dem Leistungsdatum im Betrieb auftreten, wäre die nächste
Stufe, die Fundstelle mit der Bezeichnung davor zu vergleichen (etwa „Rechnungsdatum“).

**Einschränkungen:**
- Die Verfälschungen sind künstlich. Echte Lesefehler können anders aussehen.
- Scans sind mit 7 von 35 Vorgängen schwach vertreten.
- Getestet wird der Abgleich gegen eine gespeicherte Abschrift. Liest das Prüfmodell selbst falsch, zeigt das dieser
  Versuch nicht; Ticket 27 zeigt dazu nur, dass es richtige Werte ohne Fehlalarm bestätigt.

**Aufwand:** keine GPU, weil die Abschriften des Messlaufs gespeichert sind.

## 29: Dokumenttyp richtig erkennen

**What to build:** Im Messlauf V5 (Ticket 27) las das Auslesemodell alle 8 Mahnungen und alle 6 Lieferscheine der Stichprobe als Rechnung. Gebucht wurde keines davon, weil andere Prüfregeln anschlugen (fehlendes Leistungsdatum, fehlende Bestellnummer), aber aus dem falschen Grund: Die Regel `mahnung`, die die gemahnte Rechnung im ERP sucht, lief nie. Der Auslese-Prompt soll den Dokumenttyp nach Überschrift und Zweck bestimmen, nicht danach, ob Rechnungsnummer und Betrag vorkommen.

**Blocked by:** 27 (Messung mit Bildabgleich)

**Status:** erledigt (21.12.2026)

- [x] Prompt um einen Absatz zum Dokumenttyp ergänzt (Mahnung, Gutschrift, Sonstiges, Rechnung), in `extraktion/src/extraktion/app.py` („V6“)
- [x] Kalibrierungsteil, alle 200 Dokumente, im Kern
- [x] Testteil, jedes 5. Dokument (dieselben 80 wie in Ticket 27), im Kern
- [x] Rundgang auf den neuen Messlauf umgestellt; der Fall „Mahnung“ zeigt jetzt die Regel `mahnung`

### Ergebnis (21.12.2026)

Kern `3bdfd6c` mit dem Prompt V6 (im Arbeitsstand, mit diesem Ticket committet), `qwen3.6:27b` (`bcbdbd4bcf86…`) und
`deepseek-ocr` (`0e7b018b8a22…`), GPU mit 24 GB.

**Kalibrierungsteil, 200 Dokumente.** Dokumenttyp richtig: Mahnung 13 von 14, Sonstiges 10 von 10, Gutschrift 16 von 16,
Rechnung 157 von 160. Alle vier Fehlgriffe sind „Sonstiges“ und damit Prüffall. Dunkelverarbeitung 89 (44,5 %), falsche
Felder darin 0,45 %, kein kritisches Feld. Eine zweite Prompt-Fassung war nicht nötig.

**Testteil, jedes 5. Dokument (80), gegen V5 auf denselben Dokumenten:**

| | V5 | V6 |
|---|---|---|
| Mahnungen als Rechnung gelesen | 8 von 8 | **0 von 8** |
| Lieferscheine als Rechnung gelesen | 6 von 6 | **0 von 6** |
| Zu vorsichtig: als Sonstiges gelesen | 0 | 4 (2 Mahnungen, 1 Gutschrift, 1 Rechnung), alle Prüffall |
| Dunkelverarbeitung | 35 (43,8 %) | 35 (43,8 %) |
| davon digital / Scan leicht / Scan stark | 28 / 4 / 3 | 28 / 4 / 3 |
| Falsche Felder in der Dunkelverarbeitung | 8 von 1280 (0,62 %) | **7 von 1280 (0,55 %)**, alle nicht kritisch |
| Ergebnis wie erwartet (Ground Truth) | 81,3 % | 81,3 % |
| Bildabgleich: bestätigt / Fehlalarm / erkannt | 349 / 0 / 0 | 349 / 0 / 0 |
| Lesefehler kritischer Felder, von den Regeln abgefangen | 85 | 32 |
| Fehlgeschlagen | 0 | 0 |

**Bewertung.** Kein Dokument, das keine Rechnung ist, wird noch als Rechnung gelesen. Der Preis sind vier Dokumente, die
das Modell zu vorsichtig als „Sonstiges“ einordnet; sie werden Prüffall, gebucht wird dadurch nichts Falsches. Alle
übrigen Kennzahlen bleiben gleich oder werden leicht besser. Dass die Regeln weniger Lesefehler kritischer Felder
abfangen (85 gegen 32), ist nicht untersucht; naheliegend ist, dass die 14 als Rechnung gelesenen Nicht-Rechnungen in V5
viele davon beitrugen.

Laufzeit: Der Testteil brauchte 24 Minuten Wanduhr (22 Minuten Dienstlaufzeit). Der Kalibrierungsteil brauchte für 200
Dokumente knapp 2 Stunden, deutlich langsamer je Dokument; die Ursache ist nicht untersucht.

Die Läufe stehen in der Datenbank: `01a298e9…` (Kalibrierungsteil) und `01a2991e…` (Testteil). Der Rundgang
(`src/Eingangsrechnungen.Demo`) zeigt jetzt den Testteil-Lauf und schreibt zusätzlich das Ergebnis jedes Dokuments
nach `rundgang.json`. Der Versuch aus Ticket 28 lief auf den Vorgängen von V5; seine Zahlen gelten weiter, sind aber
nicht neu gemessen.

### Neu gemessen am 23.12.2026, mit neu erzeugtem Datensatz

Der alte Datensatz enthielt fünf USt-IdNr. echter Firmen. Der Generator schließt vergebene Nummern jetzt aus, deshalb
wurde der Datensatz mit demselben Seed neu erzeugt und der Testteil noch einmal gemessen. Bei 50 der 80 Dokumente sind
Lieferant oder Inhalt anders, Mischung und Fehlerfälle sind gleich. Prompt, Modelle und Prüfregeln sind unverändert,
deshalb liefen Kalibrierungsteil und Vergleich mit V5 nicht noch einmal.

| | 21.12. | 23.12. |
|---|---|---|
| Dunkelverarbeitung | 35 (43,8 %) | **34 (42,5 %)** |
| davon digital / Scan leicht / Scan stark | 28 / 4 / 3 | 28 / 4 / 2 |
| Falsche Felder in der Dunkelverarbeitung | 7 von 1280 (0,55 %) | **6 von 1246 (0,48 %)**, alle nicht kritisch, in 2 Rechnungen |
| Ergebnis wie erwartet (Ground Truth) | 81,3 % | 80,0 % |
| Mahnungen und Lieferscheine als Rechnung gelesen | 0 von 14 | 0 von 14 |
| Zu vorsichtig als Sonstiges gelesen | 4 | 4 |
| Bildabgleich: bestätigt / Fehlalarm / erkannt | 349 / 0 / 0 | 338 / 0 / 0 |
| Lesefehler kritischer Felder, von den Regeln abgefangen | 32 | 44 |
| Verfälschte Nummern und Daten erkannt (Ticket 28) | 171 von 173 | **148 von 150**, kein Fehlalarm |
| Fehlgeschlagen | 0 | 0 |

Drei Dokumente gingen anders aus: doc-0486 und doc-0536 wurden Prüffall statt gebucht, doc-0496 umgekehrt. Die
Unterschiede liegen im Rahmen dessen, was bei 80 Dokumenten Zufall ist. Die eine zu Unrecht gebuchte Rechnung ist wieder
doc-0441, eine Dublette von doc-0432, das nicht in der Stichprobe liegt.

Der Lauf (`01a2a05e…`) brauchte 22 Minuten. Die letzten zwei Dokumente teilten sich die Grafikkarte mit einem anderen
Programm, ihre Durchlaufzeit ist deshalb etwas zu lang. Den Versuch aus Ticket 28 rechnet der Rundgang jetzt bei jedem
Export selbst aus den gespeicherten Abschriften.
