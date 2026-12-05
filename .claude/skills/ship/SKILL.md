---
name: ship
description: Ship one spec, from writing it after grill-me to one checked PR of all its tickets, without merging.
argument-hint: "[<spec path>]"
disable-model-invocation: true
---

# Ship

Take one spec to a single checked PR that implements all its tickets. The argument is the spec's path. Without one, you run in the session that has just finished grill-me, and write the spec from it.

The holdout stays unseen here too: read none of its test values, and give each subagent only what its step names.

Run one command per Bash call, without `&&` or `;`: the permission rules and the commit hook judge each call as one command. Your working directory stays in `reservr`; reach `../reservr-holdout` by path, and run git there as `git -C ../reservr-holdout <command>`.

## 1. Check the start

Stop at the first failed check and tell the user which one and why:

- `reservr` is on `main`, `git status --porcelain` is empty, and after `git fetch origin` HEAD equals `origin/main`.
- `../reservr-holdout` passes the same check against its own `origin/main`.
- `docker info` succeeds.
- With an argument, the spec exists at that path.

Then create the **branch** from `main`: `git switch -c ship-<spec file name without .md>`. Without an argument, pick the file name first, as step 2 of `.claude/skills/to-spec/SKILL.md` does.

## 2. Write the spec

Without an argument, read `.claude/skills/to-spec/SKILL.md` and follow it to write the spec from this session's conversation. While the spec holds an open question or a contradiction (within itself, with another spec or with an ADR), stop and ask the user, then settle the answers in the spec. Commit the spec.

In both cases, bring the glossary and the ADRs up to the spec next. to-tickets and the implementer read them, so they must be up to date before any ticket exists:

- Every term the spec's Decisions introduce or change that `GLOSSARY.md` lacks or defines differently goes into `GLOSSARY.md` with the definition from Decisions, as `.claude/skills/domain-modeling/GLOSSARY-FORMAT.md` describes.
- Every ADR the spec supersedes gets a new ADR with the decision from Decisions, as `.claude/skills/domain-modeling/ADR-FORMAT.md` describes. Mark the old ADR `superseded by ADR-<new number>`.

Commit these changes in their own commit, apart from the spec. When there are none, make no commit.

Then push the branch (`git push -u origin <branch>`): holdout-author reads the spec from it.

## 3. Tickets

The **tickets** are the open issues whose body names the spec's path (`gh issue list --state open --limit 1000 --json number,title,body`). When there are none, read `.claude/skills/to-tickets/SKILL.md` and follow it for the spec, publishing as soon as the draft is done instead of waiting for approval. The spec differs from `origin/main` by design. When to-tickets finds a spec blocker, stop and ask the user, settle the answer in the spec, commit, push and redraft.

When a ticket is blocked by an open issue outside the tickets, stop and tell the user which.

## 4. Holdout tests

For each ticket in turn (they all push to the same `main`), launch the `holdout-author` subagent with the prompt `<issue number> <branch>` and wait for its report. When its `Problem:` is anything but `None`, stop and pass the problem on.

## 5. Implementation

Implement the tickets one at a time, each after every ticket under its **Blocked by**. For each:

1. Launch the `implementer` subagent with the prompt `<issue number>`. On the branch it commits and opens no PR. When any implementer stops on a question or a reason, stop and pass it on.
2. Run `bash ../reservr-holdout/run.sh holdout-tickets.txt`. When it reports a failure, launch a new `implementer` with the prompt `<issue number> <failed IDs run.sh printed>` and run `run.sh` again.
3. When two such fix rounds leave `run.sh` failing, stop and report the failed IDs for the user to judge.

The ticket is done when `run.sh` passes.

## 6. Review

Once every ticket passes `run.sh`, read `.claude/skills/code-review/SKILL.md` and follow it with the arguments `origin/main <spec path>`. Keep both reports.

The **violations** are the findings labelled Violation that carry their citation. The judgement calls stay as they are and go into the PR in step 7.

When there are violations, launch one new `implementer` with the prompt `<issue number of the last ticket>`, then a line `Review findings:`, then every violation verbatim, prefixed by its axis and number (`Spec 2`, `Standards 1`). When it stops on a question or a reason, stop and pass it on. Then run `bash ../reservr-holdout/run.sh holdout-tickets.txt` and the full `dotnet test`. When either fails, stop and report the failures and the implementer's commits for the user to judge.

The review runs once: `run.sh` and `dotnet test` alone check the fixes.

## 7. Check the PR

Push the branch and open one PR with a line `Closes #<n>` for every ticket, and the judgement calls of step 6 as suggestions under `## Review suggestions`, verbatim with their citations, or "None". Wait for CI with `gh pr checks <pr> --watch`, then `git fetch origin` and diff with `origin/main...origin/<branch>`. Check every point:

- `gh pr checks <pr>` shows three checks (`build-and-unit`, `integration`, `holdout`), all passing.
- The body contains `Closes #<n>` for every ticket.
- The diff of `holdout-tickets.txt` adds exactly one line per ticket, its number, and removes nothing.
- No changed path starts with `.github/` or `.claude/`. The only changed paths under `docs/` are the spec and the ADRs of step 2.
- `GLOSSARY.md` and `docs/adr/` change only in the glossary and ADR commit of step 2: `git diff <that commit> origin/<branch> -- GLOSSARY.md docs/adr` is empty. Without that commit, neither changes at all.

Then list the existing tests the PR changed or deleted: in each file under `tests/` the diff modifies or deletes, every test method with a removed or changed line. Added tests don't count.

## 8. Report

- the PR link and the tickets with their links
- per ticket, the holdout test IDs and which were red before the implementation
- each point of step 7: passed, or failed and why
- the changed or deleted tests, or "None"
- both review reports of step 6, verbatim
- the violations the implementer fixed, and those it declined with its reasons, or "None"
- the terms step 2 recorded in `GLOSSARY.md` and the ADRs it wrote or marked superseded, or "None"
- the spec problems to-tickets filed as later
- anything else that failed along the way

The user merges the PR.
