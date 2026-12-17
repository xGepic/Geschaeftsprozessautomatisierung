# 03: Durchstich: Upload bis Buchung

**What to build:** Der erste durchgehende Weg durch das System. Ein Befehl startet über den Aspire-AppHost den .NET-Kern, den ERP-Mock, den Python-Dienst und SQL Server. Der Sachbearbeiter lädt in der Blazor-Oberfläche eine oder mehrere Rechnungen hoch. Für jede entsteht ein Vorgang, Hangfire führt das Auslesen aus, und der Vorgang wird mit Idempotenz-Key im ERP-Mock gebucht. Die Vorgangsliste zeigt den Zustand. Prüfregeln gibt es in diesem Ticket noch nicht.

**Blocked by:** 02 (Rechnungsschema und Extraktionsdienst)

**Status:** done (Traces im Aspire-Dashboard noch per Hand zu prüfen)

- [x] Der Aspire-AppHost startet Kern, ERP-Mock, Python-Dienst (`AddUvicornApp`, `WithUv`) und SQL Server. Ollama wird per URL eingebunden.
- [x] Die Zeitgrenzen für Aufrufe an den Python-Dienst sind auf mehrere Minuten angehoben, die Parallelität ist auf 1–2 begrenzt
- [x] Zustandsautomat des Vorgangs (`Eingegangen`, `Ausgelesen`, `Gebucht`, `Prüffall`, `Freigegeben`, `Abgelehnt`, `Fehlgeschlagen`), persistiert über EF Core, Schritte laufen als Hangfire-Jobs
- [x] Jeder Schritt schreibt ein Vorgangsereignis
- [x] Die Originale liegen per SHA-256-Hash auf einem Volume. Wird dieselbe Datei erneut hochgeladen, verweist das System auf den bestehenden Vorgang.
- [x] Der ERP-Mock bucht mit dem Header `Idempotency-Key` (Vorgangs-ID). Kommt ein bekannter Key erneut, liefert er die bestehende Buchung zurück.
- [x] Der Kern spricht das Zielsystem nur über eine Adapter-Schnittstelle an (Lieferanten, Bestellungen, buchen)
- [x] Die Blazor-Seite bietet Upload für mehrere Dateien und eine Vorgangsliste mit Zustand
- [ ] Logs und Traces von Kern und Python-Dienst erscheinen im Aspire-Dashboard, das Hangfire-Dashboard ist erreichbar (Dashboard erreichbar; Traces nicht geprüft, die Telemetrie-API verlangt Login)
- [x] Teststelle 1 ist eingerichtet: Integrationstests über die Vorgangs-Schnittstelle mit SQL Server per Testcontainers und einer Attrappe des Extraktionsdienstes. Abgedeckt sind Buchung, Dublette per Hash und Idempotenz.
