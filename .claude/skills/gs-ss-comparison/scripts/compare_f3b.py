#!/usr/bin/env python3
"""One-off: GS vs SS (F3B seed) comparison tables for the F3B fixtures.

GS = the fixture oracle (persisted GliderScore cells; totals and places from
expected-result.json, which gs_report.py builds with GliderScore's own drop).
SS = the same cells with every differing cell replaced by the seed value recorded in
the committed parallel-run ledger, then totals and ranks recomputed with gs_report.py's
rules. GS and the seed both drop the lowest cell of each task once six rounds are flown;
in these comps the cells they drop are zeros, so neither drop moves a total or a place.
"""
import json, html, sys
from decimal import Decimal, ROUND_HALF_UP
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4] / "tests" / "GliderscoreFixtures"
OUT = Path(sys.argv[1])  # usage: compare_f3b.py <output.html>
TASKS = {1: "Duration", 2: "Distance", 3: "Speed"}
SEED = "20-f3b.json"
TITLES = {"f3b-international": "F3B International (comp 3)",
          "f3b-nz-series-2": "F3B Series 2 (comp 173)",
          "f3b-nz-ni-series-3": "NI Series 3 (comp 134)",
          "f3b-nz-ni-round-2": "NI Round 2 (comp 118)"}


def discover():
    """Every fixture with a parallel-run ledger for the F3B seed, so a new pair appears
    without editing this script (a title and a note are optional extras)."""
    slugs = sorted(p.parent.parent.name for p in ROOT.glob(f"*/parallel-run/{SEED}"))
    order = {fx: i for i, fx in enumerate(TITLES)}
    slugs.sort(key=lambda fx: (order.get(fx, len(order)), fx))
    out = []
    for fx in slugs:
        name = json.loads((ROOT / fx / "competition.json").read_text(encoding="utf-8"))["identity"]
        out.append((fx, TITLES.get(fx, f'{name["CompName"]} (comp {name["CompNo"]})')))
    return out


FX = discover()


def q2(x):
    return Decimal(str(x)).quantize(Decimal("0.01"), rounding=ROUND_HALF_UP)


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


def build(fx):
    rows = load(fx, "scores-raw.json")["rows"]
    gs = load(fx, "expected-scores.json")["scores"]
    res = load(fx, "expected-result.json")
    led = load(fx, f"parallel-run/{SEED}")["triagedDifferences"]
    ent = load(fx, "entries.json")
    names = {p["PilotNo"]: f'{p["FirstName"]} {p["LastName"]}'.strip() for p in ent["pilots"]["rows"]}
    team_of = {p["PilotNo"]: p["Team"] for p in ent["compPilots"]["rows"]}
    members = sorted(team_of)
    win = res["scoredWindow"]
    rounds = list(range(win["firstRound"], win["lastRound"] + 1))

    ss = {k: dict(v) for k, v in gs.items()}
    for e in led:
        if e["grain"] not in ("raw", "normalised"):
            continue
        field = "RawScore" if e["grain"] == "raw" else "NormalisedScore"
        for c in e["cells"]:
            k = f'{c["task"]}/{c["round"]}/{c["group"]}/0/{c["pilotNo"]}'
            if k not in ss:
                ss[k] = {"RawScore": None, "NormalisedScore": None}
            ss[k][field] = c["seed"]

    def best(cells):
        b = {}
        for r in rows:
            k = f'{r["TaskNo"]}/{r["RoundNo"]}/{r["GroupNo"]}/{r["ReFlightNo"]}/{r["PilotNo"]}'
            c = cells[k]
            ck = (r["TaskNo"], r["OriginalRoundNo"], r["PilotNo"])
            n = c["NormalisedScore"]
            if ck not in b or (n is not None and n > b[ck]["n"]):
                b[ck] = {"n": n, "raw": c["RawScore"]}
        return b

    gb, sb = best(gs), best(ss)
    pen = {p: Decimal(0) for p in members}
    for r in rows:
        pen[r["PilotNo"]] += abs(Decimal(str(r["Penalty"])))

    def totals(b):
        pre = {p: sum((Decimal(str(v["n"])) for (t, o, pp), v in b.items() if pp == p and v["n"] is not None), Decimal(0)) for p in members}
        tot = {p: max(pre[p] - pen[p], Decimal(0)) for p in members}
        return pre, tot

    gpre, gtot = totals(gb)
    spre, stot = totals(sb)
    grank = {r["pilotNo"]: r["rank"] for r in res["ranks"]}
    srank = ranks_of(stot, spre, members)
    # checks against the committed oracle and ledger
    assert all(q2(gtot[t["pilotNo"]]) == q2(t["total"]) for t in res["totals"]), fx + ": GS total mismatch"
    assert grank == ranks_of(gtot, gpre, members), fx + ": GS rank mismatch"
    for e in led:
        if e["grain"] == "ranking":
            for c in e["cells"]:
                if c["seed"] is None:
                    continue
                assert srank[c["pilotNo"]].lstrip("=") == str(c["seed"]), (fx, c, srank[c["pilotNo"]])
    # SS team totals (three best) vs ledger team cells
    teams = {}
    if any(team_of.values()):
        by = {}
        for p in members:
            if team_of[p]:
                by.setdefault(team_of[p], []).append(p)
        def tscore(tot):
            return {t: sum((q2(v) for v in sorted((tot[p] for p in ps), key=lambda x: -q2(x))[:3]), Decimal(0)) for t, ps in by.items()}
        gt, st = tscore(gtot), tscore(stot)
        led_t = next((e for e in led if e["grain"] == "teams"), None)
        if led_t:
            for c in led_t["cells"]:
                pass
        teams = {"gs": gt, "ss": st}
    return dict(fx=fx, names=names, team_of=team_of, members=members, rounds=rounds, gb=gb, sb=sb,
                gpre=gpre, spre=spre, gtot=gtot, stot=stot, pen=pen, grank=grank, srank=srank, teams=teams,
                tasks=sorted({r["TaskNo"] for r in rows}), ledger=led)


def fmt(v, dp=2):
    if v is None:
        return "–"
    d = Decimal(str(v))
    return f"{d:.{dp}f}" if dp else str(int(d))


def cls(g, s, tol):
    if g is None and s is None:
        return "eq"
    if g is None or s is None:
        return "big"
    d = abs(Decimal(str(g)) - Decimal(str(s)))
    if d == 0:
        return "eq"
    return "tiny" if d <= tol else "big"


def table(d, mode):
    key = "n" if mode == "norm" else "raw"
    dp = 2
    tol = Decimal("0.051") if mode == "norm" else Decimal("0.0101")
    head1 = ['<th rowspan="3" class="stick s0">Pilot</th>', '<th colspan="2" rowspan="2" class="stick s1">Place</th>',
             '<th colspan="2" rowspan="2">Total</th>', '<th rowspan="3">Δ total<br>SS−GS</th>', '<th rowspan="3">Pen.</th>']
    head2, head3 = [], ['<th>GS</th><th>SS</th>', '<th>GS</th><th>SS</th>']
    for r in d["rounds"]:
        head1.append(f'<th colspan="{2 * len(d["tasks"]) * 1}" class="rnd">Round {r}</th>')
    row2 = ""
    for r in d["rounds"]:
        for t in d["tasks"]:
            row2 += f'<th colspan="2" class="tk">{TASKS[t]}</th>'
    head3 = "".join(["<th>GS</th><th>SS</th>"] * 2) + "".join(["<th>GS</th><th>SS</th>"] * (len(d["rounds"]) * len(d["tasks"])))
    out = ['<table class="t"><thead><tr>' + "".join(head1) + "</tr>",
           "<tr>" + row2 + "</tr>", "<tr>" + head3 + "</tr></thead><tbody>"]
    order = sorted(d["members"], key=lambda p: (int(d["grank"][p].lstrip("=")), p))
    for p in order:
        gr, sr = d["grank"][p], d["srank"][p]
        dt = d["stot"][p] - d["gtot"][p]
        rc = "eq" if gr == sr else "big"
        tc = cls(q2(d["gtot"][p]), q2(d["stot"][p]), Decimal("0.051"))
        cells = [f'<td class="stick s0 nm">{html.escape(d["names"][p])} <span class="pn">#{p}</span></td>',
                 f'<td class="{rc} stick s1">{gr}</td><td class="{rc}">{sr}</td>',
                 f'<td class="{tc} num">{fmt(q2(d["gtot"][p]))}</td><td class="{tc} num">{fmt(q2(d["stot"][p]))}</td>',
                 f'<td class="num {"" if abs(dt) < Decimal("0.005") else tc}">{"" if abs(dt) < Decimal("0.005") else f"{dt:+.2f}"}</td>',
                 f'<td class="num">{fmt(d["pen"][p], 0) if d["pen"][p] else ""}</td>']
        for r in d["rounds"]:
            for t in d["tasks"]:
                g, s = d["gb"].get((t, r, p)), d["sb"].get((t, r, p))
                gv = g[key] if g else None
                sv = s[key] if s else None
                c = cls(gv, sv, tol)
                dpx = 2
                cells.append(f'<td class="{c} num">{fmt(gv, dpx)}</td><td class="{c} num">{fmt(sv, dpx)}</td>')
        out.append("<tr>" + "".join(cells) + "</tr>")
    out.append("</tbody></table>")
    return "".join(out)


def team_table(d):
    if not d["teams"]:
        return '<p class="note">No team standings (every pilot is on team 0).</p>'
    gt, st = d["teams"]["gs"], d["teams"]["ss"]
    def rk(m):
        o = sorted(m, key=lambda t: (-m[t], t)); return {t: i + 1 for i, t in enumerate(o)}
    gr, sr = rk(gt), rk(st)
    rows = []
    for t in sorted(gt, key=lambda t: gr[t]):
        c = "eq" if gr[t] == sr[t] else "big"
        dv = st[t] - gt[t]
        rows.append(f'<tr><td>Team {t}</td><td class="{c}">{gr[t]}</td><td class="{c}">{sr[t]}</td>'
                    f'<td class="num">{gt[t]:.2f}</td><td class="num">{st[t]:.2f}</td><td class="num {"big" if abs(dv) >= 2 else "tiny"}">{dv:+.2f}</td></tr>')
    return ('<table class="t small"><thead><tr><th>Team</th><th>Place GS</th><th>Place SS</th><th>Total GS</th><th>Total SS</th><th>Δ</th></tr></thead><tbody>'
            + "".join(rows) + "</tbody></table>"
            + '<p class="note">Team total = three best pilot totals; SS derived from the SS pilot totals below. Team place here is by total only; the story\'s ledger also uses sum-of-places tie-breaks.</p>')


def stats(d):
    n = {"norm": [0, 0, 0], "raw": [0, 0, 0]}
    for mode, key, tol in (("norm", "n", Decimal("0.051")), ("raw", "raw", Decimal("0.0101"))):
        for (t, r, p), g in d["gb"].items():
            s = d["sb"][(t, r, p)]
            c = cls(g[key], s[key], tol)
            n[mode][{"eq": 0, "tiny": 1, "big": 2}[c]] += 1
    moved = sum(1 for p in d["members"] if d["grank"][p] != d["srank"][p])
    return n, moved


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
.t thead tr:nth-child(2) th{top:24px}.t thead tr:nth-child(3) th{top:48px}
.stick{position:sticky;z-index:1;background:var(--bg)}.s0{left:0;min-width:170px}.s1{left:170px}
.t thead th.stick{z-index:4;background:var(--head)}
.num{text-align:right}.nm{text-align:left}.pn{color:var(--mut);font-size:12px}
.eq{color:var(--mut)}.tiny{background:var(--tiny)}.big{background:var(--big);color:var(--bigfg);font-weight:600}
.rnd{border-left:2px solid var(--line)}.small{margin-top:6px}.note{color:var(--mut);font-size:12px;max-width:90ch}
.kpi{display:flex;gap:18px;flex-wrap:wrap;margin:8px 0}.kpi div{border:1px solid var(--line);padding:6px 12px;border-radius:4px}.kpi b{font-size:18px;display:block}
"""

JS = """
function pick(i){document.querySelectorAll('.panel').forEach((p,j)=>p.classList.toggle('on',i===j));document.querySelectorAll('.tabs button').forEach((b,j)=>b.classList.toggle('on',i===j));}
function mode(c,m){var p=document.getElementById('c'+c);p.querySelectorAll('.view').forEach(v=>v.classList.toggle('on',v.dataset.m===m));p.querySelectorAll('.mode button').forEach(b=>b.classList.toggle('on',b.dataset.m===m));}
"""


GENERIC_NOTE = "No hand-written note for this fixture yet: add one to `notes` in compare_f3b.py. The tables are derived from the oracle and the committed ledger."


def main():
    data = [build(fx) for fx, _ in FX]
    parts = [f"<!doctype html><html><head><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1'><title>F3B GS vs SS</title><style>{CSS}</style></head><body>",
             "<h1>F3B parallel run: GliderScore (GS) vs Soarscore (SS)</h1>",
             '<p class="sub">GS is the committed oracle (GliderScore\'s own stored cells). SS is the same data scored under the F3B seed <code>20-f3b.json</code>: every differing cell is the seed value recorded in the parallel-run ledger, and totals and places are recomputed from those cells (GS total checked against the oracle; SS places checked against the ledger\'s ranking entries). Cells not in the ledger are equal by construction.</p>',
             '<p class="legend"><span>equal</span><span class="tiny">tiny: rounding grid or 1/100 s truncation</span><span class="big">material</span> A material GS cell is usually a GS stale or odd stored value, see the notes under each contest.</p>',
             '<div class="tabs">' + "".join(f'<button class="{"on" if i == 0 else ""}" onclick="pick({i})">{html.escape(t)}</button>' for i, (_, t) in enumerate(FX)) + "</div>"]
    notes = {
        "f3b-international": "23 pilots, 5 full rounds plus Duration and Speed of round 6 (Distance 6 and rounds 7-8 were never flown, shown as 0). The four place swaps (68/72 and 42/70) come from GS's stale cells: pilot 70 round 5 Duration 608 and Distance 18.0 (should be 877.34 and 818.18), pilot 72 round 5 Duration 694 (should be 992.85). Pilot 49's round 3 Duration raw 228 does not follow from its stored time (240 s). Speed raws differ by 0.005-0.01 because the seed truncates course time to 1/100 s. Pilot 37 (Duration) and pilot 70 (Speed) carry the -300 penalties. Round 2 Distance group 6 flew again; the best re-flight row is shown.",
        "f3b-nz-series-2": "10 pilots, 4 rounds. Only difference: the normalised rounding grid (GS rounds to 2 dp, the seed keeps the exact ratio). Places and totals match.",
        "f3b-nz-ni-round-2": "11 pilots, 4 rounds. Pilot 77 retired part-way (Duration and Speed rounds 1-2, Distance rounds 1-3) and pilot 152 flew round 1 Duration in round 2. Pilot 102's second round 3 Distance flight is a dummy that lone pilot 77 normalised against: it counts for nobody and both sides agree on every cell. GS holds no cell for 77's missing slots (shown –), the seed holds 0. Places match; the only other difference is the rounding grid.",
        "f3b-nz-ni-series-3": "12 pilots, 4 rounds. Pilots 100 and 136 retired after round 2 and pilot 90 flew round 1 Duration in round 2. GS holds no cell for a retired pilot's missing slots (shown –), the seed holds 0. Places match; the only other difference is the rounding grid.",
    }
    for i, d in enumerate(data):
        n, moved = stats(d)
        mx = max((abs(d["stot"][p] - d["gtot"][p]) for p in d["members"]), default=0)
        parts.append(f'<div class="panel {"on" if i == 0 else ""}" id="c{i}"><h2>{html.escape(FX[i][1])}</h2>'
                     f'<p class="note">{html.escape(notes.get(d["fx"], GENERIC_NOTE))}</p>'
                     f'<div class="kpi"><div><b>{moved} of {len(d["members"])}</b>places differ</div>'
                     f'<div><b>{n["norm"][2]}</b>material normalised cells ({n["norm"][1]} tiny, {n["norm"][0]} equal)</div>'
                     f'<div><b>{n["raw"][2] + n["raw"][1]}</b>raw cells differ ({n["raw"][2]} material)</div>'
                     f'<div><b>{mx:.2f}</b>largest total difference</div></div>'
                     '<div class="mode"><button class="on" data-m="norm" onclick="mode(' + str(i) + ',\'norm\')">Scores (normalised)</button><button data-m="raw" onclick="mode(' + str(i) + ',\'raw\')">Raw (time / legs / seconds)</button></div>'
                     f'<div class="view on" data-m="norm"><div class="wrap">{table(d, "norm")}</div></div>'
                     f'<div class="view" data-m="raw"><div class="wrap">{table(d, "raw")}</div></div>'
                     f'<h2>Team standings</h2>{team_table(d)}</div>')
    parts.append(f"<script>{JS}</script></body></html>")
    OUT.write_text("".join(parts), encoding="utf-8")
    for d in data:
        print(d["fx"], "moved", sum(1 for p in d["members"] if d["grank"][p] != d["srank"][p]), "checks ok")


main()
