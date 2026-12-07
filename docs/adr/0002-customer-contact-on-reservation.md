# Customer contact details are stored on the reservation

A staff member records the customer's name, with an optional phone and email, for each reservation, typically while the customer is on the phone. These contact details are stored on the reservation itself; there is no customer entity yet. Nothing but the reservation needs the customer so far, and with phone and email optional a customer cannot be identified reliably during a call, so a customer entity would collect duplicates or wrong merges.

Customers will later get their own web to manage their reservations, and staff members and customers will log in separately to a shared backend. The logins are separate because permissions and the way an account comes to exist differ: a customer may reach only their own reservations. Customer login comes later because the first version is only a back office.

## Consequences

- Customers are not deduplicated: two reservations for the same person hold two independent copies of their contact details.
- The model must allow linking a reservation to a customer account later, so that the customer web is not blocked. The link will be optional, and the contact details stay on the reservation. How reservations get linked is left to a later ADR.
- The contact details are the current contact for that reservation, not a record of what was given when it was created: a staff member may correct them (spec 0005), and the original values are not kept. A history of selected changes, deletions and creations is planned later.
