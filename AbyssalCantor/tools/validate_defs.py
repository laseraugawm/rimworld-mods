"""Validate AbyssalCantor XML files and cross-check defNames against DESIGN.md contract."""
import os, sys, xml.etree.ElementTree as ET

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
errors = []

def err(m): errors.append(m); print("ERROR:", m)

# 1. parse every XML
xmls = []
for d, _, fs in os.walk(ROOT):
    for f in fs:
        if f.endswith(".xml"):
            xmls.append(os.path.join(d, f))
trees = {}
for p in xmls:
    try:
        trees[p] = ET.parse(p).getroot()
    except ET.ParseError as e:
        err(f"parse {os.path.relpath(p, ROOT)}: {e}")
print(f"parsed {len(trees)}/{len(xmls)} xml files")

# 2. collect defs
defs = {}  # type -> set(defName)
for p, r in trees.items():
    if "Defs" + os.sep not in os.path.relpath(p, ROOT) + "" or os.path.relpath(p, ROOT).startswith("Languages"):
        continue
    if r.tag != "Defs": continue
    for el in r:
        dn = el.findtext("defName")
        if dn: defs.setdefault(el.tag, set()).add(dn)
        else: err(f"{el.tag} without defName in {os.path.basename(p)}")

contract = {
 "ThingDef": ["AC_TideHalberd", "AC_AbyssCloak", "AC_CantorCrown"],
 "HairDef": ["AC_CantorHair"],
 "BackstoryDef": ["AC_Backstory_Child_Lighthouse", "AC_Backstory_Adult_Cantor"],
 "TerrainDef": ["AC_AbyssTile", "AC_PearlTile"],
 "HediffDef": ["AC_BrineMark", "AC_PressureWard", "AC_Riptide", "AC_TideGauge"],
 "AbilityDef": ["AC_UndertowStep", "AC_TidalLance", "AC_PressureVeil", "AC_RiftChain", "AC_Maelstrom", "AC_AbyssalDescent"],
 "FleckDef": ["AC_SlashArc","AC_SlashArcThin","AC_RippleRing","AC_TideFlare","AC_FoamBurst","AC_MoonDisc",
              "AC_TideArc","AC_SplashHit","AC_PearlGlint","AC_TideWisp","AC_VeilSigil","AC_DomeRim","AC_Bubble"],
 "SoundDef": ["AC_Sound_"+n for n in "Draw Sheath SlashLight SlashHeavy Step Mark Ward Chain Flare UltCharge UltBurst UltFinish CutIn Hit Wave Pull".split()],
 "EffecterDef": ["AC_AbyssalDescentDomeEffecter"],
}
for t, names in contract.items():
    have = defs.get(t, set())
    for n in names:
        if n not in have: err(f"missing {t} {n}")
    for n in have - set(names): print(f"note: extra {t} {n}")
    print(f"{t}: {len(have & set(names))}/{len(names)}")

# 3. comp classes per ability
comp_cls = {"AC_UndertowStep":"CompProperties_AC_UndertowStep","AC_TidalLance":"CompProperties_AC_TidalLance",
 "AC_PressureVeil":"CompProperties_AC_PressureVeil","AC_RiftChain":"CompProperties_AC_RiftChain",
 "AC_Maelstrom":"CompProperties_AC_Maelstrom","AC_AbyssalDescent":"CompProperties_AC_AbyssalDescent"}
fields = {"AC_UndertowStep":["markStacks"],"AC_TidalLance":["hits","damage","hitIntervalTicks","markStacks"],
 "AC_PressureVeil":["radius"],"AC_RiftChain":["maxJumps","jumpRadius","damage","consumeMarks"],
 "AC_Maelstrom":["radius","damage","burnChance"],"AC_AbyssalDescent":["radius","chargeTicks","domeTicks","damage","allyWardRadius"]}
refs_abilities = set(); weapon_ok = False
for p, r in trees.items():
    for el in r.iter():
        if el.tag == "AbilityDef":
            dn = el.findtext("defName")
            if dn in comp_cls:
                li = el.find("comps/li")
                if li is None or li.get("Class") != "AbyssalCantor." + comp_cls[dn]:
                    err(f"{dn}: comp Class mismatch")
                else:
                    for f in fields[dn]:
                        if li.find(f) is None: err(f"{dn}: missing field {f}")
                if el.findtext("verbProperties/verbClass") != "Verb_CastAbility": err(f"{dn}: verbClass")
                icon = el.findtext("iconPath")
                if icon != "UI/" + dn: err(f"{dn}: iconPath {icon}")
        if el.tag == "ThingDef" and el.findtext("defName") == "AC_TideHalberd":
            for li in el.findall("comps/li"):
                if li.get("Class") == "CompProperties_EquippableAbility": refs_abilities.add(li.findtext("abilityDef"))
            # Tool has no verbProperties field in RimWorld 1.7: it must not appear inside <tools>
            weapon_ok = not el.findall("tools/li/verbProperties")
            if not any(li.get("Class") == "AbyssalCantor.CompProperties_AC_Halberd" for li in el.findall("comps/li")):
                err("halberd missing CompProperties_AC_Halberd")
if refs_abilities != set(contract["AbilityDef"]): err(f"saber abilities mismatch: {sorted(refs_abilities)}")
if not weapon_ok: err("saber tools must not contain <verbProperties> (not a field of Tool)")
# text fields must be plain text: child elements such as <i> break string parsing ("more than one child node")
for p, r in trees.items():
    for tag in ("description", "label"):
        for el in r.iter(tag):
            if len(list(el)): err(f"{os.path.relpath(p, ROOT)}: <{tag}> contains child elements")
    if "DefInjected" in p:
        for el in r.iter():
            if len(list(el)) and el.tag.endswith(".description"): err(f"{os.path.relpath(p, ROOT)}: {el.tag} contains child elements")

# 4. cross refs: fleck / sound / ability / hediff names mentioned in Defs must exist
allnames = set().union(*defs.values())
for p, r in trees.items():
    if not os.path.relpath(p, ROOT).startswith("Defs"): continue
    for el in r.iter():
        if el.tag in ("fleckDef", "abilityDef") and el.text and el.text.startswith("AC_") and el.text not in allnames:
            err(f"unresolved ref <{el.tag}>{el.text}")
# fleck/sound textures & clipPaths follow naming contract
for p, r in trees.items():
    for el in r.iter("FleckDef"):
        dn = el.findtext("defName")
        if el.findtext("graphicData/texPath") != "VFX/" + dn: err(f"{dn}: texPath")
    for el in r.iter("SoundDef"):
        dn = el.findtext("defName"); cp = el.findtext(".//clipPath")
        if cp != "AC/" + dn[len("AC_Sound_"):]: err(f"{dn}: clipPath {cp}")

# 5. keyed + definjected
def keys(path):
    return {c.tag for c in ET.parse(path).getroot()}
en = keys(os.path.join(ROOT, "Languages/English/Keyed/AC_Keys.xml"))
ko = keys(os.path.join(ROOT, "Languages/Korean/Keyed/AC_Keys.xml"))
print(f"Keyed: en={len(en)} ko={len(ko)}")
if en != ko: err(f"Keyed mismatch: {sorted(en ^ ko)}")
for k in ["AC_TideGauge","AC_TideGaugeDesc","AC_NeedTide","AC_VeilShelters","AC_Msg_UltCast","AC_Msg_MarkStacks"]:
    if k not in en: err(f"missing key {k}")
inj = {}
for d, _, fs in os.walk(os.path.join(ROOT, "Languages/Korean/DefInjected")):
    for f in fs:
        t = os.path.basename(d)
        for c in ET.parse(os.path.join(d, f)).getroot():
            inj.setdefault(t, set()).add(c.tag)
for t, names in contract.items():
    if t in ("FleckDef","SoundDef","EffecterDef"): continue
    for n in names:
        if n + ".label" not in inj.get(t, set()) and not (t=="BackstoryDef" and n + ".title" in inj.get(t,set())):
            err(f"DefInjected missing {t} {n}")
for t, ks in inj.items():  # every injection must target an existing def
    for k in ks:
        dn = k.split(".")[0]
        if dn not in defs.get(t, set()): err(f"DefInjected {t}/{k}: no such def")
print("DefInjected:", {t: len(v) for t, v in inj.items()})

# 6. About
a = trees[os.path.join(ROOT, "About", "About.xml")]
assert a.findtext("packageId") == "Original.AbyssalCantor", "packageId"
if a.findtext("modDependencies/li/packageId") != "brrainz.harmony": err("harmony dependency")
if "1.7" not in [x.text for x in a.findall("supportedVersions/li")]: err("1.7 not supported")
# 7. every texture / sound / flipbook the Defs name must exist on disk
tex = os.path.join(ROOT, "Textures")
def need(rel, what):
    p = os.path.join(tex, rel + ".png")
    if not os.path.exists(p): err(f"missing texture {rel}.png ({what})")
for p, r in trees.items():
    if not os.path.relpath(p, ROOT).startswith("Defs"): continue
    for el in r.iter("ThingDef"):
        ext = el.find("modExtensions/li")
        if ext is not None and ext.get("Class") == "AbyssalCantor.FlipbookExt":
            folder = ext.findtext("folder")
            n = len([f for f in os.listdir(os.path.join(tex, folder)) if f.endswith(".png")]) if os.path.isdir(os.path.join(tex, folder)) else 0
            print(f"flipbook {el.findtext('defName')}: {n} frames")
            if n < 4: err(f"{el.findtext('defName')}: only {n} frames in {folder}")
            need(el.findtext("graphicData/texPath"), el.findtext("defName"))
    for el in r.iter("FleckDef"): need(el.findtext("graphicData/texPath"), el.findtext("defName"))
    for el in r.iter("AbilityDef"): need(el.findtext("iconPath"), el.findtext("defName"))
    for el in r.iter("TerrainDef"): need(el.findtext("texturePath"), el.findtext("defName"))
    for el in r.iter("SoundDef"):
        wav = os.path.join(ROOT, "Sounds", el.findtext(".//clipPath") + ".wav")
        if not os.path.exists(wav): err(f"missing sound {wav}")
cut = [f for f in os.listdir(os.path.join(tex, "UI", "CutIn"))] if os.path.isdir(os.path.join(tex, "UI", "CutIn")) else []
print("cut-in frames:", len(cut))
if len(cut) < 24: err("cut-in flipbook has fewer than 24 frames")
print("RESULT:", "FAIL" if errors else "OK", f"({len(errors)} errors)")
sys.exit(1 if errors else 0)
