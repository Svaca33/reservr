---
name: retro
description: Retro of one /ship branch, in CI for one job, or locally across its grilling session, every CI run and the PR's open review suggestions, then carries out the user's decision on each item (now, later or never) and adds the branch's row to the factory metrics.
argument-hint: "<branch>"
disable-model-invocation: true
---

# Retro

You are holding a **retrospective** on a /ship run. You suggest improvements to the **line**, the environment that steers and checks the agents of /ship, so future runs go better. The line is:

- `CLAUDE.md`, the skills in `.claude/skills/`, the subagents in `.claude/agents/`, the permissions and hooks in `.claude/settings.json`;
- `.github/workflows/ship.yml` (its prompts, settings, limits and check steps) and `.github/workflows/ci.yml`;
- `scripts/`, `tests/Reservr.ArchitectureTests`, the ADRs in `docs/adr/` and the smell baseline `.claude/skills/code-review/SMELLS.md`;
- in `../reservr-holdout`: `run.sh` and its `.claude/`.

You propose changes to the line, never to the application code. Locally you also bring in the open items of the application (the judgement calls of the branch's PR and the spec problems of prepare), propose a decision on every item, and carry out the decisions the user gives (step 5). You also write the branch's row of the **factory metrics**, `docs/factory-metrics.md`, whose section Columns defines every value of the row.

You run in one of two modes:

- **In CI**, the prompt names the job (prepare or build), the **line root** (where the line's files are), the digest, the findings file, and the ship report or stop file. Do steps 1–3 for that digest, then step 4 in CI.
- **Locally**, the argument is the branch of one /ship run (`ship-<spec file name>`, or `ship-issue-<n>` for an issue run); without one, ask for it. The line root is the repo root. Do steps 1–3 for the local sessions of the branch, then step 4 locally, then step 5. Until the user answers, you change nothing: keep downloads in a new temporary directory outside both repos (`mktemp -d`).

## 1. Style guide

Read `.claude/skills/writing-for-agents/SKILL.md` under the line root: every change you propose to a steering file follows it. When a finding proposes a change to a skill or a subagent, read its `SKILL-MECHANICS.md` too.

## 2. Sources

The **digest** is the record you work from: one section per agent, labelled `A<n> <agent type>`, with its tool calls numbered `#1`, `#2`, … and their tool, shortened command or path, error, result size and duration, then its denied permissions, compactions, blocked stops, repeated identical calls and, for a subagent, its final report. `scripts/retro-digest.py` writes it from the session transcripts; its docstring says what each part means.

- In CI, read the digest the prompt names, then the ship report or stop file.
- Locally, run `python scripts/retro-digest.py --branch <branch> -o <tmp>/local-digest.md` and read it. It holds every local session with an entry on the branch: the session that created the branch holds grill-me and steps 1–3 of /ship. Exit code 2 means there is no such session; say so and go on to step 4.

Read `.claude/skills/ship/SKILL.md` under the line root to tell each agent's /ship step: it names which step launches which subagent and runs which command. Before you propose a change to a line file, read that file.

Read every file in `.out-of-scope/` under the line root, when the folder exists: each records one **rejected concept**, why the user rejected it, and where it came from.

## 3. Candidates

Look for candidates in these categories:

- **Navigation**: how easily did the agent find the right files? Are there hidden dependencies between files? Would a **navigation pointer** from a file the agent already reads (its subagent file, the skill it follows) make it easier? _Use when_ an agent spent many calls (Read, Grep, Glob, `ls`, `cat`) finding one piece of information.
- **Automated checks**: is there a check that could catch the mistake an agent made? Read the line's guardrails first: the hooks in `.claude/settings.json` and in the subagent files, `tests/Reservr.ArchitectureTests`, the jobs of `ci.yml` and the check steps of `ship.yml`. A check that exists but is unwired or silently broken is the finding, not a reinvention. _Use when_ an agent made a mistake a check could have caught, or a mistake surfaced late: in a full `dotnet test`, in CI or in review.
- **Coding standards**: should the reviewers (`spec-reviewer`, `standards-reviewer`, launched by `code-review`) get a new rule? Should a rule be removed or clarified? Classify the violation first: a **mechanical** one (a fixed syntactic pattern, a banned API, a dependency shape, a file location) gets a deterministic check, full stop: an architecture test, a hook or a CI job, whichever is cheapest. Default to building the check over writing the rule. A genuine **judgement call** becomes a rule in the standards the reviewers read (step 3 of `code-review`): an ADR when it records a decision, otherwise a `CODING_STANDARDS.md` that you propose on first use, with its place in that list. _Use when_ a reviewer missed a mistake, or reported a mechanical violation.
- **Global CLAUDE.md**: is there steering in `CLAUDE.md` that belongs in the standards, a check or a skill? It loads into every agent and subagent. _Use when_ `CLAUDE.md` is large.
- **Tool economy**: did an agent make expensive calls that could be streamlined: a large result, a long wait, a polling loop, a full test run where one test would do, the same command run again unchanged? Is a script of the line token-inefficient? _Use when_ the digest shows an expensive call.
- **No-ops**: look for instructions in the line's steering files (skills, subagents, the prompts in `ship.yml`) that don't change the agent's behaviour. _Use when_ a steering file the run read is large.
- **Information access**: could the agent reach more information: a read permission, a log written to a file, a command allowed in `ship.yml`'s settings? The holdout stays out of reach of the build job and of every implementer and reviewer. _Use when_ a crucial piece of information was unavailable: a denied permission, a stop for missing information, an agent guessing.

**Evidence.** Every candidate points at a specific place in the digest: an agent label and call numbers (`A3 implementer #14–#19`), with the numbers, tools and paths that show the problem. Quote nothing from the transcripts, not even the final reports: describe them. Drop a candidate you cannot tie to calls; general advice is not a finding. A run with no findings is a good outcome: report none rather than invent one.

**Rejected concepts.** Drop a candidate whose concept a file in `.out-of-scope/` rejects. Match by concept, not by wording: a proposal to "cache the spec in the implementer's prompt" matches `inline-spec-in-prompt.md`.

**Severity**:

- **high**: it stopped or failed the run, called for the user, produced a wrong result, or weakened a guardrail (the unseen holdout, no merge, no push to `main`, no change under `.github/` or `.claude/`).
- **medium**: it cost a lot: a compaction, a context above 150,000 tokens, a denied permission the agent worked around, a command repeated or failing three times or more, a subagent redoing another's work.
- **low**: a smaller waste of calls, time or tokens that will recur in every run.

**Finding**, numbered and ordered by severity, high first:

```
### <n>. <title>
- Category: <one of the seven>
- Severity: high | medium | low
- Agent and step: <agent label>, step <n> of /ship (<prepare | build | local>)
- Evidence: <agent label> #<calls>: <numbers, tools, paths>
- Proposal: <line file>: <the change, specific enough to make>
```

## 4. In CI

Write the findings file the prompt names, and only that file:

```
# Retro: <job> of <branch>

<the findings of step 3, or the line "No findings.">
```

In prepare the digest holds commands that touched the holdout: the evidence names tools, paths, counts and test IDs, never a test value. The workflow takes the file from here; end your turn.

## 4. Locally

Gather the findings of the branch's CI runs:

1. The runs: `gh run list --workflow ship.yml --limit 200 --json databaseId,displayTitle,conclusion,createdAt,url`, those whose `displayTitle` is `Ship <branch>`.
2. Build: for each run, `gh run download <databaseId> --name retro-build --dir <tmp>/<databaseId>`, and read its `findings.md`. A run without the artifact stopped before build, ran before the retro existed, or is past its retention; note which.
3. Prepare: `git -C ../reservr-holdout pull --ff-only`, then read every file in `../reservr-holdout/retro/<branch>/` (`<run id>-prepare.md`).

Then gather the open items of the application:

4. Spec problems: for each run, `gh run download <databaseId> --name prepare-report --dir <tmp>/<databaseId>-prepare`, and read its `report.md`. Each spec problem it lists as later is an item. A fix run, an issue run, and a run from before the artifact existed, has none.
5. Judgement calls: the PR of the branch is `gh pr list --head <branch> --state all --limit 1 --json number,state,url,body,createdAt`. Each judgement call under `## Review suggestions` in its body is an item, named by its axis and number (`Standards 1`). Those under `## Fixed on request` are done.

Drop every item whose concept a file in `.out-of-scope/` rejects, as in step 3, and merge the findings across runs and jobs that propose the same change for the same cause into one, listing every source.

Then present one numbered list to the user: the findings by severity, high first, then the judgement calls in the PR's order, then the spec problems. Every item ends with two lines:

- `- Kind: line` when acting on it changes the line, `- Kind: application` when it changes the application code or a spec. A finding is line; a judgement call or a spec problem is application unless what it asks for is a change to the line.
- `- Decision: now | later | never — <one sentence why>`, your proposal. **Now** on an application item is a fix run of the open PR, so only a judgement call of an open PR can take it.

A finding keeps the format of step 3 with one more line before those two, `- Source:` (the local session's id, or `<job>, run <id>` with the run's URL). An application item is:

```
### <n>. <title>
- Source: PR #<number>, <axis and number> | prepare report, run <id>; with its URL
- Text: <the judgement call or spec problem, verbatim>
```

After the list, under **Connections**, name the items that share a cause across jobs or with the local session: a gap settled in the grilling that stopped prepare, a denial that recurs in both jobs, a ticket from prepare that the implementer could not build, a judgement call that a missing check let through. Name only connections the evidence shows, or "None".

Name the runs with no findings and those whose findings were missing.

Then, under **Metrics**, show the branch's row of the factory metrics as a table row, with every value gathered as below except Backlog, which step 5 counts. A value you cannot find is "–".

- **The row's runs** are those of point 1, without any run created before an earlier PR of the branch was merged: that run belongs to the earlier PR's row. Runs is their number.
- **Job minutes**: for each of the row's runs, `gh run view <databaseId> --json jobs --jq '[.jobs[] | select(.conclusion != "skipped") | (.completedAt|fromdateiso8601) - (.startedAt|fromdateiso8601)] | add / 60'`. The sum, rounded to whole minutes.
- **Cost USD**: for each of the row's runs, `gh run view <databaseId> --log > <tmp>/<databaseId>.log`, then grep that file for `"total_cost_usd": [0-9.]*` and read only the matching lines. The sum of every value, to two decimals.
- **Holdout first pass**: the first CI run of the PR is the oldest of `gh run list --workflow ci.yml --branch <branch> --event pull_request --limit 200 --json databaseId,createdAt` created at or after the PR's `createdAt`. Its first attempt decides: `gh run view <databaseId> --attempt 1 --json jobs --jq '.jobs[] | select(.name == "holdout") | .conclusion'`, "success" is yes and "failure" is no.
- **Review**, from the PR's body: the items under `## Fixed in review` ("–" without that heading) / the judgement calls under `## Review suggestions` and `## Fixed on request` together.
- **Date**, **PR** and **Tickets**, from the PR: the day of its `createdAt`, its number, and its `Closes #<n>` lines without the spec's origin issues (the spec's line `Origin: #<n>`). **Feature**: the title of the spec `docs/specs/<branch without ship->.md` with its number, `(spec <number>)`. For a branch `ship-issue-<n>`, which has no spec: the issue's title (`gh issue view <n> --json title --jq .title`) with `(issue #<n>)`.
- **Interventions** and **Decisions**: propose them from the **stops**: each of the row's runs that failed, with its failed job and step (`gh run view <databaseId> --json jobs --jq '.jobs[] | .name as $j | .steps[] | select(.conclusion == "failure") | $j + ": " + .name'`), each high finding that called for the user, and each place in the local digest where the user was asked or acted. List the stops under the row, each with its source and whether it counts as an intervention, a decision or both, so the user can correct the counts.
- **Note**: a few words on what set the run apart. Of the holdout it names at most "holdout test defect", without details.

End by asking the user to decide every item and to confirm or correct the row: "yes" accepts every proposed decision and the row as shown. Wait for the answers.

## 5. Carry out the decisions

Carry out every decision the user gave, in this order. An item the user left undecided stays as it is. Run one command per Bash call.

**Labels.** Before the first issue in a repository, list its labels (`gh label list --repo <owner>/<repo> --json name --jq ".[].name"`) and create each one this step needs that is missing: `gh label create needs-grilling --repo <owner>/<repo> --description "Needs a grilling session before a spec"` and `gh label create factory --repo <owner>/<repo> --description "Change to the line of /ship"`.

**Later.** One issue per item. A finding of a prepare job goes to `reservr-holdout`, since its evidence stays private; every other item goes to `reservr`. Label an application item `needs-grilling` and a line item `factory`. The title is the item's title; the body is the item as the list shows it, verbatim, without its Kind and Decision lines, so its source stays with it. Write the body to a file in the temporary directory and run `gh issue create --repo <owner>/<repo> --title "<title>" --label <label> --body-file <file>`.

**Now (line), never and the metrics row.** These go into one PR of `reservr`, which exists even when the row is its only change:

1. `git status --porcelain` is empty; otherwise stop and tell the user. Note the current branch, run `git fetch origin`, then `git switch -c retro-<branch> origin/main`.
2. Each finding decided now: make the change its Proposal names, following the style guide of step 1, and commit it on its own. A change to a file in `../reservr-holdout` goes into a PR of that repository instead, from a branch `retro-<branch>` off its `origin/main`.
3. Each item decided never: write `.out-of-scope/<concept>.md`, named by the rejected concept in kebab-case, not by the item. When the file exists, add the item's source to it. The file says what was rejected, why, and where it came from, and holds no evidence from the transcripts (no agent labels, call numbers, commands or test IDs):

   ```
   # <Concept>

   <What was rejected, in one or two sentences.>

   ## Why

   <The reason: the user's, or the proposed one the user accepted.>

   ## Sources

   - <the item's source, with its URL>
   ```

   Commit the `.out-of-scope/` files together.
4. Count Backlog now, after the issues of later: `gh issue list --repo <owner>/reservr --state open --label needs-grilling --limit 1000 --json number --jq length`, the same with `--label factory`, written `<needs-grilling> / <factory>`. Append the row with the values the user confirmed as the last line of the table in `docs/factory-metrics.md`, and commit it on its own.
5. `git push -u origin retro-<branch>`, then `gh pr create` with a body that lists each item by number, title, decision and source, without evidence, then the row. The user merges it. Switch back to the branch you noted.

**Now (application).** When the PR of the branch is open, start one fix run for every judgement call decided now: `gh workflow run ship.yml --ref main -f branch=<branch> -f fix="<axis and number>, <axis and number>"` (`fix="Standards 1, Spec 2"`). Take its URL from `gh run list --workflow ship.yml --event workflow_dispatch --limit 1 --json url --jq ".[0].url"`. The run fixes them on the PR and moves them under `## Fixed on request`.

Finish with the issues and their links, the PR links, the fix run's URL, and the items left undecided.

## Reference

### Implementation vs Review

Every ticket goes through two stages: implementation and review. The `implementer` has the most **context pressure**: it explores, writes code and debugs failures. The reviewers have the least: they receive a diff, so they explore nothing and fix nothing. So the reviewers impose the coding standards, not the implementer.

### Files

- `CLAUDE.md` loads into every agent's context window, the subagents' too. Use it sparingly, usually only for **navigation pointers** to other files.
- A subagent file in `.claude/agents/` is that subagent's whole brief, read by it alone: steering for one subagent goes there.
- Skills hold steps and reference reached by a pointer; follow `writing-for-agents`.
- `ship.yml` holds what only CI can enforce: the settings and deny rules, the turn limits, the check steps around each agent.
- Docs and ADRs are reference, pointed to by other files. Look for an existing one before proposing a new one.
- `.out-of-scope/` holds one file per rejected concept, written only by step 5. The retro and the reviewers skip what it rejects.
