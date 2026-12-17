# Herkunft der E-Rechnungen für die Fast-Path-Tests

Unverändert übernommen, Lizenz Apache-2.0. Die Tests wandeln sie nur im Speicher ab (Schemaverstoß, unbekannte
Version, ohne Positionen).

| Datei | Quelle |
|---|---|
| `kosit-01.01a-ubl.xml` | [KoSIT xrechnung-testsuite](https://github.com/itplr-kosit/xrechnung-testsuite) `1ce1dafffd035e5ce59a7ab0d3bf44ac14af16c9`, `src/test/business-cases/standard/01.01a-INVOICE_ubl.xml` |
| `kosit-01.01a-cii.xml` | dito, `01.01a-INVOICE_uncefact.xml` |
| `zugferd-mustang-508.pdf` | [ZUGFeRD/corpus](https://github.com/ZUGFeRD/corpus) `031269e9c4f15dc1ce79da7e4b3f7dd5d294f059`, `ZUGFeRDv2/correct/Mustangproject/MustangGnuaccountingBeispielRE-20201121_508.pdf` (im Realitätscheck zf-25, auf echte Daten geprüft) |
| `zugferd-ungueltiges-xml.pdf` | dito, `ZUGFeRDv2/fail/Mustangproject/factur-x-invalid-xml-encoding-attribute.pdf` (absichtlich fehlerhaft: `encoding="UTF-8-W/O-BOM"`) |

Die beiden Corpus-Dateien liegen ausnahmsweise im Repo: Teststelle 1 läuft ohne Netz. Der Realitätscheck lädt
seine 25 Dateien weiterhin per Skript.
