# 24: Bildabgleich im Extraktionsdienst

**What to build:** Neuer Endpunkt `POST /abgleichen`: Dokument, Prüfmodell und die Liste der Werte (JSON-Pointer, Wert) rein; je Wert `gefunden`, abgeschriebener Text und Fundstelle (Seite, Rechteck) raus, dazu Modell, Laufzeit und GPU-Sekunden. Der Dienst erzeugt die Schreibweisen der Werte (wie bei den Fundstellen) und spricht das Prüfmodell so an, wie der Spike (22) es festgelegt hat. Er entscheidet nicht, ob ein Feld bestätigt ist.

**Blocked by:** 22 (Spike Prüfmodell)

**Status:** ready

- [ ] `/abgleichen` mit Pydantic-Modellen für Anfrage und Antwort
- [ ] Schreibweisen für Beträge, Datumsangaben, IBAN und Texte (Wiederverwendung der Fundstellen-Logik)
- [ ] Teststelle 2 mit Attrappe des Prüfmodells: gefundener Wert, nicht gefundener Wert, mehrseitiges Dokument, Fehlerverhalten (Modell nicht erreichbar, unlesbare Antwort)
- [ ] Laufzeit und GPU-Sekunden in der Antwort
