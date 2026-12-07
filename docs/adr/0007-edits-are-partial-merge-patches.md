# Edits of existing data are partial changes with JSON Merge Patch semantics

The staff member UI is to save an edit of existing data as soon as the staff member leaves a field, with no Save button. So an edit is a partial change of one sub-resource, sent as `PATCH` on that sub-resource (for example `PATCH /reservations/{id}/contact-details`) with JSON Merge Patch semantics (RFC 7396): a field missing from the body is unchanged, `null` clears it, and a value sets it. The UI sends only the field that was left, and never overwrites what a colleague changed meanwhile in another field.

## Considered Options

- **Full replacement** (the client always sends every field): rejected, because every save would also write the untouched fields, and a stale form would overwrite a colleague's change in another field.
- **One endpoint per field**: rejected, because Merge Patch already lets the UI send a single field; per-field endpoints would multiply the slices and repeat the rules they share.
- **`POST` of a command with a partial body**: rejected, because `PATCH` tells the caller that the change is partial, and an unusual mix would hide it.

## Consequences

- An edit targets a narrow sub-resource, never the whole aggregate, so an edit endpoint opens changing only what it names (spec 0003 refused `PATCH` on the whole reservation for this reason).
- For the same field the last write wins. Protection against concurrent edits (optimistic concurrency) is left to its own ADR.
- Commands that are not edits of existing data, such as creating or cancelling a reservation, stay `POST`s (ADR 0006).
