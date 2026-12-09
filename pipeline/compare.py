"""Compare built members against an answer-key member list (from tools/ifc_members.py).

Match rule: same profile, centre lines parallel (angle < 2 deg), perpendicular offset <= pos_tol,
and the shorter member overlaps the other along the axis. End differences are reported, not
failed, because Tekla connections cut members back at their ends.
"""
import json, sys, math, argparse
import numpy as np


def seg(m, keys):
    a, b = np.array(m[keys[0]], float), np.array(m[keys[1]], float)
    return a, b


def relate(A, B):
    a0, a1 = A; b0, b1 = B
    da, db = a1 - a0, b1 - b0
    la, lb = np.linalg.norm(da), np.linalg.norm(db)
    ua, ub = da / la, db / lb
    ang = math.degrees(math.acos(min(1.0, abs(float(ua @ ub)))))
    # perpendicular offset of B's midpoint from line A
    mid = (b0 + b1) / 2
    off = np.linalg.norm((mid - a0) - ((mid - a0) @ ua) * ua)
    ta = sorted([0.0, la]); tb = sorted([float((b0 - a0) @ ua), float((b1 - a0) @ ua)])
    overlap = min(ta[1], tb[1]) - max(ta[0], tb[0])
    end_diff = max(abs(ta[0] - tb[0]), abs(ta[1] - tb[1]))
    return ang, off, overlap, end_diff, la, lb


def compare(built, truth, pos_tol=5.0):
    used, rows = set(), []
    for m in built:
        best = None
        for j, t in enumerate(truth):
            if j in used or t["profile"] != m["profile"]:
                continue
            ang, off, ov, ed, la, lb = relate(seg(m, ("cl_start", "cl_end")), seg(t, ("start", "end")))
            if ang < 2 and off <= 300 and ov > 0.5 * min(la, lb):
                if best is None or off < best[1]:
                    best = (j, off, ed, la, lb)
        if best and best[1] <= pos_tol:
            used.add(best[0]); rows.append(dict(id=m["id"], mark=m["mark"], profile=m["profile"], status="match",
                                               offset=round(best[1], 1), end_diff=round(best[2]), truth=truth[best[0]]["guid"]))
        elif best:
            used.add(best[0]); rows.append(dict(id=m["id"], mark=m["mark"], profile=m["profile"], status="position_off",
                                               offset=round(best[1], 1), end_diff=round(best[2]), truth=truth[best[0]]["guid"]))
        else:
            rows.append(dict(id=m["id"], mark=m["mark"], profile=m["profile"], status="extra"))
    missing = [t for j, t in enumerate(truth) if j not in used]
    return rows, missing


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("built"); ap.add_argument("truth"); ap.add_argument("--report")
    ap.add_argument("--profiles", help="comma list: only score truth members with these profiles")
    ap.add_argument("--xrange", help="min,max model X for truth members")
    ap.add_argument("--pos-tol", type=float, default=5.0)
    a = ap.parse_args()
    built = json.load(open(a.built))["members"]; truth = json.load(open(a.truth))
    if a.profiles:
        keep = set(a.profiles.split(",")); truth = [t for t in truth if t["profile"] in keep]
    if a.xrange:
        lo, hi = map(float, a.xrange.split(","))
        truth = [t for t in truth if lo < min(t["start"][0], t["end"][0]) and max(t["start"][0], t["end"][0]) < hi]
    rows, missing = compare(built, truth, a.pos_tol)
    from collections import Counter
    c = Counter(r["status"] for r in rows)
    lines = [f"built={len(built)} truth={len(truth)} match={c['match']} position_off={c['position_off']} extra={c['extra']} missing={len(missing)}"]
    offs = [r["offset"] for r in rows if r["status"] == "match"]
    if offs: lines.append(f"match offset max={max(offs)} mm; end diff max={max(r['end_diff'] for r in rows if r['status']=='match')} mm")
    for r in rows:
        if r["status"] != "match": lines.append(f"  {r['status']:13} {r['id']} {r['mark']} {r['profile']} offset={r.get('offset')}")
    for t in missing:
        lines.append(f"  missing       {t['name']} {t['profile']} {t['start']} -> {t['end']}")
    print("\n".join(lines))
    if a.report:
        json.dump({"summary": lines[0], "rows": rows, "missing": missing}, open(a.report, "w"), indent=1)
