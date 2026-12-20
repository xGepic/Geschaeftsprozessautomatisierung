# Verteilungssicht (arc42, Kapitel 7)

Stand 20.12.2026. Bausteine: [arc42-bausteinsicht.md](arc42-bausteinsicht.md).

Alles läuft auf einem Windows-Rechner mit einer NVIDIA-Grafikkarte (24 GB). Gestartet wird mit
`dotnet run --project src/Eingangsrechnungen.AppHost`; der AppHost (.NET Aspire) startet die Prozesse und den Container.
Ollama, Tesseract und Docker Desktop sind vorher installiert.

```mermaid
flowchart TB
    browser(["Browser"])

    subgraph pc ["Windows-Rechner"]
        subgraph aspire ["Aspire AppHost (dotnet run)"]
            dash["Aspire-Dashboard<br/>Logs, Traces"]
            kern["Kern<br/>.NET-Prozess<br/>https://localhost:7258"]
            erp["ERP-Mock<br/>.NET-Prozess<br/>http://localhost:5103"]
            extr["Extraktionsdienst<br/>Python, uvicorn über uv<br/>Port von Aspire vergeben"]
        end

        subgraph docker ["Docker Desktop"]
            sql[("SQL Server 2022<br/>Container, per SHA256 gepinnt<br/>Datenbanken kern, hangfire, erp")]
            vol[("Volume<br/>SQL-Daten, bleibt erhalten")]
        end

        ollama["Ollama<br/>nativ unter Windows<br/>http://localhost:11434"]
        gpu{{"NVIDIA-GPU 24 GB<br/>CUDA"}}
        tess["Tesseract<br/>lokal installiert"]
        daten[("Ordner daten/<br/>originale, testdaten, zugferd")]
        modelle[("Modelldateien<br/>Ollama-Modelle, Docling-Modelle<br/>(Hugging-Face-Cache)")]
    end

    browser -- HTTPS --> kern
    browser --> dash
    browser -- HTTP --> erp
    kern -- HTTP --> extr
    kern -- HTTP --> erp
    kern -- TDS --> sql
    erp -- TDS --> sql
    sql --- vol
    kern -- Dateizugriff --> daten
    erp -. "stammdaten.json beim Start" .-> daten
    extr -- HTTP --> ollama
    extr --> tess
    extr -- "Docling-Layout, TableFormer" --> gpu
    ollama --> gpu
    ollama --- modelle
    extr --- modelle
    kern -. OTLP .-> dash
    erp -. OTLP .-> dash
    extr -. OTLP .-> dash
```

| Knoten | Inhalt | Hinweise |
|---|---|---|
| Aspire AppHost | Startet Kern, ERP-Mock und Extraktionsdienst als lokale Prozesse und den SQL-Server-Container; gibt Verbindungen und URLs als Umgebungsvariablen weiter | Ports von Kern und ERP-Mock aus deren `launchSettings.json` |
| SQL Server | Drei Datenbanken: `kern` (Vorgänge, Ereignisse, Läufe), `hangfire` (Jobs), `erp` (Stammdaten, Buchungen) | Container mit Lebensdauer „persistent“ und Datenvolume: Daten bleiben über Neustarts erhalten |
| Ollama | Auslesemodell `qwen3.6:27b` (16 GB) und Prüfmodell `deepseek-ocr` (7,4 GB) | Beide passen nicht gleichzeitig in 24 GB; Ollama lädt je Vorgang um (rund 12 s). `ModellApiUrl` im AppHost ändert die Adresse |
| GPU | Ollama und die Docling-Modelle im Extraktionsdienst | Der Extraktionsdienst verarbeitet ein Dokument zur Zeit, Hangfire startet ein Auslesen zur Zeit (`Extraktion:Parallelitaet` = 1) |
| Ordner `daten/` | `originale/` (Dokumente nach SHA-256), `testdaten/` (Generator), `zugferd/` (Realitätscheck) | Nicht im Repository. Evaluationsläufe lesen nur unterhalb davon |
| Tesseract | OCR für Scans, mit `deu` aus tessdata_best | Einrichtung in [extraktion/README.md](../extraktion/README.md) |

Nicht vorgesehen: Betrieb auf einem Server, mehrere Rechner, Login. Die Tests (`dotnet test`) starten einen eigenen
SQL-Server-Container über Testcontainers und ersetzen Extraktionsdienst und Ollama durch Attrappen.
