# Spec 0005: Correct reservation contact details

## Problem

A staff member records the customer's name, phone and email when creating a reservation, often while the customer is on the phone. A name gets misspelt, a digit is misheard, or the customer calls later with a new number. Reservr has no way to correct the contact details of an existing reservation, so the staff member has to cancel it and create it again, which frees the lanes for a moment and risks losing them to a colleague.

## Solution

The staff member corrects the reservation contact details of one reservation: its customer's name, phone and email. Only the fields sent in the request change, so a future UI can save each field as soon as the staff member leaves it, without overwriting a field a colleague changed meanwhile. A phone or email can be cleared; the name cannot. The corrected values follow the same rules as when the reservation was created. If anything is wrong, Reservr reports every problem at once and changes nothing. A correction works on any reservation, also one that has started, has ended or is cancelled. The original values are not kept.

The day schedule shows the corrected contact details, and an open day schedule stream receives a new snapshot without reloading.

This spec depends on spec 0002 (`POST /lanes` returns `201` with the new lane's `id`), spec 0001 (`POST /reservations` returns `201` with the new reservation's `id`, and `409` when a lane booking conflicts), spec 0003 (`POST /reservations/{id}/cancellation` returns `204`) and spec 0004 (`GET /day-schedules/{date}` and its stream show each reservation with its `customer`).

## User stories

1. As a staff member, I want to correct a customer's misspelt name or misheard phone on their reservation, so that we can reach them and greet them by their name. (R1, R2)
2. As a staff member, I want to change only the field I edited, so that a UI that saves each field on leaving it never overwrites what a colleague changed in another field. (R1, R10)
3. As a staff member, I want to remove a wrong phone or email, so that nobody calls or writes to a stranger. (R1, R8)
4. As a staff member, I want to see every problem with a correction at once, and nothing saved until it is right, so that a half-correct contact is never stored. (R7, R11)
5. As a staff member, I want Reservr to refuse a field it does not know, so that the UI never reports as saved a value that was thrown away. (R9)
6. As a staff member, I want to correct the contact of a reservation that has started, has ended or is cancelled, so that the customer can still be reached about it. (R4, R5)
7. As a staff member, I want the day schedule to show a colleague's correction by itself, so that I never call an outdated number. (R3)

## Rules and examples

Unless an example says otherwise:

- Now is 2026-12-05 17:30 Europe/Prague (UTC+01:00), fixed through `Clock:FixedNow` as in spec 0001.
- All times are Europe/Prague local times on 2026-12-06.
- Each example starts with the staff member creating the lanes it names through `POST /lanes`, and uses the `id`s that call returns.
- Lane numbers in the examples ("lane 1", "lane 2") are only labels within that example. Each test uses lane numbers that no other test in the same run uses, and never 1 or 999, which are set aside for R2.E1 and R2.E2 in spec 0002.
- Reservation A is created beforehand through `POST /reservations` with a customer named "Jan Novák", phone "+420 777 123 456", email "jan@example.cz", no note, and lane 1 18:00–20:00, and the example uses the `id` that call returns. Reservation B, where an example names it, is created the same way on lane 2.
- "Correct A with X" means `PATCH /reservations/{id}/contact-details` with A's `id` and the JSON body X.
- "The day schedule shows ..." means that `GET /day-schedules/2026-12-06` with `Accept: application/json` lists the reservation with that `customer`. The tests share one database, so the reservation is found by its `id`.
- "Error(s) on X" means that the keys of `errors` are exactly X, no more and no fewer. How many messages a key has, and their wording, is not checked.
- The Guards column names the faulty behaviour the example catches.

### R1 - A correction changes only the fields present in the request, on the one reservation it names; the other fields and every other reservation keep their values.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R1.E1 | Reservation A | Correct A with `{ "phone": "+420 777 654 321" }` | 200; `name` "Jan Novák", `phone` "+420 777 654 321", `email` "jan@example.cz". The day schedule shows A with the same values | The typical correction is refused, or the fields not sent are cleared. |
| R1.E2 | Reservations A and B | Correct A with `{ "phone": "+420 777 654 321" }` | 200. The day schedule shows B with phone "+420 777 123 456" | A correction changes other reservations with the same customer. |
| R1.E3 | Reservation A | Correct A with `{ "email": null }`; then correct A with `{ "phone": "   " }` | First: 200; `email` null, `phone` "+420 777 123 456". Second: 200; `phone` null, `email` null. The day schedule shows A with phone and email null | A phone or email cannot be cleared, a blank value is stored as text, or `null` is read as "unchanged". |
| R1.E4 | Reservation A | Correct A with `{ "name": "Jana Nováková", "phone": "777 000 111", "email": "jana@example.cz" }` | 200; all three new values. The day schedule shows A with the same values | Only one field of a request is applied. |

### R2 - Corrected reservation contact details follow the rules of spec 0001 R5: the name is trimmed and has 1–100 characters, a phone has at most 30 characters of digits, spaces and `+ - ( )`, and an email has at most 254 characters and exactly one `@` with a non-empty part on each side.

Phone and email are trimmed too, and one that is empty after trimming counts as not given (null).

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R2.E1 | Reservation A | Correct A with `{ "name": "   " }` | 400; error on `name`. The day schedule shows A with name "Jan Novák" | A blank name is stored. |
| R2.E2 | Reservation A | Correct A with `{ "phone": "volat večer" }` | 400; error on `phone` | Free text is accepted as a phone. |
| R2.E3 | Reservation A | Correct A with `{ "email": "jan.example.cz" }` | 400; error on `email` | An email without `@` is accepted. |
| R2.E4 | Reservation A | Correct A with a 100-character name; separately, with a 101-character name; separately, with a 30-character phone; separately, with a 31-character phone | 100-character name: 200. 101-character name: 400, error on `name`. 30-character phone: 200. 31-character phone: 400, error on `phone` | A length limit differs from creating a reservation or is off by one. |
| R2.E5 | Reservation A | Correct A with `{ "name": "  Jana  ", "email": " jana@example.cz " }` | 200; `name` "Jana", `email` "jana@example.cz" | Surrounding spaces are stored. |

### R3 - An open day schedule stream receives a snapshot with the corrected reservation contact details within 5 seconds of the `200` response.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R3.E1 | Reservation A; a stream of the day schedule of 2026-12-06 is open and has received its first snapshot | Correct A with `{ "phone": "+420 777 654 321" }` | 200. Within 5 seconds of that response, the stream receives a `snapshot` that lists A with phone "+420 777 654 321" | A correction is not announced, so colleagues keep seeing the old contact. |

### R4 - The contact details of a cancelled reservation can be corrected; the reservation stays cancelled.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R4.E1 | Reservation A, cancelled | Correct A with `{ "phone": "+420 777 654 321" }` | 200; `phone` "+420 777 654 321". The day schedule of 2026-12-06 does not list A, and booking lane 1 18:00–20:00 afterwards returns 201 | A cancelled reservation is refused, or a correction restores it. |

### R5 - The contact details can be corrected at any time, also after the reservation has started.

A reservation that started before now or has already ended cannot be created through the API (spec 0001 R4), so the rule is checked at its boundary: a lane booking that starts exactly now has started.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R5.E1 | Now is 2026-12-05 17:30 Europe/Prague; reservation A has lane 1 on 2026-12-05 17:30–19:00 | Correct A with `{ "phone": "+420 777 654 321" }` | 200; `phone` "+420 777 654 321" | The time limit of cancelling (spec 0003 R2) is applied to a correction. |

### R6 - An unknown reservation, or an id that is not a GUID, returns 404.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R6.E1 | No reservation has id `00000000-0000-7000-8000-000000000001` | Correct that id with `{ "phone": "+420 777 654 321" }` | 404 | An unknown reservation returns 200, 400 or 500. |
| R6.E2 | — | Send `PATCH /reservations/abc/contact-details` with `{ "phone": "+420 777 654 321" }` | 404 | A route id that is not a GUID returns 400 or 500. |

### R7 - A refused correction reports every validation error at once and changes nothing, not even its valid fields.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R7.E1 | Reservation A | Correct A with `{ "name": "   ", "phone": "volat večer", "email": "jan.example.cz" }` | 400; errors on `name`, `phone` and `email`. The day schedule shows A with "Jan Novák", "+420 777 123 456", "jan@example.cz" | Validation stops at the first error. |
| R7.E2 | Reservation A | Correct A with `{ "phone": "+420 777 654 321", "email": "jan.example.cz" }` | 400; error on `email`. The day schedule shows A with phone "+420 777 123 456" | The valid fields of a refused correction are stored. |

### R8 - The name cannot be cleared.

A missing `name` leaves the name as it is (R1.E1); a `name` that is null or empty after trimming is an error.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R8.E1 | Reservation A | Correct A with `{ "name": null }`; separately, with `{ "name": "" }` | Each: 400; error on `name`. The day schedule shows A with name "Jan Novák" | A `null` name clears the name, or is read as "unchanged". |

### R9 - A field the correction does not know returns 400 with an error under its key and changes nothing.

The known fields are `name`, `phone` and `email`.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R9.E1 | Reservation A | Correct A with `{ "phone": "+420 777 654 321", "note": "Narozeniny" }` | 400; error on `note`. The day schedule shows A with phone "+420 777 123 456" | An unknown field is ignored, so the UI reports as saved a value that was thrown away. |
| R9.E2 | Reservation A | Correct A with `{ "customer": { "phone": "+420 777 654 321" } }` | 400; error on `customer`. The day schedule shows A with phone "+420 777 123 456" | The body shape of creating a reservation is accepted and silently changes nothing. |

### R10 - An empty correction changes nothing and returns the current reservation contact details.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R10.E1 | Reservation A | Correct A with `{}` | 200; `name` "Jan Novák", `phone` "+420 777 123 456", `email` "jan@example.cz". The day schedule shows A with the same values | An empty correction is refused or clears the fields. |

### R11 - A malformed request returns 400 and changes nothing; the shape of the error is not part of the contract.

A request is malformed when its body is not a JSON object or a value cannot be read as a string or null. A `name` that is null (R8) and a field the correction does not know (R9) are not malformed: they are validation errors. R7 does not apply to a malformed request.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R11.E1 | Reservation A | Correct A with `{ "phone": 5 }`; separately, with `{ "name": {} }` | Each: 400. The day schedule shows A with "Jan Novák", "+420 777 123 456", "jan@example.cz" | A value of the wrong type yields 500 or is stored as text. |
| R11.E2 | Reservation A | Send the body `[]`; separately, `{`; separately, an empty body (all with a JSON content type) | Each: 400 | A body that cannot be read yields 500. |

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

The examples use it to set up their situation and, in R4.E1, to observe that the lane stays free. Its inputs, rules and other outcomes belong to spec 0001.

| Outcome | Response |
|---|---|
| Created | `201 Created`; the body has the new reservation's `id` |

### Cancel reservation (prerequisite from spec 0003)

`POST /reservations/{id}/cancellation`

The examples use it only to set up their situation (R4.E1). Its inputs, rules and other outcomes belong to spec 0003.

| Outcome | Response |
|---|---|
| Cancelled | `204 No Content` |

### Get day schedule (prerequisite from spec 0004)

`GET /day-schedules/{date}`

The examples use it to observe the stored reservation contact details: the `customer` (`name`, `phone`, `email`) of each reservation, with `Accept: application/json`, and as a stream with `Accept: text/event-stream` (R3). Its inputs, rules and other outcomes belong to spec 0004, except that a correction of reservation contact details is now one of the changes that send a new snapshot.

| Outcome | Response |
|---|---|
| Day schedule | `200 OK`; `reservations[]` lists each reservation that is not cancelled with its `id` and `customer` |
| Stream | `200 OK`, server-sent events with `event: snapshot` and the day schedule as data; a new snapshot within 5 seconds of the `200` response to a correction that changes it |

### Correct reservation contact details

`PATCH /reservations/{id}/contact-details`, `Content-Type: application/json`

Inputs:

- `id` (route): the reservation's id, as `POST /reservations` returned it. The route accepts only a GUID.
- The body is a JSON object with optional fields, each applied only when present (JSON Merge Patch semantics):
  - `name`: string. Trimmed, 1–100 characters (R2). Cannot be null or empty (R8).
  - `phone`: string or null. Trimmed; null or empty means cleared. At most 30 characters; digits, spaces and `+ - ( )` only (R2).
  - `email`: string or null. Trimmed; null or empty means cleared. At most 254 characters; exactly one `@` with a non-empty part on each side (R2).
- Any other field is a validation error (R9).

| Outcome | Response |
|---|---|
| Corrected, including an empty body, a cancelled reservation and a reservation that has started (R1, R2, R4, R5, R10) | `200 OK`. The body is the resulting reservation contact details `{ name, phone, email }`, after trimming and with every field, also those the request did not change; `phone` and `email` are `null` when not given. |
| Invalid input, including a null or empty name and an unknown field (R2, R7, R8, R9) | `400 Bad Request`, validation problem details. `errors` is keyed by field (`name`, `phone`, `email`, or the unknown field's name) and has exactly the keys of all errors. Nothing changes. |
| Malformed request (R11) | `400 Bad Request`; the shape of the error is not part of the contract. Nothing changes. |
| Unknown reservation, including one of another venue, or an id that is not a GUID (R6) | `404 Not Found` |

### Setting the clock in tests

Now comes from the time provider of spec 0001. A test fixes it with `Clock:FixedNow` (for example `Clock__FixedNow=2026-12-05T17:30:00+01:00`) when it starts the API, outside Production only. One API instance with now at 2026-12-05 17:30 Europe/Prague serves every example. Now affects only which reservations a test can create (spec 0001 R4); a correction itself does not depend on now.

## Decisions

- New term **Reservation contact details**: the **Customer**'s name, with an optional phone and email, recorded on one **Reservation** (avoid: contact, customer data, customer info). - The glossary had no word for what a staff member corrects.
- ADR 0002 is amended, not superseded: reservation contact details are the current contact for that reservation, a staff member may correct them, and the original values are not kept; a history of selected changes, deletions and creations is planned later. - Its sentence that the contact details stay "as a record of what was given when it was created" contradicts correcting them; storing contact details on the reservation, with no customer entity, stays.
- New ADR 0007: edits of existing data are partial changes of one sub-resource with JSON Merge Patch semantics (a missing field is unchanged, `null` clears it, a value sets it); for the same field the last write wins until concurrency control gets its own ADR. - The UI is to save each field when the staff member leaves it, and a full replacement would overwrite a colleague's change in another field.
- ADR 0006 is amended, not superseded: "commands stay HTTP `POST`s" becomes "commands stay plain HTTP requests (`POST`, or `PATCH` for edits per ADR 0007)". - The point of that sentence is that data from the client flows through ordinary HTTP requests, not WebSockets; the rest of ADR 0006 stays in force.
- A correction is one use case with one endpoint, not one endpoint per field. - Merge Patch semantics already let the UI send a single field; per-field endpoints would triple the slices and repeat the rules.
- The correction is `PATCH /reservations/{id}/contact-details`. - `PATCH` says the change is partial; the narrow sub-resource changes only the contact, so the objection of spec 0003 to `PATCH` on the whole reservation (it would open changing anything) does not apply.
- The body is flat (`name`, `phone`, `email`), not nested under `customer` as when creating a reservation, and validation errors are keyed `name`, `phone` and `email`. - The route already names the contact details.
- Only fields present in the request change; a phone or email that is null or empty after trimming is cleared; the name cannot be cleared. - A missing field and `null` mean different things in Merge Patch, and the name is required (spec 0001 R5).
- Corrected values follow the rules of spec 0001 R5 unchanged. - The same contact details must not be valid at creation and invalid at correction, or the other way round.
- A refused correction reports every validation error at once and changes nothing, not even its valid fields. - As in spec 0001 R8, the staff member fixes everything in one go, and a half-applied correction is never stored.
- A field the correction does not know returns `400` with an error under its key. - Ignoring it, the framework's default, would let a UI that saves automatically report as saved a value that was thrown away.
- An empty body `{}` returns `200` with the current contact details and changes nothing. - In Merge Patch it is a change of nothing.
- A malformed request returns `400`, and the shape of its error is not part of the contract. - As in spec 0001 R10, the framework's default error is enough.
- Success returns `200 OK` with the resulting `{ name, phone, email }`. - The UI shows the stored, trimmed values at once, and for a cancelled reservation the response is the only place the correction is visible.
- The contact details of a cancelled reservation can be corrected, and the reservation stays cancelled. - A cancelled reservation is kept for later features such as cancellation fees, which need a correct contact.
- The contact details can be corrected at any time, also after the reservation has started or ended. - Unlike cancelling, a correction hides no no-show and changes no lanes; a customer may need to be reached after the game.
- A correction concerns one reservation and is not copied to other reservations of the same person. - Customers are not deduplicated (ADR 0002).
- An unknown reservation, including one of another venue (ADR 0005), and an id that is not a GUID return `404`. - The id is in the URL, as for cancelling in spec 0003.
- A correction records a domain event (reservation contact details corrected), and the day schedule listens to it, so an open stream receives a new snapshot. - Queries a screen shows are live (ADR 0006), and the day schedule shows the contact details.
- The corrected values are observed through the `200` response and the day schedule. - Reading one reservation is out of scope, and ADR 0003 allows only the public HTTP API.
- A reservation that started earlier or has ended gets no example; R5 is checked at its boundary, a reservation that starts exactly now. - Such a reservation cannot be created through the API (spec 0001 R4).
- New: correcting reservation contact details in the domain (the reservation's contact details become changeable, with the same invariants as at creation, and record a domain event), and a correct-reservation-contact-details slice in the reservations area. The get-day-schedule slice changes only in the domain events it listens to.

## Out of scope

- Changing the time ranges or lanes of a reservation's lane bookings.
- A history of changes to the contact details (who, when, the previous values); a history of selected changes, deletions and creations is planned later.
- Notifying the customer of a correction by email or SMS.
- Correcting the note of a reservation.
- Reading one reservation (`GET /reservations/{id}`).
- Protection against concurrent edits (optimistic concurrency); the last write wins.
- Copying a correction to other reservations of the same customer.
- Searching for a reservation by name or phone.
- Content types other than `application/json` (including `application/merge-patch+json`), repeated field names in JSON, and field names in a different letter case.

## Open questions

None.
