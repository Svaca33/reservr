# Order of 404 and 400

A spec deciding whether a request that is both for an unknown resource and malformed (or invalid) returns `404` or `400`.

## Why

No one needs that order, and no example depends on it. Either answer is correct, so a spec leaves it open and a test does not pin it.

## Sources

- Prepare report of `ship-0008-change-lane-booking-times`, run 48297998526 (https://github.com/Svaca33/reservr/actions/runs/48297998526): spec 0008 does not say whether an unknown reservation with a malformed body returns 404 or 400 first.
