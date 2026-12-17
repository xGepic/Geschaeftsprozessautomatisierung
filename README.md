# Eingangsrechnungen automatisiert verarbeiten

Lokale Demo: Eingangsrechnungen hochladen, mit einem lokalen Modell auslesen und im ERP-Mock buchen.
Fachsprache: [docs/GLOSSARY.md](docs/GLOSSARY.md) · Spezifikation: [docs/SPEC.md](docs/SPEC.md) · Lizenzen Dritter: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)

## Starten

Voraussetzungen: .NET SDK 10+, Docker Desktop (SQL Server), [uv](https://docs.astral.sh/uv/), Ollama nativ unter Windows mit
`ollama pull qwen3.5:4b` und `ollama pull qwen3.6:27b`.

```sh
dotnet run --project src/Eingangsrechnungen.AppHost
```

Der AppHost startet SQL Server, ERP-Mock, Kern und den Python-Extraktionsdienst; die Konsole zeigt den Link zum Aspire-Dashboard.

| | Adresse |
|---|---|
| Oberfläche (Upload, Vorgänge) | https://localhost:7258 |
| Vorgangs-API | https://localhost:7258/api/vorgaenge |
| Hangfire-Dashboard | https://localhost:7258/hangfire |
| ERP-Mock-Buchungen | http://localhost:5103/buchungen |

Eine andere Modell-API (z. B. llama.cpp) setzt `ModellApiUrl` in `src/Eingangsrechnungen.AppHost/appsettings.json`.
Originaldokumente liegen unter `daten/originale/`, benannt nach ihrem SHA-256-Hash.

**Stammdaten:** Der ERP-Mock importiert beim Start `daten/testdaten/stammdaten.json` (vorher `cd generator && uv run testdaten`),
aber nur in eine leere Datenbank. Ersetzen: `curl -X PUT http://localhost:5103/stammdaten -H "Content-Type: application/json" --data-binary @daten/testdaten/stammdaten.json`.
Ohne Stammdaten ist jeder Lieferant unbekannt und jeder Vorgang ein Prüffall.

**Prüfregeln:** Die Regel „Datum plausibel“ (nicht in der Zukunft, nicht älter als 12 Monate) misst am heutigen Tag.
Für die erzeugten Testdaten muss der Kern den Stichtag des Datensatzes nutzen: `Pruefung__Stichtag=2026-12-15`
(Einstellung `Pruefung:Stichtag`), sonst veralten die Rechnungsdaten.

**Dokumenttypen:** Rechnungen und Gutschriften werden geprüft und gebucht; der ERP-Mock speichert den Dokumenttyp.
Mahnungen und Sonstiges werden nie gebucht, sondern Prüffall (`mahnung` mit Hinweis, ob die gemahnte Rechnung
gebucht ist, bzw. `kein_rechnungsdokument`).

## Tests

```sh
dotnet test                       # Teststelle 1: Kern + ERP-Mock, SQL Server per Testcontainers (Docker nötig)
cd extraktion && uv run pytest    # Teststelle 2: Python-Extraktionsdienst
cd generator && uv run pytest     # Testdatengenerator (Testdaten erzeugen: siehe generator/README.md)
```
