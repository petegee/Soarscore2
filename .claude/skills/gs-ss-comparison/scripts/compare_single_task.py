#!/usr/bin/env python3
"""GS vs SS comparison pages for every single-task paired fixture the F3K and F3B scripts
do not cover (ALES, F3J, F5J, F5K and any family added later).

Same page as the F3K and F3B ones: one tab per fixture, GS column beside SS column, place /
total / penalty / dropped round / every round, a normalised-vs-raw toggle, equal / tiny /
material shading. Fixtures are discovered from tests/GliderscoreFixtures/*/parallel-run/*.json,
so a newly added pair appears without editing this file; one page per family, named
<family>-gs-vs-ss.html (family = the fixture slug up to its first '-').

GS = the fixture oracle (stored cells; totals, dropped rounds and places from
expected-result.json). SS = the GS cells with every raw/normalised cell in the committed
ledger replaced by its seed value (retired-pilot seats the harness adds included), the
seed's own drop rule (read from the seed JSON) applied, totals and places recomputed.

usage: compare_single_task.py <output-dir>
"""
import json, html, sys
from decimal import Decimal, ROUND_HALF_UP
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4] / "tests" / "GliderscoreFixtures"
SEEDS = Path(__file__).resolve().parents[4] / "tools" / "Soarscore.SeedData" / "json"
OUT = Path(sys.argv[1])
# Families with their own, richer script: skipped here.
OWN_SCRIPT_SEEDS = {"85e-nz-f3k-gliderscore", "20-f3b"}
TOL_NORM, TOL_RAW = Decimal("0.051"), Decimal("0.0101")
TITLES = {"eres": "NZ E-RES (Class R)"}
LABELS = {
    "eres-nz-nats-2024": "eRES NATs 2024",
    "eres-nz-soarchamps-2024": "eRES SoarChamps 2024",
    "eres-nz-nats-2025": "eRES NATs 2025 (NDC)",
    "eres-nz-soarchamps-2025": "eRES SoarChamps 2025",
    "eres-nz-nats-2026": "eRES NATs 2026 (NDC)",
}

# Plain-language bullets shown above a fixture's table; re-check them when its ledger changes.
SUMMARY = {
    "jerilderie-2010": [
        "Long flights: for flights of 600 seconds or more, GS reduces points past 600 but keeps the landing bonus, while SS caps flight points at 599 and gives no landing bonus.",
        "Raw scores: that rule accounts for all 227 raw score differences out of 882.",
        "Group winners: where it changes a group's best score, everyone else in the group is rescaled, causing 414 normalised differences.",
        "Own scores: another 220 normalised differences come directly from the pilot's own changed raw score.",
        "Rounding: GS rounds normalised scores to whole points and SS truncates to one decimal place, causing a further 161 differences.",
        "Dropped scores: GS drops each pilot's two worst scores, while SS drops only one.",
        "Placings: 49 of the 63 pilots finish in a different place (the count of places differing below also includes pilot 21, whose GS tie marker is the only change).",
        "Penalty: both deduct pilot 2's 100 points, but SS must name an offence, so it records a late towline clearance that was assigned by the owner rather than observed.",
        "Landings: the landing readings themselves are entered the same way, and differ in score only where SS refuses the bonus on a long flight.",
        "Assumption: SS treats none of the long flights as overflying the working time, because GS doesn't record that.",
    ],
}


def q2(x):
    return Decimal(str(x)).quantize(Decimal("0.01"), rounding=ROUND_HALF_UP)


def D(x):
    return Decimal(str(x))


def load(fx, name):
    return json.loads((ROOT / fx / name).read_text(encoding="utf-8"))


def ranks_of(total, pre, members):
    order = sorted(members, key=lambda p: (-q2(total[p]), -q2(pre[p]), p))
    out, i = {}, 0
    while i < len(order):
        j = i
        while j + 1 < len(order) and q2(total[order[j + 1]]) == q2(total[order[i]]):
            j += 1
        for pos in range(i, j + 1):
            out[order[pos]] = (f"={i + 1}" if j > i else str(i + 1))
        i = j + 1
    return out


def discover():
    pairs = []
    for ledger in sorted(ROOT.glob("*/parallel-run/*.json")):
        seed = ledger.stem
        if seed in OWN_SCRIPT_SEEDS:
            continue
        pairs.append((ledger.parent.parent.name, seed))
    return pairs


def seed_drop(seed):
    drops = json.loads((SEEDS / f"{seed}.json").read_text(encoding="utf-8"))["phases"][0]["drops"]
    if not drops:
        return None
    if len(drops) != 1 or drops[0]["dimension"] != "ByRound":
        raise SystemExit(f"{seed}: drop rule {drops} is not a single ByRound rule; extend this script")
    return drops[0]


def build(fx, seed):
    rows = load(fx, "scores-raw.json")["rows"]
    tasks = sorted({r["TaskNo"] for r in rows})
    if len(tasks) != 1:
        raise SystemExit(f"{fx}: flies tasks {tasks} per round; this script is single-task only (see compare_f3b.py)")
    task = tasks[0]
    gs = load(fx, "expected-scores.json")["scores"]
    res = load(fx, "expected-result.json")
    ledger = load(fx, f"parallel-run/{seed}.json")
    led = ledger["triagedDifferences"]
    ent = load(fx, "entries.json")
    names = {p["PilotNo"]: f'{p["FirstName"]} {p["LastName"]}'.strip() for p in ent["pilots"]["rows"]}
    team_of = {p["PilotNo"]: p.get("Team") for p in ent["compPilots"]["rows"]}
    win = res["scoredWindow"]
    rounds = list(range(win["firstRound"], win["lastRound"] + 1))
    members = sorted({t["pilotNo"] for t in res["preDropTotals"]})
    rule = seed_drop(seed)

    ss = {k: dict(v) for k, v in gs.items()}
    for e in led:
        if e["grain"] not in ("raw", "normalised"):
            continue
        field = "RawScore" if e["grain"] == "raw" else "NormalisedScore"
        for c in e["cells"]:
            k = f'{c.get("task") or task}/{c["round"]}/{c["group"]}/{c.get("reFlight") or 0}/{c["pilotNo"]}'
            ss.setdefault(k, {"RawScore": None, "NormalisedScore": None})[field] = c["seed"]

    def best(cells, extra):
        b = {}
        keys = [(f'{r["TaskNo"]}/{r["RoundNo"]}/{r["GroupNo"]}/{r["ReFlightNo"]}/{r["PilotNo"]}', r["OriginalRoundNo"], r["PilotNo"]) for r in rows]
        keys += extra
        for k, orig, p in keys:
            c = cells.get(k)
            if c is None:
                continue
            n = c["NormalisedScore"]
            if (orig, p) not in b or (n is not None and (b[(orig, p)]["n"] is None or n > b[(orig, p)]["n"])):
                b[(orig, p)] = {"n": n, "raw": c["RawScore"]}
        return b

    synth = []
    for k in ss:
        if k not in gs:
            _, rn, _, _, pn = k.split("/")
            synth.append((k, int(rn), int(pn)))
    gb, sb = best(gs, []), best(ss, synth)
    pen = {p: Decimal(0) for p in members}
    for r in rows:
        if r["PilotNo"] in pen:
            pen[r["PilotNo"]] += abs(D(r["Penalty"]))

    def totals(b, drop):
        pre, tot, dropped = {}, {}, {}
        for p in members:
            vals = {o: D(v["n"]) for (o, pp), v in b.items() if pp == p and v["n"] is not None and o in rounds}
            s = sum(vals.values(), Decimal(0))
            pre[p] = s
            dr = None
            if drop and rule and len(vals) >= rule["applyWhenRoundsCompletedAtLeast"]:
                lowest = min(vals.values())
                dr = max(o for o, v in vals.items() if v == lowest)  # tieBreak "Latest"
                s -= vals[dr]
            dropped[p] = dr
            tot[p] = max(s - pen[p], Decimal(0))
        return pre, tot, dropped

    opre, _, _ = totals(gb, False)
    assert all(q2(opre[t["pilotNo"]]) == q2(t["total"]) for t in res["preDropTotals"]), fx + ": pre-drop total mismatch"
    gpre = {t["pilotNo"]: D(t["total"]) for t in res["preDropTotals"]}
    gtot = {p: Decimal(0) for p in members}
    gtot.update({t["pilotNo"]: D(t["total"]) for t in res["totals"]})
    gdrop = {p: None for p in members}
    gdrop.update({d["pilotNo"]: (d["droppedRounds"][0] if d["droppedRounds"] else None) for d in res["discards"]})
    for t in res["totals"]:
        p = t["pilotNo"]
        dropped = sum((D(v) for v in next(d for d in res["discards"] if d["pilotNo"] == p)["droppedValues"]), Decimal(0))
        assert q2(max(gpre[p] - pen[p], Decimal(0)) - dropped) == q2(gtot[p]), (fx, p, "oracle total != cells - penalty - drops")
    grank = {r["pilotNo"]: r["rank"] for r in res["ranks"]}
    spre, stot, sdrop = totals(sb, True)
    srank = ranks_of(stot, spre, [p for p in members if p in grank])
    for p in members:
        grank.setdefault(p, "–")
        srank.setdefault(p, "–")
    for e in led:
        if e["grain"] == "ranking":
            for c in e["cells"]:
                if c["seed"] is not None:
                    assert srank[c["pilotNo"]].lstrip("=") == str(c["seed"]), (fx, c, srank[c["pilotNo"]])

    teams = None
    team_cells = [c for e in led if e["grain"] == "teams" for c in e["cells"]]
    if team_cells and load_optional(fx, "expected-teams.json"):
        gt = {c["pilotNo"]: D(c["gs"]) for c in team_cells}
        st = {c["pilotNo"]: D(c["seed"]) for c in team_cells}
        teams = {"gs": gt, "ss": st}
    verified = res["source"] == "gs-report-transcript"
    return dict(fx=fx, seed=seed, names=names, members=members, rounds=rounds, gb=gb, sb=sb,
                gpre=gpre, spre=spre, gtot=gtot, stot=stot, pen=pen, grank=grank, srank=srank,
                sdrop=sdrop, gdrop=gdrop, verified=verified, source=res["source"], ledger=led,
                teams=teams, retired=sum(1 for v in team_of.values() if v is None))


def load_optional(fx, name):
    return (ROOT / fx / name).exists()


def fmt(v, dp=2):
    if v is None:
        return "–"
    d = D(v)
    return f"{d:.{dp}f}" if dp else str(int(d))


def cls(g, s, tol):
    if g is None and s is None:
        return "eq"
    if g is None or s is None:
        return "big"
    d = abs(D(g) - D(s))
    if d == 0:
        return "eq"
    return "tiny" if d <= tol else "big"


def place_key(r):
    return (int(r.lstrip("=")) if r[0] in "=0123456789" else 10 ** 6)


def table(d, mode):
    key = "n" if mode == "norm" else "raw"
    tol = TOL_NORM if mode == "norm" else TOL_RAW
    head1 = ['<th rowspan="2" class="stick s0">Pilot</th>', '<th colspan="2" class="stick s1">Place</th>',
             '<th colspan="2">Total</th>', '<th rowspan="2">Δ total<br>SS−GS</th>', '<th rowspan="2">Pen.</th>',
             '<th colspan="2">Dropped</th>']
    for r in d["rounds"]:
        head1.append(f'<th colspan="2" class="rnd">R{r}</th>')
    head2 = "".join(["<th>GS</th><th>SS</th>"] * (3 + len(d["rounds"])))
    out = ['<table class="t"><thead><tr>' + "".join(head1) + "</tr><tr>" + head2 + "</tr></thead><tbody>"]
    order = sorted(d["members"], key=lambda p: (place_key(d["grank"][p]), p))
    for p in order:
        gr, sr = d["grank"][p], d["srank"][p]
        dt = d["stot"][p] - d["gtot"][p]
        rc = "eq" if gr == sr else "big"
        tc = "big" if gr != sr else cls(q2(d["gtot"][p]), q2(d["stot"][p]), TOL_NORM)
        dropped, gdropped = d["sdrop"][p], d["gdrop"][p]
        cells = [f'<td class="stick s0 nm">{html.escape(d["names"].get(p, ""))} <span class="pn">#{p}</span></td>',
                 f'<td class="{rc} stick s1">{gr}</td><td class="{rc}">{sr}</td>',
                 f'<td class="{tc} num">{fmt(q2(d["gtot"][p]), 1)}</td><td class="{tc} num">{fmt(q2(d["stot"][p]), 1)}</td>',
                 f'<td class="num">{"" if abs(dt) < Decimal("0.005") else f"{dt:+.1f}"}</td>',
                 f'<td class="num">{fmt(d["pen"][p], 0) if d["pen"][p] else ""}</td>',
                 f'<td class="num">{"" if gdropped is None else "R" + str(gdropped)}</td>'
                 f'<td class="num">{"" if dropped is None else "R" + str(dropped)}</td>']
        for r in d["rounds"]:
            g, s = d["gb"].get((r, p)), d["sb"].get((r, p))
            gv = g[key] if g else None
            sv = s[key] if s else None
            c = cls(gv, sv, tol)
            mark = " drop" if (dropped == r and mode == "norm") else ""
            gmark = " drop" if (gdropped == r and mode == "norm") else ""
            cells.append(f'<td class="{c} num{gmark}">{fmt(gv, 1)}</td><td class="{c} num{mark}">{fmt(sv, 1)}</td>')
        out.append("<tr>" + "".join(cells) + "</tr>")
    out.append("</tbody></table>")
    return "".join(out)


def team_table(d):
    gt, st = d["teams"]["gs"], d["teams"]["ss"]

    def rk(m):
        o = sorted(m, key=lambda t: (-m[t], t))
        return {t: i + 1 for i, t in enumerate(o)}
    gr, sr = rk(gt), rk(st)
    rows = []
    for t in sorted(gt, key=lambda t: gr[t]):
        c = "eq" if gr[t] == sr[t] else "big"
        dv = st[t] - gt[t]
        rows.append(f'<tr><td>Team {t}</td><td class="{c}">{gr[t]}</td><td class="{c}">{sr[t]}</td>'
                    f'<td class="num">{gt[t]:.1f}</td><td class="num">{st[t]:.1f}</td>'
                    f'<td class="num {"eq" if dv == 0 else "big" if abs(dv) >= 2 else "tiny"}">{dv:+.1f}</td></tr>')
    return ('<table class="t small"><thead><tr><th>Team</th><th>Place GS</th><th>Place SS</th><th>Total GS</th><th>Total SS</th><th>Δ</th></tr></thead><tbody>'
            + "".join(rows) + "</tbody></table>"
            + '<p class="note">Team totals are the ledger\'s teams cells (GS ladder and seed-run, as the harness compares them); places here are by total.</p>')


def stats(d):
    n = {"norm": [0, 0, 0], "raw": [0, 0, 0]}
    for mode, key, tol in (("norm", "n", TOL_NORM), ("raw", "raw", TOL_RAW)):
        for k, g in d["gb"].items():
            n[mode][{"eq": 0, "tiny": 1, "big": 2}[cls(g[key], d["sb"][k][key], tol)]] += 1
        for k in d["sb"]:
            if k not in d["gb"]:
                n[mode][2] += 1
    moved = sum(1 for p in d["members"] if d["grank"][p] != d["srank"][p])
    return n, moved


def note(d):
    first = lambda t: (t[: t.index(". ") + 1] if ". " in t[:420] else t[:420])
    status = ("VERIFIED: the oracle is the GliderScore Overall Results report." if d["verified"]
              else f"UNVERIFIED GS side: the oracle is the {d['source']} reconstruction of the GliderScore report.")
    return (f"{status} {len(d['members'])} pilots, {len(d['rounds'])} scored rounds. Both sides' drops, totals and places are shown; "
            f"{len(d['ledger'])} triaged ledger entries explain the differences (first sentences below).",
            [f'{e["grain"]}: {first(e["difference"])}' for e in d["ledger"]])


CSS = """
:root{--bg:#fff;--fg:#1b1f23;--mut:#6a737d;--line:#e1e4e8;--head:#f6f8fa;--tiny:#fff3bf;--big:#ffc9c9;--bigfg:#8a1f1f;--accent:#0a58ca}
@media (prefers-color-scheme:dark){:root{--bg:#14171a;--fg:#e6e8ea;--mut:#9aa4ad;--line:#2d333b;--head:#1c2128;--tiny:#4a3f10;--big:#5a2222;--bigfg:#ffb4b4;--accent:#6ea8fe}}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--fg);font:14px/1.45 system-ui,sans-serif;padding:16px}
h1{font-size:20px;margin:0 0 4px}h2{font-size:16px;margin:28px 0 6px}.sub{color:var(--mut);margin:0 0 12px;max-width:80ch}
.legend span{display:inline-block;padding:1px 8px;border:1px solid var(--line);border-radius:3px;margin-right:6px}
.tabs button,.mode button{font:inherit;padding:5px 12px;border:1px solid var(--line);background:var(--head);color:var(--fg);cursor:pointer}
.tabs button.on,.mode button.on{background:var(--accent);color:#fff;border-color:var(--accent)}
.panel{display:none}.panel.on{display:block}.view{display:none}.view.on{display:block}
.wrap{overflow:auto;max-height:78vh;border:1px solid var(--line);margin-top:8px}
table.t{border-collapse:separate;border-spacing:0;font-variant-numeric:tabular-nums;white-space:nowrap}
.t th,.t td{padding:2px 6px;border-bottom:1px solid var(--line);border-right:1px solid var(--line)}
.t thead th{background:var(--head);position:sticky;top:0;z-index:2;text-align:center}
.t thead tr:nth-child(2) th{top:24px}
.stick{position:sticky;z-index:1;background:var(--bg)}.s0{left:0;min-width:170px}.s1{left:170px}
.t thead th.stick{z-index:4;background:var(--head)}
.num{text-align:right}.nm{text-align:left}.pn{color:var(--mut);font-size:12px}
.eq{color:var(--mut)}.tiny{background:var(--tiny)}.big{background:var(--big);color:var(--bigfg);font-weight:600}
.drop{text-decoration:line-through}.rnd{border-left:2px solid var(--line)}.small{margin-top:6px}.note{color:var(--mut);font-size:12px;max-width:90ch}
.sum{max-width:90ch;padding-left:20px}.sum li{margin:2px 0}
.kpi{display:flex;gap:18px;flex-wrap:wrap;margin:8px 0}.kpi div{border:1px solid var(--line);padding:6px 12px;border-radius:4px}.kpi b{font-size:18px;display:block}
"""

JS = """
function pick(i){document.querySelectorAll('.panel').forEach((p,j)=>p.classList.toggle('on',i===j));document.querySelectorAll('.tabs button').forEach((b,j)=>b.classList.toggle('on',i===j));}
function mode(c,m){var p=document.getElementById('c'+c);p.querySelectorAll('.view').forEach(v=>v.classList.toggle('on',v.dataset.m===m));p.querySelectorAll('.mode button').forEach(b=>b.classList.toggle('on',b.dataset.m===m));}
"""


def page(family, data):
    seeds = ", ".join(sorted({d["seed"] for d in data}))
    title = TITLES.get(family, family.upper())
    parts = [f"<!doctype html><html><head><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1'><title>{html.escape(title)} GS vs SS</title><style>{CSS}</style></head><body>",
             f"<h1>{html.escape(title)} parallel run: GliderScore (GS) vs Soarscore (SS)</h1>",
             f'<p class="sub">GS is the committed oracle (GliderScore\'s own stored cells). SS is the same data scored under the seed <code>{html.escape(seeds)}</code>: every differing cell is the seed value recorded in the parallel-run ledger, SS drops each pilot\'s worst round under the seed\'s own drop rule, and SS totals and places are recomputed. GS totals, dropped rounds and places are read from the oracle. Cells not in the ledger are equal by construction.</p>',
             '<p class="legend"><span>equal</span><span class="tiny">tiny: rounding grid or 1/100 s truncation</span><span class="big">material</span></p>',
             '<div class="tabs">' + "".join(f'<button class="{"on" if i == 0 else ""}" onclick="pick({i})">{html.escape(LABELS.get(d["fx"], d["fx"]))}</button>' for i, d in enumerate(data)) + "</div>"]
    for i, d in enumerate(data):
        n, moved = stats(d)
        mx = max((abs(d["stot"][p] - d["gtot"][p]) for p in d["members"]), default=0)
        text, items = note(d)
        lis = "".join(f"<li>{html.escape(t)}</li>" for t in items)
        bullets = "".join(f"<li>{html.escape(t)}</li>" for t in SUMMARY.get(d["fx"], []))
        summary = f'<ul class="sum">{bullets}</ul>' if bullets else ""
        parts.append(f'<div class="panel {"on" if i == 0 else ""}" id="c{i}"><h2>{html.escape(LABELS.get(d["fx"], d["fx"]))} <span class="pn">under {html.escape(d["seed"])}</span></h2>'
                     f'<p class="note">{html.escape(text)}</p>{summary}<details class="note"><summary>Triaged differences</summary><ul>{lis}</ul></details>'
                     f'<div class="kpi"><div><b>{moved} of {len(d["members"])}</b>places differ</div>'
                     f'<div><b>{n["norm"][2]}</b>material normalised cells ({n["norm"][1]} tiny, {n["norm"][0]} equal)</div>'
                     f'<div><b>{n["raw"][2] + n["raw"][1]}</b>raw cells differ ({n["raw"][2]} material)</div>'
                     f'<div><b>{mx:.1f}</b>largest total difference</div></div>'
                     '<div class="mode"><button class="on" data-m="norm" onclick="mode(' + str(i) + ',\'norm\')">Scores (normalised)</button><button data-m="raw" onclick="mode(' + str(i) + ',\'raw\')">Raw (task points)</button></div>'
                     f'<div class="view on" data-m="norm"><div class="wrap">{table(d, "norm")}</div></div>'
                     f'<div class="view" data-m="raw"><div class="wrap">{table(d, "raw")}</div></div>'
                     + (f'<h2>Team standings</h2>{team_table(d)}' if d["teams"] else "") + "</div>")
    parts.append(f"<script>{JS}</script></body></html>")
    return "".join(parts)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    families = {}
    for fx, seed in discover():
        families.setdefault(fx.split("-")[0], []).append(build(fx, seed))
    for family, data in sorted(families.items()):
        path = OUT / f"{family}-gs-vs-ss.html"
        path.write_text(page(family, data), encoding="utf-8")
        for d in data:
            n, moved = stats(d)
            print(d["fx"], "moved", moved, n, "checks ok")
        print("wrote", path)


main()
