# Reservr will be a multi-tenant SaaS with the venue as the tenant

Reservr will serve independent operators who must not see each other's data. It will run as one shared installation with one database, where each lane belongs to exactly one venue, so a new operator needs no new deployment. The tenant is the venue: every two venues are isolated, even when they have the same operator, and a staff member may have access to several venues. Venue becomes an entity only when a second venue is confirmed, meaning that its operator has agreed to use Reservr and named a person who will describe how the venue works; until then Reservr has a single, implicit venue.

## Considered Options

- **One installation and database per venue**: rejected. It isolates data more strongly and needs no change to the model, but the cost of running it grows with every venue.
- **The operator as the tenant from the start**: deferred, because nothing needs the operator yet. It will be needed later, so it must stay possible (see Consequences).

## Consequences

- Isolation is enforced by shared infrastructure, never by a filter that each slice has to remember: an omission in a slice must not expose another venue's data. The mechanism (a global EF Core query filter, PostgreSQL row-level security or both) is chosen in an ADR when Venue is introduced.
- An id from another venue behaves as if it did not exist. A `laneId` of another venue in a reservation is refused like an unknown lane (400, spec 0001 R7).
- Staff member login, tied to venues, must exist before the first lane is created in the second venue. When Venue is introduced, all existing lanes are assigned to the existing venue.
- A lane number is unique within its venue. With a single venue, the unique index on the number alone (spec 0002) is enough; with the second venue, an index on venue and number replaces it. Existing data satisfies the new index, and reservations are unaffected because they refer to lanes by id.
- All lane bookings of a reservation are in one venue.
- The 30-minute grid, the 60-240 minute length and Europe/Prague are values of the venue. Only a value that actually differs for a new venue is moved into data; the others stay fixed.
- The operator will be added above the venue when an operator with several venues wants something shared between them. Data will still belong to the venue, so nothing moves and lane numbers stay unique within the venue. What is shared is left to a later ADR.
- Whether a customer account spans venues is left to the ADR on linking reservations to accounts (ADR 0002).
