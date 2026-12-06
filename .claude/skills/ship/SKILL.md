---
name: ship
description: Ship one spec, from writing it after grill-me to one checked PR of all its tickets, without merging. Writes the spec locally, then hands the tickets, implementation and PR to GitHub Actions.
argument-hint: "[<spec path>]"
disable-model-invocation: true
---

# Ship

Take one spec to a single checked PR that implements all its tickets. The argument is the spec's path. Without one, you run in the session that has just finished grill-me, and write the spec from it.

Ship runs in two parts. The **local part** (steps 1–3) runs here, with the user: it settles the spec and hands the branch over. The **CI part** (steps 4–9) runs without a user in `.github/workflows/ship.yml`, which follows this file from step 4. You are in the CI part when your prompt names a stop file.

The holdout stays unseen here too: read none of its test values, and give each subagent only what its step names.

Run one command per Bash call, without `&&` or `;`: the permission rules and the commit hook judge each call as one command. Your working directory stays in `reservr`; reach `../reservr-holdout` by path, and run git there as `git -C ../reservr-holdout <command>`.

Never merge a PR, never push to `main` of `reservr`, and never change a path under `.github/` or `.claude/`.

## Stops

Wherever a step says to stop, ask or tell the user:

- **Locally**, stop and ask or tell the user.
- **In CI**, the stop ends the run. Write the stop file the prompt names, in Markdown, with three headings: `### Reason` (what stopped you and at which step), `### Ticket` (the issue number and link, or "None") and `### Decide` (what the user has to decide or do, as a question when there is one). Then end your turn: do no further step, retry nothing and wait for nothing. The workflow puts the file into the job summary and fails the job.

After a CI stop, the user settles the answer on the branch (an answer about the spec goes into the spec, committed and pushed) and runs step 3 again. The CI part starts over from step 4 and reuses the tickets, holdout tests and implemented tickets it finds.

## 1. Check the start

Stop at the first failed check and tell the user which one and why:

- `reservr` is on `main`, `git status --porcelain` is empty, and after `git fetch origin` HEAD equals `origin/main`.
- `../reservr-holdout` passes the same check against its own `origin/main`.
- `docker info` succeeds.
- With an argument, the spec exists at that path.

Then create the **branch** from `main`: `git switch -c ship-<spec file name without .md>`. Without an argument, pick the file name first, as step 2 of `.claude/skills/to-spec/SKILL.md` does. The CI part finds the spec at `docs/specs/<branch without ship->.md`, so the two names must match.

## 2. Write the spec

Without an argument, read `.claude/skills/to-spec/SKILL.md` and follow it to write the spec from this session's conversation. While the spec holds an open question or a contradiction (within itself, with another spec or with an ADR), stop and ask the user, then settle the answers in the spec. Commit the spec.

In both cases, bring the glossary and the ADRs up to the spec next. to-tickets and the implementer read them, so they must be up to date before any ticket exists:

- Every term the spec's Decisions introduce or change that `GLOSSARY.md` lacks or defines differently goes into `GLOSSARY.md` with the definition from Decisions, as `.claude/skills/domain-modeling/GLOSSARY-FORMAT.md` describes.
- Every ADR the spec supersedes gets a new ADR with the decision from Decisions, as `.claude/skills/domain-modeling/ADR-FORMAT.md` describes. Mark the old ADR `superseded by ADR-<new number>`.

Commit these changes in their own commit, apart from the spec. When there are none, make no commit.

Then push the branch (`git push -u origin <branch>`): holdout-author reads the spec from it.

## 3. Hand over to CI

Run `gh workflow run ship.yml --ref main -f branch=<branch>`. It prints the URL of the run it created; when it prints none, take it from `gh run list --workflow ship.yml --event workflow_dispatch --limit 1 --json url --jq ".[0].url"`.

Tell the user the run's URL and that the run's summary will hold either the step 9 report or the reason it stopped. The local part ends here.

## 4. Tickets

The **tickets** are the open issues whose body names the spec's path (`gh issue list --state open --limit 1000 --json number,title,body`). When there are none, read `.claude/skills/to-tickets/SKILL.md` and follow it for the spec, publishing as soon as the draft is done instead of waiting for approval. The spec differs from `origin/main` by design. When to-tickets finds a spec blocker, stop and pass it on with the tickets it affects.

When a ticket is blocked by an open issue outside the tickets, stop and tell the user which.

## 5. Holdout tests

For each ticket in turn (they all push to the same `main`), launch the `holdout-author` subagent with the prompt `<issue number> <branch>` and wait for its report. When its `Problem:` is anything but `None`, stop and pass the problem on.

## 6. Implementation

Implement the tickets one at a time, each after every ticket under its **Blocked by**. A ticket whose number is already in this branch's `holdout-tickets.txt` was implemented by an earlier run: it is done when `run.sh` passes, and otherwise goes to the fix rounds of point 2. For each other ticket:

1. Launch the `implementer` subagent with the prompt `<issue number>`. On the branch it commits and opens no PR. When any implementer stops on a question or a reason, stop and pass it on.
2. Run `bash ../reservr-holdout/run.sh holdout-tickets.txt`. When it reports a failure, launch a new `implementer` with the prompt `<issue number> <failed IDs run.sh printed>` and run `run.sh` again.
3. When two such fix rounds leave `run.sh` failing, stop and report the failed IDs for the user to judge.

The ticket is done when `run.sh` passes.

## 7. Review

Once every ticket passes `run.sh`, read `.claude/skills/code-review/SKILL.md` and follow it with the arguments `origin/main <spec path>`. Keep both reports.

The **violations** are the findings labelled Violation that carry their citation. The judgement calls stay as they are and go into the PR in step 8.

When there are violations, launch one new `implementer` with the prompt `<issue number of the last ticket>`, then a line `Review findings:`, then every violation verbatim, prefixed by its axis and number (`Spec 2`, `Standards 1`). When it stops on a question or a reason, stop and pass it on. Then run `bash ../reservr-holdout/run.sh holdout-tickets.txt` and the full `dotnet test`. When either fails, stop and report the failures and the implementer's commits for the user to judge.

The review runs once: `run.sh` and `dotnet test` alone check the fixes.

## 8. Check the PR

Push the branch and open one PR with a line `Closes #<n>` for every ticket, and the judgement calls of step 7 as suggestions under `## Review suggestions`, verbatim with their citations, or "None". When a PR from the branch is open already, update its body instead. Wait for CI with `gh pr checks <pr> --watch`, then `git fetch origin` and diff with `origin/main...origin/<branch>`. Check every point:

- `gh pr checks <pr>` shows three checks (`build-and-unit`, `integration`, `holdout`), all passing.
- The body contains `Closes #<n>` for every ticket.
- The diff of `holdout-tickets.txt` adds exactly one line per ticket, its number, and removes nothing.
- No changed path starts with `.github/` or `.claude/`. The only changed paths under `docs/` are the spec and the ADRs of step 2.
- `GLOSSARY.md` and `docs/adr/` change only in the glossary and ADR commit of step 2: `git diff <that commit> origin/<branch> -- GLOSSARY.md docs/adr` is empty. Without that commit, neither changes at all.

Then list the existing tests the PR changed or deleted: in each file under `tests/` the diff modifies or deletes, every test method with a removed or changed line. Added tests don't count.

## 9. Report

In CI, write the report to the report file the prompt names; the workflow puts it into the job summary. It holds:

- the PR link and the tickets with their links
- per ticket, the holdout test IDs and which were red before the implementation
- each point of step 8: passed, or failed and why
- the changed or deleted tests, or "None"
- both review reports of step 7, verbatim
- the violations the implementer fixed, and those it declined with its reasons, or "None"
- the terms step 2 recorded in `GLOSSARY.md` and the ADRs it wrote or marked superseded, or "None"
- the spec problems to-tickets filed as later
- anything else that failed along the way

The user merges the PR.
