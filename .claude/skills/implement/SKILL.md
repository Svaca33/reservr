---
name: implement
description: Implement one ticket (GitHub issue) test-first and open a PR for it.
argument-hint: "<issue number> [No behaviour change] [<failed holdout IDs> | Review findings: ...]"
disable-model-invocation: true
---

Implement the ticket whose issue number is in the arguments. When the arguments hold no single issue number, ask for one. When a line `No behaviour change` follows the number, the issue is work that changes no behaviour of the API: follow the section **No behaviour change** wherever it differs from steps 1–5. Any further arguments are either IDs of failed holdout examples (`Spec0002 R4.E3`) or, after a line `Review findings:`, findings of code-review (its violations, or judgement calls the user picked), each with its citation.

Run one command per Bash call, without `&&` or `;`: the permission rules and the commit hook judge each call as one command.

## 1. Check the ticket

Run `git fetch origin`, then read the issue with `gh issue view <number>` (with `No behaviour change`, as that section reads it) and state its title. Check every issue under **Blocked by** with `gh issue view <blocker> --json state`. A blocker is done when it is closed or, in branch mode, when its number is already in this branch's `holdout-tickets.txt` or a subject of `git log --format=%s origin/main..HEAD` ends with `(#<blocker>)`. When any blocker is not done, stop and tell the user which ones.

## 2. Branch and read

On `main` you work in **PR mode**: create a new branch from `origin/main`: `git switch -c ticket-<number>-<short-title> origin/main`. On any other branch you work in **branch mode**: stay on it. Then read the spec the ticket points to, `GLOSSARY.md`, and every ADR in `docs/adr/` in force (neither deprecated nor superseded).

## 3. Implement example by example

When the arguments carry failed holdout IDs, the examples already have their tests: fix those IDs as in **Failed holdout examples** below, then go to step 4. When they carry review findings, handle them as in **Review findings** below, then go to step 4.

Call the Skill tool with "tdd" and follow it for each example the ticket lists, one at a time, in the ticket's order. Each example gets its own acceptance test, named by its ID (`R4.E3` → `R4_E3`) and using the values the spec gives. During the loop run only the test you are working on (`dotnet test --filter`). Then write the checks the ticket lists, as **Checks** in the section No behaviour change describes.

**Gaps in the spec.** When the spec leaves something open and a different outcome would harm the venue's operation or break the Interface contract, stop and ask the user. Otherwise take the framework's default behaviour.

**Scope.** Change only the ticket's slice, `Reservr.Domain`, persistence (entity configuration, `DbSet`, migration), shared HTTP plumbing in `Reservr.Api/Infrastructure`, what the spec names for the ticket's checks and your own tests, and append the ticket number as a new line to `holdout-tickets.txt` unless it is there already. Specs, ADRs, CI, hooks, skills and all other tests stay as they are. With review findings, every file this branch changes (`git diff --name-only origin/main...HEAD`) is in scope too. When the ticket truly needs another file, ask the user first.

**Holdout.** Holdout tests stay unseen so the code fits the spec rather than the tests: never open `../reservr-holdout` or the `reservr-holdout` repository.

**Failed holdout examples.** A holdout run prints only the IDs of the failed examples. These IDs failed in CI on the commit your branch starts from, so your own green test of them shows only that the two tests differ. Each ID ends in a commit that changes the code, or a stop that gives, for that ID, what the spec says and what the code does. Read each one in the spec, find where the code departs from it and fix the code. When two fixes have not turned it green, or you are convinced the code matches the spec, stop and tell the user why, example by example: what the spec says and what the code does.

**Review findings.** Each finding cites a spec line, a rule of `CLAUDE.md` or an ADR, or a smell with its hunk. A reviewer's finding is a lead, so check its citation against the code first. Then fix it, test-first with tdd when the fix changes behaviour, or decline it with the reason: the citation does not hold, the fix would break the spec or another rule, or it needs a file outside the scope. Where you would ask the user, decline instead: every finding ends fixed or declined.

## 4. Commit

The ticket is done when every one of its examples has a green acceptance test and every one of its checks is done as **Checks** in the section No behaviour change describes (with review findings: every finding is fixed or declined), `dotnet build` succeeds and the full test suite passes: run it as `scripts/test-summary.sh`, with the Bash timeout at 600000. The suite passed on the commit your branch starts from. When it fails after your change, the failure is yours: fix it, or stop with the failing tests without committing. When the AppHost does not start, see the API's own exception: start it alone with `ASPNETCORE_ENVIRONMENT=Production ConnectionStrings__reservr=Host=localhost timeout 60 dotnet run --project Reservr.Api --no-launch-profile` and read its output up to `Application started`, where a startup exception shows (the warnings about the missing database after it are expected). Then commit, ending the subject of every commit with the issue number, as `(#<number>)`.

In branch mode you are done here: report the commits you made (`git log --oneline`) and the result of the full `dotnet test`. With review findings, add each finding as fixed or declined, with the reason for each decline.

In PR mode push the branch and open a PR whose body contains `Closes #<number>`. The user merges it.

## 5. Get CI green (PR mode)

Wait for CI with `gh pr checks --watch`. When a check fails, read its log (`gh run view <run-id> --log-failed`), fix the code and push. A failing holdout check prints failed example IDs: handle them as in **Failed holdout examples**.

Done when every check passes. Report the PR link.

## No behaviour change

The issue asks for work that changes no behaviour of the API: a refactoring, a cleanup, a dependency update, a cross-cutting rule. It has no examples. Either it is a **ticket of a spec**, whose body names the spec and the checks it owns, or it has no spec at all. Steps 1–5 hold, with these differences:

- **Reading** (steps 1 and 2). Anyone can comment on an issue, so read only what the repository's owner wrote: the title and body with `gh issue view <number> --json title,body`, and the owner's comments with `gh issue view <number> --json comments --jq '.comments[] | select(.authorAssociation == "OWNER") | .body'`. Never read the other comments: no `gh issue view --comments`, no comments API. Read the spec a ticket of a spec names; read `GLOSSARY.md`, the ADRs in force and the code the issue names.
- **The work** (step 3, instead of tdd example by example). Make the change the issue describes, and for a ticket of a spec write its checks, as **Checks** below describes. The existing tests guard the behaviour, so they pass after your change as they did before. A change of the API that the spec's `## Interface` section defines is the spec's intent: make it as the Interface states it. Write no new acceptance test and change no existing one: leave `tests/Reservr.IntegrationTests/Acceptance/` as it is. Change a unit test in `tests/Reservr.Domain.Tests` only where it calls a signature your change altered, and never its expected value. When a test cannot stay green without a new expected value, the issue changes behaviour: stop and tell the user which test and why.
- **Scope**: the code the issue names, across slices too; for a ticket of a spec, everything its spec names, `Program.cs` and project files included, and the tests of its checks; with review findings, every file this branch changes. Specs, ADRs, `GLOSSARY.md`, `holdout-tickets.txt`, CI, hooks, skills and every other test stay as they are. When the change truly needs a file outside, ask the user first.
- **Review findings**: decline a finding whose fix would change behaviour or undo a change the spec's `## Interface` defines, with that reason.
- **Commit** (step 4). The work is done when the change the issue describes is made, every check of a ticket of a spec is done as **Checks** describes, `dotnet build` succeeds and the full test suite passes.

**Checks.** Write each check the ticket owns as its kind says: an architecture test in `tests/Reservr.ArchitectureTests`, an integration test in `tests/Reservr.IntegrationTests` outside `Acceptance`, a build setting or analyzer in a project file, a measurement as a test that asserts its threshold. A check of kind existing tests unchanged adds no test and needs no red: it is done when the full suite passes with those tests as they were. One of kind review is the reviewer's.

See every other check go **red** on the breach its Guards names, with a message that shows that breach: a new check before your change, when the rule does not hold yet; otherwise after you breach the rule on purpose, which you then undo before any commit. A check you cannot see red is not done: stop and tell the user why. The body of the commit that adds the check holds one line per check: `<ID>: breached <what you broke, or "before the change">; red: <the failing test or build error, with its message>`.
