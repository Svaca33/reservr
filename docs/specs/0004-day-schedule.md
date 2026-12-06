# Spec 0004: Day schedule

## Problem

A staff member needs to know who comes on a given day, when, and on which lanes. Reservr can create and cancel reservations, but it cannot show any of them, so the staff member has no way to see the day ahead. A colleague may create or cancel a reservation at any moment, so a view that has to be reloaded by hand or polled is out of date as soon as it is shown.

## Solution

The staff member opens the day schedule of one day: all lanes, and every reservation of that day with its customer's name, phone, email, note and lane bookings. A reservation belongs to a day when any of its lane bookings overlaps that calendar day in Europe/Prague, even outside opening hours, so a reservation made at an unusual hour is never hidden. Cancelled reservations are left out. The day schedule also carries the day's opening hours (08:00–24:00 for now), so that a future scheduler in the UI can draw its time axis and work out the free time on each lane itself.

The day schedule is live. A client that asks for a stream gets the current day schedule at once and a new one whenever it changes, within 5 seconds of the change, so a colleague's new or cancelled reservation and a new lane appear without reloading or polling. This spec is the first live query and brings the shared mechanism that every later live query uses (ADR 0006).

This spec depends on spec 0002 (`POST /lanes` returns `201` with the new lane's `id`), spec 0001 (`POST /reservations` returns `201` with the new reservation's `id`) and spec 0003 (`POST /reservations/{id}/cancellation` returns `204`).

## User stories

1. As a staff member, I want to see all reservations of one day with their lanes and times, so that I know who comes when and on which lanes. (R3, R4, R5, R6)
2. As a staff member, I want to see every lane, including lanes with nothing booked, and the day's opening hours, so that a scheduler can show where and when a lane is free. (R1, R7)
3. As a staff member, I want cancelled reservations left out, so that the day schedule shows only customers who will come. (R2)
4. As a staff member, I want the customer's phone, email and note with each reservation, so that I can call a customer who is late. (R3)
5. As a staff member, I want the day schedule to update by itself when a colleague creates or cancels a reservation or creates a lane, so that I never act on an outdated view. (R8)
6. As a staff member, I want a reservation booked outside opening hours or across midnight to show up, so that a mistyped time cannot hide a reservation. (R5)

## Rules and examples

Unless an example says otherwise:

- Now is 2026-12-05 17:30 Europe/Prague (UTC+01:00), fixed through `Clock:FixedNow` as in spec 0001.
- All times are Europe/Prague local times on 2026-12-06.
- Each example starts with the staff member creating the lanes it names through `POST /lanes`, and uses the `id`s that call returns.
- Lane numbers in the examples ("lane 1", "lane 2") are only labels within that example. Each test uses lane numbers that no other test in the same run uses, and never 1 or 999, which are set aside for R2.E1 and R2.E2 in spec 0002. Where an example relies on the order of lane numbers, the labels keep that order.
- Every reservation in a situation ("A", "B") is created beforehand through `POST /reservations` with a customer named "Jan Novák" and no phone, email or note, and the example uses the `id` that call returns.
- "Cancelled" means cancelled through `POST /reservations/{id}/cancellation`.
- "The day schedule of D" means `GET /day-schedules/D` with `Accept: application/json`.
- The tests share one database, so a day schedule also holds lanes and reservations of other tests. An expected outcome therefore says only which of the example's own lanes and reservations a day schedule contains, and in which order relative to each other, except where it states the whole list.
- The Guards column names the faulty behaviour the example catches.

### R1 - The day schedule lists every lane, including lanes with nothing booked that day, ordered by lane number.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R1.E1 | Lanes 3, 1 and 2 are created in this order; none has a reservation on 2026-12-06 | Get the day schedule of 2026-12-06 | 200. `lanes` contains lanes 1, 2 and 3, in this order relative to each other, each with its `id` and `number` | Lanes without a reservation are left out, or lanes are listed in the order they were created. |

### R2 - A cancelled reservation is not in the day schedule.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R2.E1 | Reservation A has lane 1 18:00–20:00 and is cancelled | Get the day schedule of 2026-12-06 | 200. `reservations` does not contain A | A cancelled reservation is shown as if the customer will come. |
| R2.E2 | Reservation A had lane 1 18:00–20:00 and was cancelled; reservation B was then created with lane 1 18:00–20:00 | Get the day schedule of 2026-12-06 | 200. `reservations` contains B and does not contain A | The cancelled and the new reservation are both shown on the same lane at the same time. |

### R3 - Each reservation in the day schedule carries its id, its customer's name, phone and email, its note and all its lane bookings.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R3.E1 | Reservation A for customer "Jan Novák", phone `+420 777 123 456`, email `jan@example.cz`, note "Narozeniny", with lane 1 18:00–20:00 and lane 2 18:00–20:00 | Get the day schedule of 2026-12-06 | 200. `reservations` contains A with `id` as `POST /reservations` returned it, `customer` `{ name: "Jan Novák", phone: "+420 777 123 456", email: "jan@example.cz" }`, `note` "Narozeniny" and `laneBookings` lane 1 and lane 2, each `start` `2026-12-06T17:00:00Z`, `end` `2026-12-06T19:00:00Z` | Contact details or the note are missing, or times are not in UTC. |
| R3.E2 | Reservation A for customer "Jan Novák" with no phone, email or note, with lane 1 18:00–20:00 | Get the day schedule of 2026-12-06 | 200. A has `customer.phone`, `customer.email` and `note` all `null` | Missing optional values are left out of the body or returned as empty strings. |

### R4 - A day schedule can be shown for any day, past or future.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R4.E1 | Now is 2026-12-05 17:30 Europe/Prague | Get the day schedule of 2026-12-04 | 200. `reservations` is `[]` | A past day is refused. |
| R4.E2 | Reservation A has lane 1 on 2030-06-15 18:00–20:00 | Get the day schedule of 2030-06-15 | 200. `reservations` contains A | A day far ahead is refused or limited. |

R4.E1 can state the whole list because no lane booking can start before now (spec 0001 R4), so no test can create a reservation on 2026-12-04.

### R5 - A reservation is in the day schedule of every day whose calendar day [00:00, 24:00) Europe/Prague overlaps at least one of its lane bookings, with all its lane bookings, even outside opening hours.

A calendar day in Europe/Prague lasts 23 or 25 hours on the days the clocks change. A lane booking that only touches a day does not overlap it.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R5.E1 | Reservation A has lane 1 18:00–20:00 | Get the day schedules of 2026-12-05, 2026-12-06 and 2026-12-07 | Only the day schedule of 2026-12-06 contains A | A reservation shows up on the wrong day or on every day. |
| R5.E2 | Reservation A has lane 1 2026-12-06 00:00–01:00 | Get the day schedules of 2026-12-05 and 2026-12-06 | 2026-12-06 contains A; 2026-12-05 does not | Days are cut in UTC instead of in Europe/Prague. |
| R5.E3 | Reservation A has lane 1 2026-12-06 23:00 – 2026-12-07 00:00 | Get the day schedules of 2026-12-06 and 2026-12-07 | 2026-12-06 contains A; 2026-12-07 does not | A lane booking that only touches the next day counts as overlapping it. |
| R5.E4 | Reservation A has lane 1 2026-12-06 23:00 – 2026-12-07 01:00 | Get the day schedules of 2026-12-06 and 2026-12-07 | Both contain A, each with `start` `2026-12-06T22:00:00Z` and `end` `2026-12-07T00:00:00Z` | A lane booking across midnight is missing from one day or cut at midnight. |
| R5.E5 | Reservation A has lane 1 06:00–07:30, before opening hours | Get the day schedule of 2026-12-06 | 200. `reservations` contains A | A reservation outside opening hours is hidden. |
| R5.E6 | Reservation A has lane 1 2027-06-15 00:00–01:00 Europe/Prague (UTC+02:00) | Get the day schedules of 2027-06-14 and 2027-06-15 | 2027-06-15 contains A with `start` `2027-06-14T22:00:00Z`; 2027-06-14 does not | Days are cut with a fixed UTC+01:00 offset that ignores summer time. |
| R5.E7 | Reservation A has lane 1 2026-12-06 22:00–24:00 and lane 2 2026-12-06 23:00 – 2026-12-07 01:00 | Get the day schedule of 2026-12-07 | 200. `reservations` contains A with both lane bookings | Only the lane bookings that overlap the day are returned. |

### R6 - Reservations are ordered by the start of their earliest lane booking, then by the lowest lane number among the lane bookings with that start; the lane bookings of a reservation are ordered by start, then by lane number.

The order of reservations is unambiguous, because two reservations cannot start at the same time on the same lane without a conflict.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R6.E1 | Created in this order: reservation A with lane 1 19:00–21:00, reservation B with lane 2 18:00–20:00, reservation C with lane 1 18:00–19:00 | Get the day schedule of 2026-12-06 | 200. `reservations` contains C, B and A, in this order relative to each other | Reservations are in the order they were created, or a tie in start is broken by something other than the lane number. |
| R6.E2 | Reservation A was sent with lane bookings in the order lane 1 18:30–20:00, lane 3 18:00–20:00, lane 2 18:00–20:00 | Get the day schedule of 2026-12-06 | 200. A's `laneBookings` are lane 2, lane 3, lane 1, in this order | Lane bookings keep the order of the create request. |

### R7 - The day schedule carries the opening hours of its day, 08:00–24:00 Europe/Prague, as instants in UTC.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R7.E1 | — | Get the day schedule of 2026-12-06 | 200. `date` `"2026-12-06"`, `opensAt` `2026-12-06T07:00:00Z`, `closesAt` `2026-12-06T23:00:00Z` | Opening hours are returned as UTC wall-clock times or are missing. |
| R7.E2 | — | Get the day schedule of 2027-06-15 | 200. `opensAt` `2027-06-15T06:00:00Z`, `closesAt` `2027-06-15T22:00:00Z` | Opening hours ignore summer time. |

### R8 - A stream of the day schedule sends the current day schedule as soon as it opens and a new one after every change to it, within 5 seconds of the `2xx` response to the command that changed it.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R8.E1 | — | Open the stream of 2026-12-06 | Within 5 seconds an event `snapshot` arrives whose data equals the body of the day schedule of 2026-12-06 | The stream waits for the first change before sending anything, or sends a different shape. |
| R8.E2 | The stream of 2026-12-06 is open and its first snapshot has been read | Create reservation A with lane 1 18:00–20:00 | Within 5 seconds of the `201`, a snapshot arrives that contains A | A new reservation reaches open streams late or never. |
| R8.E3 | Reservation A has lane 1 18:00–20:00; the stream of 2026-12-06 is open and its first snapshot, which contains A, has been read | Cancel A | Within 5 seconds of the `204`, a snapshot arrives that does not contain A | A cancellation does not reach open streams. |
| R8.E4 | The stream of 2026-12-06 is open and its first snapshot has been read | Create lane 1 | Within 5 seconds of the `201`, a snapshot arrives whose `lanes` contains lane 1 | A new lane does not reach open streams. |

### R9 - A day that does not exist or is not written as `yyyy-MM-dd` is refused.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R9.E1 | — | Send `GET /day-schedules/2026-02-30` | 404 | A date that does not exist returns 400, 500 or another day. |
| R9.E2 | — | Send `GET /day-schedules/abc` | 404 | A value that is not a date returns 400 or 500. |

## Interface

The behaviour is checked through the HTTP API.

### Create lane (prerequisite from spec 0002)

`POST /lanes`

The examples use it to set up their situation and, in R8.E4, as the change a stream observes. Its inputs, rules and other outcomes belong to spec 0002.

| Outcome | Response |
|---|---|
| Created | `201 Created`; the body has the new lane's `id` |

### Create reservation (prerequisite from spec 0001)

`POST /reservations`

The examples use it to set up their situation and, in R8.E2, as the change a stream observes. Its inputs, rules and other outcomes belong to spec 0001.

| Outcome | Response |
|---|---|
| Created | `201 Created`; the body has the new reservation's `id` |

### Cancel reservation (prerequisite from spec 0003)

`POST /reservations/{id}/cancellation`

The examples use it to set up their situation and, in R8.E3, as the change a stream observes. Its inputs, rules and other outcomes belong to spec 0003.

| Outcome | Response |
|---|---|
| Cancelled | `204 No Content` |

### Get day schedule

`GET /day-schedules/{date}`

Inputs:

- `date` (route): a calendar day in Europe/Prague, written exactly as `yyyy-MM-dd`, for example `2026-12-06`. Any day, past or future.
- `Accept` (header): `text/event-stream` asks for the stream; `application/json` or no `Accept` header asks for one day schedule.

The day schedule (the `200` body, and the data of every `snapshot` event) is:

- `date`: the day, as `"yyyy-MM-dd"`.
- `opensAt`, `closesAt`: the start and end of the day's opening hours (08:00–24:00 Europe/Prague) as instants in UTC with `Z` (R7).
- `lanes`: every lane, as `{ id, number }`, ordered by number ascending (R1).
- `reservations`: every reservation that is not cancelled and has a lane booking overlapping the calendar day in Europe/Prague (R2, R5), ordered as R6 states. Each is `{ id, customer: { name, phone, email }, note, laneBookings: [{ laneId, start, end }] }` with all its lane bookings, ordered as R6 states (R3). `phone`, `email` and `note` are `null` when not given. Times are in UTC with `Z`. A lane booking refers to its lane by `laneId`; the lane's number is in `lanes`.

| Outcome | Response |
|---|---|
| Day schedule (`Accept: application/json` or none) (R1–R7) | `200 OK`, the day schedule as JSON. `reservations` is `[]` when the day has none. |
| Stream (`Accept: text/event-stream`) (R8) | `200 OK`, a stream of server-sent events. Each event has `event: snapshot` and the day schedule as JSON in its data. The first event arrives as soon as the stream opens; a new one arrives within 5 seconds of the `2xx` response to every command that changes the day schedule. When a change leaves the day schedule as it was, no event need be sent. Keep-alive comments and their interval are not part of the contract. |
| A day that does not exist or is not written as `yyyy-MM-dd`, with either `Accept` (R9) | `404 Not Found` |

### Setting the clock in tests

Now comes from the time provider of spec 0001. A test fixes it with `Clock:FixedNow` (for example `Clock__FixedNow=2026-12-05T17:30:00+01:00`) when it starts the API, outside Production only. One API instance with now at 2026-12-05 17:30 Europe/Prague serves every example. Now affects only which reservations a test can create (spec 0001 R4); the day schedule itself does not depend on now.

## Decisions

- New term **Day schedule**: all **Lanes** of a **Venue** together with the **Reservations** that occupy them on one day (avoid: agenda, overview, timetable, scheduler, which is the UI component that shows it). - The glossary had no word for the view, and "scheduler" names the UI, not the data.
- New term **Opening hours**: the part of each day during which the **Lanes** are open to **Customers**; for now 08:00–24:00 Europe/Prague every day (avoid: working hours, business hours). - Spec 0001 already says "opening hours"; they belong to the lanes, not the venue, because one venue can run bowling, billiards and a children's play area with different hours.
- ADR 0004 gains a point under "Bowling only": opening hours belong to the lanes, not to the venue, and with a second sport each sport has its own. - The venue this is built for has different hours for each of its sports; the group that carries them is named only at the ADR 0004 trigger.
- New ADR 0006: queries a screen shows are live, pushed as snapshots over server-sent events, driven by domain events delivered through PostgreSQL `LISTEN/NOTIFY`. - The UI is to avoid reloading and polling everywhere, so this needs one shared mechanism rather than one per screen.
- ADR 0001 stays in force: no repository layer and no MediatR; domain events are dispatched by Reservr's own small dispatcher. - The only consumers of domain events so far are live queries; MediatR may be reconsidered in its own ADR once domain event handlers arrive.
- Queries are live by default, and a query slice may opt out of being live. - Most screens need live data, but some queries may not.
- Live updates use server-sent events, not WebSockets or SignalR. - Data flows only from server to client, since commands stay HTTP `POST`s (ADR 0001); the browser's `EventSource` reconnects by itself, and SSE passes proxies and HTTP/2 without a client library or a protocol of its own.
- A stream sends the whole query result (a snapshot), first when it opens and then after every change to the result, not deltas or a bare "changed" signal. - The client only replaces what it shows; a reconnect brings a fresh snapshot, so nothing can be missed and no event ids, versions or replay are needed; a bare signal would mean reloading.
- The stream and the one-off day schedule share one route and differ by `Accept`. - `EventSource` sends `Accept: text/event-stream` by itself, and one route keeps one query in one slice (ADR 0001).
- Entities record domain events (lane created, reservation created, reservation cancelled) in the domain; the same transaction that saves them publishes them through PostgreSQL `pg_notify` as their type and id only, and each API instance listens on one connection and hands them to live queries in process. - Notifications are delivered only after commit, so a rolled-back change is never announced, and they reach every API instance without new infrastructure.
- A live query declares which domain events concern it; on such an event it queries its result again and sends it if it changed. The day schedule listens to lane created, reservation created and reservation cancelled. - The query is the single place that knows what it shows.
- Notifications carry no data, and a snapshot is always queried again in the subscriber's context. - When Venue arrives (ADR 0005), its isolation then covers streams too.
- `LISTEN/NOTIFY` is not durable, so after its listening connection is lost an API instance queries every open live query again; reactions that must happen (such as emails) will need a transactional outbox in their own ADR. - Snapshots make a lost notification harmless for live queries, but not for reactions.
- The day schedule is one query that carries everything the future scheduler screen needs (backend for frontend): lanes, reservations and opening hours. - One live stream then drives the whole screen, and the client works out free time from it.
- A reservation belongs to every day whose calendar day [00:00, 24:00) Europe/Prague overlaps at least one of its lane bookings, regardless of opening hours. - Opening hours are not enforced when a reservation is created (spec 0001), so filtering by them would hide a reservation made at an unusual hour, for example a mistyped 06:00 instead of 18:00.
- A reservation is returned with all its lane bookings, also those outside the day. - A reservation is one whole; the scheduler shows only what falls on its axis.
- Opening hours are fixed at 08:00–24:00 Europe/Prague every day and returned as `opensAt` and `closesAt` in UTC. - The scheduler draws its time axis from them; making them configurable is a later feature.
- Cancelled reservations are left out. - The day schedule answers who will come, and a cancelled reservation no longer occupies its lane.
- Each reservation carries its customer's name, phone and email and its note. - The staff member can call a customer who is late, and the note often concerns the visit.
- Any day can be shown, past or future, with no limit. - Reservations can be created with no limit ahead (spec 0001), and past days show what was played.
- Lanes are ordered by lane number; reservations by the start of their earliest lane booking, then by the lowest lane number among the lane bookings with that start; lane bookings by start, then by lane number. - The list reads top-down as who comes when, and the order is unambiguous.
- Lane bookings refer to their lane by `laneId`, and the lane's number is found in `lanes`. - The lane is not repeated in every lane booking.
- A day that does not exist or is not written as `yyyy-MM-dd` returns `404`, also for the stream. - The day is in the URL, so the resource is missing; this matches a route id that is not a GUID in spec 0003.
- A stream must deliver a change within 5 seconds of the `2xx` response to the command, and its first snapshot within 5 seconds of opening. - "Arrives" can only be checked with a time limit.
- Sending no snapshot when a change leaves the result as it was gets no example. - An extra snapshot does not harm the venue.
- Examples say only which of their own lanes and reservations a day schedule contains, and in which relative order, except for a past day. - The tests share one database and nothing can be deleted through the API (ADR 0003); no test can create a reservation on a past day.
- New: domain events on lanes and reservations, the shared infrastructure for live queries (publishing domain events on save, one listening connection per API instance, an in-process dispatcher, server-sent event streams), and a get-day-schedule slice in the reservations area. The create-lane, create-reservation and cancel-reservation slices are unchanged apart from their entities recording domain events.

## Out of scope

- Filtering the day schedule.
- Searching for a customer.
- Paging.
- Export.
- Printing.
- Reading one reservation (`GET /reservations/{id}`).
- Free lanes and times worked out by the server.
- Several days in one request (a week or a date range).
- Marking that a customer came or did not come (no-show).
- UI for staff members and the customer web, including customers viewing their own reservations.
- Authentication and authorisation.
- Who created or cancelled a reservation, and when.
- Creating or changing reservations from the scheduler.
- Showing cancelled reservations.
- Making `GET /lanes` live.
- Durable handling of domain events (outbox) for reactions such as emails.
- Domain event handlers inside the transaction, and MediatR.
- Configurable opening hours, and opening hours for each sport or area of a venue.
- Billiards, the children's play area and other sports (ADR 0004).

## Open questions

None.
