#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright 2026 Jerome (printJerome05) and DotNetCrew Contributors
"""
Builds a stakeholder-ready Architecture Presentation from system-map.json:
  1. presentation.html       - Zero-dependency interactive HTML slide deck (keyboard nav + Print-to-PDF)
  2. architecture-deck.pptx  - Native 16:9 PowerPoint presentation (when python-pptx is installed)

Usage:
  python Build-ArchitectureDeck.py --map system-map.json --out-dir ./out --title "MyERP System Architecture"
"""

from __future__ import annotations

import argparse
import html
import json
import sys
from pathlib import Path
from typing import Any


def build_slides_model(data: dict[str, Any], title: str) -> list[dict[str, Any]]:
    metrics = data.get("metrics", {})
    projects = data.get("projects", [])
    endpoints = data.get("endpoints", [])
    screens = data.get("uiScreens", [])
    db_contexts = data.get("dbContexts", [])
    entities = data.get("entities", [])
    workers = data.get("workers", [])
    config_keys = data.get("configKeys", [])

    langs = sorted({p.get("language", "Unknown") for p in projects})
    tfms = sorted({t for p in projects for t in p.get("targetFrameworks", [])})

    slides: list[dict[str, Any]] = [
        {
            "kind": "cover",
            "title": title,
            "subtitle": f"System Architecture & Technical Overview — {data.get('systemName', 'DotNet Solution')}",
            "meta": f"Extracted {data.get('extractedAt', '')} | Languages: {', '.join(langs) or 'N/A'} | TFMs: {', '.join(tfms) or 'N/A'}",
        },
        {
            "kind": "metrics",
            "title": "Executive System Snapshot",
            "subtitle": "Deterministic inventory extracted directly from source code",
            "cards": [
                ("Projects", str(metrics.get("projectCount", len(projects)))),
                ("API Endpoints", str(metrics.get("endpointCount", len(endpoints)))),
                ("UI Screens", str(metrics.get("uiScreenCount", len(screens)))),
                ("Data Entities", str(metrics.get("entityCount", len(entities)))),
                ("Workers / Hubs", str(metrics.get("workerCount", len(workers)))),
                ("SQL Scripts", str(metrics.get("sqlFileCount", 0))),
            ],
            "bullets": [
                f"Solutions discovered: {', '.join(data.get('solutions', [])) or 'Project-level layout'}",
                f"Languages & Runtimes: {', '.join(langs) or 'N/A'} across {', '.join(tfms) or 'N/A'}",
                f"Configuration keys mapped: {len(config_keys)} (key names only; zero secret values exported)",
            ],
        },
        {
            "kind": "list",
            "title": "Solution Projects & Dependency Topology",
            "subtitle": "Project classification, target frameworks, and internal references",
            "bullets": [
                f"{p['name']} ({p['language']} / {p['kind']} / {', '.join(p.get('targetFrameworks', [])) or 'N/A'}) -> Refs: {', '.join(p.get('projectReferences', [])) or 'None'}"
                for p in projects[:8]
            ]
            or ["No .csproj or .vbproj files detected in target path."],
        },
        {
            "kind": "list",
            "title": "API Surface & Background Services",
            "subtitle": f"{len(endpoints)} HTTP route(s) and {len(workers)} worker/hub component(s)",
            "bullets": (
                [f"[{e['verb']}] {e['route']} ({e['style']}) — {e['path']}" for e in endpoints[:7]]
                + [f"[{w['kind']}] {w['name']} — {w['path']}" for w in workers[:3]]
            )
            or ["No HTTP controllers, Minimal API routes, or background workers detected."],
        },
        {
            "kind": "list",
            "title": "Desktop & Web User Interface Surface",
            "subtitle": f"{len(screens)} WinForms, WPF, Razor, and Blazor view(s)",
            "bullets": [
                f"{s['name']} ({s['kind']}) — {s['path']}" for s in screens[:8]
            ]
            or ["Headless / library solution (no desktop or web UI views detected)."],
        },
        {
            "kind": "list",
            "title": "Data Persistence & Configuration Boundary",
            "subtitle": f"{len(db_contexts)} DbContext(s), {len(entities)} entity type(s), {len(config_keys)} config key(s)",
            "bullets": (
                [f"DbContext {c['name']}: {', '.join(c.get('entities', [])[:8]) or 'No DbSets'}" for c in db_contexts[:5]]
                + ([f"Config Keys: {', '.join(config_keys[:8])}"] if config_keys else [])
            )
            or ["No EF Core DbContext or configuration keys detected."],
        },
    ]
    return slides


def write_html_deck(slides: list[dict[str, Any]], out_path: Path, title: str) -> None:
    sections = []
    total = len(slides)
    for idx, s in enumerate(slides, start=1):
        esc_title = html.escape(s["title"])
        esc_sub = html.escape(s.get("subtitle", ""))
        body = ""
        if s["kind"] == "cover":
            body = f"""
            <div class="cover-wrap">
              <span class="pill">DotNetCrew Architecture Dossier</span>
              <h1>{esc_title}</h1>
              <p class="subtitle">{esc_sub}</p>
              <p class="meta">{html.escape(s.get('meta', ''))}</p>
            </div>
            """
        elif s["kind"] == "metrics":
            cards_html = "".join(
                f'<div class="card"><div class="card-val">{html.escape(v)}</div><div class="card-lbl">{html.escape(k)}</div></div>'
                for k, v in s["cards"]
            )
            bullets_html = "".join(f"<li>{html.escape(b)}</li>" for b in s["bullets"])
            body = f"""
            <h2>{esc_title}</h2>
            <p class="subtitle">{esc_sub}</p>
            <div class="grid">{cards_html}</div>
            <ul>{bullets_html}</ul>
            """
        else:
            bullets_html = "".join(f"<li>{html.escape(b)}</li>" for b in s.get("bullets", []))
            body = f"""
            <h2>{esc_title}</h2>
            <p class="subtitle">{esc_sub}</p>
            <ul>{bullets_html}</ul>
            """
        active = " active" if idx == 1 else ""
        sections.append(
            f'<section class="slide{active}" data-index="{idx}">{body}<footer><span>{html.escape(title)}</span><span>{idx} / {total}</span></footer></section>'
        )

    doc = f"""<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width, initial-scale=1.0" />
<title>{html.escape(title)}</title>
<style>
  :root {{ --bg: #0f172a; --panel: #1e293b; --accent: #38bdf8; --text: #f8fafc; --muted: #94a3b8; }}
  * {{ box-sizing: border-box; }}
  body {{ margin: 0; font-family: "Segoe UI", system-ui, sans-serif; background: var(--bg); color: var(--text); }}
  .deck {{ width: 100vw; height: 100vh; display: flex; align-items: center; justify-content: center; padding: 24px; }}
  .slide {{ display: none; width: min(1120px, 96vw); height: min(630px, 90vh); background: var(--panel); border-radius: 16px; padding: 48px 56px; position: relative; box-shadow: 0 24px 64px rgba(0,0,0,0.45); border: 1px solid rgba(148,163,184,0.18); flex-direction: column; }}
  .slide.active {{ display: flex; }}
  .cover-wrap {{ margin: auto 0; }}
  .pill {{ display: inline-block; padding: 6px 14px; border-radius: 999px; background: rgba(56,189,248,0.15); color: var(--accent); font-size: 13px; font-weight: 600; letter-spacing: 0.04em; text-transform: uppercase; }}
  h1 {{ font-size: 44px; margin: 18px 0 12px; line-height: 1.15; }}
  h2 {{ font-size: 30px; margin: 0 0 6px; color: var(--accent); }}
  .subtitle {{ color: var(--muted); font-size: 17px; margin: 0 0 24px; }}
  .meta {{ color: var(--muted); font-size: 14px; margin-top: 28px; }}
  .grid {{ display: grid; grid-template-columns: repeat(3, 1fr); gap: 16px; margin-bottom: 24px; }}
  .card {{ background: rgba(15,23,42,0.7); border: 1px solid rgba(56,189,248,0.25); border-radius: 12px; padding: 18px 20px; }}
  .card-val {{ font-size: 32px; font-weight: 700; color: var(--accent); }}
  .card-lbl {{ font-size: 13px; color: var(--muted); text-transform: uppercase; letter-spacing: 0.05em; margin-top: 4px; }}
  ul {{ margin: 0; padding-left: 22px; line-height: 1.65; font-size: 16px; }}
  li {{ margin-bottom: 8px; }}
  footer {{ margin-top: auto; display: flex; justify-content: space-between; font-size: 13px; color: var(--muted); border-top: 1px solid rgba(148,163,184,0.15); padding-top: 12px; }}
  .nav {{ position: fixed; bottom: 16px; right: 24px; display: flex; gap: 8px; }}
  .nav button {{ background: var(--panel); color: var(--text); border: 1px solid rgba(148,163,184,0.3); border-radius: 8px; padding: 8px 14px; cursor: pointer; font-size: 14px; }}
  @media print {{
    body {{ background: #fff; color: #0f172a; }}
    .deck {{ display: block; height: auto; padding: 0; }}
    .slide {{ display: flex !important; width: 100%; height: 95vh; page-break-after: always; box-shadow: none; background: #fff; color: #0f172a; border: 1px solid #cbd5e1; }}
    .nav {{ display: none; }}
  }}
</style>
</head>
<body>
  <main class="deck">
    {''.join(sections)}
  </main>
  <div class="nav">
    <button onclick="step(-1)">Prev</button>
    <button onclick="step(1)">Next</button>
  </div>
  <script>
    const slides = Array.from(document.querySelectorAll('.slide'));
    let cur = 0;
    function show(i) {{
      cur = Math.max(0, Math.min(slides.length - 1, i));
      slides.forEach((el, idx) => el.classList.toggle('active', idx === cur));
    }}
    function step(d) {{ show(cur + d); }}
    document.addEventListener('keydown', e => {{
      if (e.key === 'ArrowRight' || e.key === ' ') step(1);
      if (e.key === 'ArrowLeft') step(-1);
    }});
  </script>
</body>
</html>
"""
    out_path.write_text(doc, encoding="utf-8")


def write_pptx_deck(slides: list[dict[str, Any]], out_path: Path) -> bool:
    try:
        from pptx import Presentation
        from pptx.dml.color import RGBColor
        from pptx.util import Inches, Pt
    except ImportError:
        return False

    prs = Presentation()
    prs.slide_width = Inches(13.333)
    prs.slide_height = Inches(7.5)
    blank_layout = prs.slide_layouts[6]

    bg_dark = RGBColor(15, 23, 42)
    accent = RGBColor(56, 189, 248)
    text_light = RGBColor(248, 250, 252)
    text_muted = RGBColor(148, 163, 184)
    card_bg = RGBColor(30, 41, 59)

    for s in slides:
        slide = prs.slides.add_slide(blank_layout)
        bg = slide.background.fill
        bg.solid()
        bg.fore_color.rgb = bg_dark

        if s["kind"] == "cover":
            tb = slide.shapes.add_textbox(Inches(0.9), Inches(2.0), Inches(11.5), Inches(3.2))
            tf = tb.text_frame
            tf.word_wrap = True
            p = tf.paragraphs[0]
            p.text = s["title"]
            p.font.size = Pt(40)
            p.font.bold = True
            p.font.color.rgb = text_light

            p2 = tf.add_paragraph()
            p2.text = s.get("subtitle", "")
            p2.font.size = Pt(20)
            p2.font.color.rgb = accent
            p2.space_before = Pt(14)

            p3 = tf.add_paragraph()
            p3.text = s.get("meta", "")
            p3.font.size = Pt(13)
            p3.font.color.rgb = text_muted
            p3.space_before = Pt(24)
            continue

        # Header
        htb = slide.shapes.add_textbox(Inches(0.75), Inches(0.45), Inches(11.8), Inches(1.1))
        htf = htb.text_frame
        htf.word_wrap = True
        hp = htf.paragraphs[0]
        hp.text = s["title"]
        hp.font.size = Pt(28)
        hp.font.bold = True
        hp.font.color.rgb = accent
        hp2 = htf.add_paragraph()
        hp2.text = s.get("subtitle", "")
        hp2.font.size = Pt(14)
        hp2.font.color.rgb = text_muted

        top_y = 1.75
        if s["kind"] == "metrics":
            cards = s.get("cards", [])
            for idx, (lbl, val) in enumerate(cards[:6]):
                col = idx % 3
                row = idx // 3
                left = Inches(0.75 + col * 4.0)
                top = Inches(1.75 + row * 1.45)
                shape = slide.shapes.add_shape(1, left, top, Inches(3.7), Inches(1.2))
                shape.fill.solid()
                shape.fill.fore_color.rgb = card_bg
                shape.line.color.rgb = accent
                ctf = shape.text_frame
                ctf.word_wrap = True
                cp = ctf.paragraphs[0]
                cp.text = val
                cp.font.size = Pt(26)
                cp.font.bold = True
                cp.font.color.rgb = accent
                cp2 = ctf.add_paragraph()
                cp2.text = lbl
                cp2.font.size = Pt(12)
                cp2.font.color.rgb = text_muted
            top_y = 4.85

        btb = slide.shapes.add_textbox(Inches(0.75), Inches(top_y), Inches(11.8), Inches(7.0 - top_y))
        btf = btb.text_frame
        btf.word_wrap = True
        for i, bullet in enumerate(s.get("bullets", [])[:8]):
            bp = btf.paragraphs[0] if i == 0 else btf.add_paragraph()
            bp.text = f"• {bullet}"
            bp.font.size = Pt(15)
            bp.font.color.rgb = text_light
            bp.space_after = Pt(8)

    prs.save(str(out_path))
    return True


def main() -> int:
    parser = argparse.ArgumentParser(description="Build HTML and PPTX architecture decks from system-map.json.")
    parser.add_argument("--map", required=True, help="Path to system-map.json generated by Extract-DotNetSystemMap.ps1")
    parser.add_argument("--out-dir", required=True, help="Output directory for presentation artifacts")
    parser.add_argument("--title", default="", help="Custom deck title")
    args = parser.parse_args()

    map_path = Path(args.map)
    if not map_path.is_file():
        print(f"ERROR: system map not found: {map_path}", file=sys.stderr)
        return 2

    data = json.loads(map_path.read_text(encoding="utf-8-sig"))
    title = args.title.strip() or f"{data.get('systemName', 'DotNet')} System Architecture"
    out_dir = Path(args.out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)

    slides = build_slides_model(data, title)
    html_out = out_dir / "presentation.html"
    write_html_deck(slides, html_out, title)

    pptx_out = out_dir / "architecture-deck.pptx"
    pptx_ok = write_pptx_deck(slides, pptx_out)

    result = {
        "passed": True,
        "slideCount": len(slides),
        "htmlDeck": str(html_out),
        "pptxDeck": str(pptx_out) if pptx_ok else None,
        "pptxGenerated": pptx_ok,
        "note": "" if pptx_ok else "Install python-pptx (`python -m pip install python-pptx`) to emit native .pptx alongside presentation.html.",
    }
    print(json.dumps(result, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
