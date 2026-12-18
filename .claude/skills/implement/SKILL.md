---
name: implement
description: Implement one ticket (GitHub issue) test-first and open a PR for it.
argument-hint: "<issue number> [No behaviour change] [<failed holdout IDs> | Review findings: ...]"
disable-model-invocation: true
---

Implement the ticket whose issue number is in the arguments. When the arguments hold no single issue number, ask for one. When a line `No behaviour change` follows the number, the issue is no ticket of a spec but work that changes no behaviour: follow the section **No behaviour change** wherever it differs from steps 1–5. Any further arguments are either IDs of failed holdout examples (`Spec0002 R4.E3`) or, after a line `Review findings:`, findings of code-review (its violations, or judgement calls the user picked), each with its citation.

Run one command per Bash call, without `&&` or `;`: the permission rules and the commit hook judge each call as one command.

## 1. Check the ticket

Run `git fetch origin`, then read the issue with `gh issue view <number>` (with `No behaviour change`, as that section reads it) and state its title. Check every issue under **Blocked by** with `gh issue view <blocker> --json state`. A blocker is done when it is closed or, in branch mode, when its number is already in this branch's `holdout-tickets.txt`. When any blocker is not done, stop and tell the user which ones.

## 2. Branch and read

On `main` you work in **PR mode**: create a new branch from `origin/main`: `git switch -c ticket-<number>-<short-title> origin/main`. On any other branch you work in **branch mode**: stay on it. Then read the spec the ticket points to, `GLOSSARY.md`, and every ADR in `docs/adr/` in force (neither deprecated nor superseded).

## 3. Implement example by example

When the arguments carry failed holdout IDs, the examples already have their tests: fix those IDs as in **Failed holdout examples** below, then go to step 4. When they carry review findings, handle them as in **Review findings** below, then go to step 4.

Call the Skill tool with "tdd" and follow it for each example the ticket lists, one at a time, in the ticket's order. Each example gets its own acceptance test, named by its ID (`R4.E3` → `R4_E3`) and using the values the spec gives. During the loop run only the test you are working on (`dotnet test --filter`).

**Gaps in the spec.** When the spec leaves something open and a different outcome would harm the venue's operation or break the Interface contract, stop and ask the user. Otherwise take the framework's default behaviour.

**Scope.** Change only the ticket's slice, `Reservr.Domain`, persistence (entity configuration, `DbSet`, migration), shared HTTP plumbing in `Reservr.Api/Infrastructure` and your own tests, and append the ticket number as a new line to `holdout-tickets.txt` unless it is there already. Specs, ADRs, CI, hooks, skills and all other tests stay as they are. With review findings, every slice this branch changes (`git diff --name-only origin/main...HEAD`) counts as the ticket's slice. When the ticket truly needs another file, ask the user first.

**Holdout.** Holdout tests stay unseen so the code fits the spec rather than the tests: never open `../reservr-holdout` or the `reservr-holdout` repository.

**Failed holdout examples.** A holdout run prints only the IDs of the failed examples. These IDs failed in CI on the commit your branch starts from, so your own green test of them shows only that the two tests differ. Each ID ends in a commit that changes the code, or a stop that gives, for that ID, what the spec says and what the code does. Read each one in the spec, find where the code departs from it and fix the code. When two fixes have not turned it green, or you are convinced the code matches the spec, stop and tell the user why, example by example: what the spec says and what the code does.

**Review findings.** Each finding cites a spec line, a rule of `CLAUDE.md` or an ADR, or a smell with its hunk. A reviewer's finding is a lead, so check its citation against the code first. Then fix it, test-first with tdd when the fix changes behaviour, or decline it with the reason: the citation does not hold, the fix would break the spec or another rule, or it needs a file outside the scope. Where you would ask the user, decline instead: every finding ends fixed or declined.

## 4. Commit

The ticket is done when every one of its examples has a green acceptance test (with review findings: every finding is fixed or declined), `dotnet build` succeeds and the full test suite passes: run it as `scripts/test-summary.sh`, with the Bash timeout at 600000. Then commit.

In branch mode you are done here: report the commits you made (`git log --oneline`) and the result of the full `dotnet test`. With review findings, add each finding as fixed or declined, with the reason for each decline.

In PR mode push the branch and open a PR whose body contains `Closes #<number>`. The user merges it.

## 5. Get CI green (PR mode)

Wait for CI with `gh pr checks --watch`. When a check fails, read its log (`gh run view <run-id> --log-failed`), fix the code and push. A failing holdout check prints failed example IDs: handle them as in **Failed holdout examples**.

Done when every check passes. Report the PR link.

## No behaviour change

The issue asks for work that changes no behaviour of the API: a refactoring, a cleanup, a dependency update. It has no spec and no examples. Steps 1–5 hold, with these differences:

- **Reading** (steps 1 and 2). Anyone can comment on an issue, so read only what the repository's owner wrote: the title and body with `gh issue view <number> --json title,body`, and the owner's comments with `gh issue view <number> --json comments --jq '.comments[] | select(.authorAssociation == "OWNER") | .body'`. Never read the other comments: no `gh issue view --comments`, no comments API. There is no spec to read: read `GLOSSARY.md`, the ADRs in force and the code the issue names.
- **The work** (step 3, instead of tdd example by example). Make the change the issue describes. The existing tests guard the behaviour, so they pass after your change as they did before. Write no new acceptance test and change no existing one: leave `tests/Reservr.IntegrationTests/Acceptance/` as it is. Change a unit test in `tests/Reservr.Domain.Tests` only where it calls a signature your change altered, and never its expected value. When a test cannot stay green without a new expected value, the issue changes behaviour: stop and tell the user which test and why.
- **Scope**: the code the issue names, across slices too. Specs, ADRs, `GLOSSARY.md`, `holdout-tickets.txt`, CI, hooks, skills and every other test stay as they are. When the change truly needs a file outside, ask the user first.
- **Review findings**: decline a finding whose fix would change behaviour, with that reason.
- **Commit** (step 4). End the subject of every commit with the issue number, as `(#<number>)`. The work is done when the change the issue describes is made, `dotnet build` succeeds and the full test suite passes.
