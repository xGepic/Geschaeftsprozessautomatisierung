# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

Sachbearbeiter der Kreditorenbuchhaltung. Sie bearbeiten am Arbeitsplatz mit großem Bildschirm viele Prüffälle am Tag:
Originalbeleg und ausgelesene Felder vergleichen, Felder korrigieren, freigeben oder mit Begründung ablehnen. Daneben
sehen Entwickler und Fachverantwortliche Evaluationsläufe und das Vorher-Nachher-Dashboard an.

## Product Purpose

Eingangsrechnungen (PDF, Scan, E-Rechnung) werden mit lokalen Modellen ausgelesen, gegen Prüfregeln und Stammdaten
geprüft, per Bildabgleich bestätigt und im ERP gebucht. Was nicht sicher ist, wird Prüffall für einen Menschen.
Erfolg: möglichst viel Dunkelverarbeitung bei höchstens 1 % falschen Feldern und möglichst wenig Prüfminuten je Prüffall.

## Positioning

Alles läuft lokal (keine Cloud), jede Entscheidung ist nachvollziehbar: Prüfregeln mit verständlicher Meldung,
Bildabgleich mit Fundstelle im Original, Audit-Trail je Vorgang.

## Operating Context

- Seiten: Upload und Vorgangsliste (`/`), Prüffall-Liste (`/pruefung`), Prüffall (`/pruefung/{id}`), Audit-Trail,
  Evaluationsläufe (`/laeufe`), Dashboard (`/dashboard`).
- Die Prüfoberfläche misst die Bearbeitungszeit je Prüffall; Prüfminuten sind eine Kernkennzahl.
- Ampel der Felder: gelb = im Bild nicht bestätigt, rot = verletzt eine Prüfregel; Fundstelle wird im Original umrahmt.
- Betrugsverdacht (abweichende IBAN) muss auffallen.

## Capabilities and Constraints

- Blazor (.NET 10, interaktives Server-Rendering), eine globale `wwwroot/app.css`, keine Komponentenbibliothek.
- Sprache der Oberfläche: Deutsch, Fachbegriffe laut `docs/GLOSSARY.md`.
- Portfolio-Projekt, läuft lokal; kein Mobile-Einsatz vorgesehen.

## Brand Commitments

Keine: kein Logo, keine Firmenfarben. Der Name „Eingangsrechnungen“ bleibt.

## Evidence on Hand

Testdaten (`daten/testdaten`, synthetisch), Messergebnisse in `docs/issues/27-messung-bildabgleich.md` und
`docs/issues/28-erkennungsrate-bildabgleich.md`. Keine echten Kunden oder Erfahrungsberichte; nichts davon erfinden.

## Product Principles

1. Der Beleg ist die Wahrheit: Original und Felder stehen nebeneinander, Abweichungen sind sofort sichtbar.
2. Jede Markierung erklärt sich: Wer gelb oder rot sieht, liest daneben, warum.
3. Schnell entscheiden: Die häufigen Aktionen (freigeben, korrigieren, ablehnen) sind ohne Suchen erreichbar.
4. Ruhig und dicht: Viele Fälle am Tag vertragen keine Ablenkung.
