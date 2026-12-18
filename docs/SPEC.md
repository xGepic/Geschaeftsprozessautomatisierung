# Spezifikation: Eingangsrechnungen automatisiert verarbeiten

Status: ready-for-agent
Stand: 2026-12-18
Fachsprache: [GLOSSARY.md](GLOSSARY.md) · Architekturentscheidungen: [docs/adr/](adr/)

## Problem Statement

Eingangsrechnungen werden in vielen Firmen noch von Hand bearbeitet: abtippen, Summen nachrechnen, Lieferant und Bestellung nachschlagen, Unklares klären, buchen. Studien beziffern das auf rund 10 Minuten und etwa 7,50 € Personalkosten pro Rechnung bei 8 Tagen Durchlaufzeit. Etwa 18 % der Rechnungen brauchen eine Klärung, und beim Abtippen ist rund 1 % der Felder falsch.

Firmen wissen, dass „KI“ hier helfen könnte. Ihnen fehlt aber ein greifbares Beispiel, das zeigt, wie das konkret abläuft. Sie wollen sehen, wo der Mensch eingreift, wie verhindert wird, dass Fehler unbemerkt gebucht werden, und was es unterm Strich bringt.

Für das KI-Portfolio des Entwicklers soll es eine lokal lauffähige Demo geben. Sie zeigt den ganzen Prozess an einem Fall, den jede Firma bei sich wiedererkennt. Dazu gehört ein ehrlicher Vorher-Nachher-Vergleich mit Durchlaufzeit, Fehlerquote und Kosten pro Vorgang.

## Solution

Eine lokal laufende Anwendung nimmt Eingangsrechnungen als PDF, Scan oder E-Rechnung entgegen. Für jedes Dokument entsteht ein **Vorgang**:

1. **E-Rechnungen** (XRechnung, ZUGFeRD/Factur-X, ebInterface) werden ohne Modell direkt aus dem XML gelesen. Das ist der Fast-Path.
2. Alle anderen Dokumente macht **Docling** zu Text (Textschicht oder OCR). Ein **lokales Modell** klassifiziert und liest daraus die Felder aus. Danach schreibt ein zweites, kleines **Dokumentmodell** die Seitenbilder ab, und der Kern sucht jeden Wert eines kritischen Feldes in diesem Text (**Bildabgleich**).
3. Danach wird der Vorgang gegen **Prüfregeln** und **Stammdaten** geprüft (Summen, Pflichtangaben, Lieferant, Bestellabgleich, Dubletten).
4. Vorgänge, deren kritische Felder alle im Bild bestätigt sind und die keine Regel verletzen, laufen in **Dunkelverarbeitung** bis zur **Buchung** im ERP-Mock. Alle anderen werden ein **Prüffall** für den **Sachbearbeiter**. Er sieht das Original neben den ausgelesenen Feldern, korrigiert, gibt frei oder lehnt ab.
5. **Korrekturen** werden gespeichert. Sie dienen als neue Ground Truth (Korrektur-Testset).
6. Ein **Evaluationslauf** über synthetisch erzeugte Rechnungen mit bekannter Ground Truth misst Precision und Recall pro Feld, die Automatisierungsquote, die Durchlaufzeit und die Kosten. Ein **Dashboard** stellt das der Ausgangslage aus Studien gegenüber.

## User Stories

### Eingang

1. Als Sachbearbeiter möchte ich eine oder mehrere Rechnungen per Upload einreichen, damit sie ohne weiteren Aufwand verarbeitet werden.
2. Als Entwickler möchte ich einen ganzen Ordner mit Dokumenten per Batch-Import einspielen, damit ich Evaluationsläufe über Hunderte Dokumente starten kann.
3. Als Sachbearbeiter möchte ich, dass eine versehentlich doppelt hochgeladene Datei keinen zweiten Vorgang erzeugt, sondern auf den bestehenden verweist, damit nichts doppelt bearbeitet wird.
4. Als Sachbearbeiter möchte ich zu jedem eingereichten Dokument sofort einen Vorgang mit Status sehen, damit ich weiß, dass es angekommen ist.
5. Als Entwickler möchte ich, dass das Original jedes Dokuments unverändert gespeichert bleibt, damit es in der Prüfoberfläche angezeigt und im Audit-Trail nachvollzogen werden kann.

### E-Rechnung (Fast-Path)

6. Als Sachbearbeiter möchte ich, dass XRechnungen (UBL und CII) automatisch erkannt und ohne Modell ausgelesen werden, damit sie schnell und fehlerfrei durchlaufen.
7. Als Sachbearbeiter möchte ich, dass ZUGFeRD- und Factur-X-PDFs am eingebetteten XML erkannt und daraus ausgelesen werden, damit der rechtlich maßgebliche Datensatz verwendet wird.
8. Als Sachbearbeiter möchte ich, dass österreichische ebInterface-Rechnungen ebenso erkannt und ausgelesen werden, damit auch AT-E-Rechnungen den Fast-Path nutzen.
9. Als Sachbearbeiter möchte ich, dass bei den ZUGFeRD-Profilen MINIMUM und BASIC WL nur die Kopfdaten übernommen und die Positionen über den normalen Pfad ausgelesen werden, weil diese Profile keine vollwertigen E-Rechnungen sind.
10. Als Sachbearbeiter möchte ich, dass auch E-Rechnungen alle Prüfregeln und den Stammdatenabgleich durchlaufen, damit „E-Rechnung“ nicht „ungeprüft“ bedeutet.
11. Als Sachbearbeiter möchte ich, dass eine E-Rechnung mit ungültigem XML oder unbekannter Version ein Prüffall wird statt verworfen, damit keine Rechnung verloren geht.
12. Als Sachbearbeiter möchte ich, dass E-Rechnungen ohne Positionen (Übergangsregel 2027: nur Summen je Steuersatz) akzeptiert werden, damit gesetzeskonforme Rechnungen nicht fälschlich hängen bleiben.
13. Als Entscheider möchte ich im Dashboard sehen, wie viele Vorgänge über den Fast-Path liefen, damit ich den Nutzen der E-Rechnung erkenne.

### Klassifikation und Extraktion

14. Als Sachbearbeiter möchte ich, dass jedes Dokument als Rechnung, Gutschrift, Mahnung oder Sonstiges klassifiziert wird, damit nur buchbare Dokumente gebucht werden.
15. Als Sachbearbeiter möchte ich, dass Mahnungen nie automatisch gebucht, sondern als Prüffall mit dem Hinweis vorgelegt werden, ob die gemahnte Rechnung bereits gebucht ist, damit nichts doppelt bezahlt wird.
16. Als Sachbearbeiter möchte ich, dass Dokumente vom Typ Sonstiges (z. B. Lieferschein, Werbung) als Prüffall „kein Rechnungsdokument“ erscheinen, damit ich sie aussortieren kann.
17. Als Sachbearbeiter möchte ich, dass Kopfdaten und Positionen nach einem festen Schema ausgelesen werden, damit jede Rechnung gleich strukturiert im System landet.
18. Als Entwickler möchte ich, dass alle PDFs und Scans denselben Weg nehmen (Docling-Text → Auslesemodell → Bildabgleich), damit Verhalten und Messung nicht von einer Pipeline-Wahl abhängen.
19. Als Entwickler möchte ich, dass ausschließlich lokale Modelle verwendet werden, damit keine Rechnungsdaten das Gerät verlassen und keine API-Kosten entstehen.
20. Als Entwickler möchte ich, dass Auslesemodell und Prüfmodell zwei verschiedene Modelle auf zwei verschiedenen Eingaben sind (Text bzw. Bild), damit der Bildabgleich unabhängig vom Auslesen ist.
21. Als Sachbearbeiter möchte ich, dass die Fundstelle jedes Feldes auf dem Original bekannt ist, damit ich es in der Prüfoberfläche sofort finde.

### Prüfregeln und Stammdaten

22. Als Sachbearbeiter möchte ich, dass geprüft wird, ob die Positionen den Nettobetrag ergeben, Netto plus Steuer den Bruttobetrag und die Steuer dem Steuersatz entspricht, damit Rechenfehler auffallen.
23. Als Sachbearbeiter möchte ich, dass nur in DE bzw. AT zulässige Steuersätze akzeptiert werden, damit falsche Steuersätze auffallen.
24. Als Sachbearbeiter möchte ich, dass die gesetzlichen Pflichtangaben (DE § 14 UStG, AT § 11 UStG, inkl. Kleinbetragsregeln und AT-Empfänger-UID über 10.000 €) geprüft werden, damit kein Vorsteuerabzug gefährdet ist.
25. Als Sachbearbeiter möchte ich, dass ein Rechnungsdatum in der Zukunft oder älter als 12 Monate auffällt, damit Tipp- oder Auslesefehler beim Datum erkannt werden.
26. Als Sachbearbeiter möchte ich, dass der Lieferant gegen die Stammdaten abgeglichen wird, damit Rechnungen unbekannter Lieferanten nicht automatisch gebucht werden.
27. Als Sachbearbeiter möchte ich, dass USt-IdNr. und IBAN mit den Stammdaten übereinstimmen müssen und eine abweichende IBAN als Betrugsverdacht markiert wird, damit Zahlungsumleitungen auffallen.
28. Als Sachbearbeiter möchte ich, dass die Rechnung gegen die referenzierte Bestellung abgeglichen wird (passender Lieferant, Betragsabweichung höchstens 2 % oder 5 €, der kleinere Wert zählt), damit nur bestellte Leistungen automatisch gebucht werden.
29. Als Sachbearbeiter möchte ich, dass Rechnungen ohne Bestellbezug ein Prüffall werden, damit sie eine menschliche Freigabe bekommen.
30. Als Sachbearbeiter möchte ich, dass eine Rechnung mit bereits gebuchter Kombination aus Lieferant und Rechnungsnummer als Dublette auffällt, damit nichts doppelt gebucht wird.
31. Als Sachbearbeiter möchte ich, dass jeder Regelverstoß mit verständlichem Text am betroffenen Feld erscheint, damit ich nicht raten muss, was falsch ist.
32. Als Sachbearbeiter möchte ich, dass das System nie selbst ablehnt, sondern jeden Zweifelsfall mir vorlegt, damit die Verantwortung für Ablehnungen beim Menschen bleibt.

### Bildabgleich und Routing

33. Als Sachbearbeiter möchte ich, dass sichere Vorgänge ohne mein Zutun gebucht werden, damit ich mich auf die schwierigen Fälle konzentrieren kann.
34. Als Prüfer möchte ich, dass jede Buchung ohne Menschen nachvollziehbar begründet ist (welches kritische Feld wurde wo im Bild gefunden, was stand dort), damit sie nicht auf der Selbsteinschätzung eines Modells beruht.
35. Als Entwickler möchte ich, dass ein Prüfmodell die Seitenbilder unabhängig vom Auslesen abschreibt und jeder Wert eines kritischen Feldes darin gesucht wird, damit Lesefehler des Auslesemodells auffallen.
36. Als Entwickler möchte ich, dass der Kern und nicht das Prüfmodell entscheidet, ob ein Feld bestätigt ist (Vergleich des Abgeschriebenen mit dem ausgelesenen Wert nach festen Regeln), damit ein zustimmendes Modell nichts bestätigen kann, was nicht dasteht.
37. Als Entwickler möchte ich, dass ein Vorgang nur gebucht wird, wenn alle vorhandenen kritischen Felder bestätigt sind und keine Prüfregel verletzt ist, damit ein einziges unbestätigtes Feld den Vorgang zum Prüffall macht.
38. Als Entwickler möchte ich, dass die Modell-Wahrscheinlichkeiten weiter gespeichert, aber nicht zur Entscheidung herangezogen werden, damit das Routing ohne Schwellwerte und Kalibrierung auskommt.
39. Als Entscheider möchte ich sehen, wie sich die Vorgänge auf Dunkelverarbeitung und Prüffall verteilen und wie viele Lesefehler der Bildabgleich gefunden oder übersehen hat, damit ich verstehe, wie viel Arbeit wegfällt und wie gut die Kontrolle ist.

### Prüfoberfläche

40. Als Sachbearbeiter möchte ich eine Liste aller offenen Prüffälle mit ihrem Grund sehen, sortiert nach Eingang, damit ich weiß, was zu tun ist.
41. Als Sachbearbeiter möchte ich das Original links und die ausgelesenen Felder rechts sehen, damit ich direkt vergleichen kann.
42. Als Sachbearbeiter möchte ich, dass im Bild nicht bestätigte Felder gelb und Regelverstöße rot markiert sind, damit ich gezielt nur diese prüfe.
43. Als Sachbearbeiter möchte ich, dass beim Fokus auf ein Feld seine Fundstelle im Original hervorgehoben wird (soweit bekannt), damit ich nicht suchen muss.
44. Als Sachbearbeiter möchte ich bei reinen XML-E-Rechnungen eine lesbare Darstellung statt eines PDFs sehen, damit ich auch diese prüfen kann.
45. Als Sachbearbeiter möchte ich einen Prüffall unverändert freigeben können, damit korrekt ausgelesene, aber regelauffällige Rechnungen schnell gebucht werden.
46. Als Sachbearbeiter möchte ich Felder und Positionen korrigieren und dann freigeben können, damit Auslesefehler nicht in die Buchung gelangen.
47. Als Sachbearbeiter möchte ich einen Prüffall mit Begründung ablehnen können, damit nicht buchbare Dokumente abgeschlossen werden.
48. Als Sachbearbeiter möchte ich, dass nach dem Korrigieren die Prüfregeln erneut laufen, damit ich sehe, ob meine Korrektur die Probleme behebt.
49. Als Entwickler möchte ich, dass die Bearbeitungszeit jedes Prüffalls gemessen wird, damit die Personalkosten nachher auf echten Werten beruhen.
50. Als Sachbearbeiter möchte ich bei einem Betrugsverdacht (abweichende IBAN) einen deutlich sichtbaren Warnhinweis bekommen, damit ich ihn nicht übersehe.

### Zielsystem (ERP-Mock)

51. Als Sachbearbeiter möchte ich, dass freigegebene und dunkel verarbeitete Rechnungen im ERP-Mock gebucht werden, damit der Prozess bis zum Ende sichtbar ist.
52. Als Entwickler möchte ich, dass jede Buchung einen Idempotenz-Key (die Vorgangs-ID) trägt und eine Wiederholung dieselbe Buchung zurückliefert, damit Wiederholungen nach Fehlern nie doppelt buchen.
53. Als Entwickler möchte ich, dass der ERP-Mock eine bereits gebuchte Rechnung (Lieferant + Rechnungsnummer) mit Konflikt ablehnt, damit Dubletten auch auf Zielsystemseite abgefangen werden.
54. Als Entwickler möchte ich, dass der ERP-Mock per Einstellung zufällige Fehler und Verzögerungen erzeugt, damit Wiederholungen und Idempotenz in der Demo sichtbar werden.
55. Als Entwickler möchte ich, dass der Kern das Zielsystem nur über einen Adapter anspricht, damit später ein echtes ERP angebunden werden kann.
56. Als Entwickler möchte ich, dass der ERP-Mock Lieferanten und Bestellungen bereitstellt, die der Testdatengenerator erzeugt, damit Rechnungen und Stammdaten zusammenpassen.

### Korrekturen

57. Als Entwickler möchte ich, dass jede Korrektur zusammen mit dem Dokument und den ursprünglich ausgelesenen Werten gespeichert wird, damit Fehler nachvollziehbar bleiben.
58. Als Entwickler möchte ich, dass Korrekturen als Ground Truth in ein Korrektur-Testset eingehen, damit die Evaluation mit echten Fehlerfällen wächst.

### Messung und Dashboard

61. Als Entwickler möchte ich reproduzierbare synthetische Rechnungen samt Ground Truth erzeugen (gleicher Seed, gleiche Dokumente), damit Messungen vergleichbar sind.
62. Als Entwickler möchte ich einen Evaluationslauf über einen Datensatz starten und pro Lauf Konfiguration, Auslesemodell, Prüfmodell und alle Ergebnisse gespeichert bekommen, damit Läufe vergleichbar sind.
63. Als Entscheider möchte ich Precision und Recall pro Feld sehen, damit ich weiß, welche Felder zuverlässig sind.
64. Als Entscheider möchte ich die Automatisierungsquote sehen, damit ich den Entlastungseffekt kenne.
65. Als Entscheider möchte ich die Fehlerquote nachher sehen (gebuchte Vorgänge mit mindestens einem falschen Feld, und pro Feld), verglichen mit der manuellen Tippfehlerquote, damit ich die Qualität einschätzen kann.
66. Als Entscheider möchte ich Durchlaufzeit und Kosten pro Vorgang vorher und nachher nebeneinander sehen, damit ich den Nutzen in Geld und Zeit erkenne.
67. Als Entscheider möchte ich, dass jeder Vorher-Wert seine Quelle nennt und US-Werte als „US-Benchmark“ gekennzeichnet sind, damit ich den Zahlen trauen kann.
68. Als Entscheider möchte ich Spannen für die Annahmen (Stundensatz, Prüfminuten, Liegezeit) sehen, damit ich die Rechnung auf meine Firma übertragen kann.
69. Als Entscheider möchte ich eine hochgerechnete Cloud-API-Kostenspalte sehen, damit ich lokale und Cloud-Modelle wirtschaftlich vergleichen kann.
70. Als Entscheider möchte ich die Ergebnisse getrennt nach digitalen PDFs und Scans sehen, damit ich verstehe, wo der Ansatz an seine Grenzen kommt.
71. Als Entwickler möchte ich, dass die ZUGFeRD-Realitätscheck-Dateien wie normale PDFs ausgelesen und gegen ihr eingebettetes XML gemessen werden, damit die Ergebnisse nicht nur auf synthetischen Layouts beruhen.

### Betrieb und Nachvollziehbarkeit

72. Als Entwickler möchte ich das ganze System mit einem Befehl lokal starten (Aspire AppHost), damit die Demo ohne Handarbeit läuft.
73. Als Entwickler möchte ich im Aspire-Dashboard Logs und Traces über .NET-Kern und Python-Dienst hinweg sehen, damit ich Fehler schnell finde.
74. Als Entwickler möchte ich im Hangfire-Dashboard fehlgeschlagene Schritte sehen und erneut anstoßen können, damit kein Vorgang stecken bleibt.
75. Als Sachbearbeiter möchte ich zu jedem Vorgang die Historie aller Schritte sehen (Eingang, Auslesen, Bildabgleich, Regeln, Prüfung, Buchung), damit jede Entscheidung nachvollziehbar ist.
76. Als Entwickler möchte ich, dass Modell-Tags per Digest und alle Bibliotheksversionen gepinnt sind, damit Messungen reproduzierbar bleiben.

## Implementation Decisions

### Architektur (siehe [ADR 0001](adr/0001-dotnet-kern-python-extraktionsdienst.md))

- **.NET-Kern** (Mindestversion .NET 10, SDK 11 vorhanden) übernimmt Ablauf und Zustand: Eingang, Vorgangssteuerung, Fast-Path, Prüfregeln, Stammdatenabgleich, Bildabgleich-Entscheidung, Routing, Korrekturen, Prüfoberfläche und Dashboard (Blazor), Messung.
- **Python-Extraktionsdienst** (FastAPI) ist zustandslos. Er liest ein Dokument aus (Dokumenttyp, Felder, Positionen) und lässt die Seitenbilder vom Prüfmodell abschreiben (Bildabgleich). Er kennt weder Regeln noch Stammdaten noch Routing und entscheidet nicht, ob ein Wert bestätigt ist.
- **ERP-Mock** ist ein eigener .NET-Dienst mit eigener Datenbank.
- **Testdatengenerator** ist ein eigenes Python-Werkzeug und nicht Teil des Extraktionsdienstes.
- **Lokaler Betrieb über .NET Aspire** (MIT, `Aspire.Hosting.Python`). Der AppHost startet Kern, ERP-Mock, Python-Dienst (`AddUvicornApp` + `WithUv`) und den SQL-Server-Container. **Ollama läuft nativ unter Windows** und wird per URL konfiguriert. Das ist der einfachste GPU-Weg.
- **Persistenz:** SQL Server im Container über EF Core. Getrennte Datenbanken für Kern, Hangfire und ERP-Mock. Originaldokumente liegen auf einem Volume, adressiert per SHA-256-Hash.
- **Schnittstelle Kern → Python: HTTP**, keine Queue. Die Standard-Resilience von Aspire bricht nach 30 s ab und muss für Extraktionsaufrufe angehoben werden, auf mehrere Minuten pro Versuch. Die Parallelität zum Python-Dienst ist auf 1–2 begrenzt, weil es nur eine GPU gibt.

### Vorgangssteuerung

- Es gibt **einen eigenen Zustandsautomaten** pro Vorgang, persistiert im Kern. **Hangfire** (LGPL, SQL-Server-Storage) führt die Hintergrundschritte aus und übernimmt die Wiederholungen. Temporal, MassTransit und Elsa wurden verworfen, siehe [ADR 0002](adr/0002-hangfire-statt-workflow-engine.md).
- Zustände: `Eingegangen → Ausgelesen → (Gebucht | Prüffall)`, `Prüffall → (Freigegeben → Gebucht | Abgelehnt)`, dazu `Fehlgeschlagen` für technisch gescheiterte Schritte. Der Bildabgleich ist ein Schritt innerhalb von `Ausgelesen` und kein eigener Zustand.
- Der Warteschritt für den Menschen ist der Zustand `Prüffall`. Die Prüfoberfläche schaltet ihn weiter.
- Jeder Schritt schreibt ein **Vorgangsereignis** (Zeitpunkt, Art, Daten). Daraus entstehen Audit-Trail und Durchlaufzeiten.
- Wird dieselbe Datei erneut eingereicht (gleicher Hash), legt das System keinen neuen Vorgang an, sondern verweist auf den bestehenden.

### Eingang

- Upload in der Blazor-Oberfläche, eine oder mehrere Dateien.
- Batch-Import aus einem Ordner, auslösbar über die Oberfläche oder einen Endpunkt. Ein Batch-Import kann als **Evaluationslauf** markiert werden und verweist dann auf einen Datensatz mit Ground Truth.
- Ein E-Mail-Eingang gehört nicht zum Umfang.

### E-Rechnungs-Fast-Path

- Erkennung deterministisch im Kern:
  - **XML-Datei:** am Wurzelelement und Namespace erkannt (UBL Invoice/CreditNote, CII CrossIndustryInvoice, ebInterface `http://www.ebinterface.at/schema/6p1/` usw.). Die Profile werden über die `CustomizationID` (UBL) bzw. `GuidelineSpecifiedDocumentContextParameter/ID` (CII) bestimmt. Kennungen werden per **Präfix** geprüft (z. B. `urn:xeinkauf.de:kosit:xrechnung_`), damit XRechnung 4.0 und ZUGFeRD 2.6 nicht brechen.
  - **PDF:** eingebettete Dateien `factur-x.xml`, `zugferd-invoice.xml`, `ZUGFeRD-invoice.xml` oder `xrechnung.xml`, ausgelesen mit **PdfPig** (Apache-2.0).
- Ein **eigenes, schlankes XPath-Mapping** von CII, UBL und ebInterface 6.x bildet die Daten auf das Rechnungsschema ab. Grund: Die einzige etablierte offene .NET-Bibliothek (ZUGFeRD-csharp) ist seit 14.12.2026 archiviert, ihr Nachfolger ist kommerziell.
- Profile MINIMUM und BASIC WL: Nur die Kopfdaten werden übernommen, die Positionen laufen über den normalen Pfad.
- Geprüft wird nur gegen das XML-Schema (XSD). Der KoSIT-Validator (Java) gehört nicht zum MVP. Ungültiges XML oder eine unbekannte Version führt zum Prüffall.
- E-Rechnungen ohne Positionen (Summen je Steuersatz) werden akzeptiert. Die Positionsregeln entfallen dann.
- Reine XML-Rechnungen werden in der Prüfoberfläche aus den gemappten Feldern dargestellt.

### Rechnungsschema (fachlich)

- **Dokumenttyp:** Rechnung, Gutschrift, Mahnung, Sonstiges.
- **Kopfdaten:**
  - Lieferant: Name und Anschrift
  - USt-IdNr. oder Steuernummer des Lieferanten
  - Empfänger: Name, Anschrift und UID
  - Rechnungsnummer und Rechnungsdatum
  - Leistungsdatum bzw. -zeitraum
  - Bestellnummer (optional)
  - Währung
  - Netto- und Steuerbetrag je Steuersatz, Bruttobetrag
  - IBAN
  - Fälligkeitsdatum
- **Positionen:** Beschreibung, Menge, Einheit, Einzelpreis netto, Steuersatz, Positionsbetrag netto.
- **Kritische Felder:** Lieferantenname, USt-IdNr., Rechnungsnummer, Rechnungsdatum, Bruttobetrag, Netto- und Steuerbetrag je Steuersatz, IBAN, Bestellnummer.
- Skonto wird nicht erfasst.
- Dasselbe Schema gilt für den Fast-Path, für die LLM-Extraktion, für die Ground Truth des Generators und für die Korrekturen. Es wird einmal als JSON-Schema definiert. Pydantic-Modelle (Python) und C#-Typen (.NET) werden daraus abgeleitet oder gegen das JSON-Schema getestet.

### Python-Extraktionsdienst

- **`POST /auslesen`:** Die Anfrage enthält Dokument und Modellname. Die Antwort enthält:
  - Dokumenttyp, Felder und Positionen nach dem Rechnungsschema
  - je Feld die Modell-Wahrscheinlichkeit (nur gespeichert und angezeigt, nicht zur Entscheidung genutzt) und die Fundstelle im Docling-Text
  - Modell, Laufzeit, Ausgabetokens, Eingabetokens und GPU-Sekunden
- **`POST /abschreiben`:** Die Anfrage enthält Dokument und Prüfmodell. Der Dienst rendert jede Seite mit 150 dpi, schneidet sie in fünf überlappende Streifen (je 30 % der Seitenhöhe, versetzt um 17,5 %) und lässt jeden Streifen vom Prüfmodell abschreiben (`Free OCR.`, höchstens 800 Tokens, `temperature: 0`). Die Antwort enthält je Streifen Seite, oben, unten (Anteile der Seite) und den Text, dazu Modell, Digest, Laufzeit und GPU-Sekunden. Das Prüfmodell bekommt keinen Wert vorgegeben; **ob ein Feld bestätigt ist, entscheidet der Kern** ([Spike](spike-pruefmodell.md)).
- Ein Endpunkt für Seitenbilder: dasselbe Rendering wie im Bildabgleich, damit die Prüfoberfläche Fundstellen über dem Original einzeichnen kann. Zustandslos, ohne Fachlogik.
- **Wer welches Modell wann aufruft, entscheidet der Kern.** Pro Vorgang ruft er `/auslesen` und danach, wenn nötig, `/abschreiben` auf.
- **Text aus dem Dokument:** Docling (MIT, Version gepinnt) mit `do_table_structure` und TableFormer `ACCURATE`, OCR-Engine Tesseract CLI mit `deu` aus `tessdata_best`, Layout-Modell auf CUDA. Digitale PDFs nutzen die Textschicht, Scans und Bildbereiche gehen in die OCR. Ans Auslesemodell geht Docling-Markdown, die Fundstellen kommen aus dem DoclingDocument-JSON. Einen Vision-Pfad, bei dem das Auslesemodell das Bild bekommt, gibt es nicht.
- **Seitenbilder** für den Bildabgleich werden mit 150–200 dpi gerendert.
- **Modellaufruf:** Ollama über die OpenAI-kompatible API, damit ein Wechsel zu llama.cpp `llama-server` nur eine Konfigurationsänderung ist. Das Auslesen setzt Schema-Zwang (`format` bzw. `response_format`), `reasoning_effort: "none"` (Ollama ignoriert `think: false` über `/v1`, siehe [Spike](spike-logprobs.md)), `temperature: 0` und `logprobs: true`. Das Abschreiben läuft über Ollamas native API `/api/generate` mit `images` und `temperature: 0`: Über die OpenAI-kompatible API gehen die Steuerzeichen von DeepSeek-OCR verloren ([Spike](spike-pruefmodell.md)).
- **Modelle:** Auslesen mit `qwen3.6:27b` (`Extraktion:Modell`), Bildabgleich mit DeepSeek-OCR (`Extraktion:Pruefmodell`, `deepseek-ocr:latest`, 3,3B, F16). Beide passen nicht gleichzeitig in 24 GB; Ollama lädt je Vorgang um (rund 12 s). Alle Tags sind per Digest gepinnt: `qwen3.6:27b` `bcbdbd4bcf86…` (volle Digests im [Spike](spike-logprobs.md)), `deepseek-ocr:latest` `0e7b018b8a22…` ([Spike](spike-pruefmodell.md)). Für die Entwicklung kann ein kleineres Auslesemodell eingestellt werden.
- Die Modell-Wahrscheinlichkeit pro Feld ist die kleinste Token-Wahrscheinlichkeit innerhalb des Feldwerts.
- Der Dienst exportiert OpenTelemetry, damit Traces im Aspire-Dashboard durchgängig sind.

### Prüfregeln und Stammdatenabgleich

Jede Regel hat eine Kennung, eine Art (**auslesebedingt** oder **fachlich**), die betroffenen Felder und einen Meldungstext.

| Regel | Art |
|---|---|
| Positionen ergeben den Nettobetrag, Netto plus Steuer ergibt Brutto, die Steuer entspricht Netto × Steuersatz (Toleranz ±0,02 €) | auslesebedingt |
| Steuersatz zulässig: DE 19/7/0 %, AT 20/13/10/0 % | auslesebedingt |
| Gesetzliche Pflichtangaben nach DE § 14 UStG bzw. AT § 11 UStG. Kleinbetragsrechnung: DE bis 250 €, AT bis 400 €, verkürzter Katalog. AT über 10.000 € brutto mit Empfänger-UID; im vollen Katalog verlangt AT die UID des Lieferanten, DE USt-IdNr. oder Steuernummer | auslesebedingt |
| Format: IBAN-Prüfziffer, Aufbau der USt-IdNr., Datum lesbar | auslesebedingt |
| Datum plausibel: nicht in der Zukunft, nicht älter als 12 Monate | auslesebedingt |
| Lieferant in den Stammdaten bekannt | fachlich |
| USt-IdNr. stimmt mit den Stammdaten überein | fachlich |
| IBAN stimmt mit den Stammdaten überein, bei Abweichung zusätzlich Kennzeichen **Betrugsverdacht** | fachlich |
| Bestellabgleich (2-Way-Match): Die Bestellung existiert und gehört zum Lieferanten, Betragsabweichung höchstens 2 % oder 5 € (der kleinere Wert zählt) | fachlich |
| Keine Bestellnummer vorhanden | fachlich |
| Dublette: Lieferant plus Rechnungsnummer ist bereits gebucht | fachlich |
| Bildabgleich: ein vorhandenes kritisches Feld ist im Bild nicht bestätigt (siehe unten) | auslesebedingt |

- Mahnungen und Dokumente vom Typ Sonstiges werden immer zum Prüffall. Bei Mahnungen steht dabei, ob die gemahnte Rechnung schon gebucht ist.
- Das System lehnt nie selbst ab.
- Die Stammdaten werden über den ERP-Adapter gelesen.

### Bildabgleich und Routing

Siehe [ADR 0003](adr/0003-bildabgleich-statt-confidence-schwellwert.md).

1. Docling macht das Dokument zu Text, das Auslesemodell liest daraus die Rechnung aus (Ereignis „Ausgelesen“).
2. Mahnungen und Dokumente vom Typ Sonstiges werden sofort Prüffall, ohne Bildabgleich.
3. Die Prüfregeln laufen. Gibt es einen Verstoß, wird der Vorgang sofort Prüffall, ohne Bildabgleich: Gebucht würde er ohnehin nicht, und der Abgleich kostet Sekunden auf der GPU.
4. **Bildabgleich:** Der Kern lässt das Dokument über `/abschreiben` vom Prüfmodell abschreiben. Ein vorhandenes kritisches Feld ist **bestätigt**, wenn ein abgeschriebener Streifen eine der Schreibweisen des Werts als zusammenhängende Zeichenfolge an Wortgrenzen enthält (ohne Leerraum, ohne Unterschied in Groß- und Kleinschreibung). Schreibweisen: Beträge wie `1.234,56`, `1234,56`, `1,234.56`, `1234.56`; Datumsangaben wie `23.12.2026`, `23.12.26`, `2026-12-23`; Texte wie ausgelesen. Das Ergebnis je Feld steht im Ereignis „Abgeglichen“: Wert, abgeschriebene Zeile, Fundstelle (Seite und Streifen), bestätigt ja/nein; dazu der abgeschriebene Text.
5. Sind alle vorhandenen kritischen Felder bestätigt, folgt die Dunkelverarbeitung und danach die Buchung. Sonst wird der Vorgang Prüffall; unbestätigte Felder erscheinen als auslesebedingter Verstoß `nicht_im_bild_bestaetigt`.

- Leere kritische Felder werden nicht abgeglichen; fehlende Pflichtangaben fangen die Prüfregeln.
- Nach einer Korrektur in der Prüfoberfläche laufen die Prüfregeln erneut, der Bildabgleich nicht: Der Sachbearbeiter hat das Original gesehen.
- Es gibt **keine Eskalation, keine Schwellwerte und keine Kalibrierung**. Die Modell-Wahrscheinlichkeiten werden gespeichert und angezeigt, entscheiden aber nichts.
- Fast-Path-Vorgänge haben keinen Bildabgleich: Das XML ist maßgeblich. Sie unterliegen denselben Prüfregeln. Einzige Ausnahme: Eine E-Rechnung ohne Positionen (nur Summen je Steuersatz, Rechnungsdatum bis 31.12.2027) wird ohne die Positionsregeln geprüft. Bei ZUGFeRD MINIMUM und BASIC WL kommen nur die Positionen aus dem Auslesen; abgeglichen werden nur kritische Felder, die nicht aus dem XML stammen.

### ERP-Mock und Adapter

- Die API bietet Lieferanten abfragen, Bestellungen abfragen und Buchung anlegen.
- Beim Anlegen einer Buchung wird der Header `Idempotency-Key` (die Vorgangs-ID) mitgeschickt. Bei einem bekannten Key liefert der Mock die bestehende Buchung zurück, ohne neu zu buchen. Ist Lieferant plus Rechnungsnummer schon unter einem anderen Key gebucht, antwortet er mit **409 Konflikt**. Der Kern macht daraus einen Prüffall.
- Per Einstellung erzeugt der Mock zufällige Fehler (5xx) und Verzögerungen. Hangfire wiederholt den Buchungsschritt, die Idempotenz verhindert dabei doppelte Buchungen.
- Die Stammdaten kommen per Seed-Import aus dem Testdatengenerator.
- Der Kern kennt nur eine Adapter-Schnittstelle (Lieferanten, Bestellungen, buchen). Der Mock ist eine Implementierung davon.

### Prüfoberfläche (Blazor)

- **Liste** der offenen Prüffälle mit Grund und Eingangszeit, die ältesten zuerst.
- **Detailansicht:** links das Original (PDF oder Bild, bei reinen XML-Rechnungen die gemappte Darstellung), rechts das Formular mit Kopfdaten und Positionstabelle.
  - Im Bild nicht bestätigte Felder sind gelb; Regelverstöße rot mit Meldungstext.
  - Betrugsverdacht erscheint als auffälliger Warnbanner.
  - Fokus auf ein Feld hebt seine Fundstelle im Original hervor, wenn sie bekannt ist (aus dem Docling-Text).
- **Aktionen:**
  - **Freigeben**
  - **Korrigieren und freigeben:** Die Regeln laufen vor der Freigabe erneut.
  - **Ablehnen mit Grund**
- Die Bearbeitungszeit (Öffnen bis Abschluss) wird als Vorgangsereignis gespeichert.
- Kein Login, keine Rollen: ein einzelner Sachbearbeiter.
- Zu jedem Vorgang gibt es eine Ansicht der Vorgangsereignisse (Audit-Trail).

### Korrekturen

- Jede Korrektur wird gespeichert: Vorgang, Lieferant, ursprünglich ausgelesene Werte, korrigierte Werte und Modell.
- Korrigierte Vorgänge bilden das **Korrektur-Testset**. Die korrigierten Werte gelten dort als Ground Truth.
- Korrekturen werden nicht als Beispiele an ein Modell gegeben (keine Few-Shot-Lernschleife, siehe ADR 0003).

### Testdatengenerator

- **Python-Werkzeug:**
  - Faker (`de_DE`, `de_AT`) für Firmen, Adressen und IBANs
  - Jinja2-HTML-Vorlagen, per Playwright/Chromium zu PDF gerendert
  - Augraphy für Scan-Verfremdungen (Rauschen, Schräglage, Kopierer-Artefakte)
- **8 Layout-Vorlagen** (DE und AT, unterschiedliche Kopfbereiche und Tabellenstile).
- **Deterministisch:** Derselbe Seed liefert dieselben Dokumente.
- **Stammdaten:** 40 Lieferanten und 200 Bestellungen, passend zu den Rechnungen erzeugt und als Seed für den ERP-Mock exportiert.
- **Datensatz:**

| Merkmal | Wert |
|---|---|
| Umfang | 600 Dokumente: 200 Kalibrierungsteil (zum Entwickeln, etwa Prompt und Vergleichsregeln des Bildabgleichs), 400 Testteil (nur zum Messen) |
| Form | 60 % digitale PDFs, 40 % Scans (je zur Hälfte leicht und stark verfremdet) |
| Dokumenttyp | 80 % Rechnung, 8 % Gutschrift, 7 % Mahnung, 5 % Sonstiges |
| Eingebaute Fehlerfälle | ca. 20 % |

  Die Fehlerfälle sind falsche Summe, unbekannter Lieferant, abweichende IBAN, fehlende Pflichtangabe, Bestellabweichung über der Toleranz, Dublette und fehlende Bestellnummer.
- **Ground Truth je Dokument als JSON:** Felder im Rechnungsschema, erwartetes Ergebnis (Dunkelverarbeitung oder Prüffall) und die erwarteten Regelverstöße.
- **Zusätzliche Datenquellen:**
  - **ZUGFeRD-Realitätscheck:** 25 gültige Hybrid-PDFs aus ZUGFeRD/corpus. Sie werden per Skript geladen, auf einen Commit gepinnt und nicht ins Repo kopiert. Die Ground Truth kommt aus dem eingebetteten XML.
  - **Fast-Path-Tests:** die KoSIT-Testsuite (Apache-2.0) und zwei Mustangproject-Dateien aus ZUGFeRD/corpus, eine davon absichtlich fehlerhaft. Diese liegen im Repo, damit Teststelle 1 ohne Netz läuft (`tests/Eingangsrechnungen.Tests/ERechnungen/HERKUNFT.md`).

### Messung und Dashboard

- **Evaluationslauf:** Er speichert Konfiguration (Auslesemodell, Prüfmodell, Versionen), das Ergebnis pro Dokument und die Kennzahlen. Läufe lassen sich miteinander vergleichen.
  - Start per `POST /api/laeufe` (Ordner relativ zu `Evaluation:Datenpfad`, Filter `teil`, `form`, Stichprobe `jedes`, Overrides für `modell` und `pruefmodell`, `fastPath`, `korrekturen` für das Korrektur-Testset) oder über die Seite `/laeufe`. Jede Datei braucht ihre Ground Truth (`<id>.json`) daneben.
  - Jeder Lauf ist ein eigener **Mandant** im ERP-Mock (Header `Mandant`): Dubletten- und Buchungsprüfung sehen nur die Buchungen des Laufs, so laufen Läufe unabhängig voneinander und von der Produktion. Der Stichtag der Ground Truth ersetzt das Tagesdatum in den Datumsregeln.
  - Läufe erscheinen nicht in der Prüfoberfläche.
- **Vereinheitlichung vor dem Vergleich:** Beträge als Dezimalzahl, Datum im ISO-Format, IBAN ohne Leerzeichen, Texte ohne Unterschied in Groß- und Kleinschreibung und Leerzeichen, Steuerzeilen nach Steuersatz geordnet, ein Leistungsdatum ohne Ende als eintägiger Zeitraum. Danach muss der Wert exakt übereinstimmen.
- **Kennzahlen:**
  - **Precision pro Feld:** richtig ausgelesene Felder geteilt durch alle ausgelesenen Felder.
  - **Recall pro Feld:** richtig ausgelesene Felder geteilt durch die Felder, die laut Ground Truth vorhanden sind.
  - **Positionen** werden nach ihrer Reihenfolge zugeordnet und getrennt ausgewiesen.
  - **Automatisierungsquote:** Anteil der Vorgänge in Dunkelverarbeitung.
  - **Fehlerquote nachher:** Anteil der gebuchten Vorgänge mit mindestens einem falschen Feld, zusätzlich pro Feld und als Anteil falscher Felder in der Dunkelverarbeitung. **Ziel: höchstens 1 % falsche Felder in der Dunkelverarbeitung**, wie bei manueller Erfassung.
  - **Bildabgleich:** je kritischem Feld, gegen die Ground Truth: *erkannt* (falsch ausgelesen, nicht bestätigt), *übersehen* (falsch ausgelesen, bestätigt), *Fehlalarm* (richtig ausgelesen, nicht bestätigt). Daraus Erkennungsrate = erkannt / (erkannt + übersehen) und Fehlalarmquote = Fehlalarm / alle richtig ausgelesenen Felder. Gezählt werden nur Vorgänge, die den Bildabgleich durchlaufen haben, also ohne Regelverstoß; Lesefehler in Vorgängen mit Verstoß werden getrennt als „von den Prüfregeln abgefangen“ ausgewiesen.
  - Alle Kennzahlen zusätzlich getrennt nach Dokumentform (digital, Scan leicht, Scan stark) aus der Ground Truth.
- **Durchlaufzeit nachher:**
  - Dunkelverarbeitung: gemessen vom Eingang bis zur Buchung.
  - Prüffall: **1 Arbeitstag Liegezeit** (Annahme) plus die gemessene Bearbeitungszeit.
- **Kosten pro Vorgang nachher** setzen sich aus drei Teilen zusammen:
  - **Personalkosten:** Anteil der Prüffälle × mittlere gemessene Prüfminuten × 45 €/h. Die Prüfminuten misst der Entwickler an rund 30 selbst bearbeiteten Prüffällen.
  - **Rechenkosten:** GPU-Sekunden × 450 W × 0,30 €/kWh.
  - **Cloud-Vergleich:** gezählte Ein- und Ausgabetokens × Listenpreis eines Cloud-Modells, nur hochgerechnet, nie aufgerufen.
- **Ausgangslage:** feste Werte aus Studien (siehe Further Notes), jeweils mit Quellenangabe.
- **Messung:** Damit die GPU nicht stundenlang belegt ist, laufen Läufe auf Stichproben (`jedes`, rund 80 Dokumente je Lauf). Gemessen wird auf dem Testteil, der ZUGFeRD-Realitätscheck mit `fastPath: false` (wie normale PDFs gelesen, gegen das eingebettete XML verglichen).
- **Dashboard (Blazor, für das Demo-Publikum):**
  - Vorher-Nachher-Kacheln
  - Precision und Recall pro Feld
  - Verteilung auf Dunkelverarbeitung und Prüffall
  - Bildabgleich: erkannte, übersehene und fälschlich gemeldete Lesefehler
  - Ergebnisse nach Dokumentform (digital, Scan)
  - Anteil Fast-Path
  - Spannen für die Annahmen
  - US-Werte als „US-Benchmark“ gekennzeichnet

### Umsetzungsreihenfolge (Vorschlag zum Ableiten der Tickets)

1. **Spike Logprobs:** Liefert Ollama mit Schema-Zwang, Bild und `think: false` Logprobs, die richtige und falsche Feldwerte unterscheiden? Ein, zwei Testrechnungen mit `qwen3.5:4b`, sonst dasselbe mit llama.cpp. Gleichzeitig Laufzeit, VRAM und Bildtokens pro A4-Seite messen. Das Ergebnis legt die Fallback-Stufe fest.
2. Rechnungsschema (JSON-Schema), Testdatengenerator mit Stammdaten.
3. ERP-Mock mit Adapter-Schnittstelle.
4. Python-Extraktionsdienst.
5. Kern: Eingang, Vorgangssteuerung, Prüfregeln, Stammdatenabgleich, Routing, Buchung, Aspire-AppHost.
6. E-Rechnungs-Fast-Path.
7. Prüfoberfläche.
8. Lernschleife.
9. Evaluationslauf, Dashboard.
10. Umbau auf Bildabgleich (ADR 0003): Spike Prüfmodell, ein Auslese-Weg, `/abschreiben`, Routing im Kern, Prüfoberfläche und Kennzahlen, Messung.

## Testing Decisions

- **Ein guter Test prüft äußeres Verhalten an einer Teststelle**, nicht die Implementierung. Er reicht ein Dokument ein und prüft, wo der Vorgang landet und was gebucht wurde. Ob eine bestimmte Regelklasse aufgerufen wurde, prüft er nicht. Interne Umbauten dürfen keine Tests brechen.
- **Teststelle 1: Vorgangs-Schnittstelle des .NET-Kerns.** Ein Dokument geht rein, am Ende steht der Zustand (`Gebucht`, `Prüffall` mit Gründen, `Abgelehnt`) und die Buchung im ERP-Mock. Der Python-Dienst wird durch eine **Attrappe an seiner HTTP-Schnittstelle** ersetzt, die vorgegebene Extraktionsergebnisse liefert. Echte Bestandteile sind SQL Server (Container), ERP-Mock, Regeln, Routing und Fast-Path. Diese Tests decken ab:
  - jede Prüfregel in beide Richtungen
  - Routing: Dunkelverarbeitung nur bei vollständig bestätigtem Bildabgleich, Prüffall bei unbestätigtem Feld, fachlich gegen auslesebedingt
  - Mahnung und Sonstiges
  - Dublette per Hash und fachliche Dublette
  - Idempotenz bei wiederholter Buchung und 409-Konflikt
  - Wiederholung nach simulierten ERP-Fehlern
  - Freigeben, Korrigieren und Ablehnen über dieselbe Schnittstelle, die die Prüfoberfläche nutzt
  - Bildabgleich: Schreibweisen und Vergleichsregel gegen den abgeschriebenen Text der Attrappe; welche Vorgänge abgeschrieben werden, sichtbar in den Anfragen an die Attrappe
  - Fast-Path mit Dateien aus KoSIT-Testsuite und ZUGFeRD/corpus, auch mit ungültigen Dateien
- **Teststelle 2: HTTP-Schnittstelle des Python-Extraktionsdienstes.** Das Modell wird durch eine **Attrappe der OpenAI-kompatiblen API** ersetzt. Docling läuft echt auf einigen wenigen festen Generator-Dokumenten. Geprüft werden:
  - die Form der Antwort gegen das JSON-Schema
  - Auslesen aus Docling-Text für digitale PDFs und Scans
  - Fundstellen
  - Abschreiben: Streifen je Seite, Antwort je Streifen, Aufruf des Prüfmodells (Attrappe der nativen Ollama-API)
  - Berechnung der Feld-Wahrscheinlichkeit aus den Logprobs
  - Fehlerverhalten
- **Modellqualität wird nicht in Tests gemessen**, sondern im **Evaluationslauf** gegen die Ground Truth. Das ist eine Messung, kein Bestanden/Nicht-bestanden-Test.
- **Testdatengenerator:** ein eingebauter Selbstcheck pro erzeugtem Dokument. Er stellt sicher, dass die Summen der Ground Truth konsistent sind (außer bei absichtlichen Summenfehlern) und die erwarteten Regelverstöße zu den eingebauten Fehlern passen.
- **Vorhandene Tests:** keine, das Repository ist leer. Teststelle 1 nutzt ASP.NET-Integrationstests (WebApplicationFactory) mit Testcontainers für SQL Server. Teststelle 2 nutzt pytest mit dem FastAPI-TestClient.

## Out of Scope

- Fine-Tuning eines Modells. Das wird ein eigenes Lernprojekt.
- PII-Erkennung und -Schwärzung. Bei B2B-Rechnungen bringt sie wenig, relevant wird sie erst bei Schadensmeldungen oder Bewerbungen.
- Weitere Dokumentarten (Schadensmeldungen, Lieferscheine, Bewerbungen). Das Schema ist nur so gebaut, dass sie sich später ergänzen lassen.
- 3-Way-Match mit dem Wareneingang.
- Cloud-LLMs. Cloud-Kosten werden nur hochgerechnet.
- Echtes ERP (Odoo, ERPNext). Der Adapter hält diese Möglichkeit offen.
- E-Mail-Postfach als Eingangskanal.
- Login, Rollen und mehrere Sachbearbeiter.
- KoSIT-Validator und Mustang (Java) als Prüfdienste.
- Skonto und Zahlungsabwicklung.
- Hosting und Präsentation auf der Website. Das ist ein späteres, eigenes Vorhaben.

## Further Notes

### Ausgangslage (Vorher-Werte für das Dashboard)

| Größe | Basiswert | Spanne | Quelle |
|---|---|---|---|
| Bearbeitungsminuten pro Rechnung | 10 min | 6–15 min | Hergeleitet aus APQC 2026 (Median 11.667 Rechnungen pro Vollzeitkraft und Jahr, n = 4.448, ≈ 8 min) und Billentis 2017 (≈ 7–9,5 min) |
| Zusatzaufwand pro Ausnahmefall | +20 min | 15–45 min | IOFM 2024 (nur sekundär belegt), passend zum Billentis-Faktor 3–8× |
| Stundensatz | 45 €/h | 40–60 €/h | Destatis, PM Nr. 148 vom 29.04.2026 (Arbeitskosten 2025). AT: 46,30 €/h (IMK über ORF). 60 €/h Vollkosten laut Billentis |
| Personalkosten pro Rechnung | ≈ 7,50 € | 4,50–15 € | Formel 10 min × 45 €/h. Plausibel gegenüber Billentis (5–15 € direkt) und APQC (Median 6 $ Vollkosten) |
| Vollkosten Papierrechnung (nur zum Vergleich) | 17,60 € | 10–18 € | Billentis, *Business Case E-Invoicing*, 2017, Einzelfall, inkl. Zahlung und Archiv |
| Durchlaufzeit | 8 Tage | 3–11 Tage | Ardent Partners, *State of ePayables 2025* (Ø 8,2 Tage). **US-Benchmark**, Umfrage von Anbietern gesponsert |
| Ausnahmequote | 18 % | 11–20 % | Ardent Partners 2025 (18,4 %). **US-Benchmark** |
| Erfassungsfehler pro Feld | 1 % | 0,5–2 % | Barchard & Pace 2011, *Computers in Human Behavior* 27(5), Laborexperiment |

Vorbehalte:
- Die Minuten sind hergeleitet, nicht gemessen.
- Die Werte von Ardent Partners sind nur über Zusammenfassungen belegt, der Volltext liegt hinter einer Bezahlschranke.
- Eine aktuelle, unabhängige DACH-Studie, die alle Größen misst, gibt es nicht.

### Rechtlicher und fachlicher Rahmen E-Rechnung (Stand 17.12.2026)

- **DE:** Empfangspflicht seit 1.1.2025. Ausstellungspflicht ab 1.1.2027 bei mehr als 800.000 € Vorjahresumsatz, ab 1.1.2028 für alle. MINIMUM und BASIC WL gelten nicht als E-Rechnung.
- **BMF-Schreiben vom 15.10.2026** (III C 5 - S 7287-a/00019/021/017), gegengelesen am 17.12.2026 (Original über zdh.de):
  - Rn. 19: Nur Summen je Steuersatz statt Einzelpositionen sind **nur bei Bruttopreisrechnungen** zulässig, die **bis 31.12.2027** ausgestellt werden. Die Einzelpositionen müssen dann in einer menschenlesbaren eingebetteten Anlage stehen, auf die der strukturierte Teil hinweist. (Bisher stand hier pauschal „2027 nur Summen je Steuersatz“.)
  - Rn. 22–23: Ein Geschäftsregelfehler ohne Formatfehler lässt die Datei umsatzsteuerlich eine E-Rechnung bleiben; ein Formatfehler (Rn. 6a des Schreibens vom 15.10.2025) nicht. Der Fast-Path prüft nur das XSD, also Formatfehler; Geschäftsregeln (KoSIT-Validator) gehören weiterhin nicht zum MVP.
  - Technisch: UBL verlangt mindestens eine Rechnungsposition (`InvoiceLine` 1..n), CII nicht. Eine UBL-Rechnung „nur mit Summen“ trägt die Summen deshalb als Positionen je Steuersatz und besteht die Regeln ohne Sonderfall.
- **BMF-Schreiben vom 15.10.2025** (III C 2 - S 7287-a/00019/007/243): am 17.12.2026 erneut nicht erreichbar (bundesfinanzministerium.de, HTTP 503). Die Aussagen zu MINIMUM/BASIC WL und den Ausstellungsfristen oben sind weiter nur über Sekundärquellen belegt.
- **AT:** Strukturierte E-Rechnungen sind nur gegenüber dem Bund Pflicht. Ab 1.7.2030 kommt über ViDA die Pflicht für grenzüberschreitende B2B-Umsätze.
- **Versionen:**
  - XRechnung 3.0.2. Version 4.0 kommt im Frühjahr 2027.
  - ZUGFeRD 2.5.2 / Factur-X 1.09.2. Ab 4.1.2027 gelten ZUGFeRD 2.6 / Factur-X 1.10.
  - ebInterface 6.1. Version 7.0 ist angekündigt.
- **Profilkennungen ZUGFeRD/Factur-X (CII):**
  - MINIMUM `urn:factur-x.eu:1p0:minimum`
  - BASIC WL `urn:factur-x.eu:1p0:basicwl`
  - BASIC `urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic`
  - EN16931 `urn:cen.eu:en16931:2017`
  - EXTENDED `urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended`
  - XRECHNUNG `urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0`
- **.NET-Bibliotheken:**
  - ZUGFeRD-csharp ist archiviert.
  - FactoorSharp ist kommerziell.
  - International.EInvoicing (MIT) und pax.XRechnung.NET (MIT) sind sehr jung.

  Vor der Umsetzung sollte die Lage erneut geprüft werden. Python-Referenz für die Erkennung: `factur-x` (Akretion, BSD).

### Testdaten-Quellen und Lizenzen

- **ZUGFeRD/corpus** (Apache-2.0, ca. 150 PDFs): Vor der Auswahl prüfen, dass keine echten Firmendaten enthalten sind, denn laut README enthält der Corpus auch „real“ Rechnungen. Die absichtlich fehlerhaften Dateien taugen nur als Testfälle für die Prüfregeln, nicht als Ground Truth.
- **KoSIT xrechnung-testsuite** (Apache-2.0): nur für den Fast-Path.
- **Nicht verwenden:**
  - DocILE: nur auf Antrag und nur für Forschung
  - FUNSD: nur nicht-kommerziell
  - XFUND: CC BY-NC-SA
  - SROIE: Lizenz unklar
  - FeRD-Musterpakete: Nutzungsbedingungen unklar, nicht ins Repo legen
- Für Apache-2.0- und CC-BY-Quellen eine Datei mit Drittanbieter-Hinweisen anlegen.
- Einen offenen deutschsprachigen Rechnungsdatensatz mit Annotationen gibt es nicht. Deshalb gibt es den eigenen Generator.

### Erwartungen aus Studien zum Pipeline-Vergleich

- Laut arXiv 2509.04469 schneidet der Vision-Pfad bei Scans 28–40 Punkte besser ab. Bei sauberen PDFs und kleinen Modellen gewinnt dagegen der Docling-Pfad deutlich: Gemma 3 4B erreicht 84,6 % über Docling und 45,7 % nativ.
- Laut arXiv 2608.18289 erreicht die beste OCR+LLM-Pipeline mit offenen Modellen das Niveau der besten Vision-Modelle.
- **Risiko für Scans:** Laut der ersten Studie verliert ein Docling-Pfad auf Scans deutlich gegen Vision. Seit ADR 0003 liest das Auslesemodell auch Scans über Docling-OCR; ob das reicht, zeigt die Messung getrennt nach Dokumentform.
- Das stützte die frühere Voreinstellung `auto`. Seit ADR 0003 liest das Auslesemodell immer Docling-Text; das Bild prüft ein zweites Modell.

### Verworfene Alternativen

- **Temporal:** stärkeres Schaufenster, aber ein zusätzlicher Container und Regeln für deterministischen Code.
- **MassTransit:** v9 ist kommerziell, der Support für v8 endet am 31.12.2026.
- **Elsa:** schwergewichtig und im verteilten Betrieb an MassTransit 8 gebunden.
- **Queue statt HTTP:** Bei einer GPU und einem Consumer bringt sie nur mehr Infrastruktur.
- **vLLM:** kein natives Windows, ein Modell pro Prozess.
- **PyMuPDF** (AGPL), **MinerU** (eigene Lizenz) und **Marker** (Lizenz der Modellgewichte): Lizenzfragen ohne Mehrwert gegenüber Docling.

### Offene Risiken

- ~~Ob Ollama Logprobs vor oder nach der Schema-Maske liefert~~: geklärt, vor der Maske ([Spike](spike-logprobs.md)).
- Gemessen: `qwen3.6:27b` liest eine Rechnung in rund 11 s, DeepSeek-OCR schreibt eine Seite in rund 17 s ab, dazu rund 12 s Umladen ([Spike](spike-pruefmodell.md)).
- **Starke Scans:** Im Spike bestätigte das Prüfmodell dort nur 22 von 32 richtigen Werten (Fehlalarme). Wie viel Dunkelverarbeitung das kostet, misst der Evaluationslauf.
- **Werte, die auf dem Dokument stehen, aber ins falsche Feld gelesen wurden** (UID des Empfängers als UID des Lieferanten), bestätigt der Bildabgleich. Abgefangen werden sie von den Stammdatenregeln.
- Die Modell-Benchmarks stammen von den Herstellern, Belege für deutsche Rechnungen gibt es nicht. Genau das misst der Evaluationslauf.
- Tesseract kann auf Scans ohne Vorverarbeitung schwanken. RapidOCR ist eine GPU-Alternative, die Erkennung deutscher Umlaute ist ungetestet.
- Docling und Aspire ändern sich schnell. Versionen pinnen.
- Docling führt mehrseitige Positionstabellen nicht nachweislich zusammen. Bei Bedarf muss der Dienst das selbst tun.
