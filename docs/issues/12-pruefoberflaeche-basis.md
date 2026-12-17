# 12: Prüfoberfläche: Liste, Detail, Freigeben, Ablehnen

**What to build:** Der Sachbearbeiter sieht in Blazor alle offenen Prüffälle mit ihrem Grund. Er öffnet einen Prüffall und sieht links das Original, rechts die ausgelesenen Kopfdaten und Positionen, mit rot markierten Regelverstößen. Er gibt den Prüffall frei, dann wird gebucht, oder lehnt ihn mit Begründung ab. Zu jedem Vorgang lässt sich der Audit-Trail ansehen.

**Blocked by:** 06 (Fachliche Prüfregeln und Stammdatenabgleich), 07 (Auslesebedingte Prüfregeln)

**Status:** ready-for-agent

- [ ] Die Liste der offenen Prüffälle zeigt Grund und Eingangszeit, die ältesten zuerst
- [ ] Die Detailansicht zeigt das Original (PDF oder Bild) neben einem Formular mit Kopfdaten und Positionstabelle
- [ ] Regelverstöße sind rot am betroffenen Feld markiert, mit Meldungstext
- [ ] Bei Betrugsverdacht erscheint ein auffälliger Warnbanner
- [ ] „Freigeben“ führt zur Buchung, „Ablehnen“ verlangt eine Begründung
- [ ] Mahnung und Sonstiges lassen sich nicht freigeben, nur ablehnen bzw. erledigen. Der ERP-Mock lehnt ihre Buchung ab (400), ein freigegebener Vorgang bliebe sonst hängen.
- [ ] Freigeben und Ablehnen laufen über die Vorgangs-Schnittstelle und sind an Teststelle 1 getestet
- [ ] Eine Ansicht zeigt den Audit-Trail eines Vorgangs mit allen Ereignissen
- [ ] Kein Login
