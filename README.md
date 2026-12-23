# Eingangsrechnungen automatisiert verarbeiten

Eine lokale Demo: Rechnungen hochladen, von einem KI-Modell auf dem eigenen Rechner auslesen lassen, automatisch prüfen
und in einem Test-ERP buchen. Nur unklare Rechnungen landen bei einem Menschen.

Mehr dazu: [Spezifikation](docs/SPEC.md) · [Fachbegriffe](docs/GLOSSARY.md) · [Tickets](docs/TICKETS.md) ·
Architektur ([Bausteine](docs/arc42/bausteinsicht.md), [Abläufe](docs/arc42/laufzeitsicht.md),
[Verteilung](docs/arc42/verteilungssicht.md)) · [Lizenzen Dritter](docs/THIRD_PARTY_NOTICES.md)

## So funktioniert es

1. **Hochladen:** Eine Rechnung kommt als PDF, Scan oder E-Rechnung (XML) herein.
2. **Auslesen:** E-Rechnungen liest das System direkt aus dem XML, ohne Modell. Alle anderen Dokumente macht Docling zu
   Text (bei Scans per Texterkennung), und das Modell `qwen3.6:27b` liest daraus die Rechnungsfelder aus.
3. **Prüfen:** Feste Regeln prüfen die Rechnung: Stimmen die Summen? Fehlen Pflichtangaben? Ist der Lieferant bekannt?
   Passt die Bestellung? Wurde die Rechnung schon gebucht?
4. **Bildabgleich:** Ist keine Regel verletzt, schreibt ein zweites Modell (`deepseek-ocr`) das Dokument ab. Das System
   sucht jeden wichtigen Wert (Lieferant, Rechnungsnummer, Datum, Beträge, IBAN usw.) in diesem Text.
5. **Buchen oder vorlegen:** Ist alles bestätigt, bucht das System die Rechnung selbst. Sonst wird sie ein **Prüffall**:
   Ein Mensch sieht das Original neben den ausgelesenen Feldern und gibt frei, korrigiert oder lehnt ab.

Mahnungen und andere Dokumente (z. B. Lieferscheine) werden nie automatisch gebucht. Das System lehnt auch nie selbst ab.

## Starten

Du brauchst:

- .NET SDK 10 oder neuer
- Docker Desktop (für SQL Server)
- [uv](https://docs.astral.sh/uv/) (für die Python-Teile)
- Ollama mit den beiden Modellen: `ollama pull qwen3.6:27b` und `ollama pull deepseek-ocr`
- eine NVIDIA-Grafikkarte mit 24 GB
- Tesseract für Scans (Einrichtung: [extraktion/README.md](extraktion/README.md))

Testdaten und Stammdaten einmal erzeugen, dann alles starten:

```sh
cd generator && uv run playwright install chromium && uv run testdaten && cd ..
dotnet run --project src/Eingangsrechnungen.AppHost
```

Der zweite Befehl startet SQL Server, Test-ERP, Kern und Extraktionsdienst. Die Konsole zeigt den Link zum
Aspire-Dashboard mit Logs und Traces.

| Was | Adresse |
|---|---|
| Startseite: Überblick, Rechnung hochladen | https://localhost:7258 |
| Alle Vorgänge | https://localhost:7258/vorgaenge |
| Prüffälle bearbeiten | https://localhost:7258/pruefung |
| Evaluationsläufe | https://localhost:7258/laeufe |
| Dashboard (Vorher-Nachher) | https://localhost:7258/dashboard |
| Vorführung (zwei feste Beispielfälle) | https://localhost:7258/vorfuehrung |
| Hangfire (Hintergrundjobs) | https://localhost:7258/hangfire |
| Buchungen im Test-ERP | http://localhost:5103/buchungen |
| API der Vorgänge | https://localhost:7258/api/vorgaenge |

Die API kann dasselbe wie die Prüfoberfläche: `POST /api/vorgaenge/{id}/freigabe`, `/ablehnung` (mit `{"begruendung"}`) und
`/korrektur` (mit `{"rechnung"}`).

## Gut zu wissen

- **Stammdaten:** Das Test-ERP lädt beim ersten Start `daten/testdaten/stammdaten.json`. Ohne Stammdaten ist jeder
  Lieferant unbekannt und jede Rechnung ein Prüffall. Neu laden:
  `curl -X PUT http://localhost:5103/stammdaten -H "Content-Type: application/json" --data-binary @daten/testdaten/stammdaten.json`
- **Datum der Testdaten:** Rechnungen älter als 12 Monate gelten als verdächtig. Die Testdaten sind auf den 15.12.2026
  datiert. Damit sie später nicht veralten, die Einstellung `Pruefung__Stichtag=2026-12-15` setzen.
- **Originale** liegen unter `daten/originale/`, benannt nach ihrem SHA-256-Hash. Lädt man dieselbe Datei zweimal hoch,
  entsteht kein zweiter Vorgang.
- **Vorführfälle:** Beim Start legt der Kern zwei Prüffälle für den Reiter „Vorführung“ an, wenn sie fehlen: eine fehlerfreie Rechnung und
  eine mit Summenfehler (`src/Eingangsrechnungen.Kern/Vorfuehrung/`, Ausleseergebnis gespeichert, ohne GPU). Sie stehen nicht
  unter Prüffälle oder Vorgänge; Freigeben und Ablehnen sind gesperrt. Abschalten mit `Vorfuehrung__Anlegen=false`.
- **Anderes Modell-Backend** (z. B. llama.cpp): `ModellApiUrl` in `src/Eingangsrechnungen.AppHost/appsettings.json`.
- **E-Rechnungen:** XRechnung (UBL, CII), ZUGFeRD/Factur-X und ebInterface 6.0/6.1. Ungültige Dateien werden Prüffall.

## Messen

Ein **Evaluationslauf** verarbeitet Testrechnungen, deren richtige Werte bekannt sind, und vergleicht das Ergebnis. Start
über die Seite `/laeufe` oder per API:

```sh
curl -X POST https://localhost:7258/api/laeufe -H "Content-Type: application/json" -d '{"ordner":"testdaten/dokumente","teil":"test","jedes":5}'
```

Jeder Lauf bucht getrennt vom normalen Betrieb und erscheint nicht bei den Prüffällen. Die Ergebnisse zeigt das Dashboard.

**Ergebnis** (80 Testrechnungen, Details in [Ticket 27](docs/TICKETS.md#27-messung-mit-bildabgleich) und
[Ticket 29](docs/TICKETS.md#29-dokumenttyp-richtig-erkennen)):

- 43 % der Rechnungen liefen ganz ohne Menschen durch (34 von 80).
- Davon waren 0,48 % der Felder falsch (6 von 1.246, in 2 der 34 Rechnungen), keines davon ein wichtiges Feld. Ziel war
  höchstens 1 %, so viel wie beim Abtippen von Hand; bei dieser Menge heißt das etwa gleich gut, nicht nachweislich besser.
- Der Bildabgleich hat keinen Fehlalarm ausgelöst. Von 150 absichtlich verfälschten Rechnungsnummern und -daten hat er
  148 erkannt ([Ticket 28](docs/TICKETS.md#28-erkennungsrate-des-bildabgleichs-belegen)).
- Keine Mahnung und kein Lieferschein wurde als Rechnung gelesen (vorher alle 14 der Stichprobe).
- Ein Prüffall dauerte im Mittel 40 Sekunden (vom Entwickler gemessen an 36 Fällen, ohne Rückfragen). Mit den
  Rückfragen bei Lieferanten, die auch mit dem System bleiben (18 % der Rechnungen × 20 min), kostet eine Rechnung rund
  2,99 € statt 7,50 € von Hand; Prüfung allein 0,29 €. Die Werte von Hand sind nicht selbst gemessen,
  sondern aus Studien hergeleitet; Quellen und Vorbehalte stehen in der
  [SPEC](docs/SPEC.md#ausgangslage-vorher-werte-für-das-dashboard).

## Ausfälle des ERP vorführen

Das Test-ERP kann absichtlich Fehler erzeugen:

| Einstellung | Wirkung |
|---|---|
| `Stoerung__Fehlerquote` (0–1) | Anteil der Aufrufe, die mit Fehler 503 scheitern |
| `Stoerung__AntwortVerloren` (0–1) | Anteil der Buchungen, die gelingen, aber trotzdem 503 melden |
| `Stoerung__VerzoegerungMs` | Verzögerung je Aufruf; ab 10 000 ms bricht der Kern ab |

Hangfire wiederholt gescheiterte Schritte bis zu 10-mal (`Hangfire__Wiederholungen`). Scheitert auch der letzte Versuch,
wird der Vorgang `Fehlgeschlagen`. Im Hangfire-Dashboard lässt er sich unter „Failed Jobs“ mit „Requeue“ neu starten.
Jede Rechnung wird trotzdem nur einmal gebucht, weil jede Buchung die Vorgangs-ID als Schlüssel mitschickt.

## Rundgang ohne Server

`src/Eingangsrechnungen.Demo` schreibt einen statischen Rundgang (HTML, JSON, Seitenbilder) nach `demo/`, den jeder
Webserver ausliefern kann, ohne Modell und Datenbank. Gezeigt werden die Kennzahlen des letzten Messlaufs und 8 Fälle aus
der Datenbank, Deutsch und Englisch (`demo/en/`):

```
dotnet run --project src/Eingangsrechnungen.Demo -- --db "<Verbindungszeichenfolge der Kern-Datenbank>"
```

Die Vorgangs-IDs der Fälle und des Messlaufs stehen in `Rundgang.cs` und gelten nur für diese eine Datenbank. Für die
Seitenbilder braucht der Befehl `uv` und den Dienst `extraktion`.

## Tests

```sh
dotnet test                       # Kern und Test-ERP, SQL Server per Testcontainers (Docker nötig)
cd extraktion && uv run pytest    # Extraktionsdienst
cd generator && uv run pytest     # Testdatengenerator
```
