# Spec 0008: Change lane booking times

## Problem

A customer phones the venue to say they will come an hour later, or a group that is playing wants another hour, or leaves early. The staff member has no way to change the time of an existing reservation in Reservr. They have to cancel it and create it again, which frees the lanes for a moment and risks losing them to a colleague, and a reservation that has already started cannot be cancelled at all (spec 0003 R2).

## Solution

The staff member changes the start, the end or both of one or more lane bookings of a reservation in one request. Lane bookings the request does not name, and fields it does not send, stay as they are. The changed time ranges follow the same rules as when a reservation is created: the half-hour grid, a length of 60 to 240 minutes, shared time among all lane bookings of the reservation, no conflict with another reservation and no overlap with a lane outage. The reservation's own former time ranges never stand in the way. A start that the request changes must not be before now, but a reservation that has started or ended can still be changed: a game in progress can be extended or shortened, and a customer who calls five minutes after the start can be moved later. A change may move a reservation to another day. Either the whole change is stored or nothing is, and every problem is reported at once. A cancelled reservation cannot be changed.

The reservation detail and the day schedule show the new times at once, and an open day schedule stream of every day the change touches receives a new snapshot without reloading.

This spec depends on spec 0002 (`POST /lanes`), spec 0001 (`POST /reservations`), spec 0003 (`POST /reservations/{id}/cancellation`), spec 0007 (`POST /lanes/{laneId}/outages` and the `409` of `POST /reservations`), spec 0006 (`GET /reservations/{id}`) and spec 0004 (`GET /day-schedules/{date}` and its stream).

## User stories

1. As a staff member, I want to extend, shorten or move a reservation when the customer asks, so that I need not cancel it and risk losing its lanes. (R1, R2, R4)
2. As a staff member, I want to move all lanes of a group in one step, so that a group is never half moved and can move by more than its own length. (R1, R3)
3. As a staff member, I want Reservr to refuse a change that clashes with another reservation or a lane outage, and tell me which, so that a lane is never booked twice or booked while out of service. (R4)
4. As a staff member, I want to extend or shorten a game that is already being played, or move a late customer, so that the reservation matches what happens at the lanes. (R5)
5. As a staff member, I want Reservr to refuse moving a reservation into the past, so that a typo cannot hide it. (R5)
6. As a staff member, I want Reservr to refuse changing a cancelled reservation, so that I never believe a cancelled reservation is still valid. (R6)
7. As a staff member, I want the day schedule to show a colleague's change by itself, so that I never send a customer to a lane at the wrong time. (R7)
8. As a staff member, I want to see every problem with a change at once, and nothing saved until it is right, so that I can fix it while the customer is on the phone. (R8, R10, R11)

## Rules and examples

Unless an example says otherwise:

- Now is 2026-12-05 17:30 Europe/Prague (UTC+01:00), fixed through `Clock:FixedNow` as in spec 0001. R5 also uses a second API instance with a later now; see "Setting the clock in tests".
- All times are Europe/Prague local times on Sunday 2026-12-06 (UTC+01:00).
- Each example starts with the staff member creating the lanes it names through `POST /lanes`, and uses the `id`s that call returns.
- Lane numbers in the examples ("lane 1", "lane 2") are only labels within that example. Each test uses lane numbers that no other test in the same run uses, and never 1 or 999, which are set aside for R2.E1 and R2.E2 in spec 0002.
- Reservation A has lane 1 18:00–20:00. Every reservation in a situation ("A", "B", "C") is created beforehand through `POST /reservations` with a customer named "Jan Novák", and the example uses the `id` that call returns. "Cancelled" means cancelled through `POST /reservations/{id}/cancellation`.
- Every lane outage in a situation ("X") is entered beforehand through `POST /lanes/{laneId}/outages`, and the example uses the `id` that call returns.
- "Change A with ..." means `PATCH /reservations/{id}/lane-bookings` with A's `id` and a body `{ "laneBookings": [...] }` whose items name each lane by its `id`. "Change A: lane 1 `end` 21:00" means the item `{ "laneId": <lane 1>, "end": "2026-12-06T21:00:00+01:00" }`; a lane booking given as "18:00–20:00" sends both `start` and `end`.
- "Separately" lists independent requests; each uses its own reservation A on its own lane, created like the others.
- "The detail" means `GET /reservations/{id}`; "the day schedule of D" means `GET /day-schedules/D` with `Accept: application/json`; "the stream of D" means the same route with `Accept: text/event-stream`. The tests share one database, so a reservation is found by its `id`.
- "Afterwards" in an expected outcome means a follow-up `POST /reservations` that shows whether the named lane and time are free (`201`) or still taken (`409`).
- "Error(s) on X" means that the keys of `errors` are exactly X, no more and no fewer. How many messages a key has, and their wording, is not checked.
- "A is unchanged" means that the detail shows A's lane bookings with the times they had before the request.
- The Guards column names the faulty behaviour the example catches.

### R1 - A change applies only to the lane bookings the request names and only to the fields it sends; it is stored as a whole or not at all.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R1.E1 | Reservation A | Change A: lane 1 `end` 21:00 | 200; `laneBookings` is `[{ laneId: lane 1, laneNumber, start: "2026-12-06T17:00:00Z", end: "2026-12-06T20:00:00Z" }]`. Afterwards, booking lane 1 20:00–21:00 returns 409 | The typical extension is refused, or the start that was not sent is cleared or reset. |
| R1.E2 | Reservation A has lane 1 and lane 2 18:00–20:00 | Change A: lane 1 20:00–22:00 and lane 2 20:00–22:00 | 200; both lane bookings 19:00Z–21:00Z. Afterwards, booking lane 1 18:00–20:00 returns 201 | The lane bookings of one request are checked one at a time, so a group cannot move by more than its own length. |
| R1.E3 | Reservation A has lane 1 and lane 2 18:00–20:00 | Change A: lane 1 `start` 19:00 | 200; lane 1 18:00Z–19:00Z, lane 2 still 17:00Z–19:00Z | A lane booking the request does not name is changed too. |
| R1.E4 | Reservation A has lane 1 and lane 2 18:00–20:00; reservation B has lane 2 21:00–23:00 | Change A: lane 1 20:00–22:00 and lane 2 20:00–22:00 | 409; `conflicts` lists only lane 2 from `2026-12-06T19:00:00Z` to `2026-12-06T21:00:00Z`; `outages` is `[]`. The detail shows both lane bookings of A at 17:00Z–19:00Z | The lane booking without a conflict is stored when another one conflicts. |
| R1.E5 | Reservation A | Change A with `{}`; separately, with `{ "laneBookings": [] }` | Each: 200; `laneBookings` shows lane 1 17:00Z–19:00Z; A is unchanged | An empty change is refused or clears the times. |

### R2 - The resulting time range of every changed lane booking follows spec 0001 R2: start and end on a whole or half hour in Europe/Prague time, with a UTC offset, lasting 60 to 240 minutes of elapsed time; an error of order or length is reported on the field the request changes, and on `end` when it changes both.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R2.E1 | Reservation A | Change A: lane 1 `end` 22:00 (240 minutes); separately, lane 1 `end` 22:30 (270 minutes) | 240 minutes: 200. 270 minutes: 400; error on `laneBookings[0].end`; A is unchanged | The length limit differs from creating a reservation or is off by one. |
| R2.E2 | Reservation A | Change A: lane 1 `start` 18:15 | 400; error on `laneBookings[0].start`; A is unchanged | An off-grid time is accepted. |
| R2.E3 | Reservation A | Change A: lane 1 `start` 20:30 (the end stays 20:00); separately, lane 1 `start` 20:30 and `end` 20:00 | Only the start: 400; error on `laneBookings[0].start`. Both: 400; error on `laneBookings[0].end`. A is unchanged | A start moved past the end is reported on an end the request did not send, or is accepted. |
| R2.E4 | Reservation A | Change A: lane 1 `start` `2026-12-06T18:30:00` (no offset); separately, lane 1 `start` null | Each: 400; error on `laneBookings[0].start`; A is unchanged | A time without an offset is guessed at, or `null` clears a required time. |

### R3 - After a change, all lane bookings of the reservation share at least one instant.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R3.E1 | Reservation A has lane 1 and lane 2 18:00–20:00 | Change A: lane 1 19:00–21:00 | 200; lane 1 18:00Z–20:00Z, lane 2 17:00Z–19:00Z | A change that keeps some shared time is refused. |
| R3.E2 | Reservation A has lane 1 and lane 2 18:00–20:00 | Change A: lane 1 20:00–22:00 | 400; error on `laneBookings`; A is unchanged | Shared time is checked only among the lane bookings the request names, or not at all. |

### R4 - A changed lane booking never conflicts with a lane booking of another reservation that is not cancelled, and never overlaps a lane outage of its lane, even when requests arrive at the same moment; the reservation's own former time ranges do not count.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R4.E1 | Reservation A | Change A: lane 1 19:00–21:00 | 200; lane 1 18:00Z–20:00Z. Afterwards, booking lane 1 18:00–19:00 returns 201 | A lane booking conflicts with its own former time range. |
| R4.E2 | Reservation A; reservation B has lane 1 21:00–23:00 | Change A: lane 1 `end` 21:00 | 200 | A lane booking that only touches another is refused. |
| R4.E3 | Reservation A; reservation B has lane 1 20:00–22:00 | Change A: lane 1 `end` 21:00 | 409; `conflicts` is `[{ laneId: lane 1, start: "2026-12-06T17:00:00Z", end: "2026-12-06T20:00:00Z" }]`; `outages` is `[]`. A is unchanged | A change into another reservation is stored, or the 409 does not say which lane booking conflicts. |
| R4.E4 | Reservation A; lane 1 has lane outage X 20:00–22:00 | Change A: lane 1 `end` 21:00 | 409; `outages` is `[{ id: X, laneId: lane 1, start: "2026-12-06T19:00:00Z", end: "2026-12-06T21:00:00Z" }]`; `conflicts` is `[]`. A is unchanged | A change into a lane outage is stored, or the 409 does not say which lane outage stands in the way. |
| R4.E5 | Reservation A; reservation C had lane 1 20:00–22:00 and was cancelled | Change A: lane 1 `end` 21:00 | 200 | A cancelled reservation keeps blocking its lane against a change. |
| R4.E6 | Reservation A has lane 3 10:00–12:00 | Send in parallel one change of A to lane 3 18:00–20:00 and 9 requests booking lane 3 18:00–20:00 | Either the change returns 200 and all 9 bookings return 409, or exactly one booking returns 201 and the change and the other 8 return 409. The day schedule of 2026-12-06 then never shows two reservations on lane 3 18:00–20:00 | A concurrent change and reservation are both stored on the same lane and time. |

### R5 - A start that the change sets to a new value must not be before now; a start that stays, whether missing from the request or sent with its current value, may be before now, and the end is not checked against now.

In R5.E1–R5.E3, reservation A has lane 1 on Saturday 2026-12-05 18:00–20:00 and is created through the API instance with now 2026-12-05 17:30 Europe/Prague; "at 19:30" means that the change is sent to the second API instance, whose now is 2026-12-05 19:30 Europe/Prague. In R5.E4, all times are on 2026-12-05 and every request goes to the instance with now 17:30.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R5.E1 | Now is 2026-12-05 19:30 Europe/Prague; reservation A has lane 1 18:00–20:00, which has started | At 19:30, change A: lane 1 `end` 21:00; separately, lane 1 `start` 18:00 and `end` 21:00 | Each: 200; lane 1 `2026-12-05T17:00:00Z`–`2026-12-05T20:00:00Z` | A game in progress cannot be extended, or a start sent with its current value is checked against now. |
| R5.E2 | Now is 2026-12-05 19:30 Europe/Prague; reservation A has lane 1 18:00–20:00, which has started | At 19:30, change A: lane 1 19:30–21:30; separately, lane 1 19:00–21:00 | 19:30–21:30: 200. 19:00–21:00: 400; error on `laneBookings[0].start`; A is unchanged | A started reservation cannot be moved later, or a changed start before now is accepted. |
| R5.E3 | Now is 2026-12-05 19:30 Europe/Prague; reservation A has lane 1 18:00–20:00, which has started | At 19:30, change A: lane 1 `end` 19:00 | 200; lane 1 `2026-12-05T17:00:00Z`–`2026-12-05T18:00:00Z` | An end before now is refused, so a game that ended early cannot be shortened. |
| R5.E4 | Now is 2026-12-05 17:30 Europe/Prague; reservation A has lane 1 on 2026-12-05 18:00–20:00 | Change A: lane 1 `start` 17:30; separately, lane 1 `start` 17:00 | 17:30: 200. 17:00: 400; error on `laneBookings[0].start`; A is unchanged | A start exactly at now is refused, or a start moved before now is accepted. |

### R6 - A change of a cancelled reservation is refused and changes nothing.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R6.E1 | Reservation A, cancelled | Change A: lane 1 `end` 21:00 | 409, problem details without `conflicts` and `outages`. The detail shows `isCancelled` true and lane 1 17:00Z–19:00Z | A cancelled reservation is changed, or a change restores it. |

### R7 - The detail and the day schedule show the changed times at once, also when the change moves a reservation to another day, and an open stream of every day the change touches receives a new snapshot within 5 seconds of the `200` response.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R7.E1 | Reservation A | Change A: lane 1 `end` 21:00 | 200. The detail and the day schedule of 2026-12-06 show A with lane 1 from `2026-12-06T17:00:00Z` to `2026-12-06T20:00:00Z` | A change is not stored, or one of the queries shows the old times. |
| R7.E2 | Reservation A; the stream of 2026-12-06 is open and its first snapshot, which contains A, has been read | Change A: lane 1 `end` 21:00 | 200. Within 5 seconds of that response, the stream receives a `snapshot` that lists A with lane 1 ending `2026-12-06T20:00:00Z` | A change is not announced, so colleagues keep seeing the old time. |
| R7.E3 | Reservation A; the stream of 2026-12-06 is open and its first snapshot, which contains A, has been read | Change A: lane 1 on 2026-12-07 18:00–20:00 | 200; lane 1 `2026-12-07T17:00:00Z`–`2026-12-07T19:00:00Z`. The day schedule of 2026-12-06 does not contain A; the day schedule of 2026-12-07 contains A. Within 5 seconds of the response, the stream of 2026-12-06 receives a `snapshot` without A | A change to another day is refused, leaves the reservation in the old day's schedule, or is not announced to that day's stream. |

### R8 - A refused change reports every validation error at once, and the cancellation, conflicts and lane outages are checked only when there are none.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R8.E1 | Reservation A has lane 1 and lane 2 18:00–20:00 | Change A: lane 1 `start` 18:15 and lane 2 `end` 22:30 | 400; errors on `laneBookings[0].start` and `laneBookings[1].end`; A is unchanged | Validation stops at the first error. |
| R8.E2 | Reservation A; reservation B has lane 1 20:00–22:00 | Change A: lane 1 `end` 21:15 | 400; error on `laneBookings[0].end`; no `conflicts` | An invalid change returns 409 because the conflict check runs first. |

### R9 - An unknown reservation, or an id that is not a GUID, returns 404.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R9.E1 | No reservation has id `00000000-0000-7000-8000-000000000001`; lane 1 exists | Change that id: lane 1 `end` 21:00; separately, send `PATCH /reservations/abc/lane-bookings` with the same body | Each: 404 | An unknown reservation or a route id that is not a GUID returns 200, 400 or 500. |

### R10 - Each item names a different lane booking of this reservation by its lane, and a field the change does not know returns 400 with an error under its key.

The known fields are `laneBookings` at the top level and `laneId`, `start` and `end` in an item.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R10.E1 | Reservation A; lane 2 exists and is not in A | Change A: lane 2 `end` 21:00 | 400; error on `laneBookings[0].laneId`; A is unchanged. Afterwards, booking lane 2 18:00–21:00 returns 201 | A lane outside the reservation is added to it, or the item is ignored. |
| R10.E2 | Reservation A | Change A: lane 1 `end` 21:00 and lane 1 `end` 22:00 | 400; error on `laneBookings[1].laneId`; A is unchanged | A lane named twice is applied twice or the last one wins. |
| R10.E3 | Reservation A | Change A with `{ "laneBookings": [<lane 1 end 21:00>], "note": "x" }`; separately, with the item `{ "laneId": <lane 1>, "lane": 5, "end": "2026-12-06T21:00:00+01:00" }` | First: 400; error on `note`. Second: 400; error on `laneBookings[0].lane`. Each: A is unchanged | An unknown field is ignored, so a UI reports as saved a value that was thrown away. |

### R11 - A malformed request returns 400 and changes nothing; the shape of the error is not part of the contract.

A request is malformed when its body is not a JSON object, `laneBookings` is not an array, an item is not an object, an item's `laneId` is missing, null or not a GUID, or a value cannot be read as the type of its field. A `start` or `end` that is null or has no offset (R2) and an unknown field (R10) are not malformed: they are validation errors. R8 does not apply to a malformed request.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R11.E1 | Reservation A | Send the body `[]`; separately, `{`; separately, an empty body (all with a JSON content type); separately, an item with `laneId` `"abc"`; separately, an item without `laneId` | Each: 400; A is unchanged | A body or `laneId` that cannot be read yields 500 or changes the reservation. |

## Interface

The behaviour is checked through the HTTP API.

### Create lane (prerequisite from spec 0002)

`POST /lanes`

The examples use it only to set up their situation. Its inputs, rules and other outcomes belong to spec 0002.

| Outcome | Response |
|---|---|
| Created | `201 Created`; the body has the new lane's `id` |

### Create reservation (prerequisite from specs 0001 and 0007)

`POST /reservations`

The examples use it to set up their situation and, as "afterwards", to observe whether a lane and time are free. Its inputs, rules and other outcomes belong to specs 0001 and 0007.

| Outcome | Response |
|---|---|
| Created | `201 Created`; the body has the new reservation's `id` |
| Conflict or overlap with a lane outage | `409 Conflict` |

### Cancel reservation (prerequisite from spec 0003)

`POST /reservations/{id}/cancellation`

The examples use it only to set up their situation (R4.E5, R6.E1). Its inputs, rules and other outcomes belong to spec 0003.

| Outcome | Response |
|---|---|
| Cancelled | `204 No Content` |

### Enter lane outage (prerequisite from spec 0007)

`POST /lanes/{laneId}/outages`

The examples use it only to set up their situation (R4.E4). Its inputs, rules and other outcomes belong to spec 0007.

| Outcome | Response |
|---|---|
| Entered | `201 Created`; the body has the new lane outage's `id` |

### Get reservation detail (prerequisite from spec 0006)

`GET /reservations/{id}`

The examples use it to observe a reservation's lane bookings and whether it is cancelled. Its inputs, rules and other outcomes belong to spec 0006.

| Outcome | Response |
|---|---|
| The reservation exists | `200 OK`; `isCancelled` and `laneBookings: [{ laneId, laneNumber, start, end }]`, times in UTC with `Z` |

### Get day schedule (from spec 0004, changed)

`GET /day-schedules/{date}`

Inputs and other outcomes are as in specs 0004 and 0007. A change of lane booking times is now one of the changes that send a new snapshot, to the stream of every day whose day schedule it changes, including the day a reservation leaves (R7).

| Outcome | Response |
|---|---|
| Day schedule (`Accept: application/json`) | `200 OK`; `reservations[]` lists each reservation that is not cancelled with its `id` and `laneBookings: [{ laneId, start, end }]` |
| Stream (`Accept: text/event-stream`) | `200 OK`, server-sent events with `event: snapshot` and the day schedule as data; a new snapshot within 5 seconds of the `200` response to a change that changes that day schedule |

### Change lane booking times

`PATCH /reservations/{id}/lane-bookings`, `Content-Type: application/json`

Inputs:

- `id` (route): the reservation's id, as `POST /reservations` returned it. The route accepts only a GUID.
- The body is a JSON object:
  - `laneBookings`: optional array; missing or `[]` changes nothing (R1.E5). Each item names one lane booking of the reservation and changes only the fields it sends (JSON Merge Patch semantics within the item):
    - `laneId`: required, the id of a lane that has a lane booking in this reservation, at most once per request (R10).
    - `start`, `end`: optional ISO 8601 date-times with a required UTC offset, for example `2026-12-06T18:00:00+01:00`. Cannot be null. A missing field keeps its current value. The resulting time range lies on :00 or :30 Europe/Prague time, is [start, end), lasts 60–240 minutes of elapsed time (R2), shares an instant with every other lane booking of the reservation (R3), and a start set to a new value is not before now (R5).
- Any other field, at the top level or in an item, is a validation error (R10).

| Outcome | Response |
|---|---|
| Changed, including an empty change, a reservation that has started or ended, and a move to another day (R1–R5, R7) | `200 OK`. The body is `{ laneBookings: [{ laneId, laneNumber, start, end }] }` with every lane booking of the reservation, also those the request did not change, ordered by start, then by lane number (as in spec 0006 R2), times in UTC with `Z`. |
| Invalid input, including a null time, a lane not in the reservation, a lane named twice and an unknown field (R2, R3, R5, R8, R10) | `400 Bad Request`, validation problem details. `errors` is keyed by field path (`laneBookings`, `laneBookings[i].laneId`, `laneBookings[i].start`, `laneBookings[i].end`, or the unknown field's path) and has exactly the keys of all errors. There is no `conflicts`. Nothing changes. |
| Malformed request (R11) | `400 Bad Request`; the shape of the error is not part of the contract. Nothing changes. |
| Conflict with another reservation or overlap with a lane outage (R1.E4, R4) | `409 Conflict`, problem details with both fields always present: `conflicts: [{ laneId, start, end }]`, the changed lane bookings of this request that conflict with a lane booking of another reservation that is not cancelled, with their new time range, in the order of the request; and `outages: [{ id, laneId, start, end }]`, the lane outages that a changed lane booking overlaps, with the lane outage's own time range, ordered by the position of their lane in the request, then by start. Times in UTC with `Z`. Either may be `[]`. The reservation's own former time ranges never appear. It does not reveal the other reservation or its customer. Nothing changes. |
| Cancelled reservation (R6) | `409 Conflict`, problem details without `conflicts` and `outages`. Nothing changes. |
| Unknown reservation, including one of another venue, or an id that is not a GUID (R9) | `404 Not Found` |

Validation runs first; the cancellation is checked only on a request that passed it, and conflicts and lane outages only after that (R8).

### Setting the clock in tests

Now comes from the time provider of spec 0001. A test fixes it with `Clock:FixedNow` when it starts the API, outside Production only. One API instance with now at 2026-12-05 17:30 Europe/Prague (`Clock__FixedNow=2026-12-05T17:30:00+01:00`) serves every example and creates every reservation.

R5.E1–R5.E3 need a reservation that started before now, which the API cannot create (spec 0001 R4). They use a second API instance, started in the same run against the same database as the first, with `Clock__FixedNow=2026-12-05T19:30:00+01:00`: the reservation is created through the first instance and changed through the second. The second instance starts only after the first is healthy, so that the two do not apply the database migrations at the same time. Both are configuration passed at startup, which ADR 0003 allows.

## Decisions

- A change follows the rules of creating a reservation (spec 0001 R1–R3, R7, spec 0007 R6): the 30-minute grid in Europe/Prague, 60–240 minutes of elapsed time, a required offset, shared time, no conflict and no overlap with a lane outage. - The same time range must not be valid when created and invalid when changed, or the other way round.
- Opening hours are not enforced on a change. - They are not enforced when a reservation is created (spec 0001), and enforcing them only on a change would refuse moving a reservation that could be created; enforcing them is a separate feature for both.
- One request changes the start, the end or both of one or more lane bookings of one reservation, all or nothing; a lane booking is named by its `laneId`, and lane bookings and fields the request does not name stay as they are. - Moving a group one lane booking at a time breaks shared time once the move exceeds the group's length, and would show a half-moved reservation in the day schedule.
- A reservation that has started or ended can be changed, including its start. - A game in progress is extended or shortened, and a customer who calls after the start that they will be late is moved; no further limits are known yet.
- A start that the request sets to a new value must not be before now; a start that stays, whether missing from the request or sent with its current value, may be before now; the end is not checked against now. - A change must not move a reservation into the past by a typo, but must not block extending or shortening a game in progress, nor shortening one that ended early.
- A change may move a reservation to another day. - Nothing harms the venue when the rules above hold, and the staff member may need it.
- A change of a cancelled reservation is refused with `409` and changes nothing. - A staff member who changes a cancelled reservation would believe it is valid again.
- The reservation's own former time ranges never count as a conflict. - A moved lane booking must not block itself, as with lane outages (spec 0007 R7).
- ADR 0007 is amended, not superseded: an item of a collection is addressed by its key inside an array element, and the collection is not replaced as a whole. - RFC 7396 replaces arrays whole, which would make the client resend every lane booking and could overwrite a colleague's change; the reason of ADR 0007 (send only what changed) holds.
- The change is `PATCH /reservations/{id}/lane-bookings` with the body `{ laneBookings: [{ laneId, start?, end? }] }`. - A narrow sub-resource of the reservation (ADR 0007), whose error keys match those of creating a reservation.
- An error of order or length is reported on the field the request changes, and on `end` when it changes both. - The UI shows the error on the field the staff member edited, never on one they did not touch; when both change, the rule of spec 0001 R8 holds.
- A `null` `start` or `end` is a validation error, a field the change does not know returns `400` with an error under its key, and an empty change returns `200` and changes nothing. - As for changing a lane outage (spec 0007) and correcting contact details (spec 0005).
- A lane that is not in the reservation, or a lane named twice, is a validation error on that item's `laneId`. - Changing lanes is out of scope, and an item applied twice would hide a mistake.
- Success returns `200 OK` with every lane booking of the reservation as `{ laneId, laneNumber, start, end }`, ordered as in the detail. - The UI shows the resulting reservation at once, unchanged lane bookings included.
- A conflict or lane outage returns the same `409` body as `POST /reservations` (spec 0007), listing the changed lane bookings with their new time ranges; a cancelled reservation returns `409` without `conflicts` and `outages`. - One shape for one kind of obstacle, and the client tells the cancelled case by the missing fields.
- Validation runs first, then the cancellation check, then conflicts and lane outages. - As in spec 0001 R8: no obstacle is reported for a request that must change anyway.
- An unknown reservation, including one of another venue (ADR 0005), and an id that is not a GUID return `404`. - The id is in the URL, as in specs 0003, 0005 and 0006.
- Concurrent changes and reservations never create a conflict or an overlap with a lane outage; the database mechanism of spec 0001 and spec 0007 covers a change too. - Only the database can prevent conflicts under concurrent requests.
- For two changes of the same lane booking at the same moment, the last write wins. - ADR 0007; optimistic concurrency is left to its own ADR.
- A change records a domain event (reservation lane bookings changed), and the day schedule listens to it, so an open stream of every day the change touches receives a new snapshot. - Queries a screen shows are live (ADR 0006), and a moved reservation must also leave the old day's stream.
- No new glossary term: the feature is a change of the time ranges of lane bookings, in the words "change" and "changed" used for lane outages (spec 0007). - The existing terms describe it fully; "reschedule" or "move" would add synonyms.
- R5.E1–R5.E3 set up a reservation that started before now through a second API instance with a later `Clock:FixedNow` against the same database. - Through one API with a fixed now, a reservation can start at the latest exactly at now, which would leave the rule for an unchanged start before now unchecked.
- New: changing lane booking times in the reservation entity in the domain (with the same invariants as at creation and a domain event), a change-lane-booking-times slice in the reservations area, the domain event among those the get-day-schedule slice listens to, and a second API instance with a later fixed now in the acceptance test fixture.

## Out of scope

- Changing the lanes of a reservation, or the number of its lanes.
- A history of changes (who, when, the former times).
- Enforcing opening hours, when creating or changing a reservation; that is a separate feature for both.
- Protection against concurrent edits of the same reservation (optimistic concurrency); the last write wins.
- Content types other than `application/json` (including `application/merge-patch+json`), repeated field names in JSON, and field names in a different letter case.

## Open questions

None.
