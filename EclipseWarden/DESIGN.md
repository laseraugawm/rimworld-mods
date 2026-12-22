# Vesperine — Eclipse Warden (RimWorld 1.7 / Waylith, .NET 8 build)  — 설계 계약서

원본 캐릭터 모드. 테마: 일식(검은 원반 + 황금 코로나). 색: 금 #FFC53D / 순백 / 암자 #1a1030.
모든 에이전트는 이 문서의 이름을 **그대로** 사용한다(이름이 다르면 빌드/로드가 깨진다).

- 작업 경로: C:\gpu-switch\project\EclipseWarden\   설치 경로: C:\Program Files (x86)\Steam\steamapps\common\RimWorld\Mods\EclipseWarden\
- packageId: Original.EclipseWarden, author: Original, modVersion 1.0.0, supportedVersions 1.7 (+1.6 표기만), LoadFolders: / 와 1.7
- Harmony 사용(의존성 brrainz.harmony; loadAfter harmony, Ludeon.RimWorld). 참조 DLL: Harmony `C:\Program Files (x86)\Steam\steamapps\workshop\content\294100\2009463077\1.7\Assemblies\0Harmony.dll`
- 어셈블리/네임스페이스: EclipseWarden, 출력 1.7\Assemblies\EclipseWarden.dll (csproj는 Source\EclipseWarden.csproj 참조)
- Harmony id: original.eclipsewarden

## Defs (접두어 EW_)
ThingDef: EW_EclipseSaber (근접무기, comp CompProperties_EW_Saber, 도구 verbClass EclipseWarden.Verb_MeleeAttackDamage_EW, 스킬 6종 부여),
          EW_VesperMantle (Shell 의상, 3방향 texPath Apparel/VesperMantle), EW_EclipseCirclet (머리 장식, Apparel/EclipseCirclet)
HairDef: EW_VesperineHair (Hair/VesperineHair, _south/_north/_east)
BackstoryDef(Childhood·Adulthood 각 1): EW_Backstory_Child_Observatory, EW_Backstory_Adult_Warden
TerrainDef: EW_UmbraTile, EW_CoronaTile (건설 가능 바닥)
HediffDef: EW_EclipseMark (적에게, 스택 1~3 = severity 0.34/0.67/1.0 단계, 받는 피해 증가·이동 둔화, 30초 소멸),
           EW_TotalityWard (아군, 방어력 상승 stage statOffsets, ~30초 소멸), EW_Afterglow (시전자, 이동·근접 속도 버프, ~20초 소멸)
AbilityDef 6개 (verbClass Verb_CastAbility, 아이콘 Textures/UI/<defName>.png):
 1 EW_UmbralStep      comp CompProperties_EW_UmbralStep      {int markStacks=1;}                         (대상 지점 돌진+표식)
 2 EW_CoronaFlurry    comp CompProperties_EW_CoronaFlurry    {int hits=3; float damage=14; int hitIntervalTicks=8; int markStacks=1;}
 3 EW_TotalityVeil    comp CompProperties_EW_TotalityVeil    {float radius=5.9;}                          (범위 내 아군 EW_TotalityWard)
 4 EW_PenumbraChain   comp CompProperties_EW_PenumbraChain   {int maxJumps=5; float jumpRadius=6.9; float damage=12; bool consumeMarks=true;}
 5 EW_SolarFlare      comp CompProperties_EW_SolarFlare      {float radius=4.5; float damage=22; float burnChance=0.5;}
 6 EW_Totality(궁극기) comp CompProperties_EW_Totality        {float radius=9.9; int chargeTicks=60; int domeTicks=90; float damage=38; float allyWardRadius=9.9;}
 (모든 CompProperties 클래스는 CompProperties_AbilityEffect 상속, 대응 CompAbilityEffect_EW_* 클래스, XML에서 Class="EclipseWarden.CompProperties_EW_*")
FleckDef 13 (텍스처 Textures/VFX/<defName>.png, Graphic_Fleck):
 EW_SlashCrescent, EW_SlashCrescentThin, EW_CoronaRing, EW_CoronaFlare, EW_UmbraBurst, EW_EclipseDisc, EW_LightningArc,
 EW_HitSpark, EW_GlintStar, EW_ShadowWisp, EW_WardSigil, EW_DomeRim, EW_Ember
SoundDef 14 (clipPath EW/<name>, 파일 Sounds/EW/<name>.wav):
 EW_Sound_Draw, EW_Sound_Sheath, EW_Sound_SlashLight, EW_Sound_SlashHeavy, EW_Sound_Step, EW_Sound_Mark, EW_Sound_Ward,
 EW_Sound_Chain, EW_Sound_Flare, EW_Sound_UltCharge, EW_Sound_UltBurst, EW_Sound_UltFinish, EW_Sound_CutIn, EW_Sound_Hit
 (SoundDef defName == 위 이름, wav 파일명은 EW_Sound_ 를 뺀 이름: Draw.wav, Sheath.wav, SlashLight.wav ...)
EffecterDef: EW_TotalityDomeEffecter (선택)

## C# (Source/, namespace EclipseWarden)
- EW_DefOf [DefOf] : 위 Fleck/Sound/Hediff/Thing 전부 static 필드
- EWSettings : ModSettings { bool showCutIn=true; bool playSfx=true; bool friendlyFire=false; float vignette=0.6f; float vfxScale=1f; int markMaxStacks=3; }, EWMod : Mod (SettingsCategory "Vesperine — Eclipse Warden", DoSettingsWindowContents, static EWSettings S)
- EWBootstrap : [StaticConstructorOnStartup] → new Harmony("original.eclipsewarden").PatchAll()
- Harmony 패치: (a) Verb_MeleeAttackDamage.ApplyMeleeDamageToTarget Postfix: 시전자가 EW_EclipseSaber 장비 시 대상에 EW_EclipseMark 스택 +1 + HitSpark/Hit sound.
  (b) Pawn_HealthTracker.PreApplyDamage Prefix: 대상에 EW_EclipseMark 있으면 dinfo 피해량을 스택별 +10%/+20%/+30%.
- EWMarks (static): AddStack(Pawn target, Pawn instigator, int n), GetStacks(Pawn), ConsumeAll(Pawn)
- EWFx (static): Fleck(Map, Vector3, FleckDef, scale, rotation), Sfx(SoundDef, IntVec3, Map) — settings(vfxScale, playSfx) 반영
- CompProperties_EW_Saber / CompEW_Saber : 장착 중 오라 틱, 징집 시 Draw sound+GlintStar
- Verb_MeleeAttackDamage_EW : Verb_MeleeAttackDamage — 타격 시 SlashCrescent/HitSpark 연출
- 6개 CompAbilityEffect_EW_* (위 계약대로), 시전 결과 타이밍은 MapComponent EW_SequenceManager(틱 큐)로 구현
- EW_CutInManager : GameComponent — 궁극기 컷인(Textures/VFX/EW_CutInBanner → 코드에서 ContentFinder<Texture2D>.Get("VFX/EW_CutInBanner")), 비네팅, settings.showCutIn
- 필수: dotnet build -c Release 경고/오류 0 (NoWarn MSB3277;CS0169;CS0649 허용)

## 텍스처/에셋 파일 목록 (에셋 담당이 생성)
Textures/VFX/<Fleck 13개>.png (RGBA), Textures/VFX/EW_CutInBanner.png (16:9), Textures/Weapons/EclipseSaber.png,
Textures/Apparel/VesperMantle_{south,north,east}.png, EclipseCirclet_{south,north,east}.png, Textures/Hair/VesperineHair_{south,north,east}.png,
Textures/UI/EW_<Ability defName 6개>.png, Textures/Terrain/EW_UmbraTile.png, EW_CoronaTile.png, About/Preview.png(640x360)
