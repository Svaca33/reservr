# Spec 0003: Cancel reservation

## Problem

A customer phones the venue to say they will not come. The staff member taking the call has no way to cancel the reservation in Reservr, so its lanes stay booked and cannot be offered to another customer.

## Solution

The staff member cancels the reservation. Its lane bookings stop occupying their lanes at once, so the same lanes and times can be booked again straight away. A reservation can be cancelled only until its earliest lane booking starts. Cancelling a reservation that is already cancelled succeeds and changes nothing. The cancelled reservation is kept, not deleted, so that later features can build on it.

This spec depends on spec 0002 (`POST /lanes` returns `201` with the new lane's `id`) and spec 0001 (`POST /reservations` returns `201` with the new reservation's `id`, or `409` when a lane booking conflicts).

## User stories

1. As a staff member, I want to cancel a reservation when the customer calls to say they will not come, so that its lanes can be booked by another customer. (R1, R4)
2. As a staff member, I want Reservr to refuse cancelling a reservation that has already started, so that a game that is being played is not rewritten as cancelled. (R2)
3. As a staff member, I want cancelling twice to be harmless, so that a double click, a retried request or a colleague cancelling at the same moment never fails or frees someone else's lanes. (R3)

## Rules and examples

Unless an example says otherwise:

- Now is 2026-12-05 17:30 Europe/Prague (UTC+01:00), fixed through `Clock:FixedNow` as in spec 0001.
- All times are Europe/Prague local times on 2026-12-05.
- Each example starts with the staff member creating the lanes it names through `POST /lanes`, and uses the `id`s that call returns.
- Lane numbers in the examples ("lane 1", "lane 2") are only labels within that example. Each test uses lane numbers that no other test in the same run uses, and never 1 or 999, which are set aside for R2.E1 and R2.E2 in spec 0002.
- Every reservation in a situation ("A", "B") is created beforehand through `POST /reservations` with a customer named "Jan Novák", and the example uses the `id` that call returns.
- "Cancel A" means `POST /reservations/{id}/cancellation` with A's `id`.
- "Afterwards" in an expected outcome means a follow-up `POST /reservations` that shows whether the named lanes are free (`201`) or still occupied (`409`).
- The Guards column names the faulty behaviour the example catches.

### R1 - Cancelling a reservation frees all its lane bookings at once and leaves every other reservation untouched.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R1.E1 | Reservation A has lane 1 on 2026-12-06 18:00–20:00 | Cancel A | 204. Afterwards, booking lane 1 on 2026-12-06 18:00–20:00 returns 201 | A cancelled reservation keeps occupying its lane. |
| R1.E2 | Reservation A has lane 1 18:00–20:00 and lane 2 18:30–20:00 | Cancel A | 204. Afterwards, booking lane 1 18:00–20:00 and lane 2 18:30–20:00 in one reservation returns 201 | Only the first lane booking of a cancelled reservation is freed. |
| R1.E3 | Reservation A has lane 1 18:00–20:00; reservation B has lane 2 18:00–20:00 | Cancel A | 204. Afterwards, booking lane 2 18:00–20:00 returns 409 | Cancelling one reservation frees the lanes of another. |

### R2 - A reservation can be cancelled only while now is before the start of its earliest lane booking.

A lane booking that starts exactly now has started, because its time range [start, end) includes its start. A reservation that started before now or has already ended cannot be created through the API (spec 0001 R4), so the rule is checked at its boundary.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R2.E1 | Now is 2026-12-05 17:30 Europe/Prague; reservation A has lane 1 18:00–20:00 | Cancel A | 204 | A reservation starting later the same day cannot be cancelled. |
| R2.E2 | Now is 2026-12-05 17:30 Europe/Prague; reservation A has lane 1 17:30–19:00 | Cancel A | 409. Afterwards, booking lane 1 17:30–19:00 returns 409 | A reservation that starts exactly now is cancelled, or a refused cancellation frees its lane. |
| R2.E3 | Now is 2026-12-05 17:30 Europe/Prague; reservation A has lane 1 18:00–20:00 and lane 2 17:30–19:00 | Cancel A | 409. Afterwards, booking lane 1 18:00–20:00 returns 409 | Only the first or the latest lane booking is checked instead of the earliest. |

### R3 - Cancelling a reservation that is already cancelled succeeds, changes nothing and never frees the lanes of another reservation.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R3.E1 | Reservation A had lane 1 18:00–20:00 and was cancelled; reservation B was then created with lane 1 18:00–20:00 | Cancel A again | 204. Afterwards, booking lane 1 18:00–20:00 returns 409 | A repeated cancellation is refused, or frees the lanes of a reservation created since. |
| R3.E2 | Reservation A has lane 3 18:00–20:00 | Send 10 cancellations of A in parallel | All 10 return 204. Afterwards, booking lane 3 18:00–20:00 returns 201 | Concurrent cancellations of one reservation fail or return 500. |

### R4 - Cancelling a reservation that does not exist is refused.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R4.E1 | No reservation has id `00000000-0000-7000-8000-000000000001` | Cancel that id | 404 | An unknown reservation returns 204 or 500. |
| R4.E2 | — | Send `POST /reservations/abc/cancellation` | 404 | An id that is not a GUID returns 400 or 500. |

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

The examples use it to set up their situation and, afterwards, to observe whether lanes are free. Its inputs, rules and other outcomes belong to spec 0001.

| Outcome | Response |
|---|---|
| Created | `201 Created`; the body has the new reservation's `id` |
| Conflict with another reservation | `409 Conflict` |

### Cancel reservation

`POST /reservations/{id}/cancellation`

Inputs:

- `id` (route): the reservation's id, as `POST /reservations` returned it. The route accepts only a GUID.
- No body.

| Outcome | Response |
|---|---|
| Cancelled, including a reservation that was already cancelled (R1, R3) | `204 No Content`. The reservation's lane bookings no longer occupy their lanes. |
| Too late: the earliest lane booking starts at or before now (R2) | `409 Conflict`, problem details. Nothing changes; the lanes stay occupied. |
| Unknown reservation (R4.E1) | `404 Not Found`, problem details |
| An id that is not a GUID (R4.E2) | `404 Not Found` |

### Setting the clock in tests

Now comes from the time provider of spec 0001. A test fixes it with `Clock:FixedNow` (for example `Clock__FixedNow=2026-12-05T17:30:00+01:00`) when it starts the API, outside Production only. One API instance with now at 2026-12-05 17:30 Europe/Prague serves every example.

## Decisions

- New term **Cancellation**: a staff member ending a reservation before it is played, typically because the customer will not come; a cancelled reservation is kept, but its lane bookings no longer occupy their lanes (avoid: deletion, storno, removal). - The glossary had no word for it, and "deletion" would contradict keeping the reservation.
- Only a staff member cancels, one whole reservation per request. - Cancellation by the customer, bulk cancellation and cancelling part of a reservation are later features.
- A cancelled reservation is kept and marked as cancelled, not deleted. - Restoring, a reason, who and when, cancellation fees, reading reservations and no-shows are planned later and all need the record.
- How the cancellation is stored (a flag, a timestamp or its own entity) is left to the implementation and is not part of the contract; it is not named "deleted". - Storage may change when who and when are recorded, without changing the API.
- The database exclusion constraint that prevents conflicts ignores lane bookings of cancelled reservations. - Spec 0001 decided that only the database can prevent conflicts under concurrent requests; that stays, and cancelled lane bookings must not block new ones.
- Cancelling frees every lane booking of the reservation at once. - A cancelled reservation should leave its lanes bookable straight away.
- A reservation can be cancelled only while now is before the start of its earliest lane booking; exactly at the start is too late. - Cancelling a game that is being played or is over would act as a hidden no-show, muddle future cancellation fees and free no bookable time.
- The earliest lane booking decides, not the first in the order of the request. - Once any lane is in play, the reservation has started.
- Cancelling an already cancelled reservation returns the same `204` and changes nothing. - The staff member wants the reservation cancelled, and that holds; double clicks, retries and two colleagues must not see errors.
- A repeated cancellation never frees the lanes of another reservation. - It must not touch a reservation created on the freed lanes since.
- Cancellation is the command `POST /reservations/{id}/cancellation` with no body. - `DELETE` implies removal, `PUT`/`PATCH` on the reservation would open changing it, and `PUT` on the cancellation would need `201` on the first call and would have to overwrite a future reason; a command fits CQRS (ADR 0001) and can take a reason in its body later.
- Success is `204 No Content`. - The caller needs nothing back, and the same response for a first and a repeated cancellation keeps it idempotent.
- Too late is `409 Conflict`. - The request is well formed, but the reservation's state forbids it.
- An unknown id, including one of another venue (ADR 0005), and an id that is not a GUID return `404`. - The id is in the URL, so the resource is missing; this differs from an unknown lane in the body, which is a `400` in spec 0001.
- Every example uses one API instance with now at 2026-12-05 17:30; a reservation that started earlier or has ended gets no example. - Such a reservation cannot be created through the API (spec 0001 R4); the boundary and the earliest-lane-booking examples catch the other policies.
- Freed or still occupied lanes are observed by a follow-up `POST /reservations`. - Reading reservations is out of scope, and ADR 0003 allows only the public HTTP API.
- New: a cancellation of a reservation in the domain, the persistence and migration it needs, including the changed exclusion constraint, and a cancel-reservation slice in the reservations area.

## Out of scope

- Cancellation fees.
- Cancelling only some lane bookings of a reservation.
- Changing a reservation.
- Restoring a cancelled reservation.
- Reading reservations, including `GET /reservations/{id}`. That a cancelled reservation is kept is therefore not observable through the API yet.
- A reason for the cancellation (planned later).
- Recording who cancelled a reservation and when (planned later).
- Notifying the customer of a cancellation by email or SMS (planned later).
- Marking a customer who did not come (no-show) (planned later).
- Cancelling several reservations in one request (planned later).
- Cancellation by the customer through the customer web (planned later).

## Open questions

None.
