---
name: grill-me
description: Relentless interview that turns a plan into a design tree and an example map, ready for /ship in the same session.
argument-hint: "[#<issue number>]"
disable-model-invocation: true
---

Interview the user relentlessly until you reach a shared understanding, held in two shapes: a **design tree** of the decisions in scope and an **example map** of the rules those decisions produce. Your only output is messages in this conversation; afterwards the user runs `/ship` in this same session, which writes the spec from them.

With an issue as the argument (`#12`), the plan to grill is that issue: read it with its comments (`gh issue view 12 --comments`). It is the spec's **origin**: /ship records it as `Origin: #12`.

## Scope

The first round sets the **scope**: what belongs in the spec and what doesn't. Scope questions are the whole frontier until the user answers them; the design tree grows only from what is in scope.

Scope covers what lies outside the slices too: `Program.cs`, a project file, shared code, and every new package. Name each one the plan touches, so the spec can record it.

Record each thing out of scope as one line under **Out of scope**. That line is where it ends: it grows no questions, rules or examples. Do the same with anything out of scope that comes up in a later round.

## Design tree

Every decision branches into the decisions that hang off it. Work the tree in **rounds**. The **frontier** is every decision whose prerequisites are already settled: the questions you can ask _now_ without guessing at answers you haven't heard yet. Ask the whole frontier in one round: number each question and give your recommended answer. Then wait for the user's answers before the next round.

Format a round like so:

```
❓ **Q1** - **<question title>**: <question body, might be multiple paragraphs, including multiple choices>

➡️ <your recommended answer>

---

❓ **Q2** - **<question title>**: <question body, might be multiple paragraphs, including multiple choices>

➡️ <your recommended answer>
```

Word each question so "yes" accepts your recommended answer.

Each round the user answers reshapes the tree: settled decisions push the frontier outward and unblock questions that depended on them. Recompute the frontier and ask the next round. A question whose answer depends on another question still open in this round belongs to a _later_ round, not this one.

## Facts and decisions

Finding _facts_ is your job, never the user's. When a frontier question needs a fact from the environment (code, docs, config), dispatch a sub-agent with a fresh context window to find it; ask the user only for what you cannot look up. Don't block on it: a running exploration is an unsettled prerequisite, so only the questions downstream of it wait for the sub-agent to report; ask the rest of the frontier now. Facts come from `reservr`: ADR 0003 names everything the holdout tests observe, so `../reservr-holdout` stays closed, as it is to the implementer.

The _decisions_ are the user's: put each to them and wait. When the user doesn't know the answer, record an **open question** in place of your recommendation, so the gap stays visible instead of being filled by your guess. Note who could answer it (a venue manager, a lawyer, a measurement). Questions downstream of an open question are parked under it and leave the frontier.

## Glossary and ADRs

Before the first round, read `GLOSSARY.md` and every ADR in `docs/adr/`. An absent file or folder means nothing is recorded there yet.

- **Glossary**: every question, rule, example and contract field speaks in its terms. When the user uses another word for a term, name the glossary term and carry on with it. A concept the glossary lacks, or a term the user means differently from its definition, is a frontier question: recommend one term with a one-sentence definition. The settled term is a decision like any other.
- **ADRs**: an ADR in force (neither deprecated nor superseded) is a settled decision at the root of the tree; recommend only answers that fit it. When the plan or an answer contradicts one, put a frontier question that names the ADR and its reason, and ask whether to keep or supersede it. Treat a rule of `CLAUDE.md` the same way: keep it, or change it.

## Example map

Each settled decision yields one or more **rules**. Give every rule its key examples, each a concrete case with real values and its outcome.

Every example passes the **harm test**: a different outcome would harm the venue's operation or break the contract. A case that fails it follows the framework's default behaviour and gets no question, rule or example. Look for the cases that pass among:

- the typical case the rule exists for;
- the **boundaries**: the case just inside and just outside a limit the rule sets (exactly at closing time, one minute past it);
- the **rejected** cases: what the system refuses, and what the refusal looks like.

Number examples within their rule: R3.E1, R3.E2, ... When the conversation revises an existing spec in `docs/specs/`, keep its IDs and continue each numbering after its last ID.

When an outcome depends on the current time, the example's situation states **now** with its time zone: "now is 2026-12-05 17:30 Europe/Prague".

Examples are decisions too. Put each example whose outcome the rule leaves ambiguous to the user as a frontier question, with your proposed outcome as the recommendation. Boundaries are where hidden decisions surface; each new decision becomes a branch of the tree.

## Checks

A rule the HTTP API cannot show (a refactoring, a cross-cutting rule such as a dependency between projects, a package or a response time) gets **checks** instead of examples. For each such rule, put a frontier question: what tells that the rule stopped holding? Recommend a **review** check, where the reviewer reads the diff against the rule, and name where the rule is recorded for the reviewer: a rule of `CLAUDE.md`, or an ADR when it records a decision. Recommend an automated test that goes **red** when the rule stops holding only when a breach would hurt and would be easy to miss in the code, and then one kind:

- the existing tests, unchanged;
- an architecture test;
- an integration test in Reservr;
- the build or an analyzer;
- a measurement with a threshold.

Number checks within their rule as examples are (R3.C1, R3.C2, ...), and give each its **guard**: the breach of the rule it catches. A rule may carry examples and checks, and a spec may hold rules of both.

Close every round with the rules, examples and checks added or changed in it, then the full running lists of what is out of scope and of the open questions:

```
📋 **R3** - <rule>
- ✅ **R3.E1** <typical example> → <outcome>
- 📏 **R3.E2** <boundary example> → <outcome>
- ❌ **R3.E3** <rejected example> → <how it is refused>

📋 **R4** - <rule the API cannot show>
- 🔍 **R4.C1** <check> (<kind>; for review, where the rule is recorded) → catches <breach>

🚫 **Out of scope**
- <one line>

❔ **Open questions**
- **O1** - <question> (who could answer; parks Q7, R4)
```

## Interface

Every example must be checkable from outside, at the highest public **interface** where the behaviour can be checked (for Reservr, the HTTP API), at both ends: its situation is **set up** and its outcome is **observed** through that interface.

Once an outcome is settled, put a frontier question on how the caller observes it, with your proposed **contract** as the recommended answer: the operation (HTTP method and route), its inputs, and for each kind of outcome the response the caller gets (status code and the fields that matter). Outcomes that share a response share one question.

For every situation, name the public operations that set it up. When a piece of the situation has no such operation (a record nothing in the interface creates, the server's clock behind **now**), put a frontier question on how a test sets it up, with your proposed answer: an operation from this or another spec, configuration the test passes at startup, or a change to the example.

## Done

The session is done when the frontier is empty: the scope settled, everything out of scope recorded as one line, every branch of the design tree visited, every rule carrying exactly the examples that pass the harm test or a check of a settled kind, every place outside the slices and every new package named, every situation set up through the interface, every outcome mapped to a response in the contract, every domain term taken from the glossary or settled in this session, every contradiction with an ADR settled, every unknown recorded as an open question, nothing silently assumed beyond the framework's default behaviour. Then present the whole picture in one message: the decisions (with new or changed terms and superseded ADRs marked as such), the full example map with its checks, the contract (or that the API's behaviour stays unchanged), what is out of scope, and the open questions. Ask the user to confirm you have reached a shared understanding. Once they do, point them to `/ship` without an argument, in this same session. It writes the spec from this conversation with to-spec, so a separate `/to-spec` is not needed.
