# 09: ERP-Ausfälle simulieren und Buchung wiederholen

**What to build:** Der ERP-Mock kann per Einstellung zufällige Fehler und Verzögerungen erzeugen. Der Kern wiederholt fehlgeschlagene Buchungen über Hangfire, und die Idempotenz stellt sicher, dass trotzdem jede Rechnung genau einmal gebucht wird. So lassen sich Wiederholungen und Idempotenz in der Demo sichtbar vorführen.

**Blocked by:** 03 (Durchstich: Upload bis Buchung)

**Status:** ready-for-agent

- [ ] Fehlerquote (5xx) und Verzögerung des ERP-Mocks sind einstellbar, auch der Fall „gebucht, aber Antwort verloren“
- [ ] Hangfire wiederholt den Buchungsschritt. Bleibt er dauerhaft erfolglos, geht der Vorgang in `Fehlgeschlagen` und lässt sich im Hangfire-Dashboard erneut anstoßen.
- [ ] Ein Integrationstest an Teststelle 1 zeigt: Auch bei erzwungenen Fehlern und verlorenen Antworten entsteht pro Vorgang genau eine Buchung
