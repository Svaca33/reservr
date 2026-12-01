# Spec 0001: Lane reservation

## Problem

A customer phones the venue (or walks in) and asks for one or more lanes. The staff member taking the call has no way to record the reservation in Reservr. Nothing stops two staff members from booking the same lane at the same time for two different customers.

## Solution

The staff member creates a reservation for the customer. A reservation has one or more lane bookings. Each lane booking has its own time range, but all of them have some shared time. The staff member enters the customer's name, plus a phone number, an email address and a note if they have them. Reservr accepts the reservation only if every lane is free for its whole time range, the times sit on the half-hour grid, the length of each lane booking is allowed and no lane booking starts in the past. If anything is wrong, Reservr reports every problem at once and stores nothing. The staff member can then fix the request and send it again.

This spec depends on spec 0002 (staff member creates a lane). All this spec needs from it is that `POST /lanes` returns `201` with the new lane's `id`.

## User stories

1. As a staff member, I want to book a lane for a customer who phones in, so that the lane is theirs for that time. (R1, R2, R4, R5, R6, R7)
2. As a staff member, I want to book several lanes in one reservation, each for its own time range, so that a group that arrives together but plays for different lengths is one reservation. (R1)
3. As a staff member, I want Reservr to refuse a lane that is already booked at that time, so that the same lane is never booked for two customers at once. (R3)
4. As a staff member, I want to see every problem with a request at once, so that I can fix it in one go while the customer is still on the phone. (R8, R10)
5. As a staff member, I want to record the customer's name with an optional phone, email and note, so that we know who the reservation is for and how to reach them. (R5, R6)
6. As a developer, I want to fix now when I start the API outside Production, and only there, so that tests are repeatable and a fixed clock never reaches production. (R9)

## Rules and examples

Unless an example says otherwise:

- Now is 2026-12-05 17:30 Europe/Prague (UTC+01:00).
- All times are Europe/Prague local times on 2026-12-05.
- A request has a customer with only the name "Jan Novák", no note, and one lane booking 18:00–20:00.
- "Separately" lists independent requests or starts; each request uses its own lane, created like the others.
- "Error(s) on X" means that the keys of `errors` are exactly X, no more and no fewer. How many messages a key has, and their wording, is not checked.
- Each example starts with the staff member creating the lanes it names through `POST /lanes`, and the requests use the `id`s that call returns.
- Lane numbers in the examples ("lane 1", "lane 2") are only labels within that example. Each test uses lane numbers that no other test in the same run uses, and never 1 or 999, which are set aside for R2.E1 and R2.E2 in spec 0002.
- Any reservation that already exists in a situation is created beforehand through `POST /reservations`.
- "Afterwards" in an expected outcome means a follow-up `POST /reservations` that shows a refused request booked nothing.
- The Guards column names the faulty behaviour the example catches.
- Each R9 example starts its own API instance in the stated environment and passes it a reachable database, which may be empty. The defaults above about now, lanes and requests do not apply to R9.

### R1 - A reservation has at least one lane booking, each lane appears at most once, and all lane bookings share at least one instant.

Each lane booking has a half-open time range [start, end). Lane bookings that only touch, where one ends at the instant the other starts, do not share an instant. A repeated lane is reported on its second and every later occurrence, whether or not there is shared time.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R1.E1 | Lane 1 is free | Book lane 1 18:00–20:00 | 201; the reservation has one lane booking, lane 1 18:00–20:00 | A reservation with one lane booking is refused. |
| R1.E2 | Lanes 1 and 2 are free | Book lane 1 18:00–20:00 and lane 2 18:00–20:00 | 201; the reservation has both lane bookings | A reservation with several lane bookings is refused. |
| R1.E3 | Lanes 1 and 2 are free | Book lane 1 17:30–19:00 and lane 2 18:30–21:00 | 201; each lane booking keeps its own time range | All lane bookings in a reservation are forced onto the same time range. |
| R1.E4 | Lanes 1 and 2 are free | Book lane 1 18:00–19:00 and lane 2 18:30–20:00 (30 minutes of shared time) | 201 | A short shared time is not enough. |
| R1.E5 | Lanes 1 and 2 are free | Book lane 1 18:00–19:00 and lane 2 19:00–20:00 | 400; error on `laneBookings`. Afterwards, booking lane 1 18:00–19:00 and lane 2 18:00–20:00 returns 201 | Touching time ranges count as sharing an instant. |
| R1.E6 | Lanes 1 and 2 are free | Book lane 1 18:00–19:00 and lane 2 20:00–21:00 | 400; error on `laneBookings`. Afterwards, booking lane 1 18:00–19:00 returns 201 | Disjoint time ranges are accepted as one reservation. |
| R1.E7 | — | Send a reservation with `laneBookings: []` | 400; error on `laneBookings` | A reservation without lane bookings is accepted. |
| R1.E8 | Lane 1 is free | Book lane 1 18:00–19:00 and lane 1 19:00–20:00 in one reservation | 400; errors on `laneBookings[1].laneId` and `laneBookings`. Afterwards, booking lane 1 18:00–20:00 returns 201 | The same lane is accepted twice in one reservation, or a repeated lane hides the missing shared time. |
| R1.E9 | Lane 1 is free | Book lane 1 18:00–20:00 three times in one reservation | 400; errors on `laneBookings[1].laneId` and `laneBookings[2].laneId` | Only the first repetition of a lane is reported, or the first occurrence is reported too. |

### R2 - Every lane booking starts and ends on a whole or half hour in Europe/Prague time, lasts 60 to 240 minutes of elapsed time, and its times carry a UTC offset.

Length is the elapsed time between the two instants, not the difference on the wall clock. Europe/Prague offsets are whole hours, so the grid is the same in Prague time and in UTC. A time with non-zero seconds or a non-zero fraction is off the grid.

A time is readable when it has the form `YYYY-MM-DDTHH:MM[:SS[.f]](Z|±HH:MM)`, with an uppercase `T` and `Z`, optional seconds, a fraction of 1 to 7 digits and an offset of at most ±14:00. Any other time is refused on its own field.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R2.E1 | Lane 1 is free | Book lane 1 18:00–19:30 | 201 | A half-hour end is refused. |
| R2.E2 | Lane 1 is free | Book lane 1 18:00–19:00 (60 minutes) | 201 | The minimum length is treated as exclusive. |
| R2.E3 | Lane 1 is free | Book lane 1 18:00–22:00 (240 minutes) | 201 | The maximum length is treated as exclusive. |
| R2.E4 | Lane 1 is free | Book lane 1 18:00–18:30 (30 minutes) | 400; error on `laneBookings[0].end` | A lane booking shorter than the minimum is accepted. |
| R2.E5 | Lane 1 is free | Book lane 1 18:00–22:30 (270 minutes) | 400; error on `laneBookings[0].end` | A lane booking longer than the maximum is accepted. |
| R2.E6 | Lane 1 is free | Book lane 1 18:15–19:15 | 400; errors on `laneBookings[0].start` and `laneBookings[0].end` | An off-grid time is accepted when the length is valid. |
| R2.E7 | Lane 1 is free | Book lane 1 with start `2026-12-05T17:00:00Z` and end `2026-12-05T19:00:00Z` (18:00–20:00 Prague) | 201; the response shows start `2026-12-05T17:00:00Z` | A time in another offset is checked against the grid without converting it to Prague time. |
| R2.E8 | Lane 1 is free | Book lane 1 with start `2026-12-05T23:00:00+05:45` (18:15 Prague) and end `2026-12-06T01:00:00+05:45` | 400; errors on `laneBookings[0].start` and `laneBookings[0].end` | The grid is checked in the sender's offset instead of Prague time. |
| R2.E9 | Lane 1 is free | Book lane 1 with start `2026-12-05T18:00:00` (no offset) and end `2026-12-05T20:00:00+01:00` | 400; error on `laneBookings[0].start` | A time without an offset is guessed at instead of refused. |
| R2.E10 | Lane 1 is free | Book lane 1 20:00–18:00 | 400; error on `laneBookings[0].end` | An end before the start yields a negative or ignored length. |
| R2.E11 | Lane 1 is free; on 2027-03-28 Prague clocks jump from 02:00 to 03:00 | Book lane 1 with start `2027-03-28T01:30:00+01:00` and end `2027-03-28T03:30:00+02:00` (60 minutes elapsed, 120 on the wall clock) | 201 | Length is measured on the wall clock instead of as elapsed time. |
| R2.E12 | Lane 1 is free; on 2027-03-28 Prague clocks jump from 02:00 to 03:00 | Book lane 1 with start `2027-03-28T01:30:00+01:00` and end `2027-03-28T02:30:00+02:00` (the same instant, 0 minutes) | 400; error on `laneBookings[0].end` | A zero-length lane booking across the spring change is accepted. |
| R2.E13 | Lane 1 is free; on 2027-10-31 Prague clocks fall back from 03:00 to 02:00 | Book lane 1 with start `2027-10-31T02:00:00+02:00` and end `2027-10-31T02:00:00+01:00` (60 minutes elapsed, 0 on the wall clock) | 201 | The repeated autumn hour is counted as 0 minutes. |
| R2.E14 | Lane 1 is free; on 2027-10-31 Prague clocks fall back from 03:00 to 02:00 | Book lane 1 with start `2027-10-31T01:00:00+02:00` and end `2027-10-31T04:00:00+01:00` (240 minutes elapsed) | 201 | 240 minutes across the autumn change is counted as 180 or 300. |
| R2.E15 | Lane 1 is free; on 2027-10-31 Prague clocks fall back from 03:00 to 02:00 | Book lane 1 with start `2027-10-31T00:30:00+02:00` and end `2027-10-31T04:00:00+01:00` (270 minutes elapsed, 210 on the wall clock) | 400; error on `laneBookings[0].end` | 270 minutes across the autumn change is accepted because the wall clock shows 210. |
| R2.E16 | Lane 1 is free | Book lane 1 with end 20:00 and start `2026-12-05T18:00+01:00`; separately, with start `2026-12-05T18:00:00.000+01:00`; separately, with start `2026-12-06T07:00:00+14:00` | Each: 201; the response shows start `2026-12-05T17:00:00Z` | Missing seconds, a zero fraction or the largest offset is refused. |
| R2.E17 | Lane 1 is free | Book lane 1 with end 20:00 and start `2026-12-05`; separately, with start `2026-12-05 18:00:00+01:00`; separately, with start `2026-12-06T08:00:00+15:00`; separately, with start `2026-12-05T18:00:00.00000000+01:00` | Each: 400; error on `laneBookings[0].start` | A time outside the accepted form is guessed at or truncated. |
| R2.E18 | Lane 1 is free | Book lane 1 18:00:30–19:00:30 | 400; errors on `laneBookings[0].start` and `laneBookings[0].end` | The grid check ignores seconds. |
| R2.E19 | Lane 1 is free | Book lane 1 with start `2026-12-05T18:00:00+01:00` and end `2026-12-05T20:00:00` (no offset) | 400; error on `laneBookings[0].end` | An offset is required only on the start. |
| R2.E20 | Lanes 1 and 2 are free | Book lane 1 20:00–18:00 and lane 2 18:00–20:00 | 400; error on `laneBookings[0].end` | An end before the start also yields a misleading shared time error. |

### R3 - Lane bookings never conflict, across all reservations and even when requests arrive at the same moment; back-to-back lane bookings are allowed with no gap.

In R3.E1–R3.E7, all times are on Sunday 2026-12-06, and lane 1 is already booked 18:00–20:00 that day by another reservation. The next day is used so that lane bookings before 18:00 are not in the past.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R3.E1 | Lane 1 booked 18:00–20:00 | Book lane 2 18:00–20:00 | 201 | Lane bookings on other lanes count as conflicts. |
| R3.E2 | Lane 1 booked 18:00–20:00 | Book lane 1 20:00–21:00 | 201 | A lane booking that starts exactly when another ends is refused. |
| R3.E3 | Lane 1 booked 18:00–20:00 | Book lane 1 17:00–18:00 | 201 | A lane booking that ends exactly when another starts is refused. |
| R3.E4 | Lane 1 booked 18:00–20:00 | Book lane 1 19:30–21:00 | 409; `conflicts` lists lane 1 from `2026-12-06T18:30:00Z` to `2026-12-06T20:00:00Z` | A partial overlap at the end is accepted. |
| R3.E5 | Lane 1 booked 18:00–20:00 | Book lane 1 18:30–19:30 | 409; `conflicts` lists lane 1 from `2026-12-06T17:30:00Z` to `2026-12-06T18:30:00Z` | A lane booking inside an existing one is accepted. |
| R3.E6 | Lane 1 booked 18:00–20:00 | Book lane 1 17:00–21:00 | 409; `conflicts` lists lane 1 from `2026-12-06T16:00:00Z` to `2026-12-06T20:00:00Z` | A lane booking that wraps an existing one is accepted. |
| R3.E7 | Lane 1 booked 18:00–20:00; lane 2 free | Book lane 2 19:00–21:00 and lane 1 19:30–21:00 in one reservation | 409; `conflicts` lists only lane 1 from `2026-12-06T18:30:00Z` to `2026-12-06T20:00:00Z`. Afterwards, booking lane 2 19:00–21:00 returns 201 | Some lane bookings of a reservation are stored when another one conflicts. |
| R3.E8 | Lane 3 is free | Send 10 identical requests for lane 3 18:00–20:00 in parallel | Exactly one returns 201 and the other nine return 409; `conflicts` of each 409 lists lane 3 from `2026-12-05T17:00:00Z` to `2026-12-05T19:00:00Z` | Concurrent requests create conflicting lane bookings, or a 409 caused by a concurrent request lacks `conflicts`. |
| R3.E9 | Lanes 1 and 2 are booked on 2026-12-06 18:00–20:00 | On 2026-12-06, book lane 2 19:00–21:00 and lane 1 19:30–21:00 in one reservation | 409; `conflicts` lists lane 2 from `2026-12-06T18:00:00Z` to `2026-12-06T20:00:00Z`, then lane 1 from `2026-12-06T18:30:00Z` to `2026-12-06T20:00:00Z` | Only the first conflict is listed, or conflicts are not in the order of the request. |
| R3.E10 | Lanes 4 and 5 are free | In parallel, send 5 requests for lanes 4 and 5 (in this order) and 5 requests for lanes 5 and 4 (in this order), every lane booking 18:00–20:00 | Exactly one returns 201 and the other nine return 409; `conflicts` of each 409 lists both lanes in the order of its own request | Concurrent requests for the same lanes in opposite order deadlock and return 500. |

### R4 - No lane booking starts before now; there is no limit on how far ahead a reservation can be created.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R4.E1 | Now is 2026-12-05 17:30 Europe/Prague | Book lane 1 19:00–21:00 | 201 | A later lane booking on the same day is refused. |
| R4.E2 | Now is 2026-12-05 17:30 Europe/Prague | Book lane 1 17:30–19:00 | 201 | A lane booking that starts exactly now is refused. |
| R4.E3 | Now is 2026-12-05 17:30 Europe/Prague | Book lane 1 17:00–19:00 | 400; error on `laneBookings[0].start` | The end is checked instead of the start. |
| R4.E4 | Now is 2026-12-05 17:30 Europe/Prague | Book lane 1 19:00–21:00 and lane 2 17:00–20:00 | 400; error on `laneBookings[1].start`. Afterwards, booking lane 1 19:00–21:00 returns 201 | Only the first lane booking is checked, or the valid lane booking is stored. |
| R4.E5 | Now is 2026-12-05 17:30 Europe/Prague | Book lane 1 2031-06-01 18:00–20:00 (Prague, UTC+02:00) | 201 | A hidden limit refuses far-future dates. |

### R5 - The customer's name is required; phone and email are optional, but when given they must be well formed.

The name is trimmed and must be 1–100 characters after trimming. A phone is at most 30 characters and contains only digits 0–9, spaces and `+ - ( )`. An email is at most 254 characters and has exactly one `@` with a non-empty part on each side.

Phone and email are trimmed too, and their limits and form apply after trimming. A phone or email that is empty after trimming counts as not given (null).

Trimming removes Unicode whitespace from both ends. A character is a Unicode code point. Text that contains U+0000 or an unpaired surrogate is refused on its field. The same holds for the note (R6).

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R5.E1 | Lane 1 is free | Book with name "Jan Novák" and phone "+420 777 123 456" | 201; the response shows both | The typical phone reservation is refused. |
| R5.E2 | Lane 1 is free | Book with name "Jan Novák", no phone, no email | 201; phone and email are null | Phone or email is required. |
| R5.E3 | Lane 1 is free | Book with a 100-character name; separately, with a 101-character name | 100 characters: 201; 101 characters: 400, error on `customer.name` | The name length limit is off by one. |
| R5.E4 | Lane 1 is free | Book with name "  Jan  " | 201; the response shows name "Jan" | Surrounding spaces are stored. |
| R5.E5 | Lane 1 is free | Book with the name missing; separately, with name `""`; separately, with name `"   "` | Each: 400; error on `customer.name` | A blank name passes as present. |
| R5.E6 | Lane 1 is free | Book with a 30-character phone; separately, with a 31-character phone | 30 characters: 201; 31 characters: 400, error on `customer.phone` | The phone length limit is off by one. |
| R5.E7 | Lane 1 is free | Book with phone "volat večer" | 400; error on `customer.phone` | Free text is accepted as a phone. |
| R5.E8 | Lane 1 is free | Book with email "jan@example.cz" | 201; the response shows the email | A valid email is refused. |
| R5.E9 | Lane 1 is free | Book with email "jan.example.cz"; separately, with "@example.cz" | Each: 400; error on `customer.email` | An email without `@` or without a local part is accepted. |
| R5.E10 | Lane 1 is free | Book with a 254-character email; separately, with a 255-character email | 254 characters: 201; 255 characters: 400, error on `customer.email` | The email length limit is off by one. |
| R5.E11 | Lane 1 is free | Book with email "jan@"; separately, with "jan@a@b.cz" | Each: 400; error on `customer.email` | An email with nothing after `@` or with two `@` is accepted. |
| R5.E12 | Lane 1 is free | Book with phone and email both `""`; separately, both `"   "`; separately, both null | Each: 201; phone and email are null | An empty phone or email is refused or stored as empty text. |
| R5.E13 | Lane 1 is free | Book with phone "  777 123 456  " and email " jan@example.cz " | 201; the response shows phone "777 123 456" and email "jan@example.cz" | Surrounding spaces of a phone or email are stored. |
| R5.E14 | Lane 1 is free | Book with a 30-character phone that also has spaces before and after it | 201; the response shows the 30 characters | The phone length is checked before trimming. |
| R5.E15 | Lane 1 is free | Book with a name of 100 emoji (U+1F600); separately, of 101 | 100 emoji: 201; 101 emoji: 400, error on `customer.name` | Length is counted in UTF-16 units or bytes. |
| R5.E16 | Lane 1 is free | Book with the JSON name `"Jan\u0000"`; separately, `"Jan\ud800"` | Each: 400; error on `customer.name` | Text that cannot be stored returns 500. |

### R6 - A reservation may carry an optional note of at most 500 characters.

The note is trimmed, and the limit applies after trimming. Spaces and line breaks inside it are kept. A note that is empty after trimming counts as not given (null).

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R6.E1 | Lane 1 is free | Book with no note | 201; note is null | The note is required. |
| R6.E2 | Lane 1 is free | Book with a 500-character note | 201; the response shows the full note | The note is truncated, or the limit is treated as exclusive. |
| R6.E3 | Lane 1 is free | Book with a 501-character note | 400; error on `note` | A note over the limit is accepted. |
| R6.E4 | Lane 1 is free | Book with note `""`; separately, with note `"   "` | Each: 201; note is null | An empty note is stored as empty text. |
| R6.E5 | Lane 1 is free | Book with the JSON note `"  dort\nv 19:00  "` | 201; the response shows note `"dort\nv 19:00"` | Surrounding spaces are stored, or the line break inside the note is lost. |
| R6.E6 | Lane 1 is free | Book with a 500-character note that also has spaces before and after it | 201; the response shows the 500 characters | The note length is checked before trimming. |
| R6.E7 | Lane 1 is free | Book with the JSON note `"a\u0000b"` | 400; error on `note` | A note that cannot be stored returns 500. |

### R7 - Every lane booking refers to an existing lane by its id.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R7.E1 | Lane 1 was created through `POST /lanes` | Book lane 1 using the `id` that `POST /lanes` returned | 201; the response shows that `laneId` | Lanes are looked up by number instead of id. |
| R7.E2 | No lane has id `00000000-0000-7000-8000-000000000001` | Book that id 18:00–20:00 | 400; error on `laneBookings[0].laneId` | An unknown lane returns 201, 404 or 500. |

### R8 - A refused request reports every validation error at once, and conflicts are checked only when there are none.

A check is skipped only when it cannot be evaluated:

- A field that is not readable reports only its own error.
- Length needs both times readable. An end at or before the start is reported only on `end`.
- Shared time needs every lane booking to have readable times with the start before the end. Errors of the grid, the length or a start before now do not skip it.
- Whether a lane exists is checked even when there are other errors.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R8.E1 | Lane 1 is free | Book with an empty name and lane 1 18:15–19:15 | 400; errors on `customer.name`, `laneBookings[0].start` and `laneBookings[0].end` | Validation stops at the first error. |
| R8.E2 | Lane 1 is booked on 2026-12-06 18:00–20:00 | Book lane 1 on 2026-12-06 18:15–19:15 | 400; errors on `laneBookings[0].start` and `laneBookings[0].end`; no `conflicts` | An invalid request returns 409 because the conflict check runs first. |
| R8.E3 | Lane 1 is booked on 2026-12-06 18:00–20:00 | Book lane 1 on 2026-12-06 19:00–20:00 with an empty name | 400; error on `customer.name`; no `conflicts` | Conflicts of valid lane bookings are checked although the request has other errors. |
| R8.E4 | Lanes 1 and 2 are free | Book lane 1 18:15–19:15 and lane 2 20:00–21:00 | 400; errors on `laneBookings[0].start`, `laneBookings[0].end` and `laneBookings` | A grid error hides the missing shared time. |
| R8.E5 | No lane has id `00000000-0000-7000-8000-000000000001` | Book that id 18:00–20:00 with an empty name | 400; errors on `customer.name` and `laneBookings[0].laneId` | The lane is not looked up when the request has other errors. |

### R9 - Now comes from the system clock unless `Clock:FixedNow` fixes it outside Production, and the API refuses to start when that setting is present in Production or its value is not a readable time.

The value is read in the form R2 gives for times; it may have non-zero seconds. An empty value counts as present and not readable. When no environment is set, the API runs in Production. The effect of a fixed now on lane bookings is checked by R4.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R9.E1 | Environment Development; `Clock:FixedNow` is `2026-12-05T17:30:00+01:00` | Start the API | Healthy | A valid fixed now stops the API outside Production. |
| R9.E2 | Environment Production; `Clock:FixedNow` is `2026-12-05T17:30:00+01:00` | Start the API | Start refused | A fixed now is used or silently ignored in Production. |
| R9.E3 | Environment Production; `Clock:FixedNow` is not set | Start the API | Healthy | The API cannot start in Production at all, or its health cannot be observed there. |
| R9.E4 | Environment Development; `Clock:FixedNow` is `zítra`; separately, `2026-12-05T17:30:00` (no offset) | Start the API | Each: start refused | A value that is not readable is guessed at, or the system clock is used silently. |
| R9.E5 | Environment Development; `Clock:FixedNow` is set to an empty value; separately, the same in Production | Start the API | Each: start refused | An empty value is treated as not set. |
| R9.E6 | No environment is set; `Clock:FixedNow` is `2026-12-05T17:30:00+01:00` | Start the API | Start refused | A missing environment is treated as a non-Production one. |
| R9.E7 | Environment Staging; `Clock:FixedNow` is `2026-12-05T17:30:00+01:00` | Start the API | Healthy | A fixed now is allowed only in Development. |
| R9.E8 | Environment Production; `Clock:FixedNow` is `zítra` | Start the API | Start refused | A value that is not readable is ignored in Production. |

### R10 - A malformed request is refused with an error keyed by the path of each malformed field, and unknown fields are ignored.

A required field that is missing or null, and any field of the wrong JSON type, is malformed. For an optional field, missing and null mean the same. Types are never converted. When an object or array itself is malformed, only its own path is reported and nothing inside it. A body that is not a JSON object is reported as `$`. A `laneId` is a UUID written with hyphens, in either letter case.

| ID | Situation | Action | Expected outcome | Guards |
|---|---|---|---|---|
| R10.E1 | — | Send `{}` | 400; errors on `customer` and `laneBookings` | A missing object or array crashes the request, or only the first one is reported. |
| R10.E2 | Lane 1 is free | Book with `customer` null; separately, with `customer` `"Jan"` | Each: 400; error on `customer` | A customer that is not an object crashes the request, or fields inside it are reported too. |
| R10.E3 | — | Send a reservation with `laneBookings` null; separately, with `laneBookings` `{}` | Each: 400; error on `laneBookings` | Lane bookings that are not an array crash the request. |
| R10.E4 | — | Send a reservation with `laneBookings: [null]`; separately, with `laneBookings: [5]` | Each: 400; error on `laneBookings[0]` | A lane booking that is not an object crashes the request, or fields inside it are reported too. |
| R10.E5 | — | Send a reservation with `laneBookings: [{}]` | 400; errors on `laneBookings[0].laneId`, `laneBookings[0].start` and `laneBookings[0].end` | Missing fields take default values, or only the first one is reported. |
| R10.E6 | — | Book 18:00–20:00 with `laneId` `"abc"`; separately, with 5; separately, with null | Each: 400; error on `laneBookings[0].laneId` | A `laneId` that is not a UUID yields the framework's default error or 500. |
| R10.E7 | Lane 1 is free | Book lane 1 with end 20:00 and start missing; separately, with start 5; separately, with start `"zítra"` | Each: 400; error on `laneBookings[0].start` | A start that is not readable also yields errors of rules that depend on it. |
| R10.E8 | Lane 1 is free | Book with `customer.name` 5; separately, with `customer.phone` 777123456; separately, with `customer.email` true; separately, with `note` 5 | Each: 400; error on that field (`customer.name`; `customer.phone`; `customer.email`; `note`) | A value of the wrong type is converted to text. |
| R10.E9 | — | Book with `laneId` `"abc"`, start null, end 20:00 and email "x" | 400; errors on `laneBookings[0].laneId`, `laneBookings[0].start` and `customer.email` | Malformed fields are reported one at a time, or without the other validation errors. |
| R10.E10 | Lane 1 is free | Book lane 1 18:00–20:00 and, in the same reservation, `laneId` `"abc"` 18:00–20:00 | 400; error on `laneBookings[1].laneId`. Afterwards, booking lane 1 18:00–20:00 returns 201 | The well-formed lane booking is stored. |
| R10.E11 | Lane 1 is free | Book lane 1 18:00–20:00 with an extra top-level field `"players": 4` | 201 | An unknown field makes the request fail. |
| R10.E12 | Lane 1 is free | Book with the `laneId` in uppercase; separately, with the `laneId` without hyphens | Uppercase: 201; without hyphens: 400, error on `laneBookings[0].laneId` | Letter case matters, or other ways of writing a UUID are accepted. |
| R10.E13 | — | Send the body `{`; separately, an empty body; separately, `[]`; separately, `null` (all with a JSON content type) | Each: 400; error on `$` | A body that is not readable yields the framework's default error or 500. |
| R10.E14 | Lanes 1 and 2 are free | Book lane 1 with start missing and end 20:00, and lane 2 18:00–20:00 | 400; error on `laneBookings[0].start` | Shared time is checked although a time is not readable. |

## Interface

The behaviour is checked through the HTTP API.

### Create lane (prerequisite from spec 0002)

`POST /lanes`

The examples use it only to set up their situation. Its inputs, rules and other outcomes belong to spec 0002.

| Outcome | Response |
|---|---|
| Created | `201 Created`; the body has the new lane's `id` |

### Create reservation

`POST /reservations`

Inputs (JSON body; unknown fields are ignored, R10):

- `customer`: object, required (R10).
- `customer.name`: string, required. Trimmed, 1–100 characters (R5).
- `customer.phone`: string or null. Trimmed; empty means null. At most 30 characters; digits 0–9, spaces and `+ - ( )` only (R5).
- `customer.email`: string or null. Trimmed; empty means null. At most 254 characters; exactly one `@` with a non-empty part on each side (R5).
- `note`: string or null. Trimmed; empty means null. At most 500 characters (R6).
- `laneBookings`: required array of lane bookings, at least one, each lane at most once, all sharing an instant (R1). Each lane booking has:
  - `laneId`: required, the lane id that `POST /lanes` returned (R7), a UUID with hyphens in either letter case (R10);
  - `start`, `end`: required date-times in the form `YYYY-MM-DDTHH:MM[:SS[.f]](Z|±HH:MM)` (R2), for example `2026-12-05T18:00:00+01:00`. They lie on :00 or :30 Europe/Prague time, the time range is [start, end), it lasts 60–240 minutes of elapsed time and start is not before now (R2, R4).

| Outcome | Response |
|---|---|
| Created | `201 Created`, `Location: /reservations/{id}`. The body has `id`, `customer` (`name`, `phone`, `email`), `note` and `laneBookings[]` (`laneId`, `start`, `end`) in the order of the request. Times are in UTC, written exactly as `YYYY-MM-DDTHH:MM:SSZ`. |
| Invalid or malformed input, including an unknown lane | `400 Bad Request`, validation problem details. `errors` is keyed by field path (`$` for a body that is not a JSON object, `customer`, `customer.name`, `customer.phone`, `customer.email`, `note`, `laneBookings`, `laneBookings[i]`, `laneBookings[i].laneId`, `laneBookings[i].start`, `laneBookings[i].end`) and has exactly the keys of all errors. There is no `conflicts`. Nothing is stored; a follow-up request for any valid lane bookings succeeds. |
| Conflict with another reservation | `409 Conflict`, problem details with `conflicts: [{ laneId, start, end }]`. It lists the lane bookings from this request that conflict with an existing lane booking, also when the conflict comes from a concurrent request, in the order of the request and with times written as in the `201` body. It does not reveal the other reservation or its customer. Nothing is stored; a follow-up request for the lane bookings without a conflict succeeds. |

Validation runs first; the conflict check runs only on a request that passed validation (R8).

### Health

`GET /health`, in every environment

Inputs: none.

| Outcome | Response |
|---|---|
| Healthy | `200 OK` |

### Startup and setting the clock in tests

The API reads now from a time provider. The setting `Clock:FixedNow` is passed when the API starts, for example as the environment variable `Clock__FixedNow=2026-12-05T17:30:00+01:00`. The fixed now applies for as long as that API instance runs, so tests choose their dates relative to it. The environment and the database connection are passed at startup too.

| Outcome | What the test observes |
|---|---|
| Healthy | `GET /health` returns `200`. |
| Start refused | Within 30 seconds of the start, the log has an error that names `Clock:FixedNow`, and `GET /health` does not return `200` at any time during those 30 seconds. |

In Production, migrations are not applied, so only startup and `/health` can be checked there.

There is no per-request time override, because it would be a security hole in production.

## Decisions

- A reservation has 1..N lane bookings, each with its own time range. A group arriving together is one reservation, and plays of different lengths are still allowed.
- All lane bookings in a reservation must share at least one instant; time ranges that only touch do not count. Unrelated time ranges belong in separate reservations.
- A lane appears at most once per reservation. Two time ranges on one lane are two reservations, which keeps the model simple.
- Time ranges are half-open [start, end), and back-to-back lane bookings are allowed with no gap. This matches how the venue hands lanes over.
- Grid of 30 minutes, length 60–240 minutes, fixed for now. Making grid and limits configurable later must stay possible.
- Length is elapsed time, not wall-clock difference. The lane is occupied for the elapsed time, including on days when the clocks change.
- Times are sent with a required offset, stored in UTC, and rules are evaluated in Europe/Prague. This avoids guessing at ambiguous local times while keeping venue rules local; it also means a nonexistent or ambiguous local time cannot be sent.
- No lane booking may start before now; starting exactly at now is allowed. Staff should not book time that has already passed.
- There is no limit on how far ahead a reservation can be created. The venue sees no reason to limit it.
- Opening hours are not enforced. The staff member knows them; enforcing them is a later, separate feature.
- Customer contact details (name required, phone and email optional) are stored on the reservation, and there is no customer entity or deduplication yet. The model must allow linking a customer account later, so that the customer web is not blocked.
- A name with no phone and no email is allowed. A customer may ask in person.
- A reservation carries an optional note of up to 500 characters; the number of players is not recorded.
- Lanes are referenced by id, not number, because a lane number is a label for people.
- An unknown lane id is a 400 validation error, not a 404. It is bad input in the body, not a missing resource at the URL.
- Reservations are all-or-nothing, and every error is reported at once. The staff member can fix everything while on the phone.
- A conflict is a 409 that lists only the conflicting lane bookings from the request. This avoids leaking another customer's data.
- The absence of conflicts is guaranteed by a database exclusion constraint over lane and time range, which mirrors the domain invariant like the existing check constraints. Only the database can prevent conflicts under concurrent requests.
- The concurrency rule is checked with 10 parallel identical requests that expect exactly one 201. A correct system always passes, and a racy one fails with high probability.
- Lanes for the examples are created through `POST /lanes` (spec 0002), not raw SQL. Acceptance tests use only the public HTTP API, and fresh lanes per test keep tests on the shared database independent, since nothing can be deleted through the API.
- Lane numbers in the examples are labels, and tests work with the returned ids. Spec 0002 makes lane numbers unique, so a number reused by another test would be refused.
- "Nothing stored" is shown by a follow-up request for the valid lane bookings that succeeds. Where a refused request has no valid lane booking, no claim about storage is made. Internal state is not observable through the API.
- The API gets a time provider that can be fixed through `Clock:FixedNow`, which is honoured only outside Production; in Production its presence stops startup. Integration tests run the API out of process and can only control it through configuration, and a fixed clock must never reach production silently.
- A setting `Clock:FixedNow` that is present but not readable, even empty, stops startup in every environment. A test must never run on the system clock by mistake, and one simple rule covers every value.
- When no environment is set, the API counts as running in Production. This is the platform's default and the safe side for a fixed clock.
- `/health` is available in every environment, and the liveness endpoint `/alive` stays in Development only. A start in Production must be observable; the accepted cost is that anyone who can reach the API can see its health without logging in and each call queries the database, unless a proxy limits it.
- A refused start is observed through the log and `/health` within 30 seconds, not through an exit code. ADR 0003 allows only these two, and "never" needs a time limit.
- An expected outcome names the exact set of error keys, not a minimum. A minimum would pass code that also reports errors on valid fields, and the staff member would be sent to fix what is right.
- The number and wording of messages under a key are not part of the contract. They may change without changing behaviour.
- A check is skipped only when it cannot be evaluated. Every real problem is reported at once, without misleading errors derived from another one.
- Malformed input returns 400 validation problem details keyed by the path of the field, not the framework's default binding error, with `$` for a body that is not a JSON object. Binding the whole body at once would stop at the first malformed field and break reporting every error at once.
- Types are never converted, and unknown fields are ignored. Spec 0002 does the same.
- Only one form of date-time and one form of UUID are accepted. Looser parsing would guess an offset or a time.
- Phone, email and note are trimmed, and an empty one is null. An empty form field means "not given", and stray spaces carry no meaning.
- A character is a Unicode code point. This is how the database counts.
- Text with U+0000 or an unpaired surrogate is a validation error. It cannot be stored and would otherwise end as 500.
- Validation precedes the conflict check. Conflicts of a request that has to change anyway are of no use.
- Times in every response are in UTC as `YYYY-MM-DDTHH:MM:SSZ`, and lane bookings and conflicts keep the order of the request. The caller needs one format and can match them to what it sent.
- Concurrent requests for the same lanes in any order end in 201 or 409, never 500. The order of lanes in a request must not matter.
- Every Guards cell is one sentence naming the faulty behaviour the example catches. This gives the column one consistent style.
- New: a reservation entity with its lane bookings in the domain, their persistence configuration and a migration, and a create-reservation slice in a new reservations area.

## Out of scope

- Cancelling or changing a reservation.
- Reading reservations, including `GET /reservations/{id}`. `Location` already points to it, but the endpoint is a later feature.
- Creating lanes: everything about `POST /lanes` beyond returning the new `id`, including whether lane numbers are unique. That belongs to spec 0002.
- Payments, authentication and authorisation, recording which staff member created a reservation.
- UI for staff members and the customer web.
- An upper limit on the number of lanes in a reservation.
- Opening hours, cleaning gaps between lane bookings, the number of players.
- Configurable grid and length limits.
- A customer entity, deduplication of customers, linking reservations to customer accounts.
- Requests with a content type other than JSON, repeated field names in JSON, and field names in a different letter case.

## Open questions

None.
