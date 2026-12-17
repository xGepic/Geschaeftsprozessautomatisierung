# 12: Prüfoberfläche: Liste, Detail, Freigeben, Ablehnen

**What to build:** Der Sachbearbeiter sieht in Blazor alle offenen Prüffälle mit ihrem Grund. Er öffnet einen Prüffall und sieht links das Original, rechts die ausgelesenen Kopfdaten und Positionen, mit rot markierten Regelverstößen. Er gibt den Prüffall frei, dann wird gebucht, oder lehnt ihn mit Begründung ab. Zu jedem Vorgang lässt sich der Audit-Trail ansehen.

**Blocked by:** 06 (Fachliche Prüfregeln und Stammdatenabgleich), 07 (Auslesebedingte Prüfregeln)

**Status:** done

- [x] Die Liste der offenen Prüffälle zeigt Grund und Eingangszeit, die ältesten zuerst
- [x] Die Detailansicht zeigt das Original (PDF oder Bild) neben einem Formular mit Kopfdaten und Positionstabelle
- [x] Regelverstöße sind rot am betroffenen Feld markiert, mit Meldungstext
- [x] Bei Betrugsverdacht erscheint ein auffälliger Warnbanner
- [x] „Freigeben“ führt zur Buchung, „Ablehnen“ verlangt eine Begründung
- [x] Mahnung und Sonstiges lassen sich nicht freigeben, nur ablehnen bzw. erledigen. Der ERP-Mock lehnt ihre Buchung ab (400), ein freigegebener Vorgang bliebe sonst hängen.
- [x] Freigeben und Ablehnen laufen über die Vorgangs-Schnittstelle und sind an Teststelle 1 getestet
- [x] Eine Ansicht zeigt den Audit-Trail eines Vorgangs mit allen Ereignissen
- [x] Kein Login
