# 16: Evaluationslauf und Kennzahlen

**What to build:** Der Entwickler spielt einen Datensatz mit Ground Truth als Evaluationslauf per Batch-Import ein. Das System verarbeitet alle Dokumente, vergleicht die Ergebnisse mit der Ground Truth und berechnet daraus die Kennzahlen. Pro Lauf sind Konfiguration und Ergebnisse gespeichert, sodass sich Läufe vergleichen lassen.

**Blocked by:** 04 (Testdatengenerator für digitale Rechnungen), 11 (Confidence und Eskalation)

**Status:** ready-for-agent

- [ ] Der Batch-Import aus einem Ordner ist über Oberfläche oder Endpunkt auslösbar und kann als Evaluationslauf mit Ground Truth markiert werden
- [ ] Ein Lauf speichert Pipeline, Modelle samt Digest, Schwellwerte und Versionen
- [ ] Vor dem Vergleich werden die Werte vereinheitlicht: Beträge als Dezimalzahl, Datum im ISO-Format, IBAN ohne Leerzeichen, Texte ohne Unterschied in Groß- und Kleinschreibung und Leerzeichen
- [ ] Precision und Recall werden pro Feld berechnet, Positionen nach Reihenfolge zugeordnet und getrennt ausgewiesen
- [ ] Automatisierungsquote, Verteilung auf Dunkelverarbeitung, Eskalation und Prüffall sowie Fehlerquote nachher (gebuchte Vorgänge mit mindestens einem falschen Feld, zusätzlich pro Feld)
- [ ] Erwartetes und tatsächliches Ergebnis (Dunkelverarbeitung oder Prüffall, Regelverstöße) werden pro Dokument verglichen. Die Kennungen `mahnung`, `kein_rechnungsdokument`, `unsicher` und `e_rechnung_ungueltig` des Kerns stehen nicht in der Ground Truth und bleiben beim Vergleich der Verstöße außen vor.
- [ ] Laufzeit, Tokens und GPU-Sekunden werden pro Vorgang gespeichert, Modell-Ladezeiten separat
- [ ] Eine einfache Ansicht listet die Läufe und vergleicht zwei Läufe
