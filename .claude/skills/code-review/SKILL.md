---
name: code-review
description: Review the commits since a fixed point against their spec and against the repo's standards, in two independent subagents.
argument-hint: "<fixed point> [<spec path>] [No behaviour change]"
disable-model-invocation: true
---

# Code review

Review the changes since a fixed point along two axes:

- **Spec**: does the code do what its spec asks?
- **Standards**: does the code follow `CLAUDE.md`, the ADRs in force and, beneath them, the smell baseline?

A change can pass one axis and fail the other: code that follows every standard but builds the wrong thing, or code that does exactly what the spec asks but breaks the conventions. Each axis runs in its own subagent with a fresh context, and the report keeps them apart, so one axis cannot mask the other.

The arguments are the **fixed point** (a commit, branch or tag, such as `origin/main`), optionally the path of a spec, and optionally a line `No behaviour change` when the diff must leave the behaviour of the API as it was. Without a fixed point, ask for one.

Run one command per Bash call, without `&&` or `;`.

## 1. Pin the fixed point

The **diff** is `git diff <fixed point>...HEAD`: the commits on HEAD since its merge-base with the fixed point. Uncommitted and untracked files are not part of it.

Stop and tell the user why, before launching anything, when:

- `git rev-parse --verify --quiet "<fixed point>^{commit}"` prints nothing: the ref does not resolve;
- `git diff --name-only <fixed point>...HEAD` prints nothing: the diff is empty;
- a spec path was given and no file exists there.

List the commits with `git log --oneline <fixed point>..HEAD`.

## 2. Find the spec

The **tickets** are the issues referenced as `#<number>` in the commit messages (`git log --format=%B <fixed point>..HEAD`) whose body names a spec under `docs/specs/` (`gh issue view <number>`). Numbers that are no such issue are not tickets.

The spec is the first of these that finds one or more:

1. the spec path in the arguments;
2. the specs the diff adds or changes: `git diff --name-only <fixed point>...HEAD -- docs/specs/`;
3. the specs the tickets name.

When none finds a spec, ask the user where it is. When there is none, skip the Spec reviewer: its section of the report says "No spec available".

## 3. List the standards

The standards, strongest first:

1. `CLAUDE.md`.
2. Every ADR in `docs/adr/` in force: its Status, if it has one, is neither `deprecated` nor `superseded by ADR-NNNN`. `grep -l -i -E '^-? *status:? *(deprecated|superseded)' docs/adr/*.md` lists the ADRs out of force; every other ADR is in force.
3. The smell baseline in `.claude/skills/code-review/SMELLS.md`, which applies only where 1 and 2 are silent.

The **rejected concepts** are the files in `.out-of-scope/`, when the folder exists: what the user decided never to do, and why.

## 4. Launch both reviewers

Launch the `spec-reviewer` and `standards-reviewer` subagents in one message, in the foreground, and wait for both reports. Each prompt holds the diff command with your fixed point and the commit list, and in addition:

- spec-reviewer: the spec paths and the ticket numbers, or "No tickets";
- standards-reviewer: the paths of the standards from step 3, in that order, and the line `No behaviour change` when the arguments hold it;
- both: the paths of the rejected concepts, or "None".

Their definitions hold the rest of the brief. Give them only these inputs, so their reading of the diff stays independent of yours.

## 5. Report

Present the two reports verbatim, under these headings:

```
## Spec

<spec-reviewer's report, or "No spec available">

## Standards

<standards-reviewer's report>
```

Each finding stays where its reviewer put it: no merging, no reordering, no ranking across the axes. End with one line counting the violations and judgement calls of each axis.
