#!/usr/bin/env python3
"""Writes <output-dir>/gs-index.html: one landing page linking every *-gs-vs-ss.html
comparison page (with the fixtures on its tabs) and the acceptance run's
gs-parallel-run.html when it is present. Reads the pages that exist, so a new family or
fixture is listed without editing this script.

usage: make_index.py <output-dir>
"""
import html, re, sys
from pathlib import Path

# Hand-written "why they differ" bullets, shown under a page's entry. One per difference type.
SUMMARIES = {
    "f5l-gs-vs-ss.html": (
        "f5l-nz-nats-2024 was scored under the NZ E-RES 2M rules (NZ.7.9), while the Soarscore seed "
        "follows the FAI F5L rulebook; parity against a class definition mirroring GliderScore is exact.",
        [("Flight time", "NZ E-RES gives 1 point per second up to 300 s (NZ.7.9(f)(ii)), while the seed gives "
          "2 points per second up to 390 s (F5L 5.5.12.11.1)."),
         ("Landing", "The same tape reading earns 0–50 points under NZ E-RES (NZ.7.9(h)(ii)) but 0–100 in the "
          "seed (F5L 5.5.12.11.2), so a 98 scores 50 against 98."),
         ("Overrun", "Four flights of 301–304 s lose a point per second over 300 s under NZ E-RES, but the "
          "seed keeps rewarding them because they are under its 390 s limit."),
         ("Raw scores", "As a result, all 76 flown scores differ, by 128 to 362 points each."),
         ("Normalised scores", "60 of 90 differ because the changed raw ratios (plus GliderScore's rounding "
          "to whole numbers) shift each group's 1000-point scaling, including a new group winner in two groups."),
         ("Final placings", "Six of 15 pilots move, the biggest changes being pilot 83 from 5th to 3rd and "
          "pilot 102 from 8th to 6th."),
         ("Drop-worst round", "This is not a source of difference, as both systems drop the same round for "
          "every pilot.")]),
}


def summary(name):
    if name not in SUMMARIES:
        return ""
    lead, bullets = SUMMARIES[name]
    rows = "".join(f"<li><b>{html.escape(k)}:</b> {html.escape(v)}</li>" for k, v in bullets)
    return f'<span>{html.escape(lead)}</span><ul class="why">{rows}</ul>'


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
    f'<span>{" · ".join(fixtures) if fixtures else "no fixture tabs"}</span>{summary(name)}</li>'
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
ul.why{{list-style:disc;padding-left:1.2rem;margin:.3rem 0;font-size:.9rem}} ul.why li{{padding:.15rem 0;border:0}}
@media(prefers-color-scheme:dark){{body{{background:#161616;color:#e8e8e8}}li{{border-color:#333}}a{{color:#6db3ff}}span{{color:#aaa}}}}
</style></head><body>
<h1>GliderScore (GS) vs Soarscore (SS): parallel runs</h1>
<p>Side-by-side pages, one per competition family, derived from the fixture oracles and committed ledgers.</p>
<ul>{items}</ul>{extra}</body></html>""", encoding="utf-8")
print("wrote", out / "gs-index.html")
