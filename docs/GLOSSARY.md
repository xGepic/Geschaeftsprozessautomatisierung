# Eingangsrechnungsverarbeitung

Automatisierte Verarbeitung eingehender Lieferantenrechnungen: erfassen, auslesen, prüfen, bei Unklarheit von einem Menschen klären lassen und im Zielsystem buchen.

## Dokumente

**Eingangsrechnung**:
Ein Dokument, mit dem ein Lieferant eine Zahlung für erbrachte Leistungen oder gelieferte Waren fordert.
_Avoid_: Rechnung (ohne Zusatz), Beleg. Ausnahme: das **Rechnungsschema** und sein Typ `Rechnung` im Code.

**Dokumenttyp**:
Die fachliche Art eines eingegangenen Dokuments, z. B. Rechnung, Gutschrift oder Mahnung.
_Avoid_: Kategorie, Klasse

**E-Rechnung**:
Eine Eingangsrechnung, die ihre Daten maschinenlesbar in einem strukturierten Format (XRechnung, ZUGFeRD, ebInterface) mitliefert.
_Avoid_: PDF-Rechnung, digitale Rechnung

**Fast-Path**:
Der Weg einer E-Rechnung durch den Kern: ohne Modell direkt aus dem XML gelesen, ohne Bildabgleich, mit denselben Prüfregeln.
_Avoid_: Schnellweg, XML-Import

**Formatfehler**:
Eine E-Rechnung verletzt das XML-Schema, ist nicht lesbar oder hat ein unbekanntes Profil. Sie gilt dann umsatzsteuerlich nicht als E-Rechnung; der Vorgang wird Prüffall.
_Avoid_: Validierungsfehler (meint auch Geschäftsregeln)

## Ablauf

**Vorgang**:
Die Verarbeitung genau eines eingegangenen Dokuments vom Eingang bis zur Buchung oder Ablehnung.
_Avoid_: Job, Fall, Ticket

**Dunkelverarbeitung**:
Ein Vorgang, der ohne menschliches Eingreifen bis zur Buchung durchläuft.
_Avoid_: Autopilot, Straight-Through

**Prüffall**:
Ein Vorgang, der wegen eines unbestätigten kritischen Feldes oder verletzter Regeln einem Sachbearbeiter zur Prüfung vorgelegt wird.
_Avoid_: Ausnahme, Fehlerfall, Klärfall

**Eingebauter Fehlerfall**:
Ein absichtlicher Regelverstoß, den der Testdatengenerator in ein Dokument einbaut (Feld `fehlerfall` der Ground Truth); er soll zu einem Prüffall führen.
_Avoid_: Fehlerfall für den Prüffall selbst

**Sachbearbeiter**:
Die Person, die Prüffälle prüft, korrigiert und freigibt oder ablehnt.
_Avoid_: Reviewer, Nutzer

**Buchung**:
Die Übergabe einer geprüften Eingangsrechnung an das Zielsystem.
_Avoid_: Export, Upload

**Stammdaten**:
Die im Zielsystem bekannten Lieferanten und Bestellungen, gegen die eine Eingangsrechnung abgeglichen wird.
_Avoid_: Referenzdaten

**Bestellabgleich**:
Der Vergleich einer Eingangsrechnung mit der referenzierten Bestellung nach Lieferant und Betrag (2-Way-Match).
_Avoid_: PO-Matching, 3-Way-Match

**Kritisches Feld**:
Ein Feld, dessen Fehler eine falsche Buchung oder Zahlung verursacht: Lieferantenname, USt-IdNr., Rechnungsnummer, Rechnungsdatum, Bruttobetrag, Netto- und Steuerbetrag je Steuersatz, IBAN, Bestellnummer.
_Avoid_: Pflichtfeld (das ist die gesetzliche Pflichtangabe)

**Fundstelle**:
Die Stelle auf dem Original, an der ein ausgelesenes Feld steht: Seite und Rechteck. Bekannt aus dem Docling-Text oder aus dem Bildabgleich.
_Avoid_: Bounding Box, Koordinaten (als Begriff)

**Auslesebedingter Verstoß**:
Eine Regelverletzung, die vermutlich durch falsches Auslesen entsteht (Summe, fehlendes Pflichtfeld, ungültiges Format).
_Avoid_: Extraktionsfehler

**Fachlicher Verstoß**:
Eine Regelverletzung, die auch bei korrektem Auslesen besteht (unbekannter Lieferant, Bestellabweichung, Dublette, abweichende IBAN).
_Avoid_: Geschäftsfehler

**Bildabgleich**:
Die Kontrolle des Ausgelesenen am Original: Das Prüfmodell sucht den Wert jedes kritischen Feldes im Seitenbild und schreibt ab, was dort steht; der Kern vergleicht nach festen Regeln. Ein Feld ist dann **bestätigt** oder nicht.
_Avoid_: Validierung, Verifikation, Confidence

**Prüfmodell**:
Das kleine Dokumentmodell, das im Bildabgleich Werte im Seitenbild sucht und abschreibt. Es entscheidet nicht, ob ein Feld bestätigt ist.
_Avoid_: Decision-Modell, Validator

**Korrektur**:
Die vom Sachbearbeiter berichtigte Belegung der Felder eines Prüffalls; sie wird zu Ground Truth im Korrektur-Testset.
_Avoid_: Feedback, Label

## Messung

**Ground Truth**:
Die bekannte richtige Belegung aller Felder eines Testdokuments, gegen die das Ausgelesene verglichen wird.
_Avoid_: Sollwerte, Labels

**Automatisierungsquote**:
Der Anteil der Vorgänge, die in Dunkelverarbeitung laufen.
_Avoid_: Durchlaufquote

**Ausgangslage**:
Die Kennzahlen des manuellen Prozesses ohne Automatisierung, die als „Vorher“ im Vergleich dienen.
_Avoid_: Baseline, Ist-Zustand
