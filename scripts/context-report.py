#!/usr/bin/env python3
"""Report the context use of one Claude Code session as a Markdown table.

One row per agent: the main session and each subagent in <session>/subagents. Columns:
the model(s), the largest context of one model call (input_tokens + cache_read_input_tokens
+ cache_creation_input_tokens), the number of model calls and the number of compactions.

    context-report.py [SESSION.jsonl] [--warn-above N] [--fail-above N]

Without SESSION.jsonl it takes the newest session of the project in the current directory,
from ~/.claude/projects (or $CLAUDE_CONFIG_DIR/projects).

With --warn-above, an agent whose largest context exceeds N gets a ::warning:: line on
stderr. With --fail-above, an agent with a compaction or a largest context above N gets an
::error:: line on stderr and the exit code is 1. The table on stdout is complete either way.
Exit code 2 means there was no session to measure.

It prints only numbers and the names of agents and models, never the text of a message:
a transcript can hold what must stay private (for example the holdout values).
The transcript format is internal to Claude Code, so a release can change what this reads.
"""

import argparse
import json
import os
import re
import sys
from pathlib import Path

MAIN = "main session"


def fail(message: str):
    """Exit 2: nothing to measure. Exit 1 is kept for a limit the session broke."""
    print(f"context-report: {message}", file=sys.stderr)
    sys.exit(2)


def projects_dir() -> Path:
    config = os.environ.get("CLAUDE_CONFIG_DIR")
    return (Path(config) if config else Path.home() / ".claude") / "projects"


def project_dir(cwd: str) -> Path:
    """The project directory Claude Code uses for cwd: non-alphanumerics become '-'."""
    root = projects_dir()
    name = re.sub(r"[^A-Za-z0-9]", "-", cwd)
    if (root / name).is_dir():
        return root / name
    dirs = [d for d in root.iterdir() if d.is_dir()] if root.is_dir() else []
    # Windows drive letters differ in case between tools; long names are truncated and hashed.
    for d in dirs:
        if d.name.lower() == name.lower():
            return d
    if len(name) > 200:
        for d in dirs:
            if d.name.lower().startswith(name[:200].lower()):
                return d
    fail(f"no Claude Code project directory for {cwd} in {root}")


def newest_session(directory: Path) -> Path:
    sessions = list(directory.glob("*.jsonl"))
    if not sessions:
        fail(f"no session in {directory}")
    return max(sessions, key=lambda p: p.stat().st_mtime)


def measure(transcript: Path) -> dict:
    """Largest context, calls per model and compactions of one transcript."""
    calls = {}  # message id -> (model, context)
    compactions = 0
    first = None
    with transcript.open(encoding="utf-8", errors="replace") as lines:
        for line in lines:
            try:
                entry = json.loads(line)
            except ValueError:
                continue
            if not isinstance(entry, dict):
                continue
            if first is None and isinstance(entry.get("timestamp"), str):
                first = entry["timestamp"]
            if entry.get("type") == "system" and entry.get("subtype") == "compact_boundary":
                compactions += 1
                continue
            if entry.get("type") != "assistant":
                continue
            message = entry.get("message")
            if not isinstance(message, dict):
                continue
            model = message.get("model")
            usage = message.get("usage")
            # <synthetic> messages are written by Claude Code itself, not by a model call.
            if not isinstance(usage, dict) or not isinstance(model, str) or model == "<synthetic>":
                continue
            # One response is written as several entries with the same message id and usage.
            key = message.get("id") or entry.get("requestId") or entry.get("uuid")
            context = sum(
                usage.get(field) or 0
                for field in ("input_tokens", "cache_read_input_tokens", "cache_creation_input_tokens")
            )
            calls[key] = (model, context)
    per_model = {}
    for model, _ in calls.values():
        per_model[model] = per_model.get(model, 0) + 1
    return {
        "models": sorted(per_model, key=lambda m: -per_model[m]),
        "max_context": max((c for _, c in calls.values()), default=0),
        "calls": len(calls),
        "compactions": compactions,
        "first": first or "",
    }


def agent_type(transcript: Path) -> str:
    meta = transcript.with_suffix(".meta.json")
    try:
        value = json.loads(meta.read_text(encoding="utf-8")).get("agentType")
    except (OSError, ValueError, AttributeError):
        value = None
    return value if isinstance(value, str) and value else "subagent"


def cell(text: str) -> str:
    return text.replace("|", "\\|").replace("\n", " ")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("session", nargs="?", type=Path, help="a session .jsonl (default: newest of this project)")
    parser.add_argument("--warn-above", type=int, metavar="N", help="warn about an agent whose context exceeds N")
    parser.add_argument("--fail-above", type=int, metavar="N", help="fail on a compaction or a context above N")
    args = parser.parse_args()

    session = args.session or newest_session(project_dir(os.getcwd()))
    if not session.is_file():
        fail(f"{session} is not a file")

    rows = [(MAIN, measure(session))]
    subagents = session.with_suffix("") / "subagents"
    if subagents.is_dir():
        found = [(agent_type(t), measure(t)) for t in subagents.rglob("*.jsonl")]
        rows += sorted(found, key=lambda row: row[1]["first"])

    out = ["| Agent | Model | Max context | Calls | Compactions |", "|---|---|--:|--:|--:|"]
    for name, m in rows:
        models = ", ".join(m["models"]) or "-"
        out.append(f"| {cell(name)} | {cell(models)} | {m['max_context']:,} | {m['calls']} | {m['compactions']} |")
    print("\n".join(out))

    failed = False
    for name, m in rows:
        reasons = []
        if args.fail_above is not None:
            if m["compactions"]:
                reasons.append(f"{m['compactions']} compaction(s)")
            if m["max_context"] > args.fail_above:
                reasons.append(f"{m['max_context']:,} tokens in one call (above {args.fail_above:,})")
        if reasons:
            failed = True
            print(f"::error::Context: {name} had " + " and ".join(reasons), file=sys.stderr)
        elif args.warn_above is not None and m["max_context"] > args.warn_above:
            print(
                f"::warning::Context: {name} reached {m['max_context']:,} tokens in one call "
                f"(above {args.warn_above:,})",
                file=sys.stderr,
            )
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
