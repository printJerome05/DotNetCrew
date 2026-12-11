#!/usr/bin/env python3
"""
Compact-SkillMemory.py — Governed Memory Health, Near-Duplicate, Contradiction & Anti-Bloat Auditor.

Audits every pod in .skills/ (excluding skill-creator and _shared):
1. Enforces <= max_lines budget on memory/distilled-rules.md (default 120 lines).
2. Detects exact duplicates AND near-duplicate rules (SequenceMatcher ratio >= 0.85).
3. Flags potential contradictions (e.g., 'always use X' vs 'never use X' sharing subject tokens).
4. Checks governed memory/inbox.md for unreviewed candidate lessons awaiting promotion.
5. Validates memory/episodic-log.jsonl JSON-Lines integrity and flags stale dated rules (>180 days).
"""

import argparse
import difflib
import json
import re
import sys
from datetime import date, datetime
from pathlib import Path

SKIP_DIRS = {"skill-creator", "_shared"}
DATE_RE = re.compile(r"\b(20\d{2}-\d{2}-\d{2})\b")
STOPWORDS = {
    "the", "and", "for", "with", "that", "this", "from", "into", "when", "only",
    "never", "always", "avoid", "prefer", "must", "should", "use", "using", "all",
    "any", "not", "are", "was", "were", "have", "has", "can", "will", "your",
}


def extract_bullets(lines: list[str]) -> list[tuple[int, str]]:
    out = []
    for idx, line in enumerate(lines, start=1):
        s = line.strip()
        if s.startswith("- ") or s.startswith("* "):
            out.append((idx, s[2:].strip()))
    return out


def content_tokens(text: str) -> set[str]:
    words = re.findall(r"[a-zA-Z0-9_.#]+", text.lower())
    return {w for w in words if len(w) >= 4 and w not in STOPWORDS}


def check_pod_memory(pod_dir: Path, max_lines: int, fix: bool, stale_days: int) -> dict:
    mem_dir = pod_dir / "memory"
    rules_file = mem_dir / "distilled-rules.md"
    patterns_file = mem_dir / "proven-patterns.md"
    log_file = mem_dir / "episodic-log.jsonl"
    inbox_file = mem_dir / "inbox.md"

    issues = []
    warnings = []
    actions = []

    if not mem_dir.exists():
        return {
            "pod": pod_dir.name,
            "status": "missing_memory_dir",
            "rules_lines": 0,
            "episodic_entries": 0,
            "inbox_pending": 0,
            "issues": ["memory/ directory does not exist"],
            "warnings": [],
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
                actions.append(f"Removed {len(raw_lines) - len(deduped)} exact duplicate bullet(s)")
                raw_lines = deduped
        rules_lines = len(raw_lines)
        if rules_lines > max_lines:
            issues.append(
                f"distilled-rules.md has {rules_lines} lines (exceeds cap of {max_lines}); "
                "merge overlapping rules and graduate detailed recipes to references/."
            )

        bullets = extract_bullets(raw_lines)
        today = date.today()
        for i in range(len(bullets)):
            ln_a, txt_a = bullets[i]
            # Check stale dated rules
            for m in DATE_RE.findall(txt_a):
                try:
                    d = datetime.strptime(m, "%Y-%m-%d").date()
                    if (today - d).days > stale_days:
                        warnings.append(f"Line {ln_a} references date {m} (>{stale_days}d old); review for staleness.")
                except ValueError:
                    pass

            for j in range(i + 1, len(bullets)):
                ln_b, txt_b = bullets[j]
                ratio = difflib.SequenceMatcher(None, txt_a.lower(), txt_b.lower()).ratio()
                if ratio >= 0.85:
                    warnings.append(
                        f"Near-duplicate bullets (similarity={ratio:.2f}) at lines {ln_a} and {ln_b}; consider merging."
                    )
                else:
                    # Simple contradiction heuristic: opposite polarity sharing >=3 domain tokens
                    a_neg = bool(re.search(r"\b(never|do not|don't|avoid|forbid)\b", txt_a, re.I))
                    a_pos = bool(re.search(r"\b(always|must|enforce|prefer)\b", txt_a, re.I))
                    b_neg = bool(re.search(r"\b(never|do not|don't|avoid|forbid)\b", txt_b, re.I))
                    b_pos = bool(re.search(r"\b(always|must|enforce|prefer)\b", txt_b, re.I))
                    if (a_neg and b_pos and not a_pos and not b_neg) or (a_pos and b_neg and not a_neg and not b_pos):
                        shared = content_tokens(txt_a) & content_tokens(txt_b)
                        if len(shared) >= 3:
                            warnings.append(
                                f"Potential contradiction between lines {ln_a} and {ln_b} (shared terms: {', '.join(sorted(shared)[:5])})."
                            )
    else:
        issues.append("Missing memory/distilled-rules.md")

    if not patterns_file.exists():
        issues.append("Missing memory/proven-patterns.md")

    inbox_pending = 0
    if inbox_file.exists():
        inbox_bullets = extract_bullets(inbox_file.read_text(encoding="utf-8").splitlines())
        inbox_pending = sum(1 for _, b in inbox_bullets if "[pending]" in b.lower() or "confidence:" in b.lower())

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
        "inbox_pending": inbox_pending,
        "issues": issues,
        "warnings": warnings,
        "actions": actions,
    }


def main() -> int:
    parser = argparse.ArgumentParser(description="Audit and compact .skills pod memory files.")
    parser.add_argument("--skills-root", default=".skills", help="Path to .skills directory")
    parser.add_argument("--max-lines", type=int, default=120, help="Max allowed lines in distilled-rules.md")
    parser.add_argument("--stale-days", type=int, default=180, help="Flag dated rules older than N days")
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
            reports.append(check_pod_memory(child, args.max_lines, args.fix, args.stale_days))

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
