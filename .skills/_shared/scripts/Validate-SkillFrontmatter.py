#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright 2026 Jerome (printJerome05) and DotNetCrew Contributors
"""
DotNetCrew SKILL.md Frontmatter Validator.

Validates one skill pod directory or every pod under a --skills-root directory:
  - SKILL.md exists and begins with valid YAML frontmatter (LF or CRLF)
  - Only allowed frontmatter keys are present
  - Required 'name' is kebab-case (<= 64 chars) and matches the directory name
  - Required 'description' is a non-empty string (<= 1024 chars) without '<' or '>'
  - Optional 'compatibility' is a string (<= 500 chars)

Usage:
  python .skills/_shared/scripts/Validate-SkillFrontmatter.py --skills-root .skills
  python .skills/_shared/scripts/Validate-SkillFrontmatter.py .skills/winforms-desktop-agent
"""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path
from typing import Any

import yaml

ALLOWED_KEYS = {
    "name",
    "description",
    "license",
    "allowed-tools",
    "metadata",
    "compatibility",
}
SKIP_DIRS = {"_shared"}
KEBAB_RE = re.compile(r"^[a-z0-9-]+$")
FRONTMATTER_RE = re.compile(r"^---\r?\n(.*?)\r?\n---(?:\r?\n|$)", re.DOTALL)


def validate_pod(pod_dir: Path) -> tuple[bool, list[str]]:
    errors: list[str] = []
    skill_md = pod_dir / "SKILL.md"
    if not skill_md.is_file():
        return False, [f"{pod_dir.name}: SKILL.md not found"]

    text = skill_md.read_text(encoding="utf-8")
    match = FRONTMATTER_RE.match(text)
    if not match:
        return False, [f"{pod_dir.name}: Missing or malformed YAML frontmatter block"]

    try:
        data: Any = yaml.safe_load(match.group(1))
    except yaml.YAMLError as exc:
        return False, [f"{pod_dir.name}: Invalid YAML in frontmatter: {exc}"]

    if not isinstance(data, dict):
        return False, [f"{pod_dir.name}: Frontmatter must parse to a YAML mapping"]

    unexpected = sorted(set(data.keys()) - ALLOWED_KEYS)
    if unexpected:
        errors.append(
            f"{pod_dir.name}: Unexpected frontmatter key(s): {', '.join(unexpected)}"
        )

    name = data.get("name")
    if not isinstance(name, str) or not name.strip():
        errors.append(f"{pod_dir.name}: Missing or non-string 'name'")
    else:
        clean_name = name.strip()
        if not KEBAB_RE.match(clean_name) or clean_name.startswith("-") or clean_name.endswith("-") or "--" in clean_name:
            errors.append(f"{pod_dir.name}: 'name' ({clean_name!r}) must be valid kebab-case")
        if len(clean_name) > 64:
            errors.append(f"{pod_dir.name}: 'name' exceeds 64 characters ({len(clean_name)})")
        if clean_name != pod_dir.name:
            errors.append(
                f"{pod_dir.name}: 'name' ({clean_name!r}) does not match folder name ({pod_dir.name!r})"
            )

    description = data.get("description")
    if not isinstance(description, str) or not description.strip():
        errors.append(f"{pod_dir.name}: Missing or empty 'description'")
    else:
        clean_desc = description.strip()
        if "<" in clean_desc or ">" in clean_desc:
            errors.append(f"{pod_dir.name}: 'description' must not contain '<' or '>'")
        if len(clean_desc) > 1024:
            errors.append(
                f"{pod_dir.name}: 'description' exceeds 1024 characters ({len(clean_desc)})"
            )

    compatibility = data.get("compatibility")
    if compatibility is not None:
        if not isinstance(compatibility, str):
            errors.append(f"{pod_dir.name}: 'compatibility' must be a string")
        elif len(compatibility) > 500:
            errors.append(
                f"{pod_dir.name}: 'compatibility' exceeds 500 characters ({len(compatibility)})"
            )

    return len(errors) == 0, errors


def main() -> int:
    parser = argparse.ArgumentParser(description="Validate DotNetCrew SKILL.md frontmatter.")
    parser.add_argument("target", nargs="?", help="Single skill pod directory to validate.")
    parser.add_argument("--skills-root", help="Validate all skill pods under this directory.")
    parser.add_argument("--json", action="store_true", help="Emit JSON summary.")
    args = parser.parse_args()

    if not args.target and not args.skills_root:
        parser.error("Provide either a single pod path or --skills-root <dir>.")

    pod_dirs: list[Path] = []
    if args.skills_root:
        root = Path(args.skills_root)
        if not root.is_dir():
            print(f"ERROR: skills root not found: {root}", file=sys.stderr)
            return 2
        pod_dirs = sorted(
            d for d in root.iterdir()
            if d.is_dir() and d.name not in SKIP_DIRS and not d.name.startswith(".")
        )
    else:
        pod_dirs = [Path(args.target)]

    results = []
    all_ok = True
    for pod in pod_dirs:
        ok, errs = validate_pod(pod)
        if not ok:
            all_ok = False
        results.append({"pod": pod.name, "valid": ok, "errors": errs})

    if args.json:
        print(json.dumps({"passed": all_ok, "pods_checked": len(results), "results": results}, indent=2))
    else:
        for item in results:
            if item["valid"]:
                print(f"[PASS] {item['pod']}")
            else:
                for err in item["errors"]:
                    print(f"[FAIL] {err}", file=sys.stderr)

    return 0 if all_ok else 1


if __name__ == "__main__":
    raise SystemExit(main())
