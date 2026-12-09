#!/usr/bin/env python3
"""Digest Claude Code session transcripts for a retro, as Markdown.

One section per agent: the main session and each subagent in <session>/subagents, found
as scripts/context-report.py finds them. Each section holds the agent's numbers, a
timeline of its tool calls (call number, time, tool, shortened command or path, error,
result size, duration), its denied permissions, compactions, blocked stops, repeated
identical calls and, for a subagent, its final report.

    retro-digest.py [SESSION.jsonl ...] [--branch BRANCH] [-o FILE]

Without a session it takes the newest session of the project in the current directory.
With --branch it takes every session of that project with an entry on BRANCH (the local
session that grilled and wrote the spec, then pushed the branch).
Exit code 2 means there was no session to digest.

It never copies the text of a model's message or the content of a tool result: only tool
names, shortened inputs, sizes, times and the final reports of subagents. A transcript can
hold what must stay private (for example the holdout values), so the digest of the prepare
job of ship.yml stays as private as its transcripts.
The transcript format is internal to Claude Code, so a release can change what this reads.
"""

import argparse
import importlib.util
import json
import re
import sys
from collections import defaultdict
from datetime import datetime
from pathlib import Path


def load_context_report():
    """context-report.py from this script's directory: the same session lookup and numbers."""
    path = Path(__file__).with_name("context-report.py")
    spec = importlib.util.spec_from_file_location("context_report", path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


report = load_context_report()

TARGET_WIDTH = 110
DENIAL_PREFIXES = (
    "Permission to use ",
    "Permission for this action was denied",
    "Claude requested permissions to ",
    "The user doesn't want to proceed",
)
SECRETS = [
    (re.compile(r"(x-access-token:)[^@\s]+@"), r"\1***@"),
    (re.compile(r"\b(gh[pousr]_|github_pat_)[A-Za-z0-9_]{10,}"), r"\1***"),
    (re.compile(r"\bsk-ant-[A-Za-z0-9_-]{10,}"), "sk-ant-***"),
]


def parse_time(value):
    if not isinstance(value, str):
        return None
    try:
        return datetime.fromisoformat(value.replace("Z", "+00:00"))
    except ValueError:
        return None


def clock(moment) -> str:
    return moment.strftime("%H:%M:%S") if moment else "?"


def duration(seconds) -> str:
    if seconds is None:
        return "?"
    seconds = int(round(seconds))
    if seconds < 60:
        return f"{seconds}s"
    if seconds < 3600:
        return f"{seconds // 60}m{seconds % 60:02d}s"
    return f"{seconds // 3600}h{seconds % 3600 // 60:02d}m"


def size(chars) -> str:
    if chars is None:
        return "-"
    return f"{chars / 1000:.1f}k" if chars >= 1000 else str(chars)


def redact(text: str) -> str:
    for pattern, replacement in SECRETS:
        text = pattern.sub(replacement, text)
    home = str(Path.home())
    for form in {home, home.replace("\\", "/")}:
        text = text.replace(form, "~")
    return text


def shorten(text: str) -> str:
    lines = text.strip().splitlines() or [""]
    first = " ".join(lines[0].split())
    if len(first) > TARGET_WIDTH:
        first = first[: TARGET_WIDTH - 1] + "…"
    if len(lines) > 1:
        first += f" (+{len(lines) - 1} lines)"
    return redact(first)


def relative(path: str, cwd) -> str:
    if not isinstance(path, str):
        return ""
    if isinstance(cwd, str) and cwd:
        base = cwd.replace("\\", "/").rstrip("/") + "/"
        if path.replace("\\", "/").lower().startswith(base.lower()):
            return path[len(base) :]
    return path


def target(name: str, tool_input, cwd) -> str:
    """The shortened command, path or subject of one tool call."""
    if not isinstance(tool_input, dict):
        return ""
    get = tool_input.get
    if name in ("Bash", "PowerShell"):
        return shorten(str(get("command", "")))
    if name in ("Read", "Write", "Edit", "MultiEdit", "NotebookEdit"):
        path = relative(get("file_path") or get("notebook_path") or "", cwd)
        extra = ""
        if name == "Read" and (get("offset") or get("limit")):
            extra = f" [offset {get('offset') or 0}, limit {get('limit') or '-'}]"
        return shorten(path + extra)
    if name == "Glob":
        where = relative(get("path") or "", cwd)
        return shorten(f"{get('pattern', '')}" + (f" in {where}" if where else ""))
    if name == "Grep":
        where = relative(get("path") or "", cwd)
        scope = " ".join(x for x in (where, get("glob") or "", get("type") or "") if x)
        return shorten(f"/{get('pattern', '')}/" + (f" in {scope}" if scope else ""))
    if name in ("Agent", "Task"):
        background = " (background)" if get("run_in_background") else ""
        return shorten(f"{get('subagent_type') or 'general-purpose'}: {get('description', '')}{background}")
    if name == "Skill":
        return shorten(" ".join(str(x) for x in (get("skill", ""), get("args") or "") if x))
    if name in ("WebFetch",):
        return shorten(str(get("url", "")))
    if name in ("WebSearch", "ToolSearch"):
        return shorten(str(get("query", "")))
    if name == "SendMessage":
        return shorten(f"to {get('to', '')}")
    if name in ("SubagentHandback",):
        return "final report"
    if name == "TodoWrite":
        todos = get("todos")
        return f"{len(todos)} todos" if isinstance(todos, list) else ""
    for key in ("path", "file_path", "url", "query", "pattern", "name", "id"):
        if isinstance(get(key), str):
            return shorten(get(key))
    return ""


def result_size(content) -> int:
    if isinstance(content, str):
        return len(content)
    if isinstance(content, list):
        total = 0
        for block in content:
            if isinstance(block, dict):
                if isinstance(block.get("text"), str):
                    total += len(block["text"])
                elif block.get("type") == "image":
                    total += 1000  # counted as 1k: the size of an image is not its token cost
        return total
    return 0


def result_text(content) -> str:
    if isinstance(content, str):
        return content
    if isinstance(content, list):
        return "".join(b.get("text", "") for b in content if isinstance(b, dict))
    return ""


def identity(name: str, tool_input) -> str:
    """Two calls are the same call when the tool and every input but the description match."""
    if isinstance(tool_input, dict):
        tool_input = {k: v for k, v in tool_input.items() if k != "description"}
    return name + json.dumps(tool_input, sort_keys=True, ensure_ascii=False)


def read(transcript: Path) -> dict:
    calls, by_id = [], {}
    denials, compactions, stops, api_errors = [], [], [], []
    final_report, text_after_last_tool = None, []
    first = last = None
    branches = []
    version = None
    with transcript.open(encoding="utf-8", errors="replace") as lines:
        for line in lines:
            try:
                entry = json.loads(line)
            except ValueError:
                continue
            if not isinstance(entry, dict):
                continue
            moment = parse_time(entry.get("timestamp"))
            if moment:
                first = first or moment
                last = moment
            if isinstance(entry.get("gitBranch"), str) and entry["gitBranch"] not in branches:
                branches.append(entry["gitBranch"])
            version = entry.get("version") or version
            kind = entry.get("type")
            if kind == "system":
                subtype = entry.get("subtype")
                if subtype == "compact_boundary":
                    meta = entry.get("compactMetadata") or {}
                    compactions.append((len(calls), moment, meta.get("trigger"), meta.get("preTokens")))
                elif subtype == "stop_hook_summary" and (entry.get("preventedContinuation") or entry.get("hookErrors")):
                    stops.append((len(calls), moment))
                elif subtype == "api_error":
                    api_errors.append((len(calls), moment))
                continue
            message = entry.get("message")
            if not isinstance(message, dict) or not isinstance(message.get("content"), list):
                continue
            if kind == "assistant":
                for block in message["content"]:
                    if not isinstance(block, dict):
                        continue
                    if block.get("type") == "tool_use" and block.get("id") not in by_id:
                        name = block.get("name") or "?"
                        tool_input = block.get("input")
                        call = {
                            "n": len(calls) + 1,
                            "id": block.get("id"),
                            "name": name,
                            "target": target(name, tool_input, entry.get("cwd")),
                            "identity": identity(name, tool_input),
                            "start": moment,
                            "end": None,
                            "error": None,
                            "size": None,
                        }
                        calls.append(call)
                        by_id[call["id"]] = call
                        text_after_last_tool = []
                        if name == "SubagentHandback" and isinstance(tool_input, dict):
                            final_report = tool_input.get("message") or final_report
                    elif block.get("type") == "text" and isinstance(block.get("text"), str):
                        text_after_last_tool.append(block["text"])
            elif kind == "user":
                decision = entry.get("permissionDecision") or {}
                for block in message["content"]:
                    if not isinstance(block, dict) or block.get("type") != "tool_result":
                        continue
                    call = by_id.get(block.get("tool_use_id"))
                    if call is None:
                        continue
                    call["end"] = moment
                    call["error"] = bool(block.get("is_error"))
                    call["size"] = result_size(block.get("content"))
                    rejected = decision.get("decision") == "reject"
                    # Older transcripts have no permissionDecision: the denial text is Claude Code's own.
                    worded = call["error"] and result_text(block.get("content")).startswith(DENIAL_PREFIXES)
                    if rejected or worded:
                        reason = decision.get("reasonCode") or decision.get("reasonType") or "denied"
                        category = decision.get("classifierCategory")
                        denials.append((call, reason + (f" ({category})" if category else "")))
    if final_report is None and text_after_last_tool:
        final_report = "\n\n".join(text_after_last_tool)
    return {
        "calls": calls,
        "denials": denials,
        "compactions": compactions,
        "stops": stops,
        "api_errors": api_errors,
        "final_report": final_report,
        "first": first,
        "last": last,
        "branches": branches,
        "version": version,
    }


def meta(transcript: Path) -> dict:
    try:
        value = json.loads(transcript.with_suffix(".meta.json").read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return {}
    return value if isinstance(value, dict) else {}


def cell(text) -> str:
    return str(text).replace("|", "\\|").replace("\n", " ").replace("`", "'")


def quote(text: str) -> str:
    return "\n".join("> " + line if line else ">" for line in redact(text).strip().splitlines())


def digest_session(session: Path) -> str:
    agents = [{"name": report.MAIN, "file": session, "meta": {}}]
    subagents = session.with_suffix("") / "subagents"
    if subagents.is_dir():
        for path in subagents.rglob("*.jsonl"):
            agents.append({"name": report.agent_type(path), "file": path, "meta": meta(path)})
    for agent in agents:
        agent["read"] = read(agent["file"])
        agent["measure"] = report.measure(agent["file"])
    main, rest = agents[0], agents[1:]
    rest.sort(key=lambda a: (a["read"]["first"] is None, a["read"]["first"] or 0))
    agents = [main] + rest
    for i, agent in enumerate(agents):
        agent["label"] = f"A{i} {agent['name']}"

    launcher = {}
    for agent in agents:
        for call in agent["read"]["calls"]:
            launcher[call["id"]] = f"{agent['label']} #{call['n']}"
    for agent in rest:
        agent["launched_by"] = launcher.get(agent["meta"].get("toolUseId"), "?")

    head = main["read"]
    out = [
        f"## Session {session.stem}",
        "",
        f"- Claude Code: {head['version'] or '?'}",
        f"- Branches: {', '.join(head['branches']) or '?'}",
        f"- From {head['first'].strftime('%Y-%m-%d %H:%M:%S') if head['first'] else '?'} UTC"
        f" to {head['last'].strftime('%Y-%m-%d %H:%M:%S') if head['last'] else '?'} UTC",
        "",
        "| Agent | Launched by | Model | Model calls | Max context | Tool calls | Errors | Denials | Compactions | Start | Duration |",
        "|---|---|---|--:|--:|--:|--:|--:|--:|---|--:|",
    ]
    for agent in agents:
        r, m = agent["read"], agent["measure"]
        span = (r["last"] - r["first"]).total_seconds() if r["first"] and r["last"] else None
        out.append(
            f"| {cell(agent['label'])} | {cell(agent.get('launched_by', '-'))} | {cell(', '.join(m['models']) or '-')}"
            f" | {m['calls']} | {m['max_context']:,} | {len(r['calls'])} | {sum(1 for c in r['calls'] if c['error'])}"
            f" | {len(r['denials'])} | {len(r['compactions'])} | {clock(r['first'])} | {duration(span)} |"
        )

    for agent in agents:
        r = agent["read"]
        out += ["", f"### {agent['label']}", ""]
        if agent is not main:
            description = agent["meta"].get("description")
            out.append(f"Launched by {agent['launched_by']}" + (f": {cell(shorten(description))}" if description else "") + ".")
            out.append("")
        events = defaultdict(list)
        for after, moment, trigger, pre in r["compactions"]:
            events[after].append(f"compaction ({trigger or '?'}, {pre or 0:,} tokens before) at {clock(moment)}")
        for after, moment in r["stops"]:
            events[after].append(f"a Stop hook blocked the end of the turn at {clock(moment)}")
        for after, moment in r["api_errors"]:
            events[after].append(f"API error at {clock(moment)}")
        if r["calls"]:
            out += ["| # | Time | Tool | Command or path | Error | Result | Took |", "|--:|---|---|---|---|--:|--:|"]
            for after in sorted(k for k in events if k == 0):
                out += [f"| | | — {e} | | | | |" for e in events[after]]
            for call in r["calls"]:
                took = (call["end"] - call["start"]).total_seconds() if call["start"] and call["end"] else None
                error = "-" if call["error"] is None else ("yes" if call["error"] else "no")
                out.append(
                    f"| {call['n']} | {clock(call['start'])} | {cell(call['name'])} | {cell(call['target'])}"
                    f" | {error} | {size(call['size'])} | {duration(took) if call['end'] else 'no result'} |"
                )
                out += [f"| | | — {e} | | | | |" for e in events.get(call["n"], [])]
        else:
            out.append("No tool calls.")
            for after in sorted(events):
                out += [f"- {e}" for e in events[after]]

        out += ["", "Denied permissions:" + (" none" if not r["denials"] else "")]
        out += [f"- #{call['n']} {call['name']} `{cell(call['target'])}`: {reason}" for call, reason in r["denials"]]

        repeats = defaultdict(list)
        for call in r["calls"]:
            repeats[call["identity"]].append(call)
        repeated = [group for group in repeats.values() if len(group) > 1]
        out += ["", "Repeated identical calls:" + (" none" if not repeated else "")]
        for group in sorted(repeated, key=lambda g: g[0]["n"]):
            numbers = ", ".join(f"#{c['n']}" for c in group)
            errors = sum(1 for c in group if c["error"])
            out.append(f"- {len(group)}× {group[0]['name']} `{cell(group[0]['target'])}` at {numbers} ({errors} with an error)")

        if agent is not main:
            out += ["", "Final report:", ""]
            out.append(quote(r["final_report"]) if r["final_report"] else "None.")
    return "\n".join(out)


def sessions_on_branch(directory: Path, branch: str) -> list:
    needle = f'"gitBranch":"{branch}"'
    found = []
    for path in directory.glob("*.jsonl"):
        with path.open(encoding="utf-8", errors="replace") as lines:
            if any(needle in line.replace('": "', '":"') for line in lines):
                found.append(path)
    return sorted(found, key=lambda p: report.measure(p)["first"])


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("sessions", nargs="*", type=Path, help="session .jsonl files (default: newest of this project)")
    parser.add_argument("--branch", help="every session of this project with an entry on BRANCH")
    parser.add_argument("-o", "--output", type=Path, help="write the digest to FILE instead of stdout")
    args = parser.parse_args()

    if args.sessions:
        sessions = args.sessions
    elif args.branch:
        sessions = sessions_on_branch(report.project_dir(str(Path.cwd())), args.branch)
        if not sessions:
            report.fail(f"no session of this project has an entry on the branch {args.branch}")
    else:
        sessions = [report.newest_session(report.project_dir(str(Path.cwd())))]
    for session in sessions:
        if not session.is_file():
            report.fail(f"{session} is not a file")

    text = "\n\n".join(
        ["# Retro digest", "Times are UTC. A call number (#n) counts the tool calls of one agent."]
        + [digest_session(s) for s in sessions]
    ) + "\n"
    if args.output:
        args.output.write_text(text, encoding="utf-8")
    else:
        sys.stdout.reconfigure(encoding="utf-8")
        sys.stdout.write(text)
    return 0


if __name__ == "__main__":
    sys.exit(main())
