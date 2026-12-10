#!/usr/bin/env python3
"""
Antigravity dynamic workflow: Hypothesis-driven .NET crash, UI deadlock, and bug triage.

Invoke from @orchestrator.md or dotnet-orchestrator via:
    run_workflow(
        ScriptPath="c:/Users/Jerome/Documents/C# Agents/.skills/dotnet-orchestrator/scripts/debug_workflow.py",
        Description="Diagnose .NET root cause, build failing repro, apply surgical fix, and verify",
        Args={
            "symptom": "WinForms FrmLedger freezes indefinitely when clicking Save Invoice",
            "target_project": ".",
            "owner_pod": "winforms-desktop-agent",
            "dry_run": False,
        },
    )
"""

import json

SNAPSHOT_SCHEMA = {
    "type": "object",
    "required": ["angle", "signals", "suspect_files"],
    "properties": {
        "angle": {"type": "string"},
        "signals": {"type": "array", "items": {"type": "string"}},
        "suspect_files": {"type": "array", "items": {"type": "string"}},
    },
}

ROOT_CAUSE_SCHEMA = {
    "type": "object",
    "required": ["root_cause", "recommended_owner_pod", "repro_command_or_test", "fix_constraints"],
    "properties": {
        "root_cause": {"type": "string"},
        "recommended_owner_pod": {"type": "string"},
        "repro_command_or_test": {"type": "string"},
        "fix_constraints": {"type": "array", "items": {"type": "string"}},
    },
}

REMEDIATION_SCHEMA = {
    "type": "object",
    "required": ["pod", "files_modified", "build_passed", "repro_now_passes", "candidate_lessons"],
    "properties": {
        "pod": {"type": "string"},
        "files_modified": {"type": "array", "items": {"type": "string"}},
        "build_passed": {"type": "boolean"},
        "repro_now_passes": {"type": "boolean"},
        "candidate_lessons": {"type": "array", "items": {"type": "string"}},
    },
}

VERIFY_SCHEMA = {
    "type": "object",
    "required": ["pod", "passed", "details"],
    "properties": {
        "pod": {"type": "string"},
        "passed": {"type": "boolean"},
        "details": {"type": "string"},
    },
}


def infer_owner_pod(symptom_text: str) -> str:
    lower = symptom_text.lower()
    if any(k in lower for k in ["winforms", "form", "designer", "wpf", "xaml", "gdi", "dpi", "ui freeze"]):
        return "winforms-desktop-agent"
    if any(k in lower for k in [".vb", "vb.net", "option strict", "withevents", "com interop", "excel"]):
        return "vbnet-csharp-modernizer"
    if any(k in lower for k in ["ef core", "dbcontext", "dapper", "sql", "deadlock victim", "migration"]):
        return "data-persistence-agent"
    if any(k in lower for k in ["razor", "blazor", "cshtml", "css", "hydration"]):
        return "web-frontend-agent"
    if any(k in lower for k in ["500.30", "iis", "docker", "clickonce", "msbuild", "publish"]):
        return "devops-release-agent"
    return "backend-dotnet-agent"


async def run_debug_pipeline(wf_args: dict) -> dict:
    symptom = wf_args.get("symptom", "Investigate runtime exception or hang in .NET solution")
    target_project = wf_args.get("target_project", ".")
    explicit_owner = wf_args.get("owner_pod", "")
    dry_run = bool(wf_args.get("dry_run", False))

    inferred_owner = explicit_owner or infer_owner_pod(symptom)

    phase("Step 1: Parallel Diagnostic Evidence Collection")
    log(f"Incident symptom: {symptom}")
    log(f"Target project: {target_project} | Initial owner pod candidate: {inferred_owner}")

    if dry_run:
        return {
            "mode": "dry_run",
            "symptom": symptom,
            "inferred_owner_pod": inferred_owner,
            "steps": [
                "Step 1: Parallel Diagnostic Evidence Collection",
                "Step 2: Root-Cause Hypothesis & Failing Repro",
                "Step 3: Surgical Owner-Pod Fix",
                "Step 4: Parallel Regression & Read-Only Security Gate",
            ],
        }

    recon_angles = [
        ("runtime-and-config", "Inspect TFMs, config files, binding redirects, DI lifetimes, and startup logs."),
        ("code-hotspots", "Inspect recent git diff, async/await chains, SynchronizationContext usage, and resource disposal."),
    ]

    snapshots = await parallel(
        recon_angles,
        lambda item: agent(
            prompt=(
                "You are acting as a read-only diagnostic scout for debugger-diagnostics-agent.\n"
                f"Target: '{target_project}'. Symptom: '{symptom}'.\n"
                f"Focus angle ({item[0]}): {item[1]}\n"
                "Do NOT edit any files. Return concrete signals and suspect file paths."
            ),
            schema=SNAPSHOT_SCHEMA,
            role=f"Diag Scout: {item[0]}",
            workspace="inherit",
        ),
    )

    phase("Step 2: Root-Cause Hypothesis & Failing Repro")
    diagnosis = await agent(
        prompt=(
            "You are acting as the debugger-diagnostics-agent specialist.\n"
            "1. Read .skills/debugger-diagnostics-agent/SKILL.md and .skills/debugger-diagnostics-agent/memory/distilled-rules.md.\n"
            f"2. Review scout snapshots: {json.dumps(snapshots)}\n"
            f"3. Diagnose the exact root cause of: '{symptom}'.\n"
            "4. Record your hypothesis matrix in .skills/debugger-diagnostics-agent/scratch/ and create a minimal "
            "reproduction test or deterministic verification command before any production fix is applied."
        ),
        schema=ROOT_CAUSE_SCHEMA,
        role="debugger-diagnostics-agent: Root Cause & Repro",
        workspace="inherit",
    )

    owner_pod = explicit_owner or diagnosis["recommended_owner_pod"] or inferred_owner
    log(f"Proven root cause: {diagnosis['root_cause']} -> Routing fix to {owner_pod}")

    phase("Step 3: Surgical Owner-Pod Fix")
    remediation_steps = await pipeline(
        [owner_pod],
        lambda pod: agent(
            prompt=(
                f"You are acting as the {pod} specialist.\n"
                f"1. Read .skills/{pod}/SKILL.md and .skills/{pod}/memory/distilled-rules.md.\n"
                f"2. Apply a surgical fix for proven root cause: {diagnosis['root_cause']}\n"
                f"3. Respect constraints: {diagnosis['fix_constraints']} (never use Application.DoEvents, sync-over-async .Result, or empty catch blocks).\n"
                f"4. Confirm compilation and verify reproduction check: {diagnosis['repro_command_or_test']}."
            ),
            schema=REMEDIATION_SCHEMA,
            role=f"{pod}: Surgical Fix",
            workspace="inherit",
        ),
    )
    fix_report = remediation_steps[0]

    phase("Step 4: Parallel Regression & Read-Only Security Gate")
    verifiers = [
        ("qa-testing-agent", f"Run regression suite and confirm '{diagnosis['repro_command_or_test']}' passes cleanly."),
        ("security-auditor-agent", "STRICT READ-ONLY: Verify the bug fix introduced zero security regressions, hardcoded secrets, or auth bypasses."),
    ]

    gate_reports = await parallel(
        verifiers,
        lambda v: agent(
            prompt=(
                f"You are acting as the {v[0]} specialist.\n"
                f"Read .skills/{v[0]}/SKILL.md and .skills/{v[0]}/memory/distilled-rules.md.\n"
                f"{v[1]}"
            ),
            schema=VERIFY_SCHEMA,
            role=f"{v[0]}: Post-Fix Gate",
            workspace="inherit",
        ),
    )

    summary = {
        "symptom": symptom,
        "diagnosis": diagnosis,
        "fix": fix_report,
        "verification": gate_reports,
        "resolved": all(g["passed"] for g in gate_reports) and fix_report["repro_now_passes"],
    }
    print(json.dumps(summary, indent=2))
    return summary


_workflow_output = await run_debug_pipeline(args if "args" in globals() else {})
