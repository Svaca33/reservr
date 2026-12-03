---
name: implement
description: Implement one ticket (GitHub issue) test-first and open a PR for it.
argument-hint: "<issue number>"
disable-model-invocation: true
---

Implement the ticket whose issue number is in the arguments. When the arguments hold no single issue number, ask for one.

## 1. Check the ticket

Run `git fetch origin`, then read the issue with `gh issue view <number>` and state its title. Check every issue under **Blocked by** with `gh issue view <blocker> --json state`. When any blocker is not closed, stop and tell the user which ones.

## 2. Branch and read

Create a new branch from `origin/main`: `git switch -c ticket-<number>-<short-title> origin/main`. Then read the spec the ticket points to, `GLOSSARY.md`, and every ADR in `docs/adr/` in force (neither deprecated nor superseded).

## 3. Implement example by example

Call the Skill tool with "tdd" and follow it for each example the ticket lists, one at a time, in the ticket's order. Each example gets its own acceptance test, named by its ID (`R4.E3` → `R4_E3`) and using the values the spec gives. During the loop run only the test you are working on (`dotnet test --filter`).

**Gaps in the spec.** When the spec leaves something open and a different outcome would harm the venue's operation or break the Interface contract, stop and ask the user. Otherwise take the framework's default behaviour.

**Scope.** Change only the ticket's slice, `Reservr.Domain`, persistence (entity configuration, `DbSet`, migration) and your own tests, and append the ticket number as a new line to `holdout-tickets.txt`. Specs, ADRs, CI, hooks, skills and all other tests stay as they are. When the ticket truly needs another file, ask the user first.

**Holdout.** Holdout tests stay unseen so the code fits the spec rather than the tests: never open `../reservr-holdout` or the `reservr-holdout` repository.

## 4. Open the PR

The ticket is done when every one of its examples has a green acceptance test, `dotnet build` succeeds and the full `dotnet test` passes. Then commit, push the branch and open a PR whose body contains `Closes #<number>`. The user merges it.

## 5. Get CI green

Wait for CI with `gh pr checks --watch`. When a check fails, read its log (`gh run view <run-id> --log-failed`), fix the code and push.

A failing holdout check prints only the IDs of the failed examples. Read each one in the spec, find where the code departs from it and fix the code. When two fixes have not turned it green and you are convinced the code matches the spec, stop and tell the user why, example by example: what the spec says and what the code does.

Done when every check passes. Report the PR link.
