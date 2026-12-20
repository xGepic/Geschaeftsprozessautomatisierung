---
status: accepted
---

# .NET-Kern mit zustandslosem Python-Extraktionsdienst

Das System wird in zwei Sprachen gebaut. Der .NET-Kern übernimmt Ablauf und Zustand: Eingang, Workflow, Prüfregeln, Stammdatenabgleich, Routing, Prüfoberfläche (Blazor), ERP-Mock und Messung. Ein zustandsloser Python-Dienst übernimmt nur die Extraktion: Klassifikation, OCR und Layout-Analyse und lokale LLMs. Er nimmt ein Dokument an und liefert Dokumenttyp und Felder zurück (die ursprünglich geplante Confidence ersetzt seit ADR 0003 der Bildabgleich). Der Entwickler bleibt so in seinem .NET- und Microsoft-Stack, nutzt für die KI aber das Python-Ökosystem (Docling, Modell-Laufzeiten, Structured Outputs), das in .NET deutlich dünner ist.

## Considered Options

- **Alles in Python:** einfacher zu betreiben, verlässt aber den Stack, den das Portfolio zeigen soll.
- **Alles in .NET:** ein einziger Stack, aber OCR, Layout-Analyse und lokale Modelle wären nur über Umwege oder schwächere Bibliotheken anzubinden.

## Consequences

- Der Python-Dienst hält keinen Zustand und kennt weder Regeln noch Stammdaten. Fachlogik gehört in den Kern, auch wenn es bequemer wäre, sie „mal eben“ im Python-Code zu prüfen.
- Die beiden Teile sprechen per HTTP miteinander. Die Vorgänge steuert ein eigener Zustandsautomat mit Hangfire, siehe [SPEC.md](../SPEC.md).
