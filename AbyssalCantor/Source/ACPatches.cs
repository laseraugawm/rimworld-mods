using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AbyssalCantor
{
    /// <summary>Melee hits made with the Tidecaller Halberd build Tide and stack Brine Mark and play hit feedback.</summary>
    [HarmonyPatch(typeof(Verb_MeleeAttackDamage), "ApplyMeleeDamageToTarget")]
    public static class Patch_MeleeApplyMark
    {
        private static int combo;

        public static void Postfix(Verb_MeleeAttackDamage __instance, LocalTargetInfo target)
        {
            try
            {
                Pawn caster = __instance?.CasterPawn;
                if (caster == null || AC_DefOf.AC_TideHalberd == null) return;
                if (caster.equipment?.Primary?.def != AC_DefOf.AC_TideHalberd) return;
                Pawn victim = target.Thing as Pawn;
                if (victim == null || victim.Dead || victim.Map == null) return;
                if (!ACUtil.IsEnemy(caster, victim)) return;

                ACMarks.AddStack(victim, caster, 1);
                ACTide.Add(caster, 6f);
                ACFx.Fleck(victim.Map, victim.DrawPos, AC_DefOf.AC_SplashHit, Rand.Range(0.8f, 1.1f), Rand.Range(0f, 360f));
                ACFx.Sfx(AC_DefOf.AC_Sound_Hit, victim.Position, victim.Map);

                // crescent slash feedback on every saber hit (a 4-hit combo cycle, the 4th one heavier)
                int c = combo++ % 4;
                float rot = c == 0 ? 0f : c == 1 ? 90f : c == 2 ? -40f : 50f;
                bool heavy = c == 3;
                ACFx.Flip(victim.Map, victim.DrawPos, AC_MoteDefOf.AC_Mote_SlashArc, Rand.Range(1.7f, 2.1f) * (heavy ? 1.35f : 1f), rot);
                if (heavy) ACFx.Flip(victim.Map, victim.DrawPos, AC_MoteDefOf.AC_Mote_Burst, 1.8f, rot);
                if (c % 2 == 1) ACFx.Fleck(victim.Map, victim.DrawPos, AC_DefOf.AC_SlashArcThin, Rand.Range(1.1f, 1.4f), rot + 25f);
                ACFx.Sfx(heavy ? AC_DefOf.AC_Sound_SlashHeavy : AC_DefOf.AC_Sound_SlashLight, victim.Position, victim.Map);
            }
            catch (Exception ex)
            {
                Log.Warning("[AbyssalCantor] melee mark patch error: " + ex.Message);
            }
        }
    }

    /// <summary>Marked pawns take +10% / +20% / +30% damage depending on stacks.</summary>
    [HarmonyPatch(typeof(Pawn_HealthTracker), "PreApplyDamage")]
    public static class Patch_MarkDamageAmp
    {
        public static void Prefix(Pawn_HealthTracker __instance, ref DamageInfo dinfo, Pawn ___pawn)
        {
            try
            {
                if (___pawn == null || AC_DefOf.AC_BrineMark == null) return;
                int stacks = ACMarks.GetStacks(___pawn);
                if (stacks <= 0) return;
                float mult = 1f + 0.1f * stacks;
                dinfo.SetAmount(dinfo.Amount * mult);
            }
            catch (Exception ex)
            {
                Log.Warning("[AbyssalCantor] damage amp patch error: " + ex.Message);
            }
        }
    }

    /// <summary>Adds the Tide gauge next to the halberd wielder's skill buttons.</summary>
    [HarmonyPatch(typeof(Pawn_EquipmentTracker), "GetGizmos")]
    public static class Patch_TideGaugeGizmo
    {
        public static void Postfix(Pawn_EquipmentTracker __instance, ref IEnumerable<Gizmo> __result)
        {
            try
            {
                Pawn pawn = __instance != null ? __instance.pawn : null;
                if (pawn == null || pawn.Faction != Faction.OfPlayer || AC_DefOf.AC_TideHalberd == null) return;
                if (ACMod.S != null && !ACMod.S.showTideGauge) return;
                if (pawn.equipment.Primary == null || pawn.equipment.Primary.def != AC_DefOf.AC_TideHalberd) return;
                __result = Prepend(new Gizmo_TideGauge(pawn), __result);
            }
            catch (Exception ex)
            {
                Log.Warning("[AbyssalCantor] tide gizmo patch error: " + ex.Message);
            }
        }

        private static IEnumerable<Gizmo> Prepend(Gizmo first, IEnumerable<Gizmo> rest)
        {
            yield return first;
            if (rest != null) foreach (Gizmo g in rest) yield return g;
        }
    }
}
