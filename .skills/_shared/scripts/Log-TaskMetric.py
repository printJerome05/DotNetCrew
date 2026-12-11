#!/usr/bin/env python3
"""
Log-TaskMetric.py — Outcome Telemetry for DotNetCrew (.skills/_shared/memory/metrics.jsonl).
Records real task outcomes (pod, duration, tokens if known, build/test pass, rework loops)
and summarizes whether the team is measurably improving over time.
"""

import argparse
import json
import sys
from datetime import datetime, timezone
from pathlib import Path


def main() -> int:
    parser = argparse.ArgumentParser(description="Log or summarize DotNetCrew task outcome metrics.")
    parser.add_argument(
        "--metrics-file",
        default=str(Path(__file__).resolve().parent.parent / "memory" / "metrics.jsonl"),
        help="Path to metrics.jsonl",
    )
    parser.add_argument("--summary", action="store_true", help="Print aggregate metrics summary")
    parser.add_argument("--pod", default="", help="Primary pod name")
    parser.add_argument("--task", default="", help="Short task slug or description")
    parser.add_argument("--duration-sec", type=float, default=0.0, help="Measured duration in seconds")
    parser.add_argument("--tokens", type=int, default=0, help="Measured tokens (0 if unavailable)")
    parser.add_argument("--build-passed", choices=["true", "false"], default="true")
    parser.add_argument("--tests-passed", choices=["true", "false"], default="true")
    parser.add_argument("--rework-loops", type=int, default=0, help="Number of fix-retry iterations")
    parser.add_argument("--notes", default="", help="Optional short observation")
    args = parser.parse_args()

    mpath = Path(args.metrics_file)
    mpath.parent.mkdir(parents=True, exist_ok=True)

    if args.summary:
        entries = []
        if mpath.exists():
            for line in mpath.read_text(encoding="utf-8").splitlines():
                if line.strip():
                    try:
                        entries.append(json.loads(line))
                    except json.JSONDecodeError:
                        pass
        total = len(entries)
        by_pod = {}
        for e in entries:
            p = e.get("pod", "unknown")
            by_pod.setdefault(p, []).append(e)
        pod_stats = {
            p: {
                "tasks": len(rows),
                "first_pass_rate": round(sum(1 for r in rows if r.get("rework_loops", 0) == 0 and r.get("build_passed")) / len(rows), 3),
                "avg_rework_loops": round(sum(r.get("rework_loops", 0) for r in rows) / len(rows), 2),
                "avg_duration_sec": round(sum(r.get("duration_sec", 0.0) for r in rows) / len(rows), 1),
            }
            for p, rows in sorted(by_pod.items())
        }
        print(json.dumps({"total_tasks": total, "by_pod": pod_stats}, indent=2))
        return 0

    if not args.pod or not args.task:
        print(json.dumps({"error": "Provide --pod and --task when logging a metric, or use --summary."}))
        return 1

    rec = {
        "ts": datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
        "pod": args.pod,
        "task": args.task,
        "duration_sec": args.duration_sec,
        "tokens": args.tokens,
        "build_passed": args.build_passed == "true",
        "tests_passed": args.tests_passed == "true",
        "rework_loops": args.rework_loops,
        "notes": args.notes,
    }
    with mpath.open("a", encoding="utf-8") as fh:
        fh.write(json.dumps(rec) + "\n")
    print(json.dumps({"logged": rec}, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
