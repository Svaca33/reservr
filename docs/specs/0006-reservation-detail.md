# Spec 0006: Reservation detail

## Problem

A staff member looks at the day schedule and clicks a reservation to see it on its own: who the customer is and how to reach them, the note, and which lanes are booked when. Reservr has no way to read one reservation, so a client would have to find it in a day schedule. That is impossible when the reservation was cancelled meanwhile, because the day schedule leaves cancelled reservations out. Creating a reservation already returns a `Location` that points to the reservation, but nothing answers there.

## Solution

The staff member gets the detail of one reservation by its id: the reservation contact details, the note, whether it is cancelled, and every lane booking with its lane's id and number and its time range. The detail has the same shape as a reservation in the day schedule, so a client shows both the same way. The lane number comes with each lane booking, so the detail needs no other request. A cancelled reservation is still shown, marked as cancelled, so a staff member who opens a reservation a colleague has just cancelled sees what happened instead of an error. An unknown id returns 404.

This spec depends on spec 0002 (`POST /lanes` returns `201` with the new lane's `id`), spec 0001 (`POST /reservations` returns `201` with the new reservation's `id`) and spec 0003 (`POST /reservations/{id}/cancellation` returns `204`).

## User stories

1. As a staff member, I want to open one reservation from the day schedule and see its customer's name, phone and email and its note, so that I can contact the customer and prepare what they asked for. (R1)
2. As a staff member, I want to see each lane of the reservation by its number with its times, in the same order as the day schedule shows them, so that I can tell the customer where and when they play. (R1, R2)
3. As a staff member, I want a reservation that was cancelled to show as cancelled rather than as missing, so that I know a colleague cancelled it and do not take it for an error. (R3)
4. As a staff member, I want an unknown reservation to be reported as not found, so that a wrong link never shows someone else's data or an error page. (R4)

## Rules and examples

Unless an example says otherwise:

- Now is 2026-12-05 17:30 Europe/Prague (UTC+01:00), fixed through `Clock:FixedNow` as in spec 0001.
- All times are Europe/Prague local times on 2026-12-12 (UTC+01:00).
- Each example starts with the staff member creating the lanes it names through `POST /lanes`, and uses the `id`s that call returns.
- Lane numbers in the examples ("lane 1", "lane 2") are only labels within that example. Each test uses lane numbers that no other test in the same run uses, and never 1 or 999, which are set aside for R2.E1 and R2.E2 in spec 0002. An expected `laneNumber` is the number the test gave that lane.
- Each reservation is created beforehand through `POST /reservations`, and the example uses the `id` that call returns.
- "Get the detail of X" means `GET /reservations/{id}` with X's `id`.
- The Guards column names the faulty behaviour the example catches.

### R1 - The detail of a reservation carries its reservation contact details, its note, whether it is cancelled, and every lane booking with its lane's id and number and its time range in UTC.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R1.E1 | Reservation A for "Jana Nováková", phone "+420 777 123 456", email "jana@example.cz", note "Narozeniny, 8 osob", with lane 3 18:00–20:00 and lane 4 18:00–20:00 | Get the detail of A | 200; `id` is A's id; `customer` is `{ "name": "Jana Nováková", "phone": "+420 777 123 456", "email": "jana@example.cz" }`; `note` "Narozeniny, 8 osob"; `isCancelled` false; `laneBookings` has two items, each with `start` "2026-12-12T17:00:00Z" and `end` "2026-12-12T19:00:00Z": one with lane 3's `laneId` and `laneNumber`, one with lane 4's | A field is missing, the lane number is left out, or times are sent in local time or without `Z`. |
| R1.E2 | Reservation B for "Petr Svoboda" with no phone, email or note, with lane 1 10:00–11:00 | Get the detail of B | 200; `customer` is `{ "name": "Petr Svoboda", "phone": null, "email": null }`; `note` null; `laneBookings` has one item with lane 1, `start` "2026-12-12T09:00:00Z", `end` "2026-12-12T10:00:00Z" | A value that was not given is omitted or sent as `""` instead of `null`. |

### R2 - The lane bookings of the detail are ordered by start, then by lane number, as in the day schedule (spec 0004 R6).

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R2.E1 | Reservation A was sent with lane bookings in the order lane 1 18:30–20:00, lane 3 18:00–20:00, lane 2 18:00–20:00 | Get the detail of A | 200; `laneBookings` are lane 2, lane 3, lane 1, in this order | Lane bookings keep the order of the create request, or a tie in start is broken by something other than the lane number. |

### R3 - A cancelled reservation has a detail like any other, marked as cancelled, with all its lane bookings.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R3.E1 | Reservation A with lane 2 18:00–20:00, cancelled through `POST /reservations/{id}/cancellation` | Get the detail of A | 200; `isCancelled` true; `laneBookings` still has the lane booking of lane 2 18:00–20:00 | A cancelled reservation returns 404 as if it did not exist, is not marked, or loses its lane bookings. |

### R4 - An unknown reservation, or an id that is not a GUID, returns 404.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R4.E1 | No reservation has id `0193a5b2-0000-7000-8000-000000000000` | Send `GET /reservations/0193a5b2-0000-7000-8000-000000000000` | 404, problem details | An unknown reservation returns 200 with empty fields, or 500. |
| R4.E2 | — | Send `GET /reservations/abc` | 404 | A route id that is not a GUID returns 400 or 500. |

## Interface

The behaviour is checked through the HTTP API.

### Create lane (prerequisite from spec 0002)

`POST /lanes`

The examples use it only to set up their situation. Its inputs, rules and other outcomes belong to spec 0002.

| Outcome | Response |
|---|---|
| Created | `201 Created`; the body has the new lane's `id` |

### Create reservation (prerequisite from spec 0001)

`POST /reservations`

The examples use it only to set up their situation. Its inputs, rules and other outcomes belong to spec 0001. Its `Location` header points to the detail of this spec.

| Outcome | Response |
|---|---|
| Created | `201 Created`; the body has the new reservation's `id` |

### Cancel reservation (prerequisite from spec 0003)

`POST /reservations/{id}/cancellation`

The examples use it only to set up their situation (R3.E1). Its inputs, rules and other outcomes belong to spec 0003.

| Outcome | Response |
|---|---|
| Cancelled | `204 No Content` |

### Get reservation detail

`GET /reservations/{id}`

Inputs:

- `id` (route): the reservation's id, as `POST /reservations` returned it. The route accepts only a GUID.

The detail (the `200` body) is `{ id, customer: { name, phone, email }, note, isCancelled, laneBookings: [{ laneId, laneNumber, start, end }] }`:

- `customer`: the reservation contact details; `phone` and `email` are `null` when not given.
- `note`: the note, or `null` when not given.
- `isCancelled`: `true` when the reservation is cancelled, otherwise `false`.
- `laneBookings`: every lane booking of the reservation, ordered by start, then by lane number (R2). `laneId` and `laneNumber` are its lane's id and lane number; `start` and `end` are its time range as instants in UTC with `Z`.

| Outcome | Response |
|---|---|
| The reservation exists, cancelled or not (R1, R2, R3) | `200 OK`, the detail as JSON |
| Unknown reservation, including one of another venue (R4.E1) | `404 Not Found`, problem details |
| An id that is not a GUID (R4.E2) | `404 Not Found` |

The detail is not live: a request with `Accept: text/event-stream` is not part of the contract.

### Setting the clock in tests

Now comes from the time provider of spec 0001. A test fixes it with `Clock:FixedNow` (for example `Clock__FixedNow=2026-12-05T17:30:00+01:00`) when it starts the API, outside Production only. One API instance with now at 2026-12-05 17:30 Europe/Prague serves every example. Now affects only which reservations a test can create (spec 0001 R4) and cancel (spec 0003 R2); the detail itself does not depend on now.

## Decisions

- Reading one reservation is a new query use case, `GET /reservations/{id}`, the route the `Location` of `POST /reservations` already points to. - The staff member opens one reservation from the day schedule, and a query is its own slice (ADR 0001).
- The detail is not live: it opts out of ADR 0006, as that ADR allows, and does not answer `Accept: text/event-stream`. ADR 0006 stays in force. - Live updating of the detail is out of scope and gets its own ticket later, as `GET /lanes` does.
- The detail has the shape of a reservation in the day schedule (`id`, `customer` with `name`, `phone` and `email`, `note`, `laneBookings` with `laneId`, `start` and `end`), adding `isCancelled` and each lane booking's `laneNumber`. - A client shows a reservation the same way in both places.
- Each lane booking carries its lane's `laneNumber`. - The detail has no `lanes` list as the day schedule does, and the staff member reads lanes by number without another request.
- Values not given are `null`, not omitted and not `""`, and times are instants in UTC with `Z`. - As in the day schedule (spec 0004 R3).
- Lane bookings are ordered by start, then by lane number. - The detail shows them in the same order as the day schedule (spec 0004 R6).
- A cancelled reservation returns `200` with `isCancelled: true` and all its lane bookings, not `404`. - A cancellation keeps the reservation; a staff member who opens a reservation a colleague has just cancelled must see that it was cancelled, not a missing reservation. This makes the kept reservation observable for the first time (spec 0003).
- Who cancelled a reservation, and when, is not in the detail. - It is not stored.
- An unknown reservation, including one of another venue (ADR 0005), returns `404` with problem details, and an id that is not a GUID returns `404`. - As for cancelling (spec 0003 R4) and correcting contact details (spec 0005 R6).
- The examples use now 2026-12-05 17:30 Europe/Prague and reservations on 2026-12-12, so one API instance with the fixed now of the other specs serves them. - The detail does not depend on now; the reservations only have to be creatable and cancellable.
- No new or changed domain term: the detail speaks of the reservation, its reservation contact details, its note and its lane bookings, and "přehled dne" is the day schedule. - The glossary already has every term.
- New: a get-reservation query slice in the reservations area that reads the reservation, its lane bookings and their lanes' numbers straight from the database into its own response. No domain, schema or other slice changes. - A query returns data shaped for its screen without going through the domain (ADR 0001).

## Out of scope

- Editing a reservation from its detail.
- A history of changes to a reservation.
- Live updating of the detail (`Accept: text/event-stream`); it comes in its own ticket.
- The UI (scheduler).
- Who cancelled a reservation, and when.

## Open questions

None.
