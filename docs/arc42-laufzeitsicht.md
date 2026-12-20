# Laufzeitsicht (arc42, Kapitel 6)

Stand 20.12.2026. Bausteine: [arc42-bausteinsicht.md](arc42-bausteinsicht.md).

## Szenario 1: Rechnung bis zur Buchung (Dunkelverarbeitung)

Ein PDF oder Scan ohne Regelverstoß, alle kritischen Felder im Bild bestätigt.

```mermaid
sequenceDiagram
    autonumber
    actor SB as Sachbearbeiter
    participant UI as Kern: Oberfläche / API
    participant VS as Kern: VorgangService
    participant HF as Hangfire
    participant S as Kern: Schritte
    participant PR as Kern: Pruefung
    participant EX as Extraktionsdienst
    participant OL as Ollama
    participant ERP as ERP-Mock

    SB->>UI: Dokument hochladen
    UI->>VS: EinreichenAsync
    VS->>VS: Original per Hash speichern, Vorgang „Eingegangen“
    VS->>HF: Job „Auslesen“ einplanen
    VS-->>UI: Vorgang (oder bestehender bei gleichem Hash)

    HF->>S: AuslesenAsync
    S->>EX: POST /auslesen (Dokument, Modell)
    EX->>EX: Docling: Text, Fundstellen
    EX->>OL: Rechnung auslesen (qwen3.6:27b, Schema-Zwang)
    OL-->>EX: Rechnung als JSON
    EX-->>S: Rechnung, Fundstellen, Messwerte
    S->>S: Vorgang „Ausgelesen“
    S->>PR: Regeln prüfen
    PR->>ERP: Lieferanten, Bestellungen, Buchungen (Dublette)
    PR-->>S: keine Verstöße
    S->>EX: POST /abschreiben (Dokument, Prüfmodell)
    EX->>OL: je Streifen „Free OCR.“ (deepseek-ocr)
    OL-->>EX: Text je Streifen
    EX-->>S: Streifen
    S->>PR: Bildabgleich: jeden kritischen Wert im Text suchen
    PR-->>S: alle bestätigt
    S->>HF: Job „Buchen“ einplanen

    HF->>S: BuchenAsync
    S->>ERP: POST /buchungen (Idempotency-Key = Vorgangs-ID)
    ERP-->>S: Buchungsnummer
    S->>S: Vorgang „Gebucht“
```

Abweichungen:

- **E-Rechnung:** Statt Schritt 7–11 liest der Kern das XML selbst (Fast-Path). Der Bildabgleich (Schritt 16–21) entfällt.
- **Regelverstoß** in Schritt 15 oder **unbestätigtes Feld** in Schritt 21: Der Vorgang wird „Prüffall“, nichts wird
  gebucht (Szenario 2). Mahnungen und Sonstiges sind immer Prüffall.
- **Dublette im ERP** (409 bei Schritt 25): Der Vorgang wird Prüffall mit Grund `dublette`.

## Szenario 2: Prüffall bearbeiten

```mermaid
sequenceDiagram
    autonumber
    actor SB as Sachbearbeiter
    participant UI as Kern: Prüfoberfläche
    participant VS as Kern: VorgangService
    participant PR as Kern: Pruefung
    participant EX as Extraktionsdienst
    participant HF as Hangfire
    participant S as Kern: Schritte
    participant ERP as ERP-Mock

    SB->>UI: Prüffall öffnen
    UI->>VS: Vorgang laden (Felder, Gründe, Fundstellen)
    UI->>EX: POST /seitenbilder
    EX-->>UI: Seiten als PNG
    UI-->>SB: Original neben den Feldern, Gründe markiert
    SB->>UI: Felder korrigieren, „Korrigieren und freigeben“
    UI->>VS: KorrekturPruefenAsync
    VS->>PR: Regeln erneut prüfen (kein Bildabgleich)
    PR-->>UI: verbleibende Verstöße
    alt Verstöße bleiben
        UI-->>SB: gelbe Box: „Trotzdem freigeben“ oder weiter bearbeiten
        SB->>UI: Trotzdem freigeben
    end
    UI->>VS: KorrigierenUndFreigebenAsync (mit Bearbeitungszeit)
    VS->>VS: Korrektur speichern, Vorgang „Freigegeben“
    VS->>HF: Job „Buchen“ einplanen
    UI-->>SB: nächster offener Prüffall
    HF->>S: BuchenAsync
    S->>ERP: POST /buchungen
    ERP-->>S: Buchungsnummer
    S->>S: Vorgang „Gebucht“
```

Ohne geänderte Felder heißt der Knopf „Freigeben“; statt Schritt 7–12 ruft die Oberfläche dann direkt `FreigebenAsync`
auf, die Regeln laufen nicht erneut. „Ablehnen“ verlangt eine Begründung und beendet den Vorgang als
„Abgelehnt“, ohne Buchung.

## Szenario 3: ERP fällt aus

```mermaid
sequenceDiagram
    autonumber
    participant HF as Hangfire
    participant S as Kern: Schritte
    participant ERP as ERP-Mock
    actor ENT as Entwickler

    HF->>S: BuchenAsync
    S->>ERP: POST /buchungen
    ERP-->>S: 503 (simulierte Störung)
    loop bis zu 10 Wiederholungen, wachsende Abstände
        HF->>S: BuchenAsync
        S->>ERP: POST /buchungen (derselbe Idempotency-Key)
    end
    alt eine Wiederholung gelingt
        ERP-->>S: Buchungsnummer (bei verlorener Antwort: die bestehende Buchung)
        S->>S: Vorgang „Gebucht“
    else alle scheitern
        S->>S: Vorgang „Fehlgeschlagen“
        ENT->>HF: „Requeue“ im Hangfire-Dashboard
        HF->>S: BuchenAsync (ein Versuch)
    end
```

Weil jede Buchung die Vorgangs-ID als Idempotency-Key trägt, entsteht auch nach Wiederholungen genau eine Buchung.

## Szenario 4: Evaluationslauf

```mermaid
sequenceDiagram
    autonumber
    actor ENT as Entwickler
    participant L as Kern: Laeufe
    participant VS as Kern: VorgangService
    participant HF as Hangfire
    participant K as Kern: Kennzahlen

    ENT->>L: POST /api/laeufe (Ordner, Teil, jedes n-te)
    L->>L: Lauf mit Konfiguration speichern
    loop je Dokument mit Ground Truth
        L->>VS: Dokument als Vorgang des Laufs einreichen
        VS->>HF: Job „Auslesen“ (wie Szenario 1, eigener ERP-Mandant, Stichtag der Ground Truth)
    end
    ENT->>K: Seite /laeufe oder /dashboard
    K->>K: Ergebnis je Vorgang gegen Ground Truth vergleichen
    K-->>ENT: Automatisierungsquote, falsche Felder, Bildabgleich, je Dokumentform
```
