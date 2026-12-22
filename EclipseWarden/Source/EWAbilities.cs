using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace EclipseWarden
{
    // ---------------------------------------------------------------- 1. Umbral Step
    public class CompProperties_EW_UmbralStep : CompProperties_AbilityEffect
    {
        public int markStacks = 1;
        public CompProperties_EW_UmbralStep() { compClass = typeof(CompAbilityEffect_EW_UmbralStep); }
    }

    public class CompAbilityEffect_EW_UmbralStep : CompAbilityEffect
    {
        public new CompProperties_EW_UmbralStep Props => (CompProperties_EW_UmbralStep)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn caster = parent?.pawn;
            if (caster?.Map == null || !target.Cell.IsValid || !target.Cell.InBounds(caster.Map)) return false;
            if (!target.Cell.Walkable(caster.Map))
            {
                if (throwMessages) Messages.Message("Cannot step there.", caster, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent?.pawn;
            Map map = caster?.Map;
            if (caster == null || map == null) return;
            try
            {
                IntVec3 goal = target.HasThing ? target.Thing.Position : target.Cell;
                List<IntVec3> path = BuildPath(map, caster, goal, target.Thing != null);
                if (path.Count == 0) return;

                EWFx.Sfx(EW_DefOf.EW_Sound_Step, caster.Position, map);
                EWFx.Fleck(map, caster.DrawPos, EW_DefOf.EW_UmbraBurst, 1.2f, Rand.Range(0f, 360f));
                EWUtil.Face(caster, goal.ToVector3Shifted());
                EW_SequenceManager.For(map)?.Enqueue(new Seq_UmbralDash(caster, path, Props.markStacks));
            }
            catch (Exception ex)
            {
                Log.Warning("[EclipseWarden] UmbralStep error: " + ex.Message);
            }
        }

        private static List<IntVec3> BuildPath(Map map, Pawn caster, IntVec3 goal, bool stopBeforeGoal)
        {
            var path = new List<IntVec3>();
            IntVec3 last = caster.Position;
            foreach (IntVec3 c in GenSight.PointsOnLineOfSight(caster.Position, goal))
            {
                if (c == caster.Position) continue;
                if (!c.InBounds(map) || !c.Walkable(map)) break;
                Building b = c.GetEdifice(map);
                if (b != null && b.def.passability == Traversability.Impassable) break;
                if (c.GetFirstPawn(map) != null) continue; // slip past other pawns without stopping
                path.Add(c);
                last = c;
            }
            if (!stopBeforeGoal && goal != caster.Position && goal.Standable(map) && goal.GetFirstPawn(map) == null && !path.Contains(goal))
            {
                // PointsOnLineOfSight can omit the end cell
                if ((goal - last).LengthHorizontalSquared <= 2) path.Add(goal);
            }
            // final cell must be free to stand on
            while (path.Count > 0 && (!path[path.Count - 1].Standable(map) || path[path.Count - 1].GetFirstPawn(map) != null))
                path.RemoveAt(path.Count - 1);
            return path;
        }
    }

    // ---------------------------------------------------------------- 2. Corona Flurry
    public class CompProperties_EW_CoronaFlurry : CompProperties_AbilityEffect
    {
        public int hits = 3;
        public float damage = 14f;
        public int hitIntervalTicks = 8;
        public int markStacks = 1;
        public CompProperties_EW_CoronaFlurry() { compClass = typeof(CompAbilityEffect_EW_CoronaFlurry); }
    }

    public class CompAbilityEffect_EW_CoronaFlurry : CompAbilityEffect
    {
        public new CompProperties_EW_CoronaFlurry Props => (CompProperties_EW_CoronaFlurry)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = target.Pawn;
            if (p == null || p.Dead)
            {
                if (throwMessages && parent?.pawn != null) Messages.Message("Target a creature.", parent.pawn, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent?.pawn;
            Pawn victim = target.Pawn;
            Map map = caster?.Map;
            if (caster == null || victim == null || map == null) return;
            try
            {
                EWFx.Sfx(EW_DefOf.EW_Sound_Draw, caster.Position, map);
                EWFx.Fleck(map, caster.DrawPos, EW_DefOf.EW_CoronaRing, 1.0f, 0f);
                EW_SequenceManager.For(map)?.Enqueue(new Seq_CoronaFlurry(caster, victim, Props.hits, Props.damage, Props.hitIntervalTicks, Props.markStacks));
            }
            catch (Exception ex)
            {
                Log.Warning("[EclipseWarden] CoronaFlurry error: " + ex.Message);
            }
        }
    }

    // ---------------------------------------------------------------- 3. Totality Veil
    public class CompProperties_EW_TotalityVeil : CompProperties_AbilityEffect
    {
        public float radius = 5.9f;
        public CompProperties_EW_TotalityVeil() { compClass = typeof(CompAbilityEffect_EW_TotalityVeil); }
    }

    public class CompAbilityEffect_EW_TotalityVeil : CompAbilityEffect
    {
        public new CompProperties_EW_TotalityVeil Props => (CompProperties_EW_TotalityVeil)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent?.pawn;
            Map map = caster?.Map;
            if (caster == null || map == null) return;
            try
            {
                IntVec3 center = target.IsValid && target.Cell.IsValid && target.Cell.InBounds(map) ? target.Cell : caster.Position;
                Vector3 pos = center.ToVector3Shifted();
                EWFx.Sfx(EW_DefOf.EW_Sound_Ward, center, map);
                EWFx.Fleck(map, pos, EW_DefOf.EW_EclipseDisc, Props.radius * 0.5f, 0f);
                EWFx.Fleck(map, pos, EW_DefOf.EW_CoronaRing, Props.radius * 1.3f, 0f);
                EWFx.Ring(map, pos, EW_DefOf.EW_DomeRim, Props.radius * 0.9f, 12, 1.0f);

                int count = 0;
                foreach (Pawn ally in EWUtil.AlliesInRadius(map, center, Props.radius, caster))
                {
                    EWMarks.ApplyWard(ally);
                    EWFx.Fleck(map, ally.DrawPos, EW_DefOf.EW_GlintStar, 0.8f, Rand.Range(0f, 360f));
                    count++;
                }
                if (count > 0 && caster.Faction == Faction.OfPlayer)
                {
                    Messages.Message("Totality Veil shelters " + count + " ally(ies).", caster, MessageTypeDefOf.PositiveEvent, false);
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[EclipseWarden] TotalityVeil error: " + ex.Message);
            }
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (target.IsValid) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }
    }

    // ---------------------------------------------------------------- 4. Penumbra Chain
    public class CompProperties_EW_PenumbraChain : CompProperties_AbilityEffect
    {
        public int maxJumps = 5;
        public float jumpRadius = 6.9f;
        public float damage = 12f;
        public bool consumeMarks = true;
        public CompProperties_EW_PenumbraChain() { compClass = typeof(CompAbilityEffect_EW_PenumbraChain); }
    }

    public class CompAbilityEffect_EW_PenumbraChain : CompAbilityEffect
    {
        public new CompProperties_EW_PenumbraChain Props => (CompProperties_EW_PenumbraChain)props;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = target.Pawn;
            if (p == null || p.Dead)
            {
                if (throwMessages && parent?.pawn != null) Messages.Message("Target a creature.", parent.pawn, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent?.pawn;
            Pawn first = target.Pawn;
            Map map = caster?.Map;
            if (caster == null || first == null || map == null) return;
            try
            {
                EWFx.Fleck(map, caster.DrawPos, EW_DefOf.EW_UmbraBurst, 0.9f, Rand.Range(0f, 360f));
                EWUtil.Face(caster, first.DrawPos);
                EW_SequenceManager.For(map)?.Enqueue(new Seq_PenumbraChain(caster, first, Props.maxJumps, Props.jumpRadius, Props.damage, Props.consumeMarks));
            }
            catch (Exception ex)
            {
                Log.Warning("[EclipseWarden] PenumbraChain error: " + ex.Message);
            }
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (target.IsValid) GenDraw.DrawRadiusRing(target.Cell, Props.jumpRadius);
        }
    }

    // ---------------------------------------------------------------- 5. Solar Flare
    public class CompProperties_EW_SolarFlare : CompProperties_AbilityEffect
    {
        public float radius = 4.5f;
        public float damage = 22f;
        public float burnChance = 0.5f;
        public CompProperties_EW_SolarFlare() { compClass = typeof(CompAbilityEffect_EW_SolarFlare); }
    }

    public class CompAbilityEffect_EW_SolarFlare : CompAbilityEffect
    {
        public new CompProperties_EW_SolarFlare Props => (CompProperties_EW_SolarFlare)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent?.pawn;
            Map map = caster?.Map;
            if (caster == null || map == null) return;
            try
            {
                IntVec3 center = target.HasThing ? target.Thing.Position : target.Cell;
                if (!center.IsValid || !center.InBounds(map)) return;
                EWFx.Fleck(map, caster.DrawPos, EW_DefOf.EW_GlintStar, 1.0f, Rand.Range(0f, 360f));
                EW_SequenceManager.For(map)?.Enqueue(new Seq_SolarFlare(caster, center, Props.radius, Props.damage, Props.burnChance));
            }
            catch (Exception ex)
            {
                Log.Warning("[EclipseWarden] SolarFlare error: " + ex.Message);
            }
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (target.IsValid) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }
    }

    // ---------------------------------------------------------------- 6. Totality (ultimate)
    public class CompProperties_EW_Totality : CompProperties_AbilityEffect
    {
        public float radius = 9.9f;
        public int chargeTicks = 60;
        public int domeTicks = 90;
        public float damage = 38f;
        public float allyWardRadius = 9.9f;
        public CompProperties_EW_Totality() { compClass = typeof(CompAbilityEffect_EW_Totality); }
    }

    public class CompAbilityEffect_EW_Totality : CompAbilityEffect
    {
        public new CompProperties_EW_Totality Props => (CompProperties_EW_Totality)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent?.pawn;
            Map map = caster?.Map;
            if (caster == null || map == null) return;
            try
            {
                IntVec3 center = target.HasThing ? target.Thing.Position : target.Cell;
                if (!center.IsValid || !center.InBounds(map)) center = caster.Position;
                EW_SequenceManager seq = EW_SequenceManager.For(map);
                if (seq == null) return;
                seq.Enqueue(new Seq_Totality(caster, center, Props.radius, Props.chargeTicks, Props.domeTicks, Props.damage, Props.allyWardRadius));
            }
            catch (Exception ex)
            {
                Log.Warning("[EclipseWarden] Totality error: " + ex.Message);
            }
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (target.IsValid) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }
    }
}
