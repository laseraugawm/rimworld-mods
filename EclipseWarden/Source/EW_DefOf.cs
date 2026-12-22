using RimWorld;
using Verse;

namespace EclipseWarden
{
    [DefOf]
    public static class EW_DefOf
    {
        // Things
        public static ThingDef EW_EclipseSaber;
        public static ThingDef EW_VesperMantle;
        public static ThingDef EW_EclipseCirclet;

        // Hediffs
        public static HediffDef EW_EclipseMark;
        public static HediffDef EW_TotalityWard;
        public static HediffDef EW_Afterglow;

        // Flecks
        public static FleckDef EW_SlashCrescent;
        public static FleckDef EW_SlashCrescentThin;
        public static FleckDef EW_CoronaRing;
        public static FleckDef EW_CoronaFlare;
        public static FleckDef EW_UmbraBurst;
        public static FleckDef EW_EclipseDisc;
        public static FleckDef EW_LightningArc;
        public static FleckDef EW_HitSpark;
        public static FleckDef EW_GlintStar;
        public static FleckDef EW_ShadowWisp;
        public static FleckDef EW_WardSigil;
        public static FleckDef EW_DomeRim;
        public static FleckDef EW_Ember;

        // Sounds
        public static SoundDef EW_Sound_Draw;
        public static SoundDef EW_Sound_Sheath;
        public static SoundDef EW_Sound_SlashLight;
        public static SoundDef EW_Sound_SlashHeavy;
        public static SoundDef EW_Sound_Step;
        public static SoundDef EW_Sound_Mark;
        public static SoundDef EW_Sound_Ward;
        public static SoundDef EW_Sound_Chain;
        public static SoundDef EW_Sound_Flare;
        public static SoundDef EW_Sound_UltCharge;
        public static SoundDef EW_Sound_UltBurst;
        public static SoundDef EW_Sound_UltFinish;
        public static SoundDef EW_Sound_CutIn;
        public static SoundDef EW_Sound_Hit;

        static EW_DefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(EW_DefOf));
        }
    }
}
