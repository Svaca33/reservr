# Queries a screen shows are live, pushed as snapshots over server-sent events

Staff members work in a shared back office where a colleague may create or cancel a reservation at any moment, and the UI is to avoid reloading and polling everywhere. So every query a screen shows is live by default: a client that asks with `Accept: text/event-stream` on the query's own route gets the whole result at once and again after every change to it. A query slice may opt out of being live. Changes are announced by domain events, which the transaction that saves them publishes through PostgreSQL `LISTEN/NOTIFY`, so live queries work across API instances without new infrastructure.

## Considered Options

- **WebSockets or SignalR**: rejected. Data flows only from server to client, because commands stay plain HTTP requests (`POST`, or `PATCH` for edits per ADR 0007); WebSockets would need reconnection, keep-alive and a protocol of our own, and SignalR adds a protocol and a client library built for two-way RPC.
- **Deltas** (`reservation-created`, `reservation-cancelled`) over an initial snapshot: rejected. The client would have to merge them, the server would need ordering, versions and replay of missed events, and every query would need its own set of events.
- **A bare "changed" signal** that the client answers by reloading: rejected, because it is the reloading this decision avoids.
- **An in-process event bus**: rejected, because it works with one API instance only. **Redis or a message broker**: rejected as new infrastructure nothing else needs yet.

## Consequences

- Entities in `Reservr.Domain` record domain events as plain records when the change happens. Saving them publishes each, in the same transaction, through `pg_notify` as its type and id only, so a rolled-back change is never announced.
- Each API instance holds one listening connection and hands the events to an in-process dispatcher. There is no MediatR (ADR 0001 stays in force); it may be reconsidered in its own ADR once domain event handlers arrive.
- A live query declares which domain events concern it. On such an event it queries its result again and sends it when it changed. The stream, the server-sent events, the listening connection and keep-alive are shared infrastructure, so a slice adds only the events it listens to and the function that produces its result.
- A snapshot is always queried again in the subscriber's context, and notifications carry no data, so the venue isolation of ADR 0005 covers streams too.
- `LISTEN/NOTIFY` is not durable: a listener that is disconnected misses notifications. After its listening connection is lost, an API instance queries every open live query again, and a reconnecting client gets a fresh snapshot, so nothing is missed. Reactions that must happen, such as an email on cancellation, need a transactional outbox, decided in its own ADR.
- Existing queries become live in their own tickets; `GET /lanes` is not live yet.
