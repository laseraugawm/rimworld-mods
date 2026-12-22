using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace EclipseWarden
{
    /// <summary>Melee hits made with the Eclipse Saber stack Eclipse Mark and play hit feedback.</summary>
    [HarmonyPatch(typeof(Verb_MeleeAttackDamage), "ApplyMeleeDamageToTarget")]
    public static class Patch_MeleeApplyMark
    {
        private static int combo;

        public static void Postfix(Verb_MeleeAttackDamage __instance, LocalTargetInfo target)
        {
            try
            {
                Pawn caster = __instance?.CasterPawn;
                if (caster == null || EW_DefOf.EW_EclipseSaber == null) return;
                if (caster.equipment?.Primary?.def != EW_DefOf.EW_EclipseSaber) return;
                Pawn victim = target.Thing as Pawn;
                if (victim == null || victim.Dead || victim.Map == null) return;
                if (!EWUtil.IsEnemy(caster, victim)) return;

                EWMarks.AddStack(victim, caster, 1);
                EWFx.Fleck(victim.Map, victim.DrawPos, EW_DefOf.EW_HitSpark, Rand.Range(0.8f, 1.1f), Rand.Range(0f, 360f));
                EWFx.Sfx(EW_DefOf.EW_Sound_Hit, victim.Position, victim.Map);

                // crescent slash feedback on every saber hit (a 4-hit combo cycle, the 4th one heavier)
                int c = combo++ % 4;
                float rot = c == 0 ? 0f : c == 1 ? 90f : c == 2 ? -40f : 50f;
                bool heavy = c == 3;
                EWFx.Fleck(victim.Map, victim.DrawPos, EW_DefOf.EW_SlashCrescent, Rand.Range(1.0f, 1.3f) * (heavy ? 1.2f : 1f), rot);
                if (c % 2 == 1) EWFx.Fleck(victim.Map, victim.DrawPos, EW_DefOf.EW_SlashCrescentThin, Rand.Range(1.1f, 1.4f), rot + 25f);
                EWFx.Sfx(heavy ? EW_DefOf.EW_Sound_SlashHeavy : EW_DefOf.EW_Sound_SlashLight, victim.Position, victim.Map);
            }
            catch (Exception ex)
            {
                Log.Warning("[EclipseWarden] melee mark patch error: " + ex.Message);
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
                if (___pawn == null || EW_DefOf.EW_EclipseMark == null) return;
                int stacks = EWMarks.GetStacks(___pawn);
                if (stacks <= 0) return;
                float mult = 1f + 0.1f * stacks;
                dinfo.SetAmount(dinfo.Amount * mult);
            }
            catch (Exception ex)
            {
                Log.Warning("[EclipseWarden] damage amp patch error: " + ex.Message);
            }
        }
    }
}
