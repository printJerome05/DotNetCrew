#!/usr/bin/env python3
"""
Compact-SkillMemory.py — Deterministic Memory Health & Anti-Bloat Validator for .skills/ Pods.

Audits every pod in .skills/ (excluding skill-creator and _shared) to ensure:
1. memory/distilled-rules.md exists and stays within the hard budget (default <= 120 lines).
2. memory/episodic-log.jsonl contains valid JSON-Lines entries and reports when archival/distillation is due.
3. Deduplicates exact repeated lines in distilled-rules.md if --fix is passed.
"""

import argparse
import json
import sys
from pathlib import Path

SKIP_DIRS = {"skill-creator", "_shared"}


def check_pod_memory(pod_dir: Path, max_lines: int, fix: bool) -> dict:
    mem_dir = pod_dir / "memory"
    rules_file = mem_dir / "distilled-rules.md"
    patterns_file = mem_dir / "proven-patterns.md"
    log_file = mem_dir / "episodic-log.jsonl"

    issues = []
    actions = []

    if not mem_dir.exists():
        return {
            "pod": pod_dir.name,
            "status": "missing_memory_dir",
            "rules_lines": 0,
            "episodic_entries": 0,
            "issues": ["memory/ directory does not exist"],
            "actions": [],
        }

    rules_lines = 0
    if rules_file.exists():
        raw_lines = rules_file.read_text(encoding="utf-8").splitlines()
        if fix:
            deduped = []
            seen_bullets = set()
            for line in raw_lines:
                stripped = line.strip()
                if stripped.startswith("- ") or stripped.startswith("* "):
                    norm = stripped.lower()
                    if norm in seen_bullets:
                        continue
                    seen_bullets.add(norm)
                deduped.append(line)
            if len(deduped) != len(raw_lines):
                rules_file.write_text("\n".join(deduped) + "\n", encoding="utf-8")
                actions.append(f"Removed {len(raw_lines) - len(deduped)} duplicate bullet(s)")
                raw_lines = deduped
        rules_lines = len(raw_lines)
        if rules_lines > max_lines:
            issues.append(
                f"distilled-rules.md has {rules_lines} lines (exceeds cap of {max_lines}); "
                "merge overlapping rules and graduate detailed recipes to references/."
            )
    else:
        issues.append("Missing memory/distilled-rules.md")

    if not patterns_file.exists():
        issues.append("Missing memory/proven-patterns.md")

    episodic_count = 0
    if log_file.exists():
        for idx, line in enumerate(log_file.read_text(encoding="utf-8").splitlines(), start=1):
            if not line.strip():
                continue
            episodic_count += 1
            try:
                obj = json.loads(line)
                if not isinstance(obj, dict):
                    issues.append(f"episodic-log.jsonl line {idx} is not a JSON object")
            except json.JSONDecodeError as exc:
                issues.append(f"episodic-log.jsonl line {idx} invalid JSON: {exc}")
    else:
        issues.append("Missing memory/episodic-log.jsonl")

    return {
        "pod": pod_dir.name,
        "status": "needs_compaction" if issues else "healthy",
        "rules_lines": rules_lines,
        "max_lines": max_lines,
        "episodic_entries": episodic_count,
        "issues": issues,
        "actions": actions,
    }


def main() -> int:
    parser = argparse.ArgumentParser(description="Audit and compact .skills pod memory files.")
    parser.add_argument("--skills-root", default=".skills", help="Path to .skills directory")
    parser.add_argument("--max-lines", type=int, default=120, help="Max allowed lines in distilled-rules.md")
    parser.add_argument("--fix", action="store_true", help="Deduplicate exact duplicate rule bullets in-place")
    args = parser.parse_args()

    root = Path(args.skills_root).resolve()
    if not root.exists():
        print(json.dumps({"error": f"Skills root not found: {root}"}))
        return 1

    reports = []
    for child in sorted(root.iterdir()):
        if not child.is_dir() or child.name in SKIP_DIRS or child.name.startswith("."):
            continue
        if (child / "SKILL.md").exists():
            reports.append(check_pod_memory(child, args.max_lines, args.fix))

    unhealthy = [r for r in reports if r["status"] != "healthy"]
    summary = {
        "skills_root": str(root),
        "pods_checked": len(reports),
        "healthy_pods": len(reports) - len(unhealthy),
        "needs_attention": len(unhealthy),
        "pods": reports,
    }
    print(json.dumps(summary, indent=2))
    return 1 if unhealthy else 0


if __name__ == "__main__":
    sys.exit(main())
