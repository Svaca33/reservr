Origin: #52

# Spec 0007: Lane renumbering and lane outages

## Problem

A staff member cannot change a lane's number once the lane exists, for example after the venue renumbers its lanes. Nor can they take a lane out of service for a repair: Reservr keeps offering a broken lane, and nothing stops a colleague from booking it for a customer who will then have nowhere to play. The future scheduler cannot show when a lane is out of service either.

## Solution

The staff member changes a lane's number under the same rules as when the lane was created. Reservations refer to the lane by its id, so they show the new number straight away.

To take a lane out of service, the staff member enters a lane outage: a time range on that lane, on the half-hour grid, of any length, in the past or the future. Reservr refuses a lane outage that overlaps a lane booking of a reservation that is not cancelled, or another lane outage of the same lane, so a lane is never booked and out of service at the same time. In the scheduler the staff member can later move the start, the end or the whole lane outage, under the same rules, and can remove it at any time, also when a colleague removes or moves the same lane outage at the same moment. Reservr refuses a reservation whose lane booking overlaps a lane outage of its lane, and tells the staff member which lane outages stand in the way.

The day schedule shows every lane outage of the day next to the reservations, and its stream sends a new snapshot when a lane is renumbered or a lane outage is entered, changed or removed, so the scheduler never shows a stale number or a stale outage.

This spec depends on spec 0002 (`POST /lanes`), spec 0001 (`POST /reservations`), spec 0003 (`POST /reservations/{id}/cancellation`), spec 0006 (`GET /reservations/{id}`) and spec 0004 (`GET /day-schedules/{date}` and its stream). It extends the `409` of `POST /reservations` (spec 0001) and the day schedule (spec 0004).

## User stories

1. As a staff member, I want to change a lane's number, so that Reservr shows the numbers the customers see at the venue. (R2)
2. As a staff member, I want to take a lane out of service for a time range, so that nobody books it while it is being repaired. (R3, R4, R5, R6)
3. As a staff member, I want Reservr to refuse a lane outage over an existing reservation and tell me which one, so that I never strand a customer without noticing and know whom to deal with. (R4)
4. As a staff member, I want to move or shorten a lane outage, or remove it, when the repair takes longer or ends sooner, so that the lane can be booked again as soon as it works. (R7, R8)
5. As a staff member, I want to see lane outages in the day schedule, and see them change live, so that the scheduler shows which lanes are out of service and when. (R1, R9)

## Rules and examples

Unless an example says otherwise:

- Now is 2026-12-05 17:30 Europe/Prague (UTC+01:00), fixed through `Clock:FixedNow` as in spec 0001.
- All times are Europe/Prague local times on Saturday 2026-12-12 (UTC+01:00).
- Each example starts with the staff member creating the lanes it names through `POST /lanes`, and uses the `id`s that call returns.
- Lane numbers in the examples ("lane 1", "lane 42") are only labels within that example, and so are the numbers a lane is renumbered to. Each test uses lane numbers that no other test in the same run uses, and never 1 or 999, which are set aside for R2.E1 and R2.E2 in spec 0002.
- Every reservation in a situation ("A", "B") is created beforehand through `POST /reservations` with a customer named "Jan Novák", and the example uses the `id` that call returns. "Cancelled" means cancelled through `POST /reservations/{id}/cancellation`.
- Every lane outage in a situation ("X", "Y") is entered beforehand through `POST /lanes/{laneId}/outages`, and the example uses the `id` that call returns. "Changed" means `PATCH /lanes/{laneId}/outages/{id}`, "removed" means `DELETE /lanes/{laneId}/outages/{id}`, each with the outage's own lane.
- "Renumber lane 42 to 52" means `PATCH /lanes/{id}` with lane 42's `id` and the body `{ "number": 52 }`.
- "The day schedule of D" means `GET /day-schedules/D` with `Accept: application/json`; "the stream of D" means the same route with `Accept: text/event-stream`.
- "Afterwards" in an expected outcome means a follow-up `POST /reservations` that shows whether the named lane and time are free (`201`) or still taken (`409`).
- "Error(s) on X" means that the keys of `errors` are exactly X, no more and no fewer.
- The tests share one database, so `GET /lanes` and a day schedule also hold lanes, reservations and lane outages of other tests. An expected outcome says only what it contains of the example's own data.
- The Guards column names the faulty behaviour the example catches.

### R1 - A stream of the day schedule sends a new day schedule within 5 seconds of the `2xx` response to renumbering a lane, and to entering, changing or removing a lane outage.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R1.E1 | Lane 42 exists; the stream of 2026-12-12 is open and its first snapshot has been read | Renumber lane 42 to 52 | Within 5 seconds of the `200`, a snapshot arrives whose `lanes` contains lane 42's `id` with `number` 52 | A renumbered lane reaches open streams late or never. |
| R1.E2 | Lane 43 exists; the stream of 2026-12-12 is open and its first snapshot has been read | Enter lane outage X on lane 43 10:00–14:00 | Within 5 seconds of the `201`, a snapshot arrives whose `outages` contains X | A new lane outage does not reach open streams. |
| R1.E3 | Lane 43 has lane outage X 10:00–14:00; the stream of 2026-12-12 is open and its first snapshot has been read | Change X's `end` to 16:00 | Within 5 seconds of the `200`, a snapshot arrives whose `outages` contains X with `end` `2026-12-12T15:00:00Z` | A changed lane outage does not reach open streams. |
| R1.E4 | Lane 43 has lane outage X 10:00–14:00; the stream of 2026-12-12 is open and its first snapshot, which contains X, has been read | Remove X | Within 5 seconds of the `204`, a snapshot arrives whose `outages` does not contain X | A removed lane outage stays in open streams. |

### R2 - A lane's number can be changed under the rules for lane numbers of spec 0002 (a whole number from 1 to 999, unique, even when requests arrive at the same moment); reservations refer to the lane by id and show its new number at once.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R2.E1 | Lane 42 exists; no lane has number 52 | Renumber lane 42 to 52 | 200; body `{ id, number: 52 }` with lane 42's `id`. `GET /lanes` then contains that `id` with number 52 and no lane with number 42 | The new number is not stored, or a new lane is created instead. |
| R2.E2 | Reservation A has lane 61 18:00–20:00 | Renumber lane 61 to 71 | 200. `GET /reservations/{id}` of A then shows that lane booking with `laneNumber` 71, and the day schedule of 2026-12-12 has that lane's `id` with `number` 71 | Reservations keep a copy of the old lane number. |
| R2.E3 | Lane 46 exists | Renumber lane 46 to 46 | 200; body `{ id, number: 46 }` | A lane's own number counts as taken by another lane. |
| R2.E4 | Lane 47 exists; no lane has number 57 | Renumber lane 47 to 57, then create lane 47 | Both succeed: 200, then 201 | The old number stays reserved after renumbering. |
| R2.E5 | Lane 48 exists | Renumber lane 48 to 0; separately, to 1000 | Each: 400; error on `number`. `GET /lanes` then still shows lane 48 with number 48 | A number outside 1–999 is accepted on renumbering. |
| R2.E6 | Lanes 44 and 45 exist | Renumber lane 45 to 44 | 409; `laneId` is the id of lane 44. `GET /lanes` then shows lanes 44 and 45 unchanged | A duplicate number is stored, or the 409 does not say which lane has it. |
| R2.E7 | 10 lanes exist; no lane has number 60 | Send 10 requests in parallel, each renumbering a different one of these lanes to 60 | Exactly one returns 200 and the other nine return 409. `GET /lanes` then contains number 60 exactly once | Concurrent renumbering stores the same number twice. |
| R2.E8 | Lane 62 exists | Send `PATCH /lanes/{id}` with `{}` | 200; body `{ id, number: 62 }` | A missing number is treated as null or zero. |
| R2.E9 | Lane 63 exists | Send `{ "number": null }`; separately `{ "number": "3" }`, `{ "number": 3.5 }`, `{ "number": 3.0 }` and `{ "number": 1e2 }` | Each: 400; error on `number`. `GET /lanes` then still shows lane 63 with number 63 | A number is cleared, coerced, rounded or accepted with a decimal part or exponent. |
| R2.E10 | Lane 64 exists | Send `{ "numbr": 74 }` | 400; error on `numbr`. Lane 64 keeps number 64 | A misspelt field is silently ignored and the staff member believes the lane was renumbered. |
| R2.E11 | No lane has id `00000000-0000-7000-8000-000000000001` | Send `PATCH /lanes/00000000-0000-7000-8000-000000000001` with `{ "number": 65 }`; separately, `PATCH /lanes/abc` | Each: 404 | An unknown lane returns 200, 400 or 500. |

### R3 - A lane outage has a start and an end on whole or half hours in Europe/Prague time, both with a UTC offset, and ends after it starts; its length has no maximum, and it may start before now.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R3.E1 | Lane 1 exists | Enter a lane outage on lane 1 10:00–14:00 | 201; body `{ id, laneId, start: "2026-12-12T09:00:00Z", end: "2026-12-12T13:00:00Z" }` with lane 1's `id`; `Location: /lanes/{laneId}/outages/{id}` | The typical lane outage is refused or its times are not returned in UTC. |
| R3.E2 | Lane 1 exists | Enter a lane outage on lane 1 from 2026-12-12 08:00 to 2026-12-15 20:00 | 201 | A lane outage over several days is refused or capped. |
| R3.E3 | Lane 1 exists | Enter a lane outage on lane 1 10:00–10:30 | 201 | A 30-minute lane outage is refused. |
| R3.E4 | Now is 2026-12-05 17:30 Europe/Prague | Enter a lane outage on lane 1 from 2026-12-05 15:00 to 19:00 | 201 | A lane outage starting before now is refused, so a lane that broke during the day cannot be taken out of service. |
| R3.E5 | Lane 1 exists | Enter a lane outage on lane 1 10:15–14:00 | 400; error on `start` | An off-grid time is accepted. |
| R3.E6 | Lane 1 exists | Enter a lane outage on lane 1 10:00–10:00; separately, 14:00–10:00 | Each: 400; error on `end` | An empty or reversed lane outage is accepted. |
| R3.E7 | Lane 1 exists | Enter a lane outage with `start` `2026-12-12T10:00:00` (no offset) and `end` `2026-12-12T14:00:00+01:00`; separately, with `start` `2026-12-12T10:00:00+01:00` and no `end` | First: 400; error on `start`. Second: 400; error on `end` | A time without an offset is guessed at, or an open-ended lane outage is accepted. |
| R3.E8 | Lane 1 exists | Enter a lane outage on lane 1 10:00–14:00 with the extra field `"reason": "x"` | 201 | An unknown field makes the request fail. |
| R3.E9 | No lane has id `00000000-0000-7000-8000-000000000001` | Send `POST /lanes/00000000-0000-7000-8000-000000000001/outages` with 10:00–14:00 | 404 | A lane outage is stored for a lane that does not exist. |

### R4 - A lane outage never overlaps a lane booking of a reservation that is not cancelled on the same lane, even when requests arrive at the same moment; time ranges that only touch do not overlap.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R4.E1 | Reservation A has lane 1 18:00–20:00 | Enter a lane outage on lane 1 16:00–19:00 | 409; `laneBookings` is `[{ reservationId: A, start: "2026-12-12T17:00:00Z", end: "2026-12-12T19:00:00Z" }]`; `laneOutages` is `[]`. Afterwards, booking lane 1 16:00–17:00 returns 201 | A lane outage is stored over a reservation, or the 409 does not say which reservation stands in the way. |
| R4.E2 | Reservation A has lane 1 18:00–20:00 | Enter a lane outage on lane 1 16:00–18:00; separately, 20:00–22:00 | Each: 201 | A lane outage that only touches a lane booking is refused. |
| R4.E3 | Reservation A has lane 1 18:00–20:00 and is cancelled | Enter a lane outage on lane 1 18:00–20:00 | 201 | A cancelled reservation blocks a lane outage. |
| R4.E4 | Reservation A has lane 2 18:00–20:00 | Enter a lane outage on lane 1 18:00–20:00 | 201 | Lane bookings on other lanes block a lane outage. |
| R4.E5 | Reservation A has lane 1 2026-12-14 18:00–20:00 | Enter a lane outage on lane 1 from 2026-12-12 08:00 to 2026-12-15 08:00 | 409; `laneBookings` contains A | Only the first day of a long lane outage is checked. |
| R4.E6 | Lane 3 is free | Send in parallel 5 requests booking lane 3 18:00–20:00 and 5 requests entering a lane outage on lane 3 18:00–20:00 | Exactly one of the 10 returns 201 and the other nine return 409 | A concurrent reservation and lane outage are both stored on the same lane and time. |
| R4.E7 | Now is 2026-12-05 17:30 Europe/Prague; reservation A has lane 1 2026-12-05 17:30–19:00, which has started | Enter a lane outage on lane 1 from 2026-12-05 16:00 to 18:00 | 409; `laneBookings` contains A | A reservation that is being played does not block a lane outage. |

### R5 - Lane outages of the same lane never overlap; lane outages that only touch, or are on other lanes, are allowed.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R5.E1 | Lane 1 has lane outage X 10:00–14:00 | Enter a lane outage on lane 1 13:00–16:00 | 409; `laneOutages` is `[{ id: X, start: "2026-12-12T09:00:00Z", end: "2026-12-12T13:00:00Z" }]`; `laneBookings` is `[]` | Overlapping lane outages are stored or silently merged. |
| R5.E2 | Lane 1 has lane outage X 10:00–14:00 | Enter a lane outage on lane 1 14:00–16:00 | 201 | Touching lane outages are refused. |
| R5.E3 | Lane 1 has lane outage X 10:00–14:00 | Enter a lane outage on lane 2 10:00–14:00 | 201 | Lane outages on other lanes count as overlapping. |

### R6 - A reservation with a lane booking that overlaps a lane outage of its lane is refused as a whole, also when requests arrive at the same moment; the check runs only on a request that passed validation and is reported together with conflicts.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R6.E1 | Lane 1 has lane outage X 10:00–14:00 | Book lane 1 13:00–15:00 | 409; `outages` is `[{ id: X, laneId: lane 1, start: "2026-12-12T09:00:00Z", end: "2026-12-12T13:00:00Z" }]`; `conflicts` is `[]` | A lane under repair is booked, or the 409 does not say which lane outage stands in the way. |
| R6.E2 | Lane 1 has lane outage X 10:00–14:00 | Book lane 1 14:00–16:00; separately, 08:00–10:00 | Each: 201 | A lane booking that only touches a lane outage is refused. |
| R6.E3 | Lane 2 has reservation B 18:00–20:00; lane 1 has lane outage X 18:00–22:00 | Book lane 2 19:00–21:00 and lane 1 19:30–21:00 in one reservation | 409; `conflicts` lists only lane 2 from `2026-12-12T18:00:00Z` to `2026-12-12T20:00:00Z`; `outages` lists only X. Afterwards, booking lane 2 20:00–21:00 returns 201 | Only one kind of obstacle is reported, or part of the reservation is stored. |
| R6.E4 | Lane 1 has lane outage X 10:00–14:00 | Book lane 1 10:15–11:15 | 400; errors on `laneBookings[0].start` and `laneBookings[0].end`; no `outages` | An invalid request returns 409 because the lane outage check runs first. |
| R6.E5 | Lane 1 has lane outages X 10:00–12:00 and Y 12:00–14:00 | Book lane 1 11:00–13:00 | 409; `outages` lists X, then Y | Only the first lane outage is reported, or they are out of order. |

### R7 - A lane outage's start, end or both can be changed at any time under the rules of R3, R4 and R5, where its own former time range does not count; a refused change leaves the lane outage as it was.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R7.E1 | Lane 1 has lane outage X 10:00–14:00 | Change X to `start` 12:00 and `end` 16:00 | 200; body `{ id: X, laneId: lane 1, start: "2026-12-12T11:00:00Z", end: "2026-12-12T15:00:00Z" }`. Afterwards, booking lane 1 10:00–11:00 returns 201 and booking lane 1 15:00–16:00 returns 409 | A moved lane outage overlaps its own former time range and is refused, or keeps blocking it. |
| R7.E2 | Lane 1 has lane outage X 10:00–14:00 | Change only X's `end` to 18:00 | 200; `start` stays `2026-12-12T09:00:00Z`, `end` is `2026-12-12T17:00:00Z` | A field missing from the patch is cleared or reset. |
| R7.E3 | Lane 1 has lane outage X 10:00–14:00 | Send `{}` | 200; X unchanged | An empty patch is refused. |
| R7.E4 | Reservation A has lane 1 18:00–20:00; lane 1 has lane outage X 10:00–14:00 | Change X's `end` to 19:00 | 409; `laneBookings` contains A. Afterwards, booking lane 1 15:00–16:00 returns 201 | A change over a reservation is stored, or a refused change moves the lane outage anyway. |
| R7.E5 | Lane 1 has lane outages X 10:00–14:00 and Y 16:00–18:00 | Change X's `end` to 17:00 | 409; `laneOutages` contains Y | A change into another lane outage is stored. |
| R7.E6 | Lane 1 has lane outage X 10:00–14:00 | Change X's `start` to 10:15; separately, send `{ "start": null }`; separately, change X's `end` to 09:00 | First and second: 400; error on `start`. Third: 400; error on `end`. Afterwards, booking lane 1 15:00–16:00 returns 201 and booking lane 1 13:00–14:00 returns 409 | An invalid change is stored, or `null` clears a required time. |
| R7.E7 | Lane 1 has lane outage X 10:00–14:00 | Send `{ "until": "2026-12-12T16:00:00+01:00" }` | 400; error on `until`. X is unchanged | A misspelt field is silently ignored. |
| R7.E8 | Lane 2 has lane outage X 10:00–14:00; lane 1 exists | Send `PATCH /lanes/{lane 1's id}/outages/{X}` with `end` 16:00 | 404. Afterwards, booking lane 2 15:00–16:00 returns 201 | A lane outage is changed through another lane's route. |
| R7.E9 | Lane 3 has lane outage X 10:00–12:00 | Send in parallel one change of X to 18:00–20:00 and 9 requests booking lane 3 18:00–20:00 | Either the change returns 200 and all 9 bookings return 409, or exactly one booking returns 201 and the change and the other 8 return 409. The day schedule of 2026-12-12 then never shows both a lane outage and a reservation on lane 3 18:00–20:00 | A concurrent change and reservation are both stored on the same lane and time. |
| R7.E10 | Now is 2026-12-05 17:30 Europe/Prague; lane 1 has lane outage X 2026-12-05 17:30–22:00, which has started | Change X's `start` to 2026-12-05 15:00 | 200 | A lane outage that has started cannot be changed. |

### R8 - A lane outage can be removed at any time, its time range is free at once, and removing it again succeeds; neither a removal nor a change of the same lane outage fails when they arrive at the same moment.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R8.E1 | Lane 1 has lane outage X 10:00–14:00 | Remove X | 204. Afterwards, booking lane 1 10:00–14:00 returns 201 | A removed lane outage keeps blocking its lane. |
| R8.E2 | Now is 2026-12-05 17:30 Europe/Prague; lane 1 has lane outage X 2026-12-05 17:30–22:00, which has started | Remove X | 204. Afterwards, booking lane 1 2026-12-05 18:00–20:00 returns 201 | A lane outage that has started cannot be removed when the repair ends early. |
| R8.E3 | Lane 1 had lane outage X, which has been removed | Remove X again | 204 | A double click or a colleague removing the same lane outage gets an error. |
| R8.E4 | Lane 2 has lane outage X 10:00–14:00; lane 1 exists | Send `DELETE /lanes/{lane 1's id}/outages/{X}` | 204. Afterwards, booking lane 2 10:00–14:00 returns 409 | A lane outage is removed through another lane's route. |
| R8.E5 | No lane has id `00000000-0000-7000-8000-000000000001` | Send `DELETE /lanes/00000000-0000-7000-8000-000000000001/outages/00000000-0000-7000-8000-000000000002`; separately, `DELETE /lanes/abc/outages/abc` | Each: 404 | An unknown lane returns 204 or 500. |
| R8.E6 | Lane 1 has lane outage X 2026-12-01 10:00–14:00, in the past | Remove X | 204. The day schedule of 2026-12-01 then does not contain X | A past lane outage cannot be removed. |
| R8.E7 | Lane 1 has lane outage X 10:00–14:00 | Send 10 removals of X in parallel | All 10 return 204. Afterwards, booking lane 1 10:00–14:00 returns 201 | Removals of the same lane outage at the same moment return 500. |
| R8.E8 | Lane 1 has lane outage X 10:00–12:00 | Send in parallel one removal of X and 9 changes of X to `start` 14:00 and `end` 16:00 | The removal returns 204, and each change returns 200 or 404. Afterwards, booking lane 1 10:00–12:00 returns 201 and booking lane 1 14:00–16:00 returns 201. The day schedule of 2026-12-12 then does not contain X | A change at the same moment as a removal returns 500, or brings the removed lane outage back. |

### R9 - The day schedule contains every lane outage that overlaps its calendar day [00:00, 24:00) Europe/Prague, whole and not cut at the day's edges; a lane outage that only touches a day is not in it.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R9.E1 | Lane 1 has lane outage X 10:00–14:00 | Get the day schedules of 2026-12-11, 2026-12-12 and 2026-12-13 | Only the day schedule of 2026-12-12 contains X, as `{ id: X, laneId: lane 1, start: "2026-12-12T09:00:00Z", end: "2026-12-12T13:00:00Z" }` | A lane outage is missing, or shows up on the wrong day. |
| R9.E2 | Lane 1 has lane outage X from 2026-12-12 20:00 to 2026-12-14 10:00 | Get the day schedules of 2026-12-12, 2026-12-13 and 2026-12-14 | Each contains X with `start` `2026-12-12T19:00:00Z` and `end` `2026-12-14T09:00:00Z` | A lane outage over several days is missing from a middle day or cut at midnight. |
| R9.E3 | Lane 1 has lane outage X from 2026-12-12 18:00 to 2026-12-13 00:00 | Get the day schedules of 2026-12-12 and 2026-12-13 | 2026-12-12 contains X; 2026-12-13 does not | A lane outage that only touches the next day counts as overlapping it. |
| R9.E4 | Lane 1 has lane outage X 2026-12-01 10:00–14:00, in the past | Get the day schedule of 2026-12-01 | 200; `outages` contains X | Lane outages on past days are hidden. |

## Interface

The behaviour is checked through the HTTP API.

### Create lane (prerequisite from spec 0002)

`POST /lanes`

The examples use it to set up their situation and, in R2.E4, after a renumbering. Its inputs, rules and other outcomes belong to spec 0002.

| Outcome | Response |
|---|---|
| Created | `201 Created`; the body has the new lane's `id` |

### List lanes (from spec 0002, unchanged)

`GET /lanes`

The examples use it to observe a lane's number. It does not show lane outages.

| Outcome | Response |
|---|---|
| Always | `200 OK`; an array of `{ id, number }` ordered by number |

### Cancel reservation (prerequisite from spec 0003)

`POST /reservations/{id}/cancellation`

The examples use it to set up their situation. Its inputs, rules and other outcomes belong to spec 0003.

| Outcome | Response |
|---|---|
| Cancelled | `204 No Content` |

### Get reservation (from spec 0006, unchanged)

`GET /reservations/{id}`

R2.E2 uses it to observe the lane number of a lane booking.

| Outcome | Response |
|---|---|
| Found | `200 OK`; each item of `laneBookings` has its lane's current `laneNumber` |

### Renumber lane

`PATCH /lanes/{id}`, `Content-Type: application/json`

Inputs:

- `id` (route): the lane's id, as `POST /lanes` returned it. The route accepts only a GUID.
- The body is a JSON object with optional fields, each applied only when present (JSON Merge Patch semantics):
  - `number`: a whole-number JSON literal from 1 to 999, unique among lanes (R2). Cannot be null.
- Any other field is a validation error (R2.E10).

| Outcome | Response |
|---|---|
| Renumbered, including the lane's own number and an empty body (R2) | `200 OK`. The body is the lane `{ id, number }`. |
| Invalid input: out of range, null, not a whole-number literal, or an unknown field | `400 Bad Request`, validation problem details. `errors` is keyed `number` or by the unknown field's name and has exactly the keys of all errors. Nothing changes. |
| Malformed request (the body is not a JSON object) | `400 Bad Request`; the shape of the error is not part of the contract. Nothing changes. |
| Number already used by another lane (R2.E6, R2.E7) | `409 Conflict`, problem details with `laneId`, the id of the lane that has the number. Nothing changes. |
| Unknown lane, or an id that is not a GUID (R2.E11) | `404 Not Found` |

### Enter lane outage

`POST /lanes/{laneId}/outages`, `Content-Type: application/json`

Inputs:

- `laneId` (route): the lane's id. The route accepts only a GUID.
- `start`, `end` (body): required ISO 8601 date-times with a required UTC offset, for example `2026-12-12T10:00:00+01:00`. They lie on :00 or :30 Europe/Prague time, the time range is [start, end), `end` is after `start`, and there is no limit on length or on where they lie relative to now (R3).
- Other fields in the body are ignored (R3.E8).

| Outcome | Response |
|---|---|
| Entered (R3) | `201 Created`, `Location: /lanes/{laneId}/outages/{id}`. The body is the lane outage `{ id, laneId, start, end }`, times in UTC with `Z`. |
| Invalid input | `400 Bad Request`, validation problem details. `errors` is keyed `start` and `end` and has exactly the keys of all errors. Nothing is stored. |
| Malformed request (the body is not a JSON object, or a value cannot be read as its type) | `400 Bad Request`; the shape of the error is not part of the contract. Nothing is stored. |
| Overlap (R4, R5) | `409 Conflict`, problem details with both fields always present: `laneBookings: [{ reservationId, start, end }]`, the overlapping lane bookings of reservations that are not cancelled on this lane, and `laneOutages: [{ id, start, end }]`, the overlapping lane outages of this lane. Each is ordered by start, times in UTC with `Z`. Nothing is stored. |
| Unknown lane, or an id that is not a GUID (R3.E9) | `404 Not Found` |

### Change lane outage

`PATCH /lanes/{laneId}/outages/{id}`, `Content-Type: application/json`

Inputs:

- `laneId`, `id` (route): the lane's id and the lane outage's id. The route accepts only GUIDs.
- The body is a JSON object with optional fields, each applied only when present (JSON Merge Patch semantics):
  - `start`, `end`: ISO 8601 date-times with a required UTC offset. Cannot be null. The resulting lane outage obeys R3 (R7).
- Any other field is a validation error (R7.E7).

| Outcome | Response |
|---|---|
| Changed, including an empty body (R7) | `200 OK`. The body is the resulting lane outage `{ id, laneId, start, end }`, times in UTC with `Z`. |
| Invalid input, including null and an unknown field | `400 Bad Request`, validation problem details. `errors` is keyed `start`, `end` or by the unknown field's name and has exactly the keys of all errors. Nothing changes. |
| Malformed request | `400 Bad Request`; the shape of the error is not part of the contract. Nothing changes. |
| Overlap (R7.E4, R7.E5, R7.E9) | `409 Conflict`, the same body as for entering a lane outage; the lane outage's own former time range never appears in it. Nothing changes. |
| Unknown lane or lane outage, including a lane outage removed at the same moment (R8.E8), a lane outage of another lane, or an id that is not a GUID (R7.E8) | `404 Not Found` |

### Remove lane outage

`DELETE /lanes/{laneId}/outages/{id}`

Inputs:

- `laneId`, `id` (route): the lane's id and the lane outage's id. The route accepts only GUIDs.
- No body.

| Outcome | Response |
|---|---|
| Removed, already removed, also at the same moment, or any lane outage id not on this lane (R8.E1–R8.E4, R8.E6–R8.E8) | `204 No Content`. A lane outage of this lane with that id no longer exists and its time range is free; a lane outage of another lane is untouched. |
| Unknown lane, or an id that is not a GUID (R8.E5) | `404 Not Found` |

### Create reservation (from spec 0001, changed)

`POST /reservations`

Inputs, rules and other outcomes are as in spec 0001. The `409` changes:

| Outcome | Response |
|---|---|
| Conflict with another reservation or overlap with a lane outage (spec 0001 R3, R6 here) | `409 Conflict`, problem details with both fields always present: `conflicts: [{ laneId, start, end }]` as in spec 0001, and `outages: [{ id, laneId, start, end }]`, the lane outages that a lane booking of the request overlaps, with the lane outage's own time range, ordered by the position of their lane in the request, then by start, times in UTC with `Z`. Either may be `[]`. Nothing is stored. |

Validation runs first; conflicts and lane outages are checked only on a request that passed it (spec 0001 R8, R6.E4 here).

### Get day schedule (from spec 0004, changed)

`GET /day-schedules/{date}`

Inputs and other outcomes are as in spec 0004. The day schedule (the `200` body, and the data of every `snapshot` event) gains:

- `outages`: every lane outage that overlaps the calendar day [00:00, 24:00) Europe/Prague (R9), as `{ id, laneId, start, end }` with its whole time range, times in UTC with `Z`, ordered by start, then by lane number; `[]` when there are none. A lane outage refers to its lane by `laneId`; the lane's number is in `lanes`.

The stream sends a new snapshot within 5 seconds of the `2xx` response to renumbering a lane and to entering, changing or removing a lane outage (R1), besides the changes of spec 0004.

### Setting the clock in tests

Now comes from the time provider of spec 0001. A test fixes it with `Clock:FixedNow` (for example `Clock__FixedNow=2026-12-05T17:30:00+01:00`) when it starts the API, outside Production only. One API instance with now at 2026-12-05 17:30 Europe/Prague serves every example. Lane outages do not depend on now; now only limits which reservations a test can create (spec 0001 R4) and decides which lane outages and reservations have started.

## Decisions

- New term **Lane outage**: a **Time range** during which a **Lane** is out of service, typically for a repair; no **Lane booking** may **Overlap** it (avoid: closure, blocking, downtime, maintenance window). - The glossary had no word for taking a lane out of service.
- Changed term **Day schedule**: all **Lanes** of a **Venue** together with the **Reservations** and **Lane outages** that occupy them on one day. - The day schedule now carries lane outages, which the scheduler must show.
- **Conflict** stays a relation between two lane bookings, and **Cancellation** stays a term for reservations; a lane outage is "removed". - The staff member must see whether a lane is booked or under repair, and a removed lane outage is not kept.
- A lane is taken out of service by a lane outage with a start and an end, not by an on/off switch. - The scheduler works with time ranges, and a lane is usually out of service for a known repair.
- A lane outage cannot be entered or changed over a lane booking of a reservation that is not cancelled, including one that has started or been played, and a reservation cannot be booked over a lane outage. - A lane is never booked and out of service at the same time, so what happens to reservations on a lane out of service never arises.
- Lane outages of one lane never overlap, and overlapping ones are refused, not merged. - Merging would hide a mistake; a longer repair is a change of the lane outage.
- Overlap between lane outages and lane bookings is prevented even when requests arrive at the same moment; the mechanism (for example a lock on the lane row, or a database constraint) is left to the implementation, but it must hold across API instances. - Spec 0001 decided that only the database can prevent conflicts under concurrent requests; the same holds for lane outages.
- Lane outages of one lane are kept apart by a database exclusion constraint over lane and time range, like lane bookings. - Domain invariants are mirrored in the database.
- A lane outage's start and end lie on the 30-minute Europe/Prague grid with a required offset, the end is after the start, and there is no maximum length. - The same grid as lane bookings, so a lane outage never leaves an unbookable sliver; a repair can take days.
- A lane outage may lie anywhere relative to now, when entered and when changed: in the past, in progress or in the future. - Its purpose is to make the time unbookable; a lane that broke during the day can be recorded from when it broke, and the past harms nothing.
- A lane outage's start, end or both are changed by one operation with JSON Merge Patch semantics (ADR 0007). - In the scheduler the staff member drags the start, the end or the whole lane outage.
- A change obeys the rules for entering a lane outage, and the lane outage's own former time range does not count as an overlap. - A moved lane outage must not block itself.
- A lane outage belongs to its lane and cannot be moved to another lane. - Out of scope; it can be removed and entered on the other lane.
- A lane outage can be removed at any time, including one that has started or ended, and it is deleted, not kept. - History is out of scope, and a removed lane outage must free its time at once.
- Removing a lane outage again, or removing an id that is not a lane outage of that lane, returns `204`; a lane outage of another lane is untouched. - A double click or a colleague removing it at the same moment must not fail, and a deleted lane outage cannot be told from one that never existed.
- Removing and changing a lane outage never fail when they arrive at the same moment as a removal of the same lane outage: they behave as if one came after the other, across API instances; the mechanism is left to the implementation. - A double click or a colleague removing or moving the same lane outage must not get an error (#52).
- Changed (#52): the remove-lane-outage slice, and the change-lane-outage slice where needed, so that neither fails on a lane outage removed at the same moment. - The two slices that race; nothing else changes.
- Lane outages are a sub-resource of the lane: `POST /lanes/{laneId}/outages`, `PATCH` and `DELETE /lanes/{laneId}/outages/{id}`. - A lane outage always belongs to one lane, and the route names it.
- Renumbering is `PATCH /lanes/{id}` with JSON Merge Patch semantics, the only field being `number`. - ADR 0007 wants a narrow sub-resource; the lane holds only its own fields (lane outages have their own route), so `PATCH /lanes/{id}` changes only what it names.
- Renumbering follows the lane number rules of spec 0002: 1–999, a whole-number literal, unique even under concurrent requests, `409` with the `laneId` of the lane that has the number. - One set of rules for a lane number, however it is set.
- Renumbering to the lane's own number succeeds and changes nothing; the old number is free at once. - The staff member wants the lane to have that number, and that holds.
- Two lanes swap numbers through a temporary number. - An atomic swap is out of scope.
- Reservations refer to the lane by id, so the reservation detail and the day schedule show the new number at once. - The lane number is a label for people (spec 0001).
- Unknown fields are a validation error in a `PATCH` (as in spec 0005) and ignored in `POST /lanes/{laneId}/outages` (as in `POST /lanes`). - A misspelt field in an edit would silently do nothing, while future additions to a create body should not break older callers.
- `null` for `number`, `start` or `end` in a `PATCH` is a validation error. - These values are required and cannot be cleared.
- The `409` for a lane outage lists the reservations (`reservationId`) and lane outages that stand in the way. - Only staff members enter lane outages; they need to know which reservation to open and deal with, and the id reveals no customer data.
- The `409` of `POST /reservations` gains `outages`, the blocking lane outages with their own `id` and time range, next to `conflicts`; both are always present. - The staff member sees which lane outage blocks the reservation; a lane appears at most once in a reservation, so `laneId` identifies the lane booking.
- A reservation is checked against lane outages only after validation, and lane outages and conflicts are reported together. - As spec 0001 R8: every obstacle is reported at once, and none for a request that must change anyway.
- The day schedule gains `outages` at its top level next to `reservations`, referring to lanes by `laneId`, ordered by start, then by lane number. - The day schedule is the backend for the future scheduler and must carry everything it shows; `GET /lanes` does not need lane outages.
- A lane outage is in the day schedule of every day whose calendar day overlaps it, whole and not cut. - As for reservations in spec 0004: the scheduler shows what falls on its axis.
- The day schedule stream reacts to a renumbered lane and to an entered, changed or removed lane outage, through new domain events (lane renumbered, lane outage entered, changed and removed). - A live query must not show a stale number or a stale lane outage (ADR 0006).
- `GET /lanes` stays unchanged and not live. - It does not need lane outages, and making it live is its own ticket (ADR 0006).
- New: renumbering in the lane entity, a lane outage entity with its own invariants in the domain, its persistence configuration and a migration with the lane outage table and its exclusion constraint, a renumber-lane slice and enter-, change- and remove-lane-outage slices in the lanes area, the lane outage check in the create-reservation slice, and lane outages in the get-day-schedule slice and its live events.

## Out of scope

- Deleting lanes.
- History of changes to lanes and lane outages: former lane numbers, who changed or removed what, and when.
- A reason or note for a lane outage.
- Bulk operations: several lanes or lane outages in one request.
- Swapping the numbers of two lanes in one step.
- Moving a lane outage to another lane.
- Concurrency gaps in slices other than removing and changing a lane outage (#52).
- `GET /lanes/{id}` and reading one lane outage.
- Lane outages or a lane's state in `GET /lanes`, and making `GET /lanes` live.
- UI.

## Open questions

None.
