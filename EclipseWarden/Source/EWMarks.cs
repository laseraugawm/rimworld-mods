using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace EclipseWarden
{
    /// <summary>Eclipse Mark helpers plus timed buff helpers (ward / afterglow).</summary>
    public static class EWMarks
    {
        private static readonly float[] StackSeverity = { 0f, 0.34f, 0.67f, 1f };
        public const int MarkLifetimeTicks = 1800;
        public const int WardLifetimeTicks = 1800;
        public const int AfterglowLifetimeTicks = 1200;

        public static int GetStacks(Pawn p)
        {
            if (p == null || p.health?.hediffSet == null || EW_DefOf.EW_EclipseMark == null) return 0;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(EW_DefOf.EW_EclipseMark);
            if (h == null) return 0;
            float s = h.Severity;
            if (s >= 0.99f) return 3;
            if (s >= 0.6f) return 2;
            if (s > 0.01f) return 1;
            return 0;
        }

        public static int MaxStacks()
        {
            int m = EWMod.S != null ? EWMod.S.markMaxStacks : 3;
            return Mathf.Clamp(m, 1, 3);
        }

        public static void AddStack(Pawn target, Pawn instigator, int n)
        {
            if (n <= 0 || target == null || target.Dead || target.health == null || EW_DefOf.EW_EclipseMark == null) return;
            int cur = GetStacks(target);
            int next = Math.Min(MaxStacks(), cur + n);
            bool grew = next > cur;
            ApplyTimed(target, EW_DefOf.EW_EclipseMark, StackSeverity[Math.Max(1, next)], MarkLifetimeTicks, true);
            if (grew && target.Map != null)
            {
                EWFx.Fleck(target.Map, target.DrawPos, EW_DefOf.EW_UmbraBurst, 0.7f + 0.2f * next, Rand.Range(0f, 360f));
                EWFx.Fleck(target.Map, target.DrawPos + new Vector3(0f, 0.1f, 0.3f), EW_DefOf.EW_GlintStar, 0.5f + 0.15f * next, Rand.Range(0f, 360f));
                EWFx.Sfx(EW_DefOf.EW_Sound_Mark, target.Position, target.Map);
            }
        }

        /// <summary>Removes the mark and returns the stack count it had.</summary>
        public static int ConsumeAll(Pawn target)
        {
            int stacks = GetStacks(target);
            if (stacks <= 0) return 0;
            Hediff h = target.health.hediffSet.GetFirstHediffOfDef(EW_DefOf.EW_EclipseMark);
            if (h != null) target.health.RemoveHediff(h);
            if (target.Map != null)
            {
                EWFx.Fleck(target.Map, target.DrawPos, EW_DefOf.EW_CoronaRing, 0.9f + 0.25f * stacks, 0f);
            }
            return stacks;
        }

        /// <summary>Adds or refreshes a hediff with a fixed lifetime. If keepHigher, severity never decreases on refresh.</summary>
        public static void ApplyTimed(Pawn p, HediffDef def, float severity, int ticks, bool setExact = false)
        {
            if (p == null || p.Dead || p.health == null || def == null) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(def);
            if (h == null)
            {
                h = HediffMaker.MakeHediff(def, p);
                h.Severity = severity;
                p.health.AddHediff(h);
            }
            else
            {
                h.Severity = setExact ? severity : Math.Max(h.Severity, severity);
            }
            var dis = h.TryGetComp<HediffComp_Disappears>();
            if (dis != null) dis.ticksToDisappear = ticks;
        }

        public static void ApplyWard(Pawn ally)
        {
            if (ally == null || ally.Dead || ally.Map == null) return;
            ApplyTimed(ally, EW_DefOf.EW_TotalityWard, 1f, WardLifetimeTicks);
            EWFx.Fleck(ally.Map, ally.DrawPos, EW_DefOf.EW_WardSigil, 1.2f, 0f);
        }

        public static void ApplyAfterglow(Pawn caster)
        {
            if (caster == null || caster.Dead) return;
            ApplyTimed(caster, EW_DefOf.EW_Afterglow, 1f, AfterglowLifetimeTicks);
        }
    }

    /// <summary>Targeting and damage helpers shared by every ability.</summary>
    public static class EWUtil
    {
        public static bool IsEnemy(Pawn caster, Pawn p)
        {
            if (p == null || p.Dead || !p.Spawned || p == caster) return false;
            if (EWMod.S != null && EWMod.S.friendlyFire) return true;
            return caster == null || p.HostileTo(caster);
        }

        public static bool IsAlly(Pawn caster, Pawn p)
        {
            if (p == null || p.Dead || !p.Spawned) return false;
            if (p == caster) return true;
            if (caster == null) return false;
            return p.Faction != null && !p.HostileTo(caster);
        }

        public static List<Pawn> PawnsInRadius(Map map, IntVec3 center, float radius)
        {
            var result = new List<Pawn>();
            if (map == null || !center.IsValid) return result;
            foreach (IntVec3 c in GenRadial.RadialCellsAround(center, radius, true))
            {
                if (!c.InBounds(map)) continue;
                List<Thing> things = c.GetThingList(map);
                for (int i = 0; i < things.Count; i++)
                {
                    if (things[i] is Pawn p && !p.Dead && !result.Contains(p)) result.Add(p);
                }
            }
            return result;
        }

        public static List<Pawn> EnemiesInRadius(Map map, IntVec3 center, float radius, Pawn caster)
        {
            var list = PawnsInRadius(map, center, radius);
            list.RemoveAll(p => !IsEnemy(caster, p));
            return list;
        }

        public static List<Pawn> AlliesInRadius(Map map, IntVec3 center, float radius, Pawn caster)
        {
            var list = PawnsInRadius(map, center, radius);
            list.RemoveAll(p => !IsAlly(caster, p));
            return list;
        }

        /// <summary>Deals damage; if consumeMarks, marks are removed and add bonusPerStack of base damage each.</summary>
        public static float Strike(Pawn victim, Pawn instigator, DamageDef def, float amount, float ap, bool consumeMarks, float bonusPerStack)
        {
            if (victim == null || victim.Dead || def == null) return 0f;
            float dmg = amount;
            if (consumeMarks)
            {
                int stacks = EWMarks.ConsumeAll(victim);
                if (stacks > 0) dmg *= 1f + bonusPerStack * stacks;
            }
            float angle = instigator != null ? (victim.DrawPos - instigator.DrawPos).AngleFlat() : -1f;
            victim.TakeDamage(new DamageInfo(def, dmg, ap, angle, instigator));
            return dmg;
        }

        public static bool TryFindAdjacentStandable(Map map, IntVec3 around, IntVec3 preferNear, out IntVec3 result)
        {
            result = IntVec3.Invalid;
            float best = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                IntVec3 c = around + GenAdj.AdjacentCells[i];
                if (!c.InBounds(map) || !c.Standable(map) || c.GetFirstPawn(map) != null) continue;
                float d = (c - preferNear).LengthHorizontalSquared;
                if (d < best) { best = d; result = c; }
            }
            return result.IsValid;
        }

        public static void Teleport(Pawn pawn, IntVec3 cell)
        {
            if (pawn == null || pawn.Map == null || !cell.IsValid || !cell.InBounds(pawn.Map)) return;
            pawn.Position = cell;
            pawn.Notify_Teleported(false, true);
        }

        public static void Face(Pawn pawn, Vector3 towards)
        {
            if (pawn == null || pawn.Dead) return;
            Vector3 d = towards - pawn.DrawPos;
            if (d.sqrMagnitude < 0.01f) return;
            pawn.Rotation = Rot4.FromAngleFlat(d.AngleFlat());
        }
    }
}
