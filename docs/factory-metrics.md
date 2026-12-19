# Factory metrics

One row per /ship branch: how much running, human help and money one feature
took, from the grilling to the pull request. `/retro <branch>` adds the row
(step 5 of `.claude/skills/retro/SKILL.md`); the rows up to PR #57 were written
by hand. A value that was not recorded is "–".

## Columns

- **Date**: the day the pull request was opened.
- **Feature**: the spec's title and number; for an issue run, which has no
  spec, the issue's title and number.
- **Tickets**: the issues the pull request closes, without the spec's origin
  issues.
- **Runs**: the runs of `ship.yml` for the branch, fix runs included.
- **Interventions**: what the human had to do beyond answering questions and
  merging, such as dispatching `ship.yml` again after a stop or fixing
  something by hand.
- **Decisions**: the stops that waited for human judgement.
- **Job minutes**: the durations of the jobs of those runs, summed. "(local)"
  marks a run on the developer's machine, before /ship ran in CI.
- **Cost USD**: the `total_cost_usd` of every Claude Code step of those runs,
  summed: Claude Code's own estimate, not an invoice.
- **Holdout first pass**: "yes" when the `holdout` check passed on the first CI
  run of the pull request, "no" when it failed.
- **Review**: violations / judgement calls of the review in build.
- **Backlog**: open issues labelled `needs-grilling` / `factory` when the row
  was written.
- **PR**: the pull request.
- **Note**: what set the run apart. Nothing about the holdout tests beyond the
  words "holdout test defect".

## Runs

| Date | Feature | Tickets | Runs | Interventions | Decisions | Job minutes | Cost USD | Holdout first pass | Review | Backlog | PR | Note |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 2026-12-03 | Create lane (spec 0002) | #9 | – | 0 | 0 | ~18 (local) | – | yes | – | – | #14 | /implement, before /ship existed |
| 2026-12-03 | Lane reservation (spec 0001) | #10, #11 | – | 2 | 2 | – | – | – | – | – | #17 | first /ship, local |
| 2026-12-04 | Cancel reservation (spec 0003) | #19 | 1 | 0 | 0 | 33 (local) | – | yes | – | – | #20 | grilling to PR in one session |
| 2026-12-06 | Day schedule (spec 0004) | #24 | 2 | 1 | 0 | 49 | 2.75 | yes | 0 / 4 | – | #26 | first run in CI |
| 2026-12-07 | Correct contact details (spec 0005) | #28 | 1 | 1 | 0 | 30 | 1.20 | yes | 0 / 2 | – | #29 | prepare and build split |
| 2026-12-08 | Reservation detail (spec 0006) | #33 | 1 | 0 | 0 | 33 | 2.88 | yes | 0 / 0 | – | #34 | Opus 5.5, context measured |
| 2026-12-08 | Lane renumbering and outages (spec 0007) | #37–#42 | 4 | 3 | 0 | 151 | 14.37 | yes | 0 / 4 | – | #44 | first waves; 1-hour token limit |
| 2026-12-09 | Change booking times (spec 0008) | #46 | 1 | 0 | 0 | 67 | 8.24 | yes | 1 / 3 | – | #47 | first retro |
| 2026-12-13 | Concurrent outage removal (spec 0007 rev.) | #55 | 4 | 3 | 1 | 61 | 7.65 | no | 0 / 0 | – | #57 | holdout test defect; first deferred issue |
| 2026-12-18 | Change the reservation note (spec 0009) | #63 | 1 | 0 | 0 | 27 | 5.07 | yes | 0 / 2 | 4 / 3 | #64 | one ticket, no stops; tests and code written in one pass |
| 2026-12-18 | Read a JSON object body in one place (issue #68) | #68 | 2 | 1 | 1 | 25 | 2.95 | yes | 0 / 0 | 4 / 3 | #70 | first issue run; first run ended without its report |
| 2026-12-19 | Logging (spec 0010) | #73, #74 | 3 | 1 | 1 | 83 | 9.34 | yes | 0 / 5 | 4 / 3 | #75 | first spec without examples; review fix broke startup, fixed by hand |
