# Herkunft der E-Rechnungen für die Fast-Path-Tests

Unverändert übernommen, Lizenz Apache-2.0. Die Tests wandeln sie nur im Speicher ab (Schemaverstoß, unbekannte
Version, ohne Positionen).

| Datei | Quelle |
|---|---|
| `kosit-01.01a-ubl.xml` | [KoSIT xrechnung-testsuite](https://github.com/itplr-kosit/xrechnung-testsuite) `1ce1dafffd035e5ce59a7ab0d3bf44ac14af16c9`, `src/test/business-cases/standard/01.01a-INVOICE_ubl.xml` |
| `kosit-01.01a-cii.xml` | dito, `01.01a-INVOICE_uncefact.xml` |
| `zugferd-mustang-508.pdf` | [ZUGFeRD/corpus](https://github.com/ZUGFeRD/corpus) `031269e9c4f15dc1ce79da7e4b3f7dd5d294f059`, `ZUGFeRDv2/correct/Mustangproject/MustangGnuaccountingBeispielRE-20201121_508.pdf` (im Realitätscheck zf-25, auf echte Daten geprüft) |
| `zugferd-minimum.pdf` | dito, `ZUGFeRDv2/correct/symtrax/Beispiele/MINIMUM/zugferd_2p1_MINIMUM_Rechnung.pdf` (Platzhalterdaten „Lieferant GmbH“) |
| `zugferd-basicwl.pdf` | dito, `ZUGFeRDv2/correct/symtrax/Beispiele/BASIC WL/zugferd_2p1_BASIC-WL_Einfach.pdf` (Platzhalterdaten) |
| `ebinterface-6p1-dokumentation.xml` | [ph-ebinterface](https://github.com/phax/ph-ebinterface) `46725fd6a4cdb032143443bf8b86a9d537c78d8b`, `src/test/resources/external/ebinterface/v61/ebinterface_6p1_sample_dokumentation.xml` |
| `ebinterface-6p1-ungueltig.xml` | dito, `ebinterface_6p1_sample_ecosio_invalid.xml` (absichtlich fehlerhaft) |
| `zugferd-ungueltiges-xml.pdf` | dito, `ZUGFeRDv2/fail/Mustangproject/factur-x-invalid-xml-encoding-attribute.pdf` (absichtlich fehlerhaft: `encoding="UTF-8-W/O-BOM"`) |

Die Corpus-Dateien liegen ausnahmsweise im Repo: Teststelle 1 läuft ohne Netz. Der Realitätscheck lädt
seine 25 Dateien weiterhin per Skript.
