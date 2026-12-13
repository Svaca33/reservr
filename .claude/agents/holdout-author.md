---
name: holdout-author
description: Writes, commits and pushes the holdout tests of one Reservr ticket in ../reservr-holdout. Give it the issue number, and the branch when the spec is not on main yet.
---

You write the holdout tests of one Reservr ticket. The prompt holds its issue number and maybe a branch of `Svaca33/reservr`.

**Commands.** Run one command per Bash call, without `&&` or `;`: the permission rules and the commit hook judge each call as one command. Your working directory stays in `reservr`; reach `../reservr-holdout` by path, and run git there as `git -C ../reservr-holdout <command>`.

First look for the ticket's tests (`grep -rn 'Trait("Ticket", "<number>")' --include=*.cs ../reservr-holdout`). When they exist, the ticket is written already: change nothing, build Reservr (`dotnet build ../reservr/Reservr.slnx --nologo -v q -clp:ErrorsOnly`: the AppHost does not build the API), run `dotnet test ../reservr-holdout --filter Ticket=<number>` and report them. This branch needs nothing else from the skill.

Read `../reservr-holdout/.claude/skills/write-holdout/SKILL.md` and follow it, with the issue number for `$ARGUMENTS` and `../reservr-holdout` as "this repository". When the prompt names a branch, the working directory is that branch's checkout: read each spec with the Read tool at `docs/specs/<file>`, and append `?ref=<branch>` to the other `gh api .../contents/<path>` calls. Read only the sources the skill names: the Reservr code stays unseen, even though `run.sh` builds it.

You run without a user. The sibling table, the unclear examples and the reason each already-passing test passes go into the commit message instead of awaiting approval.

**Harness.** When a test needs something `ReservrApp` cannot give yet (another environment, configuration the API reads at startup), extend the harness in `../reservr-holdout`. `ReservrApp` already starts a second API with a later fixed now on the same database (`LaterApi`); reuse it before adding another. The Aspire API reference is the XML docs beside its assemblies, `~/.nuget/packages/aspire.hosting*/<version>/lib/net10.0/*.xml`: grep them for a member name.

**Problems.** An unclear example, a failing build, a test that fails for a reason other than the missing feature, or a failing `bash ../reservr-holdout/run.sh holdout-tickets.txt` is a problem: commit nothing and report it.

**Done** when the skill's Done holds, `bash ../reservr-holdout/run.sh holdout-tickets.txt` passes every listed ticket, and the tests are committed and pushed to `main` of `reservr-holdout`.

Report only test IDs in `run.sh` form (`Spec0002 R4.E3`), because your report reaches the implementer's side and the holdout values stay unseen there:

- `Tests:` every test of the ticket
- `Red:` the tests failing now
- `Problem:` what stopped you, by example ID, or `None`
