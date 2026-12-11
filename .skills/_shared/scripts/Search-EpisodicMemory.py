#!/usr/bin/env python3
"""
Search-EpisodicMemory.py — Fast keyword recall over .skills/*/memory/episodic-log.jsonl.
Allows any pod or @orchestrator.md to retrieve relevant past incidents in milliseconds without
loading full history into context.
"""

import argparse
import json
import re
import sys
from pathlib import Path


def main() -> int:
    parser = argparse.ArgumentParser(description="Keyword search across pod episodic-log.jsonl files.")
    parser.add_argument("query", help="Space-separated search keywords (e.g. 'deadlock winforms gdi')")
    parser.add_argument("--skills-root", default=".skills", help="Path to .skills directory")
    parser.add_argument("--pod", default="", help="Optional single pod name to scope search")
    parser.add_argument("--limit", type=int, default=8, help="Max results to return")
    args = parser.parse_args()

    terms = [t.lower() for t in re.findall(r"[a-zA-Z0-9_.+#-]+", args.query) if len(t) >= 2]
    root = Path(args.skills_root).resolve()
    if not root.exists():
        print(json.dumps({"error": f"Skills root not found: {root}"}))
        return 1

    log_files = []
    if args.pod:
        candidate = root / args.pod / "memory" / "episodic-log.jsonl"
        if candidate.exists():
            log_files.append((args.pod, candidate))
    else:
        for child in sorted(root.iterdir()):
            if child.is_dir() and child.name not in {"skill-creator", "_shared"}:
                candidate = child / "memory" / "episodic-log.jsonl"
                if candidate.exists():
                    log_files.append((child.name, candidate))

    hits = []
    for pod_name, lf in log_files:
        for line in lf.read_text(encoding="utf-8", errors="replace").splitlines():
            if not line.strip():
                continue
            try:
                entry = json.loads(line)
            except json.JSONDecodeError:
                continue
            blob = json.dumps(entry).lower()
            score = sum(1 for t in terms if t in blob)
            if score > 0:
                hits.append({"pod": pod_name, "score": score, "entry": entry})

    hits.sort(key=lambda h: (-h["score"], str(h["entry"].get("ts", ""))), reverse=False)
    print(json.dumps({"query": args.query, "matches": hits[: args.limit]}, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
