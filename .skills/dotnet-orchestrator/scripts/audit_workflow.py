#!/usr/bin/env python3
"""
Antigravity dynamic workflow: Parallel read-only .NET architectural, polyglot, data, UI, security & release audit.

Invoke from @orchestrator.md or dotnet-orchestrator via:
    run_workflow(
        ScriptPath="c:/Users/Jerome/Documents/C# Agents/.skills/dotnet-orchestrator/scripts/audit_workflow.py",
        Description="Run comprehensive read-only multi-pod .NET solution audit",
        Args={
            "target_path": ".",
            "focus": "pre-release and legacy modernization readiness",
            "tracks": [
                "security-auditor-agent",
                "vbnet-csharp-modernizer",
                "data-persistence-agent",
                "winforms-desktop-agent",
                "devops-release-agent",
            ],
            "dry_run": False,
        },
    )
"""

import json

RECON_SCHEMA = {
    "type": "object",
    "required": ["project_count", "languages", "tfms", "recommended_tracks"],
    "properties": {
        "project_count": {"type": "integer"},
        "languages": {"type": "array", "items": {"type": "string"}},
        "tfms": {"type": "array", "items": {"type": "string"}},
        "recommended_tracks": {"type": "array", "items": {"type": "string"}},
    },
}

TRACK_FINDINGS_SCHEMA = {
    "type": "object",
    "required": ["pod", "findings"],
    "properties": {
        "pod": {"type": "string"},
        "findings": {
            "type": "array",
            "items": {
                "type": "object",
                "required": ["severity", "file", "title", "remediation"],
                "properties": {
                    "severity": {"type": "string", "enum": ["CRITICAL", "HIGH", "MEDIUM", "LOW"]},
                    "file": {"type": "string"},
                    "title": {"type": "string"},
                    "remediation": {"type": "string"},
                },
            },
        },
    },
}

ROADMAP_SCHEMA = {
    "type": "object",
    "required": ["release_ready", "executive_summary", "prioritized_waves"],
    "properties": {
        "release_ready": {"type": "boolean"},
        "executive_summary": {"type": "string"},
        "prioritized_waves": {
            "type": "array",
            "items": {"type": "string"},
        },
    },
}

DEFAULT_AUDIT_TRACKS = [
    "security-auditor-agent",
    "vbnet-csharp-modernizer",
    "data-persistence-agent",
    "winforms-desktop-agent",
    "devops-release-agent",
]


async def run_audit_pipeline(wf_args: dict) -> dict:
    target_path = wf_args.get("target_path", ".")
    focus = wf_args.get("focus", "comprehensive architecture, security, and modernization audit")
    tracks = wf_args.get("tracks") or DEFAULT_AUDIT_TRACKS
    dry_run = bool(wf_args.get("dry_run", False))

    phase("Phase 1: Deterministic Solution Reconnaissance")
    log(f"Auditing '{target_path}' | Focus: {focus}")
    log(f"Configured specialist audit tracks: {tracks}")

    if dry_run:
        return {
            "mode": "dry_run",
            "target_path": target_path,
            "focus": focus,
            "tracks": tracks,
        }

    recon = await agent(
        prompt=(
            "You are acting as the dotnet-orchestrator specialist in strictly read-only reconnaissance mode.\n"
            f"Run .skills/_shared/scripts/Inspect-DotNetSolution.ps1 against '{target_path}' and summarize "
            "detected project count, languages (C#/VB.NET), TFMs, and active audit tracks."
        ),
        schema=RECON_SCHEMA,
        role="dotnet-orchestrator: Solution Fingerprint",
        workspace="inherit",
    )
    log(f"Detected {recon['project_count']} project(s) across {recon['languages']} ({recon['tfms']})")

    phase("Phase 2: Parallel Read-Only Specialist Audits")
    track_reports = await parallel(
        tracks,
        lambda pod_name: agent(
            prompt=(
                f"You are acting as the {pod_name} specialist in STRICT READ-ONLY AUDIT MODE.\n"
                f"1. Read .skills/{pod_name}/SKILL.md and .skills/{pod_name}/memory/distilled-rules.md.\n"
                f"2. Run any non-mutating scanner script in .skills/{pod_name}/scripts/ against '{target_path}' if applicable.\n"
                f"3. Audit '{target_path}' with focus: {focus}. Do NOT modify any repository source or project files "
                "(write temporary notes only in your own scratch/ folder if needed).\n"
                "4. Return structured findings with exact file paths, severity, and concrete remediation steps."
            ),
            schema=TRACK_FINDINGS_SCHEMA,
            role=f"{pod_name}: Read-Only Audit",
            workspace="inherit",
        ),
    )

    for report in track_reports:
        log(f"Audit track [{report['pod']}] surfaced {len(report['findings'])} finding(s)")

    phase("Phase 3: Prioritized Remediation & Strangler Roadmap")
    synthesis_list = await pipeline(
        ["dotnet-orchestrator"],
        lambda pod_name: agent(
            prompt=(
                "You are acting as the dotnet-orchestrator Chief Architect.\n"
                "1. Read .skills/dotnet-orchestrator/references/architecture-decision-matrix.md.\n"
                f"2. Synthesize these specialist audit reports: {json.dumps(track_reports)}\n"
                "3. Deduplicate overlapping findings, determine whether the solution is safe to release (zero CRITICAL/HIGH blockers), "
                "and produce a sequenced Wave 1 -> Wave N remediation roadmap."
            ),
            schema=ROADMAP_SCHEMA,
            role=f"{pod_name}: Roadmap Synthesis",
            workspace="inherit",
        ),
    )
    roadmap = synthesis_list[0]
    log(f"Release ready: {roadmap['release_ready']} | {roadmap['executive_summary']}")

    output = {
        "target_path": target_path,
        "recon": recon,
        "track_reports": track_reports,
        "roadmap": roadmap,
    }
    print(json.dumps(output, indent=2))
    return output


_workflow_output = await run_audit_pipeline(args if "args" in globals() else {})
