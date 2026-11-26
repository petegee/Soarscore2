#!/usr/bin/env python3
"""One-off: GS vs SS (85e F3K seed) comparison tables for the three F3K fixtures.

GS = the fixture oracle: persisted GliderScore cells, and the totals, dropped rounds and
places in expected-result.json (the oracle already applies GliderScore's own drop). SS =
the same cells with every differing raw/normalised cell replaced by the seed value from
the committed parallel-run ledger; the seed's one drop (worst round, once 6 rounds are
complete) is applied, totals are recomputed and places are checked against the ledger's
ranking entries.
"""
import json, html, sys
from decimal import Decimal, ROUND_HALF_UP
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4] / "tests" / "GliderscoreFixtures"
OUT = Path(sys.argv[1])  # usage: compare_f3k.py <output.html>
SEED = "85e-nz-f3k-gliderscore.json"
TITLES = {"f3k-june-2020": "June 2020 (comp 54)",
          "f3k-southern-fling": "Southern Fling",
          "f3k-ni-series-1-2019": "NI Series 1 2019 (comp 33)"}


def discover():
    """Every fixture with a parallel-run ledger for the F3K seed, so a new pair appears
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


def build(fx):
    rows = load(fx, "scores-raw.json")["rows"]
    gs = load(fx, "expected-scores.json")["scores"]
    res = load(fx, "expected-result.json")
    led = load(fx, f"parallel-run/{SEED}")["triagedDifferences"]
    comp = load(fx, "competition.json")
    ent = load(fx, "entries.json")
    sched = {r["RoundNo"]: r["Task"] for r in comp["scheduleTables"]["F3KTaskByRound"]["rows"]}
    names = {p["PilotNo"]: f'{p["FirstName"]} {p["LastName"]}'.strip() for p in ent["pilots"]["rows"]}
    members = sorted({r["PilotNo"] for r in rows})
    win = res["scoredWindow"]
    rounds = list(range(win["firstRound"], win["lastRound"] + 1))

    ss = {k: dict(v) for k, v in gs.items()}
    for e in led:
        if e["grain"] not in ("raw", "normalised"):
            continue
        field = "RawScore" if e["grain"] == "raw" else "NormalisedScore"
        for c in e["cells"]:
            k = f'5/{c["round"]}/{c["group"]}/0/{c["pilotNo"]}'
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
        pen[r["PilotNo"]] += abs(D(r["Penalty"]))

    def totals(b, drop):
        pre, tot, dropped = {}, {}, {}
        for p in members:
            vals = {o: D(v["n"]) for (o, pp), v in b.items() if pp == p and v["n"] is not None}
            s = sum(vals.values(), Decimal(0))
            pre[p] = s
            dr = None
            if drop and len(vals) >= 6:
                dr = min(vals, key=lambda o: (vals[o], o))
                s -= vals[dr]
            dropped[p] = dr
            tot[p] = max(s - pen[p], Decimal(0))
        return pre, tot, dropped

    # GS side: totals, dropped rounds and places come from the oracle. Check that the
    # persisted cells, the penalties and the oracle's drops add up to the oracle's totals.
    opre, otot, _ = totals(gb, False)
    assert all(q2(opre[t["pilotNo"]]) == q2(t["total"]) for t in res["preDropTotals"]), fx + ": pre-drop total mismatch"
    gpre = {t["pilotNo"]: D(t["total"]) for t in res["preDropTotals"]}
    gtot = {t["pilotNo"]: D(t["total"]) for t in res["totals"]}
    gdrop = {d["pilotNo"]: (d["droppedRounds"][0] if d["droppedRounds"] else None) for d in res["discards"]}
    for t in res["totals"]:
        p = t["pilotNo"]
        dropped = sum((D(v) for v in next(d for d in res["discards"] if d["pilotNo"] == p)["droppedValues"]), Decimal(0))
        assert q2(max(gpre[p] - pen[p], Decimal(0)) - dropped) == q2(gtot[p]), (fx, p, "oracle total != cells - penalty - drops")
    grank = {r["pilotNo"]: r["rank"] for r in res["ranks"]}
    spre, stot, sdrop = totals(sb, True)
    srank = ranks_of(stot, spre, members)
    verified = res["source"] == "gs-report-transcript"
    return dict(fx=fx, names=names, members=members, rounds=rounds, sched=sched, gb=gb, sb=sb,
                gpre=gpre, spre=spre, gtot=gtot, stot=stot, pen=pen, grank=grank, srank=srank,
                sdrop=sdrop, gdrop=gdrop, verified=verified)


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


def table(d, mode):
    key = "n" if mode == "norm" else "raw"
    dp = 1
    tol = Decimal("0.0001")
    head1 = ['<th rowspan="2" class="stick s0">Pilot</th>', '<th colspan="2" class="stick s1">Place</th>',
             '<th colspan="2">Total</th>', '<th rowspan="2">Δ total<br>SS−GS</th>', '<th rowspan="2">Pen.</th>',
             '<th colspan="2">Dropped</th>']
    for r in d["rounds"]:
        head1.append(f'<th colspan="2" class="rnd">R{r} {html.escape(d["sched"].get(r, ""))}</th>')
    head2 = "".join(["<th>GS</th><th>SS</th>"] * (3 + len(d["rounds"])))
    out = ['<table class="t"><thead><tr>' + "".join(head1) + "</tr><tr>" + head2 + "</tr></thead><tbody>"]
    order = sorted(d["members"], key=lambda p: (int(d["grank"][p].lstrip("=")), p))
    for p in order:
        gr, sr = d["grank"][p], d["srank"][p]
        dt = d["stot"][p] - d["gtot"][p]
        rc = "eq" if gr == sr else "big"
        dropped = d["sdrop"][p]
        gdropped = d["gdrop"][p]
        cells = [f'<td class="stick s0 nm">{html.escape(d["names"][p])} <span class="pn">#{p}</span></td>',
                 f'<td class="{rc} stick s1">{gr}</td><td class="{rc}">{sr}</td>',
                 f'<td class="{"eq" if gr == sr and dt == 0 else ("big" if gr != sr else "tiny")} num">{fmt(q2(d["gtot"][p]), 1)}</td>'
                 f'<td class="{"eq" if gr == sr and dt == 0 else ("big" if gr != sr else "tiny")} num">{fmt(q2(d["stot"][p]), 1)}</td>',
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
            cells.append(f'<td class="{c} num{gmark}">{fmt(gv, dp)}</td><td class="{c} num{mark}">{fmt(sv, dp)}</td>')
        out.append("<tr>" + "".join(cells) + "</tr>")
    out.append("</tbody></table>")
    return "".join(out)


def stats(d):
    n = {"norm": [0, 0, 0], "raw": [0, 0, 0]}
    for mode, key in (("norm", "n"), ("raw", "raw")):
        for k, g in d["gb"].items():
            s = d["sb"][k]
            n[mode][{"eq": 0, "tiny": 1, "big": 2}[cls(g[key], s[key], Decimal("0.0001"))]] += 1
        for k, s in d["sb"].items():
            if k not in d["gb"]:
                n[mode][2] += 1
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
.t thead tr:nth-child(2) th{top:24px}
.stick{position:sticky;z-index:1;background:var(--bg)}.s0{left:0;min-width:170px}.s1{left:170px}
.t thead th.stick{z-index:4;background:var(--head)}
.num{text-align:right}.nm{text-align:left}.pn{color:var(--mut);font-size:12px}
.eq{color:var(--mut)}.tiny{background:var(--tiny)}.big{background:var(--big);color:var(--bigfg);font-weight:600}
.drop{text-decoration:line-through}.rnd{border-left:2px solid var(--line)}.note{color:var(--mut);font-size:12px;max-width:90ch}
.kpi{display:flex;gap:18px;flex-wrap:wrap;margin:8px 0}.kpi div{border:1px solid var(--line);padding:6px 12px;border-radius:4px}.kpi b{font-size:18px;display:block}
"""

JS = """
function pick(i){document.querySelectorAll('.panel').forEach((p,j)=>p.classList.toggle('on',i===j));document.querySelectorAll('.tabs button').forEach((b,j)=>b.classList.toggle('on',i===j));}
function mode(c,m){var p=document.getElementById('c'+c);p.querySelectorAll('.view').forEach(v=>v.classList.toggle('on',v.dataset.m===m));p.querySelectorAll('.mode button').forEach(b=>b.classList.toggle('on',b.dataset.m===m));}
"""

NOTES = {
    "f3k-june-2020": "VERIFIED: the oracle is the GliderScore Overall Results report (all 15 rows, DUMMY included; GS totals are after its one-round drop). 15 pilots, 13 rounds × 3 groups; round 7 is poker E(1). Round 7 draws 4/3/4/4 under the seed (four group-minimum warnings; the seed's minimum is a SHOULD). Raw: three GS binary64 artefacts (no visible difference) and three fractional poker cells (the seed truncates the target to the whole second: 585.5→585, 577.5→577, 567.6→567), which cascade into five round 7 normalised cells. Both sides drop the same round per pilot, so totals differ only by that cascade (at most 0.8) and no place moves.",
    "f3k-southern-fling": "UNVERIFIED GS side: the oracle is the gs_report.py proxy of the GliderScore report (no real report held for this comp). 15 pilots, 15 rounds × 3 groups; round 4 is five-flight poker E, round 9 is ladder D. Raw and normalised match GS on every cell. The only differences are pilot 89's seven retired seats (rounds 9-15): the harness replays them as flight-less seats scoring 0, GS holds no cell (–). No place changes.",
    "f3k-ni-series-1-2019": "UNVERIFIED GS side: the oracle is the gs_report.py proxy of the GliderScore report (no real report held for this comp). 14 pilots, 15 rounds × 3 groups; rounds 5 and 14 are poker E, round 6 is ladder D. Pilot 80 carries the −300 penalty in round 5 (the cause is inferred from the amount, not recorded by GS) and loses exactly 300 on both sides. Raw and normalised cells all match, so totals and places match.",
}


GENERIC_NOTE = "No hand-written note for this fixture yet: add one to `NOTES` in compare_f3k.py. The tables are derived from the oracle and the committed ledger."


def main():
    data = [build(fx) for fx, _ in FX]
    parts = [f"<!doctype html><html><head><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1'><title>F3K GS vs SS</title><style>{CSS}</style></head><body>",
             "<h1>F3K parallel run: GliderScore (GS) vs Soarscore (SS)</h1>",
             '<p class="sub">GS is the committed oracle (GliderScore\'s own stored cells). SS is the same data scored under the F3K seed <code>85e-nz-f3k-gliderscore</code>: every differing cell is the seed value recorded in the parallel-run ledger, GS drops come from the oracle, SS drops each pilot\'s worst round (once 6 rounds are complete), and SS totals and places are recomputed. GS totals, dropped rounds and places are read from the oracle: a real GliderScore report for June 2020, the gs_report.py proxy of one for the others. Cells not in the ledger are equal by construction.</p>',
             '<p class="legend"><span>equal</span><span class="tiny">tiny difference</span><span class="big">material difference</span></p>',
             '<div class="tabs">' + "".join(f'<button class="{"on" if i == 0 else ""}" onclick="pick({i})">{html.escape(t)}</button>' for i, (_, t) in enumerate(FX)) + "</div>"]
    for i, d in enumerate(data):
        n, moved = stats(d)
        mx = max((abs(d["stot"][p] - d["gtot"][p]) for p in d["members"]), default=0)
        parts.append(f'<div class="panel {"on" if i == 0 else ""}" id="c{i}"><h2>{html.escape(FX[i][1])}</h2>'
                     f'<p class="note">{html.escape(NOTES.get(d["fx"], GENERIC_NOTE))}</p>'
                     f'<div class="kpi"><div><b>{moved} of {len(d["members"])}</b>places differ</div>'
                     f'<div><b>{n["norm"][2] + n["norm"][1]}</b>normalised round cells differ</div>'
                     f'<div><b>{n["raw"][2] + n["raw"][1]}</b>raw round cells differ</div>'
                     f'<div><b>{mx:.1f}</b>largest total difference</div></div>'
                     '<div class="mode"><button class="on" data-m="norm" onclick="mode(' + str(i) + ',\'norm\')">Scores (normalised)</button><button data-m="raw" onclick="mode(' + str(i) + ',\'raw\')">Raw (task points)</button></div>'
                     f'<div class="view on" data-m="norm"><div class="wrap">{table(d, "norm")}</div></div>'
                     f'<div class="view" data-m="raw"><div class="wrap">{table(d, "raw")}</div></div></div>')
    parts.append(f"<script>{JS}</script></body></html>")
    OUT.write_text("".join(parts), encoding="utf-8")
    for d in data:
        n, moved = stats(d)
        print(d["fx"], "moved", moved, n, "checks ok")


main()
