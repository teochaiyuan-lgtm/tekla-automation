"""TC Steel stair detailing rules (learned from SGW2A-MYD Staircase, TC model V0.3).

Generates the secondary steel of a straight-flight stair from a compact description:
flight stringers (PC2), landing joists (PC2), landing trimmers (PC2), nosing angles (L1)
and grating cleats (L75x6). Works in stair coordinates:
  u = along the flights, v = across the flights, z = absolute level.
`axis` maps (u, v) to the intent's local (x, y): "u=y" (Type 2) or "u=x" (Type 1).

Every rule carries a `basis` string so a reviewer can see where it came from.
"""

RULES = {
    "stringer_offset_from_tread_edge": 47.5,   # stringer centre line outside the 1200 tread
    "stringer_top_at_upper_tog_back_from_edge": 335,
    "stringer_low_end_past_lower_edge": 65,
    "stringer_ground_top_above_sfl": 182,      # detail 8511 "MAX 180"
    "joist_start_from_support_cl": 93,   # support beam = landing-edge beam centre line ("row")
    "joist_end_past_edge_flight_side": 401,
    "joist_end_past_edge_other_side": 250,
    "trimmer_from_edge_into_landing": 191,
    "trimmer_inset_from_joist": 10,
    "nosing_angle_from_edge_into_flight": 196,
    "nosing_angle_top_above_tos": 14,
    "cleat_inset_from_joist": 74,
    "cleat_top_above_tos": 10,
    "knees": True, "nosing_at": "arriving", "nosing_profile": "L100x10", "trimmer_on_top_landing": True,
    "knee_far_from_edge": 267, "knee_near_from_edge": 8,
    "knee_low_cl_below_tos": 241, "knee_high_cl_above_tos": 220,
}
B = "TC convention learned from SGW2A V0.3 model"


def generate(stair, member_list_marks=("PC2", "L1", "L75")):
    R = dict(RULES); R.update(stair.get("rules", {}))
    out = []
    axis = stair["axis"]

    def xy(u, v):
        return [v, u] if axis == "u=y" else [u, v]

    lands = {l["id"]: l for l in stair["landings"]}
    for f in stair["flights"]:
        v0, v1 = f["half"]
        lo, up = lands.get(f["lower"]), lands[f["upper"]]
        s_up = up["into_landing"]          # +1 / -1 along u, from the landing edge into the landing
        k = f["rise"] / f["going"]
        u_top = up["edge"] - s_up * R["stringer_top_at_upper_tog_back_from_edge"]
        z_top = up["tog"]
        if lo is None:   # starts on the ground slab
            dz = z_top - (stair["sfl"] + R["stringer_ground_top_above_sfl"])
            u_low = u_top - s_up * dz / k
        else:
            u_low = lo["edge"] - lo["into_landing"] * R["stringer_low_end_past_lower_edge"]
        z_low = z_top - abs(u_top - u_low) * k
        for v in (v0 - R["stringer_offset_from_tread_edge"], v1 + R["stringer_offset_from_tread_edge"]):
            if lo is not None and R["knees"]:   # short knee piece where the stringer leaves the lower landing
                sl = lo["into_landing"]
                ka = xy(lo["edge"] - sl * R["knee_far_from_edge"], v); kb = xy(lo["edge"] - sl * R["knee_near_from_edge"], v)
                out.append(dict(mark="PC2", type="inclined", points_are_centroid=True,
                                **{"from": ka + [lo["tos"] - R["knee_low_cl_below_tos"]]}, to=kb + [lo["tos"] + R["knee_high_cl_above_tos"]],
                                basis=f"{B}: stringer knee at foot of {f['id']}"))
            a, b = xy(u_low, v), xy(u_top, v)
            out.append(dict(mark="PC2", type="inclined", **{"from": a + [z_low]}, to=b + [z_top],
                            basis=f"{B}: stringer {f['id']}, top line through upper TOG {R['stringer_top_at_upper_tog_back_from_edge']} back from landing edge, slope {f['rise']}/{f['going']}"))
    for l in stair["landings"]:
        s = l["into_landing"]
        for h in l["halves"]:
            v0, v1 = h["v"]
            flight_side = h.get("flight_ends_here", False)
            jv = (v0 - R["stringer_offset_from_tread_edge"], v1 + R["stringer_offset_from_tread_edge"])
            u_row = l["row"] - s * 0  # beam row
            u_j0 = l["row"] - s * R["joist_start_from_support_cl"]
            u_j1 = l["edge"] - s * (R["joist_end_past_edge_flight_side"] if flight_side else R["joist_end_past_edge_other_side"])
            for v in jv:
                out.append(dict(mark="PC2", type="beam", **{"from": xy(u_j0, v)}, to=xy(u_j1, v), tos=l["tos"],
                                basis=f"{B}: landing {l['id']} joist on stringer line"))
            ut = l["edge"] + s * R["trimmer_from_edge_into_landing"]
            if l.get("top") and not R["trimmer_on_top_landing"]:
                pass
            else:
              out.append(dict(mark="PC2", type="beam", **{"from": xy(ut, v0 + R["trimmer_inset_from_joist"])},
                            to=xy(ut, v1 - R["trimmer_inset_from_joist"]), tos=l["tos"], basis=f"{B}: landing {l['id']} trimmer"))
            want = flight_side if R["nosing_at"] == "arriving" else (not flight_side and not l.get("top"))
            if want:
                un = l["edge"] - s * l.get("nosing_angle_from_edge_into_flight", R["nosing_angle_from_edge_into_flight"])  # per-landing override
                out.append(dict(mark="L1", type="beam", profile=R["nosing_profile"], **{"from": xy(un, v0 + 10)}, to=xy(un, v1 - 10),
                                tos=l["tos"] + R["nosing_angle_top_above_tos"], basis=f"{B}: L1 nosing angle at top of flight"))
    return out
