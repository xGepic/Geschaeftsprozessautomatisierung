# 24: Bildabgleich im Extraktionsdienst

**What to build:** Neuer Endpunkt `POST /abschreiben`: Dokument und Prüfmodell rein; je Seite fünf überlappende Streifen (Seite, oben, unten, abgeschriebener Text) raus, dazu Modell, Digest, Laufzeit und GPU-Sekunden. Das Prüfmodell wird so angesprochen, wie der Spike (22) es festgelegt hat: native Ollama-API `/api/generate`, `Free OCR.`, höchstens 800 Tokens je Streifen, `temperature: 0`. Der Dienst kennt die ausgelesenen Werte nicht und entscheidet nicht, ob ein Feld bestätigt ist.

**Blocked by:** 22 (Spike Prüfmodell)

**Status:** ready

- [ ] `/abschreiben` mit Pydantic-Modell für die Antwort
- [ ] Seiten mit 150 dpi wie `/seitenbilder`, fünf Streifen je Seite (30 % Höhe, versetzt um 17,5 %)
- [ ] Teststelle 2 mit Attrappe der Ollama-API: Streifen und Text je Seite, mehrseitiges Dokument, Fehlerverhalten (Modell nicht erreichbar, unlesbare Antwort)
- [ ] Laufzeit und GPU-Sekunden in der Antwort
