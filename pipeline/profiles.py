"""Profile catalog: drawing labels -> Tekla profile names, plus section depth (mm) for centroid checks.
Depths are BS 4-1 nominal values. Add rows as new projects need them."""
import re

# tekla_name: depth h (mm), flange width b (mm)
CATALOG = {
    "UB356*254*91": (363.4, 253.0),
    "UB356*171*45": (351.4, 171.1),
    "UB203*102*23": (203.2, 101.8),
    "UB686*254*152": (687.5, 254.5),
    "UC254*254*89": (260.3, 256.3),
    "UC152*152*37": (161.8, 154.4),
    "UC152*152*30": (157.6, 152.9),
    "UC152*152*23": (152.4, 152.2),
    "C-250X90X9X13": (250.0, 90.0),
    "L100*100*10": (100.0, 100.0),
    "L100x10": (100.0, 100.0),      # TC nosing angle profile name (SGW2A model only)
    "L75x6": (75.0, 75.0),
}

# Section series that exist; used to catch typos such as "UC 245x254x89"
VALID_SERIES = {"UB": {"356*254", "356*171", "203*102", "686*254"}, "UC": {"254*254", "152*152"}}


def normalise(label: str):
    """Return (tekla_name, issue_or_None) for a drawing label like 'UB 356x254x91 kg/m' or 'TFC 250x90x34.6 kg/m'."""
    s = label.upper().replace("KG/M", "").replace(" ", "")
    m = re.match(r"^(UB|UC)(\d+)X(\d+)X(\d+)", s)
    if m:
        fam, d, b, w = m.groups()
        name = f"{fam}{d}*{b}*{w}"
        if f"{d}*{b}" not in VALID_SERIES[fam]:
            # common typo: depth digits transposed (245 vs 254)
            for ser in VALID_SERIES[fam]:
                if ser.endswith("*" + b) and sorted(ser.split("*")[0]) == sorted(d):
                    fixed = f"{fam}{ser}*{w}"
                    return fixed, f"Drawing label '{label}' is not a real section; assumed {fixed}. Confirm with engineer."
            return name, f"Drawing label '{label}' not found in catalog."
        return name, None
    if s.startswith("TFC250X90"):
        return "C-250X90X9X13", None
    m = re.match(r"^ANGLE(\d+)X(\d+)X(\d+)", s)
    if m:
        return f"L{m.group(1)}*{m.group(2)}*{m.group(3)}", None
    return label, f"Unrecognised profile label '{label}'."


# Names used in a TC source model that a fresh model catalog may not hold.
# gen_macro writes the catalog name; built/compare JSON keep the source name.
TEKLA_CATALOG_ALIAS = {
    "L100x10": "L100*100*10",   # same section; L100x10 missing from TEST model catalog (run-v2, 2026-12-09)
}


def catalog_name(profile):
    return TEKLA_CATALOG_ALIAS.get(profile, profile)
