# Drittanbieter-Hinweise

Dieses Projekt nutzt die folgenden Quellen unter Apache-2.0 oder CC-BY. Direkte Abhängigkeiten unter MIT, BSD
und ähnlichen Lizenzen sind nicht einzeln aufgeführt; indirekte nur, wo sie auffallen.

## Daten

| Quelle | Lizenz | Nutzung |
|---|---|---|
| [ZUGFeRD/corpus](https://github.com/ZUGFeRD/corpus), Commit `031269e9c4f15dc1ce79da7e4b3f7dd5d294f059` | Apache-2.0 | 25 Hybrid-PDFs für den ZUGFeRD-Realitätscheck; zur Laufzeit geladen, nicht im Repo ([Auswahl](docs/zugferd-realitaetscheck.md)) |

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

Die Lizenztexte liegen den Paketen bei; Apache-2.0: <https://www.apache.org/licenses/LICENSE-2.0>.
