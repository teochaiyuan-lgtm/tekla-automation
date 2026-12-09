"""Design intent JSON + grid JSON -> member list in model coordinates.

Each output member has:
  ref_start/ref_end : Tekla reference line (beams: top of steel; columns: centre line base->top)
  cl_start/cl_end   : centroid line, used for comparison with IFC exports
"""
import json, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).parent))
from profiles import CATALOG, normalise


def grid_coords(g):
    xs = {g["x_labels"][0]: g["x_first"]}
    for lab, sp in zip(g["x_labels"][1:], g["x_spacing"]):
        xs[lab] = xs[list(xs)[-1]] + sp
    ys = {g["y_labels"][0]: g["y_first"]}
    for lab, sp in zip(g["y_labels"][1:], g["y_spacing"]):
        ys[lab] = ys[list(ys)[-1]] + sp
    return xs, ys


def build(intent, grid):
    xs, ys = grid_coords(grid)
    z0 = grid["z_datum_level"]
    lines, lv = intent["local_lines"], intent["levels"]
    L = lambda v: lines[v] if isinstance(v, str) else v
    Z = lambda v: (lv[v] if isinstance(v, str) else v) - z0
    profiles, issues = {}, []
    for mark, d in intent["member_list"].items():
        name, iss = normalise(d["label"])
        profiles[mark] = (name, d["grade"])
        if iss:
            issues.append({"mark": mark, "issue": iss})
    out = []
    for inst in intent["instances"]:
        ox, oy = xs[inst["grid_x"]], ys[inst["grid_y"]]
        for i, m in enumerate(intent["members"]):
            prof, grade = profiles[m["mark"]]
            h = CATALOG.get(prof, (0, 0))[0]
            if m["type"] == "column":
                x, y = ox + L(m["at"][0]), oy + L(m["at"][1])
                a, b = [x, y, Z(m["bottom"])], [x, y, Z(m["top"])]
                cla, clb = a, b
            else:
                z = Z(m["tos"])
                a = [ox + L(m["from"][0]), oy + L(m["from"][1]), z]
                b = [ox + L(m["to"][0]), oy + L(m["to"][1]), z]
                cla, clb = [a[0], a[1], z - h / 2], [b[0], b[1], z - h / 2]
            rec = dict(id=f"{inst['id']}-{i+1:03d}", instance=inst["id"], mark=m["mark"], type=m["type"],
                       profile=prof, material=grade, ref_start=a, ref_end=b, cl_start=cla, cl_end=clb,
                       web=m.get("web"), basis=m.get("basis"))
            out.append(rec)
            if m.get("issue") and inst is intent["instances"][0]:
                issues.append({"mark": m["mark"], "member": i + 1, "issue": m["issue"]})
    return out, issues


if __name__ == "__main__":
    intent = json.load(open(sys.argv[1])); grid = json.load(open(sys.argv[2]))
    members, issues = build(intent, grid)
    json.dump({"members": members, "issues": issues}, open(sys.argv[3], "w"), indent=1)
    print(f"{len(members)} members, {len(issues)} issues")
    for i in issues: print(" -", i)
