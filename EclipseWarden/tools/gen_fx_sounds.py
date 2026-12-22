# one-shot generator for Effects_EclipseWarden.xml and Sounds_EclipseWarden.xml
import os
root = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Defs")

# name, drawSize, color(rgba), fadeIn, solid, fadeOut, growth, shader, comment
flecks = [
 ("EW_SlashCrescent",     3.6, (1.00,0.77,0.24,1.0), 0.01, 0.08, 0.24, 1.4, "MoteGlow", "golden crescent slash"),
 ("EW_SlashCrescentThin", 3.2, (1.00,1.00,1.00,1.0), 0.01, 0.05, 0.16, 1.8, "MoteGlow", "thin white crescent"),
 ("EW_CoronaRing",        3.0, (1.00,0.80,0.30,0.95),0.02, 0.30, 0.60, 3.0, "MoteGlow", "expanding corona ring"),
 ("EW_CoronaFlare",       2.6, (1.00,0.90,0.55,1.0), 0.01, 0.25, 0.50, 1.6, "MoteGlow", "solar flare burst"),
 ("EW_UmbraBurst",        3.4, (0.42,0.24,0.78,0.95),0.02, 0.10, 0.34, 2.2, "MoteGlow", "umbral violet burst"),
 ("EW_EclipseDisc",       6.0, (0.10,0.06,0.19,1.0), 0.10, 0.70, 0.45, 0.2, "Transparent", "black eclipse disc"),
 ("EW_LightningArc",      1.8, (1.00,0.85,0.35,0.95),0.02, 0.05, 0.14, 0.3, "MoteGlow", "chain lightning arc"),
 ("EW_HitSpark",          1.6, (1.00,0.95,0.75,1.0), 0.005,0.03, 0.12, 3.0, "MoteGlow", "hit spark"),
 ("EW_GlintStar",         1.4, (1.00,1.00,0.90,1.0), 0.02, 0.10, 0.30, 0.6, "MoteGlow", "four point glint"),
 ("EW_ShadowWisp",        1.8, (0.30,0.18,0.50,0.85),0.04, 0.20, 0.50, 0.5, "Transparent", "drifting shadow wisp"),
 ("EW_WardSigil",         2.4, (1.00,0.77,0.24,0.9), 0.08, 0.80, 0.50, 0.1, "MoteGlow", "ward sigil over allies"),
 ("EW_DomeRim",          22.0, (1.00,0.85,0.40,0.8), 0.10, 1.20, 0.60, 0.05,"MoteGlow", "totality dome rim"),
 ("EW_Ember",             0.7, (1.00,0.70,0.20,1.0), 0.02, 0.30, 0.60, -0.2,"MoteGlow", "floating ember"),
]
out = ['<?xml version="1.0" encoding="utf-8"?>', '<Defs>']
for n, sz, c, fi, so, fo, g, sh, cm in flecks:
    tex = "VFX/" + n
    out += [f'  <!-- {cm} -->',
            '  <FleckDef ParentName="FleckBase_Thrown">',
            f'    <defName>{n}</defName>',
            '    <graphicData>',
            f'      <texPath>{tex}</texPath>',
            '      <graphicClass>Graphic_Fleck</graphicClass>',
            f'      <shaderType>{sh}</shaderType>',
            f'      <drawSize>({sz}, {sz})</drawSize>',
            f'      <color>({c[0]}, {c[1]}, {c[2]}, {c[3]})</color>',
            '    </graphicData>',
            '    <altitudeLayer>MoteOverhead</altitudeLayer>',
            f'    <fadeInTime>{fi}</fadeInTime>',
            f'    <solidTime>{so}</solidTime>',
            f'    <fadeOutTime>{fo}</fadeOutTime>',
            f'    <growthRate>{g}</growthRate>',
            '  </FleckDef>', '']
out += ['  <EffecterDef>',
        '    <defName>EW_TotalityDomeEffecter</defName>',
        '    <children>',
        '      <li>', '        <subEffecterClass>SubEffecter_SprayerTriggered</subEffecterClass>',
        '        <fleckDef>EW_CoronaRing</fleckDef>', '        <burstCount>1</burstCount>',
        '        <scale>6.0~7.0</scale>', '      </li>',
        '      <li>', '        <subEffecterClass>SubEffecter_SprayerTriggered</subEffecterClass>',
        '        <fleckDef>EW_EclipseDisc</fleckDef>', '        <burstCount>1</burstCount>',
        '        <scale>1.0~1.0</scale>', '      </li>',
        '      <li>', '        <subEffecterClass>SubEffecter_SprayerTriggered</subEffecterClass>',
        '        <fleckDef>EW_DomeRim</fleckDef>', '        <burstCount>1</burstCount>',
        '        <scale>1.0~1.0</scale>', '      </li>',
        '      <li>', '        <subEffecterClass>SubEffecter_SprayerTriggered</subEffecterClass>',
        '        <fleckDef>EW_Ember</fleckDef>', '        <burstCount>6~10</burstCount>',
        '        <scale>0.8~1.4</scale>', '        <positionRadius>6</positionRadius>', '      </li>',
        '    </children>', '  </EffecterDef>', '</Defs>', '']
open(os.path.join(root, "Effects_EclipseWarden.xml"), "w", encoding="utf-8", newline="\n").write("\n".join(out))

sounds = [("Draw",2,"30~38","0.96~1.05"),("Sheath",2,"26~34","0.96~1.05"),("SlashLight",4,"34~42","0.94~1.08"),
 ("SlashHeavy",2,"40~48","0.92~1.04"),("Step",3,"34~42","0.95~1.06"),("Mark",3,"30~38","0.97~1.05"),
 ("Ward",2,"32~40","0.98~1.04"),("Chain",3,"36~44","0.95~1.08"),("Flare",2,"40~48","0.94~1.04"),
 ("UltCharge",1,"44~52","1.0~1.0"),("UltBurst",1,"50~58","0.98~1.02"),("UltFinish",1,"46~54","1.0~1.0"),
 ("CutIn",1,"42~50","1.0~1.0"),("Hit",4,"32~42","0.93~1.08")]
out = ['<?xml version="1.0" encoding="utf-8"?>', '<Defs>']
for n, mx, vol, pit in sounds:
    out += ['  <SoundDef>', f'    <defName>EW_Sound_{n}</defName>', '    <context>MapOnly</context>',
            f'    <maxSimultaneous>{mx}</maxSimultaneous>', '    <subSounds>', '      <li>', '        <grains>',
            '          <li Class="AudioGrain_Clip">', f'            <clipPath>EW/{n}</clipPath>', '          </li>',
            '        </grains>', f'        <volumeRange>{vol}</volumeRange>', f'        <pitchRange>{pit}</pitchRange>',
            '      </li>', '    </subSounds>', '  </SoundDef>', '']
out += ['</Defs>', '']
open(os.path.join(root, "Sounds_EclipseWarden.xml"), "w", encoding="utf-8", newline="\n").write("\n".join(out))
