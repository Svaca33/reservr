# Other sports are generalized only when one arrives, by renaming Lane

Reservr starts with bowling and is meant for other sports later, but there is no concrete second sport yet, so nothing is generalized in advance: `Lane`, `/lanes` and `laneId` stay, because an abstraction made without a real operation would be a guess. The trigger is an operator of a venue with another sport who has agreed to use Reservr and named a person who will describe how the venue works; interest, a demo or a test venue is not enough. Lane is then generalized in a separate step, before the first feature for the new sport: it is renamed to one general entity for whatever a reservation occupies, with the sport as its attribute, so that a single database constraint keeps preventing conflicts.

## Scope

- Only sports where a lane booking occupies the whole lane, court or table for its time range (tennis, badminton, squash, billiards). The definition of a conflict holds for them unchanged. Shared capacity (selling places in a pool or a class) and divisible areas (a hall split into three courts) are different models and need their own ADR.
- General as they are: Venue, Staff member, Customer, Reservation (at least one lane booking, and a shared time), Time range, Overlap and Shared time.
- General in meaning, tied to bowling by name: Lane booking and Conflict.
- Bowling only: Lane and the lane number range 1-999.
- Opening hours belong to the lanes, not to the venue: one venue can run bowling, billiards and a children's play area, each with its own hours. With a second sport, each sport has its own opening hours.
- The sport belongs to the lane, court or table, not to the venue, so one venue can offer several sports. A second sport and a second venue (ADR 0005) are independent, each with its own trigger. If both triggers occur together, the venue comes first.

## Considered Options

- **One entity and table per sport next to Lane**: rejected, because the conflict constraint would be repeated for each sport and a reservation would refer to different tables.
- **Inheritance, with Lane and others below a general entity**: rejected as premature. It pays off only once sports differ in behaviour.

## Consequences

- The rename is a breaking change of the API (`/lanes`, `laneId`, `laneBookings`) and the schema. This is accepted while all clients are our own.
- The name of the general entity is chosen at the trigger, with the actual second sport in hand. Until then the glossary has no term for it.
- Numbers will then be unique within a venue and a sport, because people say "lane 1" and "table 1". This only loosens the constraint, so existing data satisfies it.
- Whether one reservation may combine sports is left to the ADR at the trigger: the shared time rule would refuse bowling 17:00-19:00 followed by billiards 19:00-20:00.
