---
name: to-tickets
description: Break specs from docs/specs into tracer-bullet tickets and, once you approve the breakdown, publish them as GitHub issues.
argument-hint: "<spec path> [<spec path> ...]"
disable-model-invocation: true
---

# To Tickets

Break the specs whose paths are in the arguments into **tickets**: tracer bullets, each declaring the tickets that **block** it. When the arguments name no spec, list `docs/specs/` and ask which ones to break down.

The spec is the **single source of truth** for behaviour. A ticket points into it by ID and holds only what the spec lacks: the cut, the blocking edges and the order.

**Slice** always means one use case, as in `docs/adr/0001-slice-is-one-use-case.md`. IDs repeat across specs, so write an ID with its spec number (`0002 R4.E1`) wherever its spec isn't already named.

## Process

### 1. Gather context

- Read every given spec in full with the Read tool (through Bash a spec spills to a file), `GLOSSARY.md`, and every ADR in `docs/adr/`. Tickets speak in the glossary's terms and follow every ADR in force (neither deprecated nor superseded).
- Run `git fetch`, then compare each spec with its version on `origin/main`. An agent working a ticket reads the spec from there, so tell the user about any difference in step 4.
- Read the issues already published: `gh issue list --state all --limit 1000 --json number,title,state,stateReason,body`. An issue that owns examples of a given spec keeps them, and an open one can block new tickets. An issue closed as not planned owns nothing.

Collect **spec problems** as you go and sort each one:

- A **spec blocker** is a contradiction (within the spec, with another spec or with an ADR), an example that can't be verified, or a problem that would cause real harm. It goes to the user in step 4 and is settled in the spec, never in a ticket.
- Every other problem is **later**: list it in step 4, leave the spec as it is and let publishing go ahead.

### 2. Explore the codebase

Find out which slices exist, which ones the specs add or change, which changes need an EF migration, and what domain code the slices share. Look for opportunities to prefactor the code to make the implementation easier: "Make the change easy, then make the easy change."

### 3. Draft the tickets

Every ticket is a **tracer bullet**:

- It cuts a COMPLETE path through every layer its behaviour needs (schema, domain, API, tests).
- It is demoable or verifiable on its own through the spec's Interface or its checks.
- It fits in a single fresh context window.

**Size.** The natural size of a ticket is one whole slice, with all the rules and examples the specs give it.

- **Merge** tickets that would change the same slice and have to run one after the other, whether a blocking edge or contention on that slice orders them. When a merge closes a cycle of blocking edges, merge the whole cycle.
- **Split** a slice only when its ticket can't fit in a single fresh context window. Cut it by rules, so that each part is still a tracer bullet, and give the reason: what makes the whole slice too big.
- A ticket **without a slice** is fine when what it delivers lives outside every slice, such as a setting for the clock.

Prefactoring inside a slice belongs to that slice's ticket. Prefactoring of shared code comes first, as its own tickets that block the ones they make easier. Those keep behaviour unchanged and own no examples.

**Wide refactors are the exception.** A **wide refactor** is one mechanical change (rename a column, retype a shared symbol) whose **blast radius** fans across the whole codebase, so a single edit breaks call sites everywhere at once and no tracer bullet can land green. Sequence it as **expand-contract**. First expand: add the new form beside the old so nothing breaks. Then migrate the call sites over in batches sized by blast radius (per project, per area), each batch its own ticket blocked by the expand, keeping CI green batch to batch because the old form still exists. Finally contract: delete the old form once no caller remains, in a ticket blocked by every migrate batch. When even the batches can't stay green alone, keep the sequence but let them share an integration branch that all block a final integrate-and-verify ticket; green is promised only there.

**Coverage.** Every example and every check of every given spec belongs to exactly one ticket: the one after which the whole example passes, or the check guards its rule. An example the code already satisfies still needs an owner. An example or check marked Removed, or under a rule marked Removed, needs none. Every part of an Interface section, except one the spec assigns to another spec, is referenced by at least one ticket.

**Blocking edges.** A ticket is blocked by each ticket it cannot start without: one delivering an operation or setting that its examples use in the situation, the action or the expected outcome, or code it builds on. A ticket with no blockers can start immediately.

**Numbering.** Number the tickets T1, T2, ... in one order where every blocker precedes the tickets it blocks.

**Contention.** Two tickets **may run in parallel** when no chain of edges leads from one to the other. Check every such pair. It is a **contended pair** when both tickets change:

- the same **slice**, or
- the database **schema**: every EF migration rewrites `ReservrDbContextModelSnapshot`, so two migrations contend even when they touch different tables.

Propose the order to do each contended pair in, with the reason, and number the tickets in that order.

The draft is done when every example and every check has one owner, every edge is justified, every slice is changed by one ticket or by parts split for a stated reason (wide refactors aside), and every parallel pair has been checked for contention on a slice and on the schema.

### 4. Quiz the user

Present the breakdown:

1. **Tickets**, a numbered list. For each:
   - **Title**: short descriptive name
   - **Blocked by**: which tickets must complete first, and why
   - **What it delivers**: the end-to-end behaviour this ticket makes work
   - **Spec**: its rules, examples, checks and part of the Interface section, by ID and name
   - **Slices**: the slices it adds or changes; or "None"
   - **Split**: only on a part of a split slice: why the whole slice doesn't fit in a single fresh context window
   - **Schema**: what its EF migration changes; or "None"
2. **Contention**: every contended pair, what it contends on (the slice, the schema or both), the proposed order and its reason; or "None".
3. **Coverage**: one row per example and per check, plus the totals of examples, checks, missing and duplicates. Take the rows from the spec files by searching for `^\| R\d+\.[EC]\d+`, and only then fill in owners from the tickets, so a forgotten example shows up as a row without an owner. An example owned by an existing issue shows its `#number`.

   | Example | Ticket |
   |---|---|
   | 0002 R4.E1 | T2 |
   | 0002 R4.E2 | ❌ MISSING |
   | 0002 R4.E3 | ⚠️ DUPLICATE: T2, T3 |
   | 0002 R4.E4 | Removed |
   | 0002 R5.C1 | T1 |

   Below the table, list every Interface part no ticket references.
4. **Spec problems**, in two lists: spec blockers, each with its kind and the tickets it affects; and later, one line each. Write "None" for an empty list.

Ask the user:

- Does the granularity feel right? (too coarse / too fine)
- Are the blocking edges correct: does each ticket only depend on tickets that genuinely gate it?
- Should any tickets be merged or split further?
- Do you agree with the proposed order of each contended pair?

Every change the user makes reshapes the draft: recheck the size, edges, numbering, contention and coverage, and present the whole breakdown again. Iterate until the user explicitly approves a breakdown whose coverage has no missing and no duplicate example or check and whose spec blockers are all settled in the spec. Publish only after that approval.

### 5. Publish to GitHub

Publish one issue per approved ticket in the T order, so every issue it references already has a number. Write each body in English from the template to a UTF-8 file outside the repository, replace each T number with the real `#number`, and create the issue from its title and body alone, with no label:

```sh
gh issue create --title "<title>" --body-file <file>
```

When a command fails, stop and report which tickets are published and which are not. Leave every existing issue as it is.

Publishing is done when every approved ticket has an issue and no T number is left in any body. Then list the issues with their links, and name the **frontier**: the tickets whose blockers are all done.

<issue-template>

## What to build

One or two sentences naming the end-to-end behaviour this ticket makes work, from the user's perspective. The rules, values and responses stay in the spec.

## Spec

One block per spec the ticket draws on:

`docs/specs/0002-create-lane.md`

- Rules and examples: R4 (R4.E1–R4.E3)
- Rules and checks: R5 (R5.C1)
- Interface: Create lane (Created; Number already used)

A ticket without examples or checks keeps the spec's path and says under it only: "None. Behaviour stays unchanged." Step 4 of ship finds a ticket by that path.

## Blocked by

- #<number>, one line per blocking issue, or "None (can start immediately)".

## Contention

Only on the later ticket of a contended pair, one line per pair: "Changes the same <slice (use case) | database schema | both> as #<number> and is not blocked by it. Do #<number> first: <reason>."

</issue-template>

The examples and checks are the ticket's only acceptance criteria. A range covers every ID between its ends, so write one only where the ticket owns all of them; list other IDs one by one. Name slices by use case and leave out code and file paths other than the spec's: they go stale fast.
