# Bausteinsicht (arc42, Kapitel 5)

Stand 20.12.2026. Fachbegriffe: [GLOSSARY.md](GLOSSARY.md). Laufzeit: [arc42-laufzeitsicht.md](arc42-laufzeitsicht.md),
Verteilung: [arc42-verteilungssicht.md](arc42-verteilungssicht.md).

## Ebene 1: System und Umgebung

```mermaid
flowchart LR
    sb(["Sachbearbeiter"])
    ent(["Entwickler, Entscheider"])

    subgraph system [Eingangsrechnungen]
        kern["Kern (.NET)<br/>Ablauf, Regeln, Routing,<br/>Oberfläche, Messung"]
        extr["Extraktionsdienst (Python)<br/>Auslesen, Abschreiben,<br/>Seitenbilder"]
        erp["ERP-Mock (.NET)<br/>Stammdaten, Buchungen"]
    end

    gen["Testdatengenerator (Python)<br/>Rechnungen, Ground Truth,<br/>Stammdaten"]
    ollama[("Ollama<br/>qwen3.6:27b, deepseek-ocr")]
    sql[("SQL Server<br/>kern, hangfire, erp")]
    daten[("Ordner daten/<br/>Originale, Testdaten")]

    sb -- "Upload, Prüffälle" --> kern
    ent -- "Evaluationsläufe, Dashboard" --> kern
    kern -- "HTTP: /auslesen,<br/>/abschreiben, /seitenbilder" --> extr
    kern -- "HTTP: Lieferanten,<br/>Bestellungen, Buchung" --> erp
    extr -- "OpenAI-API und /api/generate" --> ollama
    kern --> sql
    erp --> sql
    kern --> daten
    gen -- "erzeugt" --> daten
    erp -. "Stammdaten beim Start" .-> daten
```

| Baustein | Verantwortung | Code |
|---|---|---|
| Kern | Vorgänge vom Eingang bis zur Buchung steuern, Prüfregeln, Bildabgleich entscheiden, Prüfoberfläche, Evaluationsläufe und Dashboard | `src/Eingangsrechnungen.Kern` |
| Extraktionsdienst | Zustandslos: Dokument zu Text (Docling), Rechnung auslesen (Auslesemodell), Seiten abschreiben (Prüfmodell), Seitenbilder rendern. Kennt keine Regeln und entscheidet nichts ([ADR 0001](adr/0001-dotnet-kern-python-extraktionsdienst.md)) | `extraktion/` |
| ERP-Mock | Stellt das Zielsystem dar: Lieferanten und Bestellungen liefern, Buchungen idempotent anlegen, Dubletten mit 409 ablehnen, auf Wunsch Ausfälle simulieren | `src/Eingangsrechnungen.ErpMock` |
| Testdatengenerator | Synthetische Rechnungen (digital und Scan) mit Ground Truth und passende Stammdaten; lädt den ZUGFeRD-Realitätscheck | `generator/` |
| AppHost | Startet alle Bausteine und den SQL-Server-Container (Aspire) | `src/Eingangsrechnungen.AppHost` |
| Rechnungsschema | Ein JSON-Schema für Auslesen, Fast-Path, Ground Truth und Korrekturen | `schema/rechnung.schema.json` |

## Ebene 2: Kern

```mermaid
flowchart TB
    subgraph kern [Kern]
        ui["Components<br/>Blazor-Seiten: Vorgänge, Prüffälle,<br/>Prüffall, Läufe, Dashboard"]
        api["Program.cs<br/>HTTP-API /api/vorgaenge, /api/laeufe"]
        vorg["Vorgaenge<br/>Vorgang (Zustandsautomat), VorgangService,<br/>Schritte (Hangfire-Jobs), KernDb, Originale"]
        erech["ERechnung<br/>Fast-Path: XML erkennen, XSD prüfen,<br/>auf das Rechnungsschema abbilden"]
        pruef["Pruefung<br/>Auslesebedingte und fachliche Regeln,<br/>Bildabgleich (Vergleichsregel)"]
        extrc["Extraktion<br/>HTTP-Client des Extraktionsdienstes"]
        ziel["Zielsystem<br/>IZielsystem, ErpMockAdapter"]
        eval["Evaluation<br/>Läufe, Kennzahlen, Vorher-Nachher"]
    end

    ui --> vorg
    ui --> eval
    api --> vorg
    api --> eval
    eval --> vorg
    vorg --> erech
    vorg --> pruef
    vorg --> extrc
    vorg --> ziel
    pruef --> ziel
```

| Baustein | Verantwortung |
|---|---|
| Vorgaenge | Ein `Vorgang` je Dokument mit den Zuständen `Eingegangen → Ausgelesen → Gebucht / Prüffall → Freigegeben / Abgelehnt`, dazu `Fehlgeschlagen`. Jeder Wechsel schreibt ein Vorgangsereignis (Audit-Trail). `Schritte` sind die Hangfire-Jobs Auslesen und Buchen. `Originale` speichert Dokumente per SHA-256-Hash. |
| ERechnung | XRechnung (UBL, CII), ZUGFeRD/Factur-X und ebInterface ohne Modell lesen; Formatfehler machen den Vorgang zum Prüffall. |
| Pruefung | `Regelpruefung` fasst die auslesebedingten Regeln (Summen, Pflichtangaben, Formate, Datum) und die fachlichen Regeln (Stammdaten, Bestellung, Dublette, Mahnung) zusammen. `Bildabgleich` sucht jeden kritischen Wert im abgeschriebenen Text ([ADR 0003](adr/0003-bildabgleich-statt-confidence-schwellwert.md)). |
| Extraktion | Ruft `/auslesen`, `/abschreiben` und `/seitenbilder` des Extraktionsdienstes auf. |
| Zielsystem | Adapter zum ERP: Lieferanten, Bestellungen, Buchungen. Der ERP-Mock ist die einzige Implementierung. |
| Evaluation | Läufe über Testdaten mit Ground Truth (eigener Mandant im ERP), Kennzahlen je Feld und Dokumentform, Vorher-Nachher-Rechnung fürs Dashboard. |
| Components | Blazor-Oberfläche: Upload und Vorgangsliste, Prüffall-Liste und -Detail, Audit-Trail, Läufe, Dashboard. |

## Ebene 2: Extraktionsdienst

```mermaid
flowchart LR
    subgraph extr [Extraktionsdienst]
        app["app.py<br/>FastAPI: /auslesen, /abschreiben,<br/>/seitenbilder"]
        ocr["ocr.py<br/>Docling: Text, Markdown,<br/>Fundstellen"]
        re["rechnung.py<br/>Pydantic-Modell des<br/>Rechnungsschemas"]
        w["wahrscheinlichkeit.py<br/>Feld-Wahrscheinlichkeit<br/>aus Logprobs"]
    end
    app --> ocr
    app --> re
    app --> w
    ocr --> tess[("Tesseract")]
```

| Baustein | Verantwortung |
|---|---|
| app.py | Endpunkte, Prompt, Modellaufrufe an Ollama; schneidet Seiten für das Abschreiben in fünf überlappende Streifen. |
| ocr.py | Docling-Konverter (Textschicht oder Tesseract-OCR, Tabellen mit TableFormer), Markdown fürs Modell, Fundstellen je Feld. |
| rechnung.py | Antwortformat des Auslesemodells nach dem Rechnungsschema. |
| wahrscheinlichkeit.py | Kleinste Token-Wahrscheinlichkeit je Feldwert; wird gespeichert, entscheidet nichts. |
