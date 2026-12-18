# Spec 0009: Change the reservation note

## Problem

A staff member can write a note on a reservation only when creating it. Afterwards the customer calls to say they bring a cake, a colleague learns during the game that a ball was broken, or the customer cancels because of illness and the reason is worth keeping. Reservr has no way to add a note to a reservation created without one, to rewrite it or to remove one that no longer holds, so the knowledge stays on paper or in someone's head.

## Solution

The staff member changes the reservation note of one reservation: they add it when there is none, rewrite it, or clear it. A reservation has one note, and a change replaces it as a whole; who wrote it and when is not recorded. The note follows the same rules as when the reservation was created. A change works on any reservation, also one that has started, has ended or is cancelled. If anything is wrong, Reservr reports every problem at once and changes nothing.

The note has its own narrow endpoint next to those for the reservation contact details and the lane booking times. A future UI shows all of them in one form and saves each field to its endpoint as soon as the staff member leaves it.

The reservation detail and the day schedule show the new note at once, and an open day schedule stream receives a new snapshot without reloading.

This spec depends on spec 0002 (`POST /lanes`), spec 0001 (`POST /reservations` with its `note`), spec 0003 (`POST /reservations/{id}/cancellation`), spec 0006 (`GET /reservations/{id}`) and spec 0004 (`GET /day-schedules/{date}` and its stream).

## User stories

1. As a staff member, I want to add a note to a reservation created without one, or rewrite it, so that my colleagues know what the customer asked for or what happened. (R1, R2)
2. As a staff member, I want to remove a note that no longer holds, so that nobody prepares for something that has changed. (R1)
3. As a staff member, I want to write a note on a cancelled reservation, so that the reason for the cancellation is kept. (R3)
4. As a staff member, I want to write a note during or after the game, so that what happened at the lanes is recorded. (R4)
5. As a staff member, I want the day schedule to show a colleague's note by itself, so that I never miss what a customer asked for. (R5)
6. As a staff member, I want Reservr to refuse a field it does not know and to report every problem at once, with nothing saved until it is right, so that the UI never reports as saved a value that was thrown away. (R2, R7, R8, R9)

## Rules and examples

Unless an example says otherwise:

- Now is 2026-12-05 17:30 Europe/Prague (UTC+01:00), fixed through `Clock:FixedNow` as in spec 0001.
- All times are Europe/Prague local times on Sunday 2026-12-06 (UTC+01:00).
- Each example starts with the staff member creating the lanes it names through `POST /lanes`, and uses the `id`s that call returns.
- Lane numbers in the examples ("lane 1", "lane 2") are only labels within that example. Each test uses lane numbers that no other test in the same run uses, and never 1 or 999, which are set aside for R2.E1 and R2.E2 in spec 0002.
- Reservation A is created beforehand through `POST /reservations` with a customer named "Jan Novák", phone "+420 777 123 456", the note the situation names (no note when it names none), and lane 1 18:00–20:00, and the example uses the `id` that call returns. Reservation B, where an example names it, is created the same way on lane 2. "Cancelled" means cancelled through `POST /reservations/{id}/cancellation`.
- "Change A with X" means `PATCH /reservations/{id}/note` with A's `id` and the JSON body X.
- "Separately" lists independent requests; each uses its own reservation A on its own lane, created like the others.
- "The detail" means `GET /reservations/{id}`; "the day schedule" means `GET /day-schedules/2026-12-06` with `Accept: application/json`; "the stream" means the same route with `Accept: text/event-stream`. The tests share one database, so a reservation is found by its `id`.
- "<n> characters" means a text of exactly n characters with no white space at either end.
- "Error(s) on X" means that the keys of `errors` are exactly X, no more and no fewer. How many messages a key has, and their wording, is not checked.
- The Guards column names the faulty behaviour the example catches.

### R1 - A change sets, replaces or clears the reservation note of the one reservation it names; its reservation contact details, its lane bookings and every other reservation keep their values.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R1.E1 | Reservation A with no note | Change A with `{ "note": "Narozeniny, 8 osob" }` | 200; `{ "note": "Narozeniny, 8 osob" }`. The detail and the day schedule show A with note "Narozeniny, 8 osob", customer name "Jan Novák" and phone "+420 777 123 456" | A note cannot be added to a reservation created without one, or the change touches the contact details. |
| R1.E2 | Reservation A with note "Narozeniny" | Change A with `{ "note": "Narozeniny, přinesou dort" }` | 200; `{ "note": "Narozeniny, přinesou dort" }`. The detail shows note "Narozeniny, přinesou dort" | The new text is appended to the old one instead of replacing it. |
| R1.E3 | Reservation A with note "Narozeniny" | Change A with `{ "note": null }`; separately, with `{ "note": "   " }` | Each: 200; `{ "note": null }`. The detail shows note `null` | A note cannot be cleared, a blank note is stored as text, or `null` is read as "unchanged". |
| R1.E4 | Reservations A and B, each with note "Narozeniny" | Change A with `{ "note": "Firemní akce" }` | 200. The detail of B shows note "Narozeniny" | A change reaches other reservations. |

### R2 - The note follows spec 0001 R6: it is trimmed, a note that is empty after trimming is cleared (null), and it has at most 500 characters after trimming.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R2.E1 | Reservation A with note "Narozeniny" | Change A with a note of 500 characters | 200; the response and the detail show the full 500 characters | The note is truncated, or the limit is lower than when creating a reservation. |
| R2.E2 | Reservation A with note "Narozeniny" | Change A with a note of 501 characters | 400; error on `note`. The detail shows note "Narozeniny" | A note over the limit is accepted or truncated. |
| R2.E3 | Reservation A | Change A with `{ "note": "  Narozeniny  " }` | 200; `{ "note": "Narozeniny" }`. The detail shows note "Narozeniny" | Surrounding spaces are stored. |
| R2.E4 | Reservation A | Change A with a note of two spaces, 498 characters and two spaces (502 characters in total) | 200; the response and the detail show the 498 characters without the spaces | The length is checked before trimming, so spaces that are never stored refuse the note. |

### R3 - The note of a cancelled reservation can be changed; the reservation stays cancelled.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R3.E1 | Reservation A, cancelled | Change A with `{ "note": "Zrušeno kvůli nemoci" }` | 200; `{ "note": "Zrušeno kvůli nemoci" }`. The detail shows note "Zrušeno kvůli nemoci" and `isCancelled` true | A cancelled reservation is refused, or the change restores it. |

### R4 - The note can be changed at any time, also after the reservation has started.

A reservation that started before now or has already ended cannot be created through the API (spec 0001 R4), so the rule is checked at its boundary: a lane booking that starts exactly now has started.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R4.E1 | Now is 2026-12-05 17:30 Europe/Prague; reservation A has lane 1 on 2026-12-05 17:30–19:00 | Change A with `{ "note": "Rozbitá koule" }` | 200; `{ "note": "Rozbitá koule" }` | The time limit of cancelling (spec 0003 R2) or of changing a start (spec 0008 R5) is applied to the note. |

### R5 - An open day schedule stream receives a snapshot with the new note within 5 seconds of the `200` response.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R5.E1 | Reservation A; the stream of 2026-12-06 is open and its first snapshot, which contains A, has been read | Change A with `{ "note": "Narozeniny" }` | 200. Within 5 seconds of that response, the stream receives a `snapshot` that lists A with note "Narozeniny" | A change is not announced, so colleagues keep seeing the old note. |

### R6 - An unknown reservation, or an id that is not a GUID, returns 404.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R6.E1 | No reservation has id `00000000-0000-7000-8000-000000000001` | Change that id with `{ "note": "Narozeniny" }` | 404 | An unknown reservation returns 200, 400 or 500. |
| R6.E2 | — | Send `PATCH /reservations/abc/note` with `{ "note": "Narozeniny" }` | 404 | A route id that is not a GUID returns 400 or 500. |

### R7 - A field the change does not know returns 400 with an error under its key and changes nothing; a refused change reports every validation error at once.

The only known field is `note`.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R7.E1 | Reservation A with note "Narozeniny" | Change A with `{ "note": "Dort", "phone": "+420 777 654 321" }` | 400; error on `phone`. The detail shows note "Narozeniny" and phone "+420 777 123 456" | An unknown field is ignored, so the UI reports as saved a value that was thrown away, or the valid note of a refused change is stored. |
| R7.E2 | Reservation A with note "Narozeniny" | Change A with `{ "note": <501 characters>, "text": "Dort" }` | 400; errors on `note` and `text`. The detail shows note "Narozeniny" | Validation stops at the first error. |

### R8 - An empty change changes nothing and returns the current note.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R8.E1 | Reservation A with note "Narozeniny" | Change A with `{}` | 200; `{ "note": "Narozeniny" }`. The detail shows note "Narozeniny" | An empty change is refused or clears the note. |

### R9 - A malformed request returns 400 and changes nothing; the shape of the error is not part of the contract.

A request is malformed when its body is empty, is not a JSON object or cannot be read, or `note` cannot be read as a string or null. A note over the limit (R2) and a field the change does not know (R7) are not malformed: they are validation errors. R7 does not apply to a malformed request.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R9.E1 | Reservation A with note "Narozeniny" | Change A with `{ "note": 5 }`; separately, with `{ "note": {} }` | Each: 400. The detail shows note "Narozeniny" | A value of the wrong type yields 500 or is stored as text. |
| R9.E2 | Reservation A | Send the body `[]`; separately, `{`; separately, an empty body (all with a JSON content type) | Each: 400 | A body that cannot be read yields 500. |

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

The examples use it only to set up their situation, with or without a `note`. Its inputs, rules and other outcomes belong to spec 0001.

| Outcome | Response |
|---|---|
| Created | `201 Created`; the body has the new reservation's `id` |

### Cancel reservation (prerequisite from spec 0003)

`POST /reservations/{id}/cancellation`

The examples use it only to set up their situation (R3.E1). Its inputs, rules and other outcomes belong to spec 0003.

| Outcome | Response |
|---|---|
| Cancelled | `204 No Content` |

### Get reservation detail (prerequisite from spec 0006)

`GET /reservations/{id}`

The examples use it to observe a reservation's note, its reservation contact details and whether it is cancelled. Its inputs, rules and other outcomes belong to spec 0006.

| Outcome | Response |
|---|---|
| The reservation exists | `200 OK`; `note` (string or `null`), `customer: { name, phone, email }` and `isCancelled` |

### Get day schedule (from spec 0004, changed)

`GET /day-schedules/{date}`

Inputs and other outcomes are as in specs 0004 and 0007. A change of the reservation note is now one of the changes that send a new snapshot (R5).

| Outcome | Response |
|---|---|
| Day schedule (`Accept: application/json`) | `200 OK`; `reservations[]` lists each reservation that is not cancelled with its `id`, `customer` and `note` |
| Stream (`Accept: text/event-stream`) | `200 OK`, server-sent events with `event: snapshot` and the day schedule as data; a new snapshot within 5 seconds of the `200` response to a change of the note of a reservation in that day schedule |

### Change the reservation note

`PATCH /reservations/{id}/note`, `Content-Type: application/json`

Inputs:

- `id` (route): the reservation's id, as `POST /reservations` returned it. The route accepts only a GUID.
- The body is a JSON object with one optional field, applied only when present (JSON Merge Patch semantics):
  - `note`: string or null. Trimmed; null or empty after trimming means cleared. At most 500 characters after trimming (R2).
- Any other field is a validation error (R7).

| Outcome | Response |
|---|---|
| Changed, including an empty body, a cancelled reservation and a reservation that has started (R1–R5, R8) | `200 OK`. The body is `{ note }`: the resulting note after trimming, or `null` when there is none. |
| Invalid input: a note over 500 characters or an unknown field (R2, R7) | `400 Bad Request`, validation problem details. `errors` is keyed by field (`note`, or the unknown field's name) and has exactly the keys of all errors. Nothing changes. |
| Malformed request (R9) | `400 Bad Request`; the shape of the error is not part of the contract. Nothing changes. |
| Unknown reservation, including one of another venue, or an id that is not a GUID (R6) | `404 Not Found` |

### Setting the clock in tests

Now comes from the time provider of spec 0001. A test fixes it with `Clock:FixedNow` (`Clock__FixedNow=2026-12-05T17:30:00+01:00`) when it starts the API, outside Production only. One API instance with now at 2026-12-05 17:30 Europe/Prague serves every example. Now affects only which reservations a test can create (spec 0001 R4); a change of the note itself does not depend on now.

## Decisions

- New term **Reservation note**: a short free text that **Staff members** keep on one **Reservation**, typically about the visit; a reservation has at most one (avoid: comment, remark, staff note). - The glossary had no word for the note, and "staff member's note" in the request is this note.
- The note changed here is the note a reservation already has (spec 0001 R6); there is no second, internal note. - Reservr is a back office, so the existing note is already read only by staff members, and two text fields with no difference in who reads them would be filled at random.
- A reservation has one note, and a change replaces it as a whole; it can be set, replaced and cleared. - A note that no longer holds must be removable, and without staff member login there is no author to attach to separate entries.
- The change is its own narrow sub-resource `PATCH /reservations/{id}/note` with the body `{ note }` and its own slice, not part of `PATCH /reservations/{id}/contact-details` and not a `PATCH` on the whole reservation. - Contact details, the note and lane booking times follow different rules (a cancelled reservation, now, conflicts), so they are separate commands (ADR 0001, ADR 0007); the note is not part of the reservation contact details; and a UI that saves each field on leaving it sends one field per request anyway, so one form maps its fields to their endpoints.
- ADR 0007 stays in force unchanged, and spec 0005 is unchanged: `PATCH /reservations/{id}/contact-details` keeps refusing `note` as an unknown field (spec 0005 R9.E1). - The note got its own sub-resource.
- The changed note follows spec 0001 R6 unchanged: trimmed, empty means null, at most 500 characters; the length is counted after trimming. - The same note must not be valid when created and invalid when changed, and spaces that are never stored must not refuse a note.
- The note of a cancelled reservation can be changed, and the reservation stays cancelled. - The reason for a cancellation is worth keeping on the reservation.
- The note can be changed at any time, also after the reservation has started or ended. - What happened during the game is written down during or after it, and a note hides nothing and changes no lanes.
- A field the change does not know returns `400` with an error under its key, a refused change reports every validation error at once and changes nothing, and an empty body `{}` returns `200` with the current note. - As in spec 0005 R7, R9 and R10: an ignored field would let the UI report as saved a value that was thrown away, and in Merge Patch `{}` changes nothing.
- A malformed request returns `400`, and the shape of its error is not part of the contract. - As in spec 0005 R11, the framework's default error is enough.
- Success returns `200 OK` with the resulting `{ note }`. - The UI shows the stored, trimmed text at once, and for a cancelled reservation the response and the detail are the only places the change is visible.
- An unknown reservation, including one of another venue (ADR 0005), and an id that is not a GUID return `404`. - The id is in the URL, as in specs 0003, 0005, 0006 and 0008.
- For two changes of the same note at the same moment, the last write wins. - ADR 0007; optimistic concurrency is left to its own ADR.
- A change of the note records a domain event (reservation note changed), and the day schedule listens to it, so an open stream receives a new snapshot. - Queries a screen shows are live (ADR 0006), and the day schedule shows the note.
- The new note is observed through the `200` response, the detail and the day schedule. - ADR 0003 allows only the public HTTP API.
- A reservation that started earlier or has ended gets no example; R4 is checked at its boundary, a reservation that starts exactly now. - Such a reservation cannot be created through one API instance with a fixed now (spec 0001 R4), and nothing about the note depends on now.
- New: changing the note in the reservation entity in the domain (with the same invariants as at creation and a domain event), a change-reservation-note slice in the reservations area, and the domain event among those the get-day-schedule slice listens to.

## Out of scope

- A second, separate note next to the reservation note.
- The author of a note, the time it was written, and several notes on one reservation.
- A history of changes to the note (who, when, the previous text).
- Notes on lanes, lane outages or single lane bookings.
- Notifying the customer of a change of the note.
- Protection against concurrent edits (optimistic concurrency); the last write wins (ADR 0007).
- Searching reservations by their note.
- One endpoint for editing the whole reservation (contact details, note and lane booking times); it would supersede ADR 0007.
- Content types other than `application/json` (including `application/merge-patch+json`), repeated field names in JSON, and field names in a different letter case.

## Open questions

None.
