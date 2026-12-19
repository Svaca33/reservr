# Acceptance and holdout tests use only the public HTTP API

Acceptance and holdout tests set up every situation and observe every outcome through the public HTTP API, never through raw SQL or internal state. They check behaviour, so they survive changes to the code and the schema and work for any implementation of the spec. A holdout test is an acceptance test that the implementing agent does not see, so the agent cannot fit the code to it.

## Consequences

- A feature whose examples need data depends on the operation that creates it: the reservation examples (spec 0001) need `POST /lanes` (spec 0002).
- A claim about internal state has to be made observable: "nothing stored" is shown by a follow-up request that succeeds.
- The tests share one database and nothing can be deleted through the API, so each test creates its own lanes, with lane numbers no other test in the run uses.
- Two things are allowed beyond the API: configuration a test passes when it starts the API, such as the fixed time (`Clock:FixedNow`, outside Production only), and, for startup behaviour, the output of the process (`/health`, and the log, where a test finds the error of a refused start on standard error). There is no per-request time override, because it would be a security hole in production.
- Integration tests in `tests/Reservr.IntegrationTests` are outside this rule and may seed and delete data with raw SQL.
