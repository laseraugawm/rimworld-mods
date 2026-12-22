using UnityEngine;
using Verse;

namespace EclipseWarden
{
    public class EWSettings : ModSettings
    {
        public bool showCutIn = true;
        public bool playSfx = true;
        public bool friendlyFire = false;
        public float vignette = 0.6f;
        public float vfxScale = 1f;
        public int markMaxStacks = 3;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref showCutIn, "showCutIn", true);
            Scribe_Values.Look(ref playSfx, "playSfx", true);
            Scribe_Values.Look(ref friendlyFire, "friendlyFire", false);
            Scribe_Values.Look(ref vignette, "vignette", 0.6f);
            Scribe_Values.Look(ref vfxScale, "vfxScale", 1f);
            Scribe_Values.Look(ref markMaxStacks, "markMaxStacks", 3);
        }

        public void Clamp()
        {
            vignette = Mathf.Clamp01(vignette);
            vfxScale = Mathf.Clamp(vfxScale, 0.4f, 2f);
            markMaxStacks = Mathf.Clamp(markMaxStacks, 1, 3);
        }
    }

    public class EWMod : Mod
    {
        public static EWSettings S { get; private set; }

        public EWMod(ModContentPack content) : base(content)
        {
            S = GetSettings<EWSettings>();
            S.Clamp();
        }

        public override string SettingsCategory() => "Vesperine \u2014 Eclipse Warden";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var ls = new Listing_Standard();
            ls.Begin(inRect);

            ls.CheckboxLabeled("Ultimate cut-in banner (궁극기 컷인 배너)", ref S.showCutIn,
                "Shows the full-width banner when Totality is cast.\n궁극기 시전 시 화면 가로 배너를 표시합니다.");
            ls.CheckboxLabeled("Play custom sound effects (전용 효과음)", ref S.playSfx,
                "Plays the mod's own synthesized sounds for abilities and strikes.\n능력/타격 전용 효과음을 재생합니다.");
            ls.CheckboxLabeled("Friendly fire (아군 피해 허용)", ref S.friendlyFire,
                "If enabled, area abilities (Solar Flare, Totality, Penumbra Chain) also hit non-hostile pawns.\n켜면 범위기가 적대적이지 않은 대상도 타격합니다.");

            ls.GapLine();
            ls.Label("Darkness / vignette strength (암전 강도): " + S.vignette.ToString("0.00"));
            S.vignette = ls.Slider(S.vignette, 0f, 1f);

            ls.Label("Effect scale (이펙트 크기): " + S.vfxScale.ToString("0.00") + "x");
            S.vfxScale = ls.Slider(S.vfxScale, 0.4f, 2f);

            ls.Label("Max Eclipse Mark stacks (표식 최대 중첩): " + S.markMaxStacks);
            S.markMaxStacks = Mathf.RoundToInt(ls.Slider(S.markMaxStacks, 1f, 3f));

            ls.Gap();
            if (ls.ButtonText("Reset to defaults (기본값)"))
            {
                S.showCutIn = true; S.playSfx = true; S.friendlyFire = false;
                S.vignette = 0.6f; S.vfxScale = 1f; S.markMaxStacks = 3;
            }
            ls.End();
            S.Clamp();
            base.DoSettingsWindowContents(inRect);
        }
    }
}
