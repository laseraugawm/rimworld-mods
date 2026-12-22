"""Validate EclipseWarden XML files and cross-check defNames against DESIGN.md contract."""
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
 "ThingDef": ["EW_EclipseSaber", "EW_VesperMantle", "EW_EclipseCirclet"],
 "HairDef": ["EW_VesperineHair"],
 "BackstoryDef": ["EW_Backstory_Child_Observatory", "EW_Backstory_Adult_Warden"],
 "TerrainDef": ["EW_UmbraTile", "EW_CoronaTile"],
 "HediffDef": ["EW_EclipseMark", "EW_TotalityWard", "EW_Afterglow"],
 "AbilityDef": ["EW_UmbralStep", "EW_CoronaFlurry", "EW_TotalityVeil", "EW_PenumbraChain", "EW_SolarFlare", "EW_Totality"],
 "FleckDef": ["EW_SlashCrescent","EW_SlashCrescentThin","EW_CoronaRing","EW_CoronaFlare","EW_UmbraBurst","EW_EclipseDisc",
              "EW_LightningArc","EW_HitSpark","EW_GlintStar","EW_ShadowWisp","EW_WardSigil","EW_DomeRim","EW_Ember"],
 "SoundDef": ["EW_Sound_"+n for n in "Draw Sheath SlashLight SlashHeavy Step Mark Ward Chain Flare UltCharge UltBurst UltFinish CutIn Hit".split()],
 "EffecterDef": ["EW_TotalityDomeEffecter"],
}
for t, names in contract.items():
    have = defs.get(t, set())
    for n in names:
        if n not in have: err(f"missing {t} {n}")
    for n in have - set(names): print(f"note: extra {t} {n}")
    print(f"{t}: {len(have & set(names))}/{len(names)}")

# 3. comp classes per ability
comp_cls = {"EW_UmbralStep":"CompProperties_EW_UmbralStep","EW_CoronaFlurry":"CompProperties_EW_CoronaFlurry",
 "EW_TotalityVeil":"CompProperties_EW_TotalityVeil","EW_PenumbraChain":"CompProperties_EW_PenumbraChain",
 "EW_SolarFlare":"CompProperties_EW_SolarFlare","EW_Totality":"CompProperties_EW_Totality"}
fields = {"EW_UmbralStep":["markStacks"],"EW_CoronaFlurry":["hits","damage","hitIntervalTicks","markStacks"],
 "EW_TotalityVeil":["radius"],"EW_PenumbraChain":["maxJumps","jumpRadius","damage","consumeMarks"],
 "EW_SolarFlare":["radius","damage","burnChance"],"EW_Totality":["radius","chargeTicks","domeTicks","damage","allyWardRadius"]}
refs_abilities = set(); weapon_ok = False
for p, r in trees.items():
    for el in r.iter():
        if el.tag == "AbilityDef":
            dn = el.findtext("defName")
            if dn in comp_cls:
                li = el.find("comps/li")
                if li is None or li.get("Class") != "EclipseWarden." + comp_cls[dn]:
                    err(f"{dn}: comp Class mismatch")
                else:
                    for f in fields[dn]:
                        if li.find(f) is None: err(f"{dn}: missing field {f}")
                if el.findtext("verbProperties/verbClass") != "Verb_CastAbility": err(f"{dn}: verbClass")
                icon = el.findtext("iconPath")
                if icon != "UI/" + dn: err(f"{dn}: iconPath {icon}")
        if el.tag == "ThingDef" and el.findtext("defName") == "EW_EclipseSaber":
            for li in el.findall("comps/li"):
                if li.get("Class") == "CompProperties_EquippableAbility": refs_abilities.add(li.findtext("abilityDef"))
            # Tool has no verbProperties field in RimWorld 1.7: it must not appear inside <tools>
            weapon_ok = not el.findall("tools/li/verbProperties")
            if not any(li.get("Class") == "EclipseWarden.CompProperties_EW_Saber" for li in el.findall("comps/li")):
                err("saber missing CompProperties_EW_Saber")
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
        if el.tag in ("fleckDef", "abilityDef") and el.text and el.text.startswith("EW_") and el.text not in allnames:
            err(f"unresolved ref <{el.tag}>{el.text}")
# fleck/sound textures & clipPaths follow naming contract
for p, r in trees.items():
    for el in r.iter("FleckDef"):
        dn = el.findtext("defName")
        if el.findtext("graphicData/texPath") != "VFX/" + dn: err(f"{dn}: texPath")
    for el in r.iter("SoundDef"):
        dn = el.findtext("defName"); cp = el.findtext(".//clipPath")
        if cp != "EW/" + dn[len("EW_Sound_"):]: err(f"{dn}: clipPath {cp}")

# 5. keyed + definjected
def keys(path):
    return {c.tag for c in ET.parse(path).getroot()}
en = keys(os.path.join(ROOT, "Languages/English/Keyed/EW_Keys.xml"))
ko = keys(os.path.join(ROOT, "Languages/Korean/Keyed/EW_Keys.xml"))
print(f"Keyed: en={len(en)} ko={len(ko)}")
if en != ko: err(f"Keyed mismatch: {sorted(en ^ ko)}")
if len(en) < 12: err("fewer than 12 keys")
for k in ["EW_Settings_ShowCutIn","EW_Settings_PlaySfx","EW_Settings_FriendlyFire","EW_Settings_Vignette","EW_Settings_VfxScale","EW_Settings_MarkMaxStacks"]:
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
assert a.findtext("packageId") == "Original.EclipseWarden", "packageId"
if a.findtext("modDependencies/li/packageId") != "brrainz.harmony": err("harmony dependency")
if "1.7" not in [x.text for x in a.findall("supportedVersions/li")]: err("1.7 not supported")
print("RESULT:", "FAIL" if errors else "OK", f"({len(errors)} errors)")
sys.exit(1 if errors else 0)
