# Drittanbieter-Hinweise

Dieses Projekt nutzt die folgenden Quellen unter Apache-2.0 oder CC-BY. Direkte Abhängigkeiten unter MIT, BSD
und ähnlichen Lizenzen sind nicht einzeln aufgeführt; indirekte nur, wo sie auffallen.

## Daten

| Quelle | Lizenz | Nutzung |
|---|---|---|
| [ZUGFeRD/corpus](https://github.com/ZUGFeRD/corpus), Commit `031269e9c4f15dc1ce79da7e4b3f7dd5d294f059` | Apache-2.0 | 25 Hybrid-PDFs für den ZUGFeRD-Realitätscheck; zur Laufzeit geladen, nicht im Repo ([Auswahl](docs/zugferd-realitaetscheck.md)). Vier Dateien (Mustangproject, symtrax) liegen als Fast-Path-Testfälle im Repo ([Herkunft](tests/Eingangsrechnungen.Tests/ERechnungen/HERKUNFT.md)) |
| [KoSIT xrechnung-testsuite](https://github.com/itplr-kosit/xrechnung-testsuite), Commit `1ce1dafffd035e5ce59a7ab0d3bf44ac14af16c9` | Apache-2.0 | Fall 01.01a in UBL und CII als Fast-Path-Testfall |
| [UN/CEFACT CII D16B](https://github.com/ConnectingEurope/eInvoicing-EN16931/tree/master/cii/schema) (XSD, über das CEN-Repository der EN 16931, Commit `b17b2695e5e3e021945c38658326b78a76f80f84`) | Repository EUPL-1.2, Schemas © UN/CEFACT | XSD-Prüfung des Fast-Path (CII) |
| [ph-ebinterface](https://github.com/phax/ph-ebinterface), Commit `46725fd6a4cdb032143443bf8b86a9d537c78d8b` | Repository Apache-2.0, Schemas © AUSTRIAPRO (frei veröffentlicht) | ebInterface-XSD 6.0 und 6.1 für die XSD-Prüfung; zwei Beispielrechnungen als Fast-Path-Testfälle |
| [OASIS UBL 2.1](https://docs.oasis-open.org/ubl/os-UBL-2.1/) (XSD) | OASIS IPR Policy, Copyright-Hinweise in den Dateien | XSD-Prüfung des Fast-Path (UBL) |

CC-BY-Quellen werden derzeit nicht genutzt.

## Software

| Komponente | Lizenz | Nutzung |
|---|---|---|
| [Playwright für Python](https://github.com/microsoft/playwright-python) | Apache-2.0 | Testdatengenerator: HTML zu PDF |
| [pypdfium2](https://github.com/pypdfium2-team/pypdfium2) / PDFium | Apache-2.0 oder BSD-3-Clause | Extraktionsdienst und Generator: PDFs rastern, Anhänge lesen |
| [OpenCV](https://github.com/opencv/opencv-python) (über Augraphy) | Apache-2.0 | Testdatengenerator: Scan-Simulation |
| [Requests](https://github.com/psf/requests) (über Augraphy) | Apache-2.0 | indirekte Abhängigkeit |
| [OpenTelemetry .NET](https://github.com/open-telemetry/opentelemetry-dotnet) | Apache-2.0 | Kern, ERP-Mock (ServiceDefaults): Traces, Metriken |
| [OpenTelemetry Python](https://github.com/open-telemetry/opentelemetry-python) | Apache-2.0 | Extraktionsdienst: Traces |
| [python-multipart](https://github.com/Kludex/python-multipart) | Apache-2.0 | Extraktionsdienst: Datei-Upload |
| [Docling](https://github.com/docling-project/docling) 2.159.1 | MIT | Extraktionsdienst: OCR-Pfad (Layout, Tabellen, Markdown) |
| [docling-layout-heron](https://huggingface.co/docling-project/docling-layout-heron) | Apache-2.0 | Layout-Modell, zur Laufzeit von Hugging Face geladen |
| [docling-models](https://huggingface.co/docling-project/docling-models) (TableFormer) | CDLA-Permissive-2.0 | Tabellenstruktur, zur Laufzeit von Hugging Face geladen |
| [PyTorch](https://github.com/pytorch/pytorch) | BSD-3-Clause | Extraktionsdienst: Docling-Modelle auf CUDA |
| [Tesseract](https://github.com/tesseract-ocr/tesseract) (Build UB Mannheim) | Apache-2.0 | OCR-Engine, lokal installiert |
| [tessdata_best](https://github.com/tesseract-ocr/tessdata_best) `deu` | Apache-2.0 | Tesseract-Sprachmodell, lokal installiert |
| [xUnit.net](https://github.com/xunit/xunit) | Apache-2.0 | .NET-Tests |
| [PdfPig](https://github.com/UglyToad/PdfPig) | Apache-2.0 | Kern: eingebettete Rechnungs-XML in ZUGFeRD/Factur-X-PDFs finden |
| [Barlow](https://github.com/jpt/barlow) (Schrift, Gewichte 500 und 600) | SIL Open Font License 1.1 | Kern-Oberfläche: Überschriften und Beschriftungen, in `wwwroot/fonts` |

Die Lizenztexte liegen den Paketen bei; Apache-2.0: <https://www.apache.org/licenses/LICENSE-2.0>; OFL-1.1: <https://openfontlicense.org>.
