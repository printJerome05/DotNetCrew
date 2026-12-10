#!/usr/bin/env python3
"""
Antigravity dynamic workflow: End-to-end multi-pod .NET feature slice delivery.

Invoke from @orchestrator.md or dotnet-orchestrator via:
    run_workflow(
        ScriptPath="c:/Users/Jerome/Documents/C# Agents/.skills/dotnet-orchestrator/scripts/feature_workflow.py",
        Description="Deliver multi-layer .NET feature slice with QA and Security gates",
        Args={
            "goal": "Add purchase order approval workflow across SQL, Web API, and WinForms",
            "solution_path": ".",
            "slices": ["backend", "winforms"],
            "include_vbnet": True,
            "dry_run": False,
        },
    )
"""

import json

CONTRACT_SCHEMA = {
    "type": "object",
    "required": ["solution_summary", "contracts_path", "persistence_tasks", "slice_briefs"],
    "properties": {
        "solution_summary": {"type": "string"},
        "contracts_path": {"type": "string"},
        "persistence_tasks": {
            "type": "array",
            "items": {"type": "string"},
        },
        "slice_briefs": {
            "type": "object",
            "additionalProperties": {"type": "string"},
        },
    },
}

SLICE_SCHEMA = {
    "type": "object",
    "required": ["pod", "status", "files_modified", "verification_command", "candidate_lessons"],
    "properties": {
        "pod": {"type": "string"},
        "status": {"type": "string", "enum": ["completed", "blocked"]},
        "files_modified": {"type": "array", "items": {"type": "string"}},
        "verification_command": {"type": "string"},
        "candidate_lessons": {"type": "array", "items": {"type": "string"}},
    },
}

GATE_SCHEMA = {
    "type": "object",
    "required": ["gate", "passed", "summary", "blocking_issues"],
    "properties": {
        "gate": {"type": "string"},
        "passed": {"type": "boolean"},
        "summary": {"type": "string"},
        "blocking_issues": {"type": "array", "items": {"type": "string"}},
    },
}

SLICE_TO_POD = {
    "backend": "backend-dotnet-agent",
    "api": "backend-dotnet-agent",
    "winforms": "winforms-desktop-agent",
    "desktop": "winforms-desktop-agent",
    "wpf": "winforms-desktop-agent",
    "web": "web-frontend-agent",
    "razor": "web-frontend-agent",
    "blazor": "web-frontend-agent",
}


async def run_feature_pipeline(wf_args: dict) -> dict:
    goal = wf_args.get("goal", "Deliver vertical .NET feature slice")
    solution_path = wf_args.get("solution_path", ".")
    requested_slices = wf_args.get("slices", ["backend"])
    include_vbnet = bool(wf_args.get("include_vbnet", False))
    dry_run = bool(wf_args.get("dry_run", False))

    phase("Wave 0: Reconnaissance & Contract Lock")
    log(f"Feature goal: {goal}")
    log(f"Target solution: {solution_path} | Slices: {requested_slices} | VB.NET co-load: {include_vbnet}")

    if dry_run:
        phase("Dry-Run Validation")
        mapped_pods = [SLICE_TO_POD.get(s.lower(), "backend-dotnet-agent") for s in requested_slices]
        log(f"Dry-run mapped pods: {mapped_pods}")
        return {
            "mode": "dry_run",
            "goal": goal,
            "waves": [
                "Wave 0: Reconnaissance & Contract Lock",
                "Wave 1: Data Persistence & Polyglot Seam",
                "Wave 2: Parallel Application & UI Delivery",
                "Wave 3: Adversarial QA & Read-Only Security Gate",
            ],
            "mapped_pods": mapped_pods,
        }

    contract_plan = await agent(
        prompt=(
            "You are acting as the dotnet-orchestrator specialist.\n"
            "1. Read .skills/dotnet-orchestrator/SKILL.md and .skills/dotnet-orchestrator/memory/distilled-rules.md.\n"
            f"2. Run .skills/_shared/scripts/Inspect-DotNetSolution.ps1 on '{solution_path}'.\n"
            f"3. For goal '{goal}', write .skills/_shared/blackboard/01-goal.md, 02-plan.md, and 03-contracts.md "
            "with exact SQL columns, CLSCompliant DTOs, HTTP ProblemDetails routes, and UI interfaces.\n"
            f"4. Produce slice briefs keyed by {requested_slices}."
        ),
        schema=CONTRACT_SCHEMA,
        role="dotnet-orchestrator: Contract Lock",
        workspace="inherit",
    )
    log(f"Locked contracts at: {contract_plan['contracts_path']}")

    phase("Wave 1: Data Persistence & Polyglot Seam")
    wave1_pods = ["data-persistence-agent"]
    if include_vbnet:
        wave1_pods.append("vbnet-csharp-modernizer")

    persistence_results = await pipeline(
        wave1_pods,
        lambda pod_name: agent(
            prompt=(
                f"You are acting as the {pod_name} specialist.\n"
                f"1. Read .skills/{pod_name}/SKILL.md and .skills/{pod_name}/memory/distilled-rules.md.\n"
                "2. Read .skills/_shared/blackboard/03-contracts.md.\n"
                "3. Keep all temporary SQL plans or translation drafts in your pod scratch/ folder.\n"
                f"4. Execute Wave 1 persistence/polyglot tasks for '{goal}': {contract_plan['persistence_tasks']}.\n"
                "5. Verify compilation before returning."
            ),
            schema=SLICE_SCHEMA,
            role=f"{pod_name}: Wave 1 Foundation",
            workspace="inherit",
        ),
    )
    for res in persistence_results:
        log(f"Wave 1 [{res['pod']}]: {res['status']} ({len(res['files_modified'])} files)")

    phase("Wave 2: Parallel Application & UI Slices")
    vb_note = (
        "Also co-load .skills/vbnet-csharp-modernizer/memory/distilled-rules.md and enforce Option Strict On."
        if include_vbnet
        else ""
    )

    slice_results = await parallel(
        requested_slices,
        lambda slice_key: agent(
            prompt=(
                f"You are acting as the {SLICE_TO_POD.get(slice_key.lower(), 'backend-dotnet-agent')} specialist.\n"
                f"1. Read .skills/{SLICE_TO_POD.get(slice_key.lower(), 'backend-dotnet-agent')}/SKILL.md and its memory/distilled-rules.md. {vb_note}\n"
                "2. Strictly implement the contracts in .skills/_shared/blackboard/03-contracts.md.\n"
                "3. Keep any mockups, prototypes, or scratch files inside your pod's scratch/ directory.\n"
                f"4. Slice assignment ('{slice_key}'): {contract_plan['slice_briefs'].get(slice_key, goal)}\n"
                "5. Run build and pod-specific safety scripts before returning."
            ),
            schema=SLICE_SCHEMA,
            role=f"{SLICE_TO_POD.get(slice_key.lower(), 'backend-dotnet-agent')}: {slice_key} slice",
            workspace="share",
        ),
    )
    for res in slice_results:
        log(f"Wave 2 [{res['pod']}]: {res['status']} ({len(res['files_modified'])} files)")

    phase("Wave 3: Adversarial QA & Read-Only Security Gate")
    gate_specs = [
        (
            "qa-testing-agent",
            "Write and execute unit/integration tests covering happy paths, validation errors, concurrency, and edge cases.",
        ),
        (
            "security-auditor-agent",
            "STRICT READ-ONLY MODE: Audit git diff and configs for OWASP Top 10, SQLi, XSS/CSRF, AuthZ, secrets, and CVEs. Never edit app code.",
        ),
    ]

    gate_results = await parallel(
        gate_specs,
        lambda spec: agent(
            prompt=(
                f"You are acting as the {spec[0]} specialist.\n"
                f"1. Read .skills/{spec[0]}/SKILL.md and .skills/{spec[0]}/memory/distilled-rules.md.\n"
                "2. Inspect .skills/_shared/blackboard/03-contracts.md and current repository changes.\n"
                f"3. {spec[1]}\n"
                "4. Record findings for .skills/_shared/blackboard/04-reviews.md."
            ),
            schema=GATE_SCHEMA,
            role=f"{spec[0]}: Verification Gate",
            workspace="inherit",
        ),
    )

    for gate in gate_results:
        log(f"Gate [{gate['gate']}]: passed={gate['passed']} | {gate['summary']}")

    summary = {
        "goal": goal,
        "contracts_path": contract_plan["contracts_path"],
        "wave1_persistence": persistence_results,
        "wave2_slices": slice_results,
        "wave3_gates": gate_results,
        "all_gates_passed": all(g["passed"] for g in gate_results),
    }
    print(json.dumps(summary, indent=2))
    return summary


_workflow_output = await run_feature_pipeline(args if "args" in globals() else {})
