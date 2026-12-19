# A startup smoke test without Docker

A test in the no-Docker test projects, run by the commit hook, that starts the API in memory and fails when it no longer starts.

## Why

The integration tests already catch an API that no longer starts. The failure got through because the agent committed past a red suite, and the implementer's duty to fix or stop on a red suite after its change, with ship stopping before it merges such a report, answers that.

## Sources

- Retro of `ship-0010-logging`, build of run 50475314742 (https://github.com/Svaca33/reservr/actions/runs/50475314742): the API no longer started after a review fix, and the run stopped in CI.
