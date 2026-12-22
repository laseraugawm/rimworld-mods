# one-shot generator (note: Motes_AbyssalCantor.xml is hand-written) for Effects_AbyssalCantor.xml and Sounds_AbyssalCantor.xml
import os
root = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Defs")

# name, drawSize, color(rgba), fadeIn, solid, fadeOut, growth, shader, comment
flecks = [
 ("AC_SlashArc",     3.6, (0.35,0.95,0.85,1.0), 0.01, 0.08, 0.24, 1.4, "MoteGlow", "teal crescent slash"),
 ("AC_SlashArcThin", 3.2, (0.90,1.00,1.00,1.0), 0.01, 0.05, 0.16, 1.8, "MoteGlow", "thin white crescent"),
 ("AC_RippleRing",        3.0, (0.30,0.90,0.85,0.95),0.02, 0.30, 0.60, 3.0, "MoteGlow", "expanding tide ring"),
 ("AC_TideFlare",       2.6, (0.70,1.00,0.95,1.0), 0.01, 0.25, 0.50, 1.6, "MoteGlow", "tide flare burst"),
 ("AC_FoamBurst",        3.4, (0.45,0.36,1.00,0.95),0.02, 0.10, 0.34, 2.2, "MoteGlow", "violet foam burst"),
 ("AC_MoonDisc",       6.0, (0.02,0.10,0.20,1.0), 0.10, 0.70, 0.45, 0.2, "Transparent", "deep moon disc"),
 ("AC_TideArc",      1.8, (0.40,0.95,1.00,0.95),0.02, 0.05, 0.14, 0.3, "MoteGlow", "tide arc"),
 ("AC_SplashHit",          1.6, (0.85,1.00,1.00,1.0), 0.005,0.03, 0.12, 3.0, "MoteGlow", "hit spark"),
 ("AC_PearlGlint",         1.4, (0.90,1.00,0.98,1.0), 0.02, 0.10, 0.30, 0.6, "MoteGlow", "four point glint"),
 ("AC_TideWisp",        1.8, (0.10,0.35,0.55,0.85),0.04, 0.20, 0.50, 0.5, "Transparent", "drifting tide wisp"),
 ("AC_VeilSigil",         2.4, (0.35,0.80,1.00,0.9), 0.08, 0.80, 0.50, 0.1, "MoteGlow", "ward sigil over allies"),
 ("AC_DomeRim",          22.0, (0.30,0.85,0.90,0.8), 0.10, 1.20, 0.60, 0.05,"MoteGlow", "abyssal dome rim"),
 ("AC_Bubble",             0.7, (0.70,1.00,0.95,1.0), 0.02, 0.30, 0.60, -0.2,"MoteGlow", "floating bubble"),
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
        '    <defName>AC_AbyssalDescentDomeEffecter</defName>',
        '    <children>',
        '      <li>', '        <subEffecterClass>SubEffecter_SprayerTriggered</subEffecterClass>',
        '        <fleckDef>AC_RippleRing</fleckDef>', '        <burstCount>1</burstCount>',
        '        <scale>6.0~7.0</scale>', '      </li>',
        '      <li>', '        <subEffecterClass>SubEffecter_SprayerTriggered</subEffecterClass>',
        '        <fleckDef>AC_MoonDisc</fleckDef>', '        <burstCount>1</burstCount>',
        '        <scale>1.0~1.0</scale>', '      </li>',
        '      <li>', '        <subEffecterClass>SubEffecter_SprayerTriggered</subEffecterClass>',
        '        <fleckDef>AC_DomeRim</fleckDef>', '        <burstCount>1</burstCount>',
        '        <scale>1.0~1.0</scale>', '      </li>',
        '      <li>', '        <subEffecterClass>SubEffecter_SprayerTriggered</subEffecterClass>',
        '        <fleckDef>AC_Bubble</fleckDef>', '        <burstCount>6~10</burstCount>',
        '        <scale>0.8~1.4</scale>', '        <positionRadius>6</positionRadius>', '      </li>',
        '    </children>', '  </EffecterDef>', '</Defs>', '']
open(os.path.join(root, "Effects_AbyssalCantor.xml"), "w", encoding="utf-8", newline="\n").write("\n".join(out))

sounds = [("Draw",2,"30~38","0.96~1.05"),("Sheath",2,"26~34","0.96~1.05"),("SlashLight",4,"34~42","0.94~1.08"),
 ("SlashHeavy",2,"40~48","0.92~1.04"),("Step",3,"34~42","0.95~1.06"),("Mark",3,"30~38","0.97~1.05"),
 ("Ward",2,"32~40","0.98~1.04"),("Chain",3,"36~44","0.95~1.08"),("Flare",2,"40~48","0.94~1.04"),
 ("UltCharge",1,"44~52","1.0~1.0"),("UltBurst",1,"50~58","0.98~1.02"),("UltFinish",1,"46~54","1.0~1.0"),
 ("CutIn",1,"42~50","1.0~1.0"),("Hit",4,"32~42","0.93~1.08"),("Wave",1,"42~48","0.97~1.03"),("Pull",1,"38~44","0.97~1.03")]
out = ['<?xml version="1.0" encoding="utf-8"?>', '<Defs>']
for n, mx, vol, pit in sounds:
    out += ['  <SoundDef>', f'    <defName>AC_Sound_{n}</defName>', '    <context>MapOnly</context>',
            f'    <maxSimultaneous>{mx}</maxSimultaneous>', '    <subSounds>', '      <li>', '        <grains>',
            '          <li Class="AudioGrain_Clip">', f'            <clipPath>AC/{n}</clipPath>', '          </li>',
            '        </grains>', f'        <volumeRange>{vol}</volumeRange>', f'        <pitchRange>{pit}</pitchRange>',
            '      </li>', '    </subSounds>', '  </SoundDef>', '']
# CutIn plays over the camera view

txt = "\n".join(out)
txt = txt.replace('<pitchRange>1.0~1.0</pitchRange>\n      </li>\n    </subSounds>\n  </SoundDef>\n\n  <SoundDef>\n    <defName>AC_Sound_Hit', '<pitchRange>1.0~1.0</pitchRange>\n        <onCamera>true</onCamera>\n      </li>\n    </subSounds>\n  </SoundDef>\n\n  <SoundDef>\n    <defName>AC_Sound_Hit')
out = [txt, '</Defs>', '']
open(os.path.join(root, "Sounds_AbyssalCantor.xml"), "w", encoding="utf-8", newline="\n").write("\n".join(out))
