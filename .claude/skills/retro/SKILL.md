---
name: retro
description: Retro of one /ship branch, locally across its grilling session and every CI run, or in CI for one job. Proposes changes to the line, changes nothing.
argument-hint: "<branch>"
disable-model-invocation: true
---

# Retro

You are holding a **retrospective** on a /ship run. You suggest improvements to the **line**, the environment that steers and checks the agents of /ship, so future runs go better. The line is:

- `CLAUDE.md`, the skills in `.claude/skills/`, the subagents in `.claude/agents/`, the permissions and hooks in `.claude/settings.json`;
- `.github/workflows/ship.yml` (its prompts, settings, limits and check steps) and `.github/workflows/ci.yml`;
- `scripts/`, `tests/Reservr.ArchitectureTests`, the ADRs in `docs/adr/` and the smell baseline `.claude/skills/code-review/SMELLS.md`;
- in `../reservr-holdout`: `run.sh` and its `.claude/`.

You propose changes to the line, never to the application code, and you only propose: nothing changes until the user picks a finding.

You run in one of two modes:

- **In CI**, the prompt names the job (prepare or build), the **line root** (where the line's files are), the digest, the findings file, and the ship report or stop file. Do steps 1–3 for that digest, then step 4 in CI.
- **Locally**, the argument is the branch of one /ship run (`ship-<spec file name>`); without one, ask for it. The line root is the repo root. Do steps 1–3 for the local sessions of the branch, then step 4 locally. You change no file: keep downloads in a new temporary directory outside both repos (`mktemp -d`).

## 1. Style guide

Read `.claude/skills/writing-for-agents/SKILL.md` under the line root: every change you propose to a steering file follows it. When a finding proposes a change to a skill or a subagent, read its `SKILL-MECHANICS.md` too.

## 2. Sources

The **digest** is the record you work from: one section per agent, labelled `A<n> <agent type>`, with its tool calls numbered `#1`, `#2`, … and their tool, shortened command or path, error, result size and duration, then its denied permissions, compactions, blocked stops, repeated identical calls and, for a subagent, its final report. `scripts/retro-digest.py` writes it from the session transcripts; its docstring says what each part means.

- In CI, read the digest the prompt names, then the ship report or stop file.
- Locally, run `python scripts/retro-digest.py --branch <branch> -o <tmp>/local-digest.md` and read it. It holds every local session with an entry on the branch: the session that created the branch holds grill-me and steps 1–3 of /ship. Exit code 2 means there is no such session; say so and go on to step 4.

Read `.claude/skills/ship/SKILL.md` under the line root to tell each agent's /ship step: it names which step launches which subagent and runs which command. Before you propose a change to a line file, read that file.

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

Then present one list to the user, ordered by severity, high first, in the finding format of step 3 with one more line, `- Source:` (the local session's id, or `<job>, run <id>` with the run's URL). Merge findings across runs and jobs that propose the same change for the same cause into one, listing every source.

After the list, under **Connections**, name the findings that share a cause across jobs or with the local session: a gap settled in the grilling that stopped prepare, a denial that recurs in both jobs, a ticket from prepare that the implementer could not build. Name only connections the evidence shows, or "None".

End by naming the runs with no findings and those whose findings were missing. Change nothing: the user picks the findings to act on.

## Reference

### Implementation vs Review

Every ticket goes through two stages: implementation and review. The `implementer` has the most **context pressure**: it explores, writes code and debugs failures. The reviewers have the least: they receive a diff, so they explore nothing and fix nothing. So the reviewers impose the coding standards, not the implementer.

### Files

- `CLAUDE.md` loads into every agent's context window, the subagents' too. Use it sparingly, usually only for **navigation pointers** to other files.
- A subagent file in `.claude/agents/` is that subagent's whole brief, read by it alone: steering for one subagent goes there.
- Skills hold steps and reference reached by a pointer; follow `writing-for-agents`.
- `ship.yml` holds what only CI can enforce: the settings and deny rules, the turn limits, the check steps around each agent.
- Docs and ADRs are reference, pointed to by other files. Look for an existing one before proposing a new one.
