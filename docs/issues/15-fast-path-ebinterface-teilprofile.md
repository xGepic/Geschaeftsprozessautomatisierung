# 15: Fast-Path ebInterface, Teilprofile und XML-Ansicht

**What to build:** Österreichische ebInterface-Rechnungen laufen ebenfalls über den Fast-Path. Bei den ZUGFeRD-Profilen MINIMUM und BASIC WL übernimmt der Fast-Path nur die Kopfdaten, die Positionen kommen über den normalen Auslesepfad. Reine XML-Rechnungen kann der Sachbearbeiter in der Prüfoberfläche lesbar ansehen.

**Blocked by:** 12 (Prüfoberfläche: Liste, Detail, Freigeben, Ablehnen), 14 (Fast-Path XRechnung und ZUGFeRD)

**Status:** ready-for-agent

- [ ] ebInterface 6.x wird am Namespace erkannt und auf das Rechnungsschema abgebildet
- [ ] Bei MINIMUM und BASIC WL werden die Kopfdaten aus dem XML übernommen, die Positionen liest der Extraktionsdienst aus
- [ ] Reine XML-Rechnungen werden in der Detailansicht aus den gemappten Feldern dargestellt
- [ ] Integrationstests an Teststelle 1 decken ebInterface und beide Teilprofile ab
