using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AbyssalCantor
{
    // ---------------------------------------------------------------- 1. Umbral Step
    public class CompProperties_AC_UndertowStep : CompProperties_ACSkill
    {
        public int markStacks = 1;
        public CompProperties_AC_UndertowStep() { tideCost = 15f;  compClass = typeof(CompAbilityEffect_AC_UndertowStep); }
    }

    public class CompAbilityEffect_AC_UndertowStep : CompAbilityEffect_ACSkill
    {
        public new CompProperties_AC_UndertowStep Props => (CompProperties_AC_UndertowStep)props;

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

                ACFx.Sfx(AC_DefOf.AC_Sound_Step, caster.Position, map);
                ACFx.Fleck(map, caster.DrawPos, AC_DefOf.AC_FoamBurst, 1.2f, Rand.Range(0f, 360f));
                ACUtil.Face(caster, goal.ToVector3Shifted());
                AC_SequenceManager.For(map)?.Enqueue(new Seq_UndertowDash(caster, path, Props.markStacks));
            }
            catch (Exception ex)
            {
                Log.Warning("[AbyssalCantor] UndertowStep error: " + ex.Message);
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
    public class CompProperties_AC_TidalLance : CompProperties_ACSkill
    {
        public int hits = 3;
        public float damage = 14f;
        public int hitIntervalTicks = 8;
        public int markStacks = 1;
        public CompProperties_AC_TidalLance() { tideCost = 20f;  compClass = typeof(CompAbilityEffect_AC_TidalLance); }
    }

    public class CompAbilityEffect_AC_TidalLance : CompAbilityEffect_ACSkill
    {
        public new CompProperties_AC_TidalLance Props => (CompProperties_AC_TidalLance)props;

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
                ACFx.Sfx(AC_DefOf.AC_Sound_Draw, caster.Position, map);
                ACFx.Fleck(map, caster.DrawPos, AC_DefOf.AC_RippleRing, 1.0f, 0f);
                AC_SequenceManager.For(map)?.Enqueue(new Seq_TidalLance(caster, victim, Props.hits, Props.damage, Props.hitIntervalTicks, Props.markStacks));
            }
            catch (Exception ex)
            {
                Log.Warning("[AbyssalCantor] TidalLance error: " + ex.Message);
            }
        }
    }

    // ---------------------------------------------------------------- 3. AbyssalDescent Veil
    public class CompProperties_AC_PressureVeil : CompProperties_ACSkill
    {
        public float radius = 5.9f;
        public CompProperties_AC_PressureVeil() { tideCost = 25f;  compClass = typeof(CompAbilityEffect_AC_PressureVeil); }
    }

    public class CompAbilityEffect_AC_PressureVeil : CompAbilityEffect_ACSkill
    {
        public new CompProperties_AC_PressureVeil Props => (CompProperties_AC_PressureVeil)props;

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
                ACFx.Sfx(AC_DefOf.AC_Sound_Ward, center, map);
                ACFx.Fleck(map, pos, AC_DefOf.AC_MoonDisc, Props.radius * 0.5f, 0f);
                ACFx.Flip(map, pos, AC_MoteDefOf.AC_Mote_Ripple, Props.radius * 1.5f, 0f);
                ACFx.Fleck(map, pos, AC_DefOf.AC_RippleRing, Props.radius * 1.1f, 0f);
                ACFx.Ring(map, pos, AC_DefOf.AC_DomeRim, Props.radius * 0.9f, 12, 1.0f);

                int count = 0;
                foreach (Pawn ally in ACUtil.AlliesInRadius(map, center, Props.radius, caster))
                {
                    ACMarks.ApplyWard(ally);
                    ACFx.Fleck(map, ally.DrawPos, AC_DefOf.AC_PearlGlint, 0.8f, Rand.Range(0f, 360f));
                    count++;
                }
                if (count > 0 && caster.Faction == Faction.OfPlayer)
                {
                    Messages.Message("AC_VeilShelters".Translate(count), caster, MessageTypeDefOf.PositiveEvent, false);
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[AbyssalCantor] PressureVeil error: " + ex.Message);
            }
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (target.IsValid) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }
    }

    // ---------------------------------------------------------------- 4. Penumbra Chain
    public class CompProperties_AC_RiftChain : CompProperties_ACSkill
    {
        public int maxJumps = 5;
        public float jumpRadius = 6.9f;
        public float damage = 12f;
        public bool consumeMarks = true;
        public CompProperties_AC_RiftChain() { tideCost = 40f;  compClass = typeof(CompAbilityEffect_AC_RiftChain); }
    }

    public class CompAbilityEffect_AC_RiftChain : CompAbilityEffect_ACSkill
    {
        public new CompProperties_AC_RiftChain Props => (CompProperties_AC_RiftChain)props;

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
                ACFx.Flip(map, caster.DrawPos, AC_MoteDefOf.AC_Mote_Rift, 1.6f, Rand.Range(0f, 360f));
                ACUtil.Face(caster, first.DrawPos);
                AC_SequenceManager.For(map)?.Enqueue(new Seq_RiftChain(caster, first, Props.maxJumps, Props.jumpRadius, Props.damage, Props.consumeMarks));
            }
            catch (Exception ex)
            {
                Log.Warning("[AbyssalCantor] RiftChain error: " + ex.Message);
            }
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (target.IsValid) GenDraw.DrawRadiusRing(target.Cell, Props.jumpRadius);
        }
    }

    // ---------------------------------------------------------------- 5. Solar Flare
    public class CompProperties_AC_Maelstrom : CompProperties_ACSkill
    {
        public float radius = 4.5f;
        public float damage = 22f;
        public float burnChance = 0.5f;
        public CompProperties_AC_Maelstrom() { tideCost = 35f;  compClass = typeof(CompAbilityEffect_AC_Maelstrom); }
    }

    public class CompAbilityEffect_AC_Maelstrom : CompAbilityEffect_ACSkill
    {
        public new CompProperties_AC_Maelstrom Props => (CompProperties_AC_Maelstrom)props;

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
                ACFx.Fleck(map, caster.DrawPos, AC_DefOf.AC_PearlGlint, 1.0f, Rand.Range(0f, 360f));
                AC_SequenceManager.For(map)?.Enqueue(new Seq_Maelstrom(caster, center, Props.radius, Props.damage, Props.burnChance));
            }
            catch (Exception ex)
            {
                Log.Warning("[AbyssalCantor] Maelstrom error: " + ex.Message);
            }
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (target.IsValid) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }
    }

    // ---------------------------------------------------------------- 6. AbyssalDescent (ultimate)
    public class CompProperties_AC_AbyssalDescent : CompProperties_ACSkill
    {
        public float radius = 9.9f;
        public int chargeTicks = 60;
        public int domeTicks = 90;
        public float damage = 38f;
        public float allyWardRadius = 9.9f;
        public CompProperties_AC_AbyssalDescent() { tideCost = 100f;  compClass = typeof(CompAbilityEffect_AC_AbyssalDescent); }
    }

    public class CompAbilityEffect_AC_AbyssalDescent : CompAbilityEffect_ACSkill
    {
        public new CompProperties_AC_AbyssalDescent Props => (CompProperties_AC_AbyssalDescent)props;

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
                AC_SequenceManager seq = AC_SequenceManager.For(map);
                if (seq == null) return;
                seq.Enqueue(new Seq_AbyssalDescent(caster, center, Props.radius, Props.chargeTicks, Props.domeTicks, Props.damage, Props.allyWardRadius));
            }
            catch (Exception ex)
            {
                Log.Warning("[AbyssalCantor] AbyssalDescent error: " + ex.Message);
            }
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if (target.IsValid) GenDraw.DrawRadiusRing(target.Cell, Props.radius);
        }
    }
}
