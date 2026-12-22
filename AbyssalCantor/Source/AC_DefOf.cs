using RimWorld;
using Verse;

namespace AbyssalCantor
{
    [DefOf]
    public static class AC_DefOf
    {
        // Things
        public static ThingDef AC_TideHalberd;
        public static ThingDef AC_AbyssCloak;
        public static ThingDef AC_CantorCrown;

        // Hediffs
        public static HediffDef AC_BrineMark;
        public static HediffDef AC_PressureWard;
        public static HediffDef AC_Riptide;
        public static HediffDef AC_TideGauge;

        // Flecks
        public static FleckDef AC_SlashArc;
        public static FleckDef AC_SlashArcThin;
        public static FleckDef AC_RippleRing;
        public static FleckDef AC_TideFlare;
        public static FleckDef AC_FoamBurst;
        public static FleckDef AC_MoonDisc;
        public static FleckDef AC_TideArc;
        public static FleckDef AC_SplashHit;
        public static FleckDef AC_PearlGlint;
        public static FleckDef AC_TideWisp;
        public static FleckDef AC_VeilSigil;
        public static FleckDef AC_DomeRim;
        public static FleckDef AC_Bubble;

        // Sounds
        public static SoundDef AC_Sound_Draw;
        public static SoundDef AC_Sound_Sheath;
        public static SoundDef AC_Sound_SlashLight;
        public static SoundDef AC_Sound_SlashHeavy;
        public static SoundDef AC_Sound_Step;
        public static SoundDef AC_Sound_Mark;
        public static SoundDef AC_Sound_Ward;
        public static SoundDef AC_Sound_Chain;
        public static SoundDef AC_Sound_Flare;
        public static SoundDef AC_Sound_UltCharge;
        public static SoundDef AC_Sound_UltBurst;
        public static SoundDef AC_Sound_UltFinish;
        public static SoundDef AC_Sound_CutIn;
        public static SoundDef AC_Sound_Hit;
        public static SoundDef AC_Sound_Wave;
        public static SoundDef AC_Sound_Pull;

        static AC_DefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(AC_DefOf));
        }
    }
}
