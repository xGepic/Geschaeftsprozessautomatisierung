---
status: accepted
---

# Eigener Zustandsautomat mit Hangfire statt Workflow-Engine

Jeder Vorgang hat einen eigenen Zustandsautomaten, der im .NET-Kern persistiert ist. Hangfire (LGPL, Storage in SQL Server) führt die Hintergrundschritte aus und wiederholt fehlgeschlagene Schritte. Der Warteschritt für den Menschen ist einfach der Zustand `Prüffall`, den die Prüfoberfläche weiterschaltet. Für eine lokale Einzelplatz-Demo mit einer GPU ist das der geringste Lernaufwand. Den Audit-Trail liefern die eigenen Vorgangsereignisse, ohne eine zweite Wahrheit in einer Engine.

## Considered Options

- **Temporal (MIT):** Jeder Vorgang wäre ein Workflow, die Prüfoberfläche schickt ein Signal, und die Event History in der Temporal-UI wäre ein starkes Schaufenster fürs Portfolio. Verworfen wegen eines zusätzlichen Containers, der Regeln für deterministischen Code und einer Aspire-Anbindung, die es nur als Community-Paket gibt.
- **MassTransit mit Sagas:** v9 ist kommerziell, der Support für v8 endet am 31.12.2026, und es braucht eine Queue, die hier nichts bringt.
- **Elsa Workflows:** schwergewichtig, der Designer kann nur Flowcharts, und im verteilten Betrieb ist Elsa an MassTransit 8 gebunden.

## Consequences

- Zustandsübergänge, Wiederholungen ganzer Vorgänge und Zeitüberschreitungen gibt es nicht fertig aus einer Engine. Sie sind eigener Code im Kern und müssen über die Vorgangs-Schnittstelle getestet werden.
- Hangfire legt die Datenbank fest: Kostenlos und offiziell unterstützt sind nur SQL Server und In-Memory. PostgreSQL ginge nur über ein Community-Paket.
- Ein späterer Wechsel zu Temporal bleibt möglich, weil die Schritte (Auslesen, Prüfen, Buchen) als eigenständige Operationen gebaut sind. Er erfordert aber einen Umbau der Vorgangssteuerung.
