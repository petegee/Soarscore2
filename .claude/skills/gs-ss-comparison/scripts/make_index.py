#!/usr/bin/env python3
"""Writes <output-dir>/gs-index.html: one landing page linking every *-gs-vs-ss.html
comparison page (with the fixtures on its tabs) and the acceptance run's
gs-parallel-run.html when it is present. Reads the pages that exist, so a new family or
fixture is listed without editing this script.

usage: make_index.py <output-dir>
"""
import html, re, sys
from pathlib import Path

out = Path(sys.argv[1])
pages = []
for path in sorted(out.glob("*-gs-vs-ss.html")):
    text = path.read_text(encoding="utf-8")
    h1 = re.search(r"<h1>(.*?)</h1>", text, re.S)
    tabs = re.search(r'<div class="tabs">(.*?)</div>', text, re.S)
    fixtures = re.findall(r"<button[^>]*>(.*?)</button>", tabs.group(1), re.S) if tabs else []
    pages.append((path.name, h1.group(1) if h1 else path.stem, fixtures))

items = "".join(
    f'<li><a href="{html.escape(name)}">{title}</a>'
    f'<span>{" · ".join(fixtures) if fixtures else "no fixture tabs"}</span></li>'
    for name, title, fixtures in pages)
report = out / "gs-parallel-run.html"
extra = ('<h2>Test-run report</h2><ul><li><a href="gs-parallel-run.html">Parallel-run verdicts</a>'
         '<span>Per pair: coverage per grain, every difference with its triage status, stale or untriaged entries.</span></li></ul>'
         if report.exists() else "")
(out / "gs-index.html").write_text(f"""<!doctype html><html><head><meta charset=utf-8>
<meta name=viewport content="width=device-width,initial-scale=1"><title>GS vs SS parallel runs</title>
<style>
body{{font:15px/1.5 system-ui,sans-serif;max-width:46rem;margin:2rem auto;padding:0 1rem;color:#1a1a1a}}
h1{{font-size:1.4rem}} h2{{font-size:1.1rem;margin-top:2rem}} ul{{list-style:none;padding:0}}
li{{padding:.6rem 0;border-bottom:1px solid #ddd}} a{{font-weight:600;color:#0b5cad}}
span{{display:block;color:#555;font-size:.9rem}}
@media(prefers-color-scheme:dark){{body{{background:#161616;color:#e8e8e8}}li{{border-color:#333}}a{{color:#6db3ff}}span{{color:#aaa}}}}
</style></head><body>
<h1>GliderScore (GS) vs Soarscore (SS): parallel runs</h1>
<p>Side-by-side pages, one per competition family, derived from the fixture oracles and committed ledgers.</p>
<ul>{items}</ul>{extra}</body></html>""", encoding="utf-8")
print("wrote", out / "gs-index.html")
