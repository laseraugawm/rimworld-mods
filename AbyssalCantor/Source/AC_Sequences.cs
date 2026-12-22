using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AbyssalCantor
{
    /// <summary>Umbral Step: caster slides cell by cell along a line, marking enemies along the way and at the landing point.</summary>
    public class Seq_UndertowDash : AC_Seq
    {
        private Pawn caster;
        private List<IntVec3> path = new List<IntVec3>();
        private int markStacks;
        private HashSet<Pawn> marked = new HashSet<Pawn>();
        private List<Pawn> markedList; // save buffer for the set
        private int index;

        public Seq_UndertowDash() { }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref caster, "caster");
            Scribe_Collections.Look(ref path, "path", LookMode.Value);
            Scribe_Values.Look(ref markStacks, "markStacks", 1);
            Scribe_Values.Look(ref index, "index", 0);
            if (Scribe.mode == LoadSaveMode.Saving) markedList = new List<Pawn>(marked);
            Scribe_Collections.Look(ref markedList, "marked", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (path == null) path = new List<IntVec3>();
                marked = new HashSet<Pawn>();
                if (markedList != null) foreach (Pawn p in markedList) if (p != null) marked.Add(p);
                markedList = null;
            }
        }

        public Seq_UndertowDash(Pawn caster, List<IntVec3> path, int markStacks)
        {
            this.caster = caster;
            this.path = path;
            this.markStacks = markStacks;
        }

        public override bool Tick(Map map)
        {
            if (caster == null || caster.Dead || !caster.Spawned || caster.Map != map) return true;

            // Move up to two cells per tick for a fast, readable dash.
            for (int step = 0; step < 2 && index < path.Count; step++, index++)
            {
                IntVec3 c = path[index];
                Vector3 from = caster.DrawPos;
                ACUtil.Teleport(caster, c);
                ACFx.Fleck(map, from, AC_DefOf.AC_TideWisp, Rand.Range(0.9f, 1.3f), Rand.Range(0f, 360f));
                if (index % 3 == 0) ACFx.Flip(map, from, AC_MoteDefOf.AC_Mote_Bubbles, 1.1f, Rand.Range(0f, 360f));
                if (Rand.Chance(0.5f)) ACFx.Fleck(map, from, AC_DefOf.AC_SlashArcThin, 1.2f, (caster.DrawPos - from).AngleFlat());
                MarkNearby(map, c, 1.5f);
            }

            if (index >= path.Count)
            {
                Vector3 pos = caster.DrawPos;
                ACFx.Flip(map, pos, AC_MoteDefOf.AC_Mote_Burst, 1.8f, Rand.Range(0f, 360f));
                ACFx.Flip(map, pos, AC_MoteDefOf.AC_Mote_Ripple, 2.2f, 0f);
                ACFx.Fleck(map, pos, AC_DefOf.AC_PearlGlint, 1.0f, Rand.Range(0f, 360f));
                ACFx.Sfx(AC_DefOf.AC_Sound_Step, caster.Position, map);
                MarkNearby(map, caster.Position, 2.2f);
                ACMarks.ApplyRiptide(caster);
                ACTide.Add(caster, 4f * marked.Count);
                return true;
            }
            return false;
        }

        private void MarkNearby(Map map, IntVec3 center, float radius)
        {
            foreach (Pawn p in ACUtil.EnemiesInRadius(map, center, radius, caster))
            {
                if (!marked.Add(p)) continue;
                ACMarks.AddStack(p, caster, markStacks);
                ACFx.Fleck(map, p.DrawPos, AC_DefOf.AC_SplashHit, 1.0f, Rand.Range(0f, 360f));
                ACFx.Sfx(AC_DefOf.AC_Sound_SlashLight, p.Position, map);
            }
        }
    }

    /// <summary>Corona Flurry: closes in on the target and lands N rapid cuts, the last one heavier.</summary>
    public class Seq_TidalLance : AC_Seq
    {
        private Pawn caster;
        private Pawn target;
        private int hits;
        private float damage;
        private int interval;
        private int markStacks;
        private int landed;
        private bool closedIn;
        private const int StartDelay = 3;

        public Seq_TidalLance() { }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref caster, "caster");
            Scribe_References.Look(ref target, "target");
            Scribe_Values.Look(ref hits, "hits", 3);
            Scribe_Values.Look(ref damage, "damage", 14f);
            Scribe_Values.Look(ref interval, "interval", 8);
            Scribe_Values.Look(ref markStacks, "markStacks", 1);
            Scribe_Values.Look(ref landed, "landed", 0);
            Scribe_Values.Look(ref closedIn, "closedIn", false);
        }

        public Seq_TidalLance(Pawn caster, Pawn target, int hits, float damage, int interval, int markStacks)
        {
            this.caster = caster;
            this.target = target;
            this.hits = Math.Max(1, hits);
            this.damage = damage;
            this.interval = Math.Max(2, interval);
            this.markStacks = markStacks;
        }

        public override bool Tick(Map map)
        {
            if (caster == null || caster.Dead || !caster.Spawned || caster.Map != map) return true;
            if (target == null || target.Dead || !target.Spawned || target.Map != map) { Finish(map); return true; }

            if (!closedIn)
            {
                closedIn = true;
                if ((caster.Position - target.Position).LengthHorizontal > 1.6f
                    && ACUtil.TryFindAdjacentStandable(map, target.Position, caster.Position, out IntVec3 land))
                {
                    ACFx.Fleck(map, caster.DrawPos, AC_DefOf.AC_TideWisp, 1.3f, Rand.Range(0f, 360f));
                    ACUtil.Teleport(caster, land);
                    ACFx.Sfx(AC_DefOf.AC_Sound_Step, land, map);
                }
            }
            ACUtil.Face(caster, target.DrawPos);

            int local = age - StartDelay;
            if (local >= 0 && local % interval == 0 && landed < hits)
            {
                DoHit(map, landed == hits - 1);
                landed++;
            }
            if (landed >= hits && age > StartDelay + (hits - 1) * interval + 4)
            {
                Finish(map);
                return true;
            }
            return false;
        }

        private void DoHit(Map map, bool last)
        {
            Vector3 pos = target.DrawPos;
            float[] rots = { -40f, 35f, 90f, -15f };
            float rot = rots[landed % rots.Length];
            float dmg = last ? damage * 1.5f : damage;
            ACUtil.Strike(target, caster, last ? DamageDefOf.Stab : DamageDefOf.Cut, dmg, 0.3f, false, 0f);
            ACTide.Add(caster, last ? 8f : 3f);
            if (last) ACUtil.Push(target, caster.Position, 2);
            ACFx.Flip(map, pos, AC_MoteDefOf.AC_Mote_SlashArc, last ? 2.6f : 2.0f, rot);
            ACFx.Fleck(map, pos, AC_DefOf.AC_SlashArcThin, 1.3f, rot + 30f);
            ACFx.Fleck(map, pos, AC_DefOf.AC_SplashHit, last ? 1.3f : 0.9f, Rand.Range(0f, 360f));
            ACFx.Sfx(last ? AC_DefOf.AC_Sound_SlashHeavy : AC_DefOf.AC_Sound_SlashLight, target.Position, map);
            if (last)
            {
                ACFx.Fleck(map, pos, AC_DefOf.AC_TideFlare, 1.3f, Rand.Range(0f, 360f));
                ACFx.Fleck(map, pos, AC_DefOf.AC_PearlGlint, 1.1f, Rand.Range(0f, 360f));
            }
        }

        private void Finish(Map map)
        {
            if (landed > 0 && target != null && !target.Dead) ACMarks.AddStack(target, caster, markStacks);
        }
    }

    /// <summary>Penumbra Chain: arcs between enemies, each jump detonating the mark on the pawn it lands on.</summary>
    public class Seq_RiftChain : AC_Seq
    {
        private Pawn caster;
        private int maxJumps;
        private float jumpRadius;
        private float damage;
        private bool consumeMarks;
        private List<Pawn> hit = new List<Pawn>();
        private Pawn current;
        private Vector3 lastPos;
        private int jumps;
        private const int JumpInterval = 6;

        public Seq_RiftChain() { }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref caster, "caster");
            Scribe_References.Look(ref current, "current");
            Scribe_Values.Look(ref maxJumps, "maxJumps", 5);
            Scribe_Values.Look(ref jumpRadius, "jumpRadius", 6.9f);
            Scribe_Values.Look(ref damage, "damage", 12f);
            Scribe_Values.Look(ref consumeMarks, "consumeMarks", true);
            Scribe_Values.Look(ref lastPos, "lastPos");
            Scribe_Values.Look(ref jumps, "jumps", 0);
            Scribe_Collections.Look(ref hit, "hit", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (hit == null) hit = new List<Pawn>();
                hit.RemoveAll(p => p == null);
            }
        }

        public Seq_RiftChain(Pawn caster, Pawn first, int maxJumps, float jumpRadius, float damage, bool consumeMarks)
        {
            this.caster = caster;
            this.current = first;
            this.maxJumps = Math.Max(1, maxJumps);
            this.jumpRadius = jumpRadius;
            this.damage = damage;
            this.consumeMarks = consumeMarks;
            lastPos = caster != null ? caster.DrawPos : first.DrawPos;
        }

        public override bool Tick(Map map)
        {
            if (caster == null || caster.Dead || !caster.Spawned || caster.Map != map) return true;
            if (age != 1 && (age - 1) % JumpInterval != 0) return false;

            if (current == null || current.Dead || !current.Spawned || current.Map != map)
            {
                current = FindNext(map, lastPos, current != null ? current.Position : caster.Position);
                if (current == null) return true;
            }

            Vector3 pos = current.DrawPos;
            ACFx.ArcLine(map, lastPos, pos, 1f);
            ACFx.Flip(map, pos, AC_MoteDefOf.AC_Mote_Rift, 1.7f, Rand.Range(0f, 360f));
            ACFx.Flip(map, lastPos, AC_MoteDefOf.AC_Mote_Rift, 1.3f, Rand.Range(0f, 360f));
            ACFx.Fleck(map, pos, AC_DefOf.AC_SplashHit, 1.2f, Rand.Range(0f, 360f));
            ACFx.Sfx(AC_DefOf.AC_Sound_Chain, current.Position, map);
            // damage first so the amp-patch applies, then (if not consuming) refresh the mark
            float dealt = ACUtil.Strike(current, caster, DamageDefOf.Cut, damage, 0.4f, consumeMarks, 0.35f);
            // the caster slips through the rift and lands beside the victim
            if (ACUtil.TryFindAdjacentStandable(map, current.Position, caster.Position, out IntVec3 slip)) ACUtil.Teleport(caster, slip);
            ACUtil.Face(caster, current.DrawPos);
            ACTide.Add(caster, 4f);
            if (!consumeMarks && !current.Dead) ACMarks.AddStack(current, caster, 1);
            hit.Add(current);
            jumps++;
            lastPos = pos;

            if (jumps >= maxJumps) return true;
            Pawn next = FindNext(map, pos, current.Position);
            if (next == null) return true;
            current = next;
            return false;
        }

        private Pawn FindNext(Map map, Vector3 fromPos, IntVec3 fromCell)
        {
            Pawn best = null;
            float bestScore = float.MaxValue;
            foreach (Pawn p in ACUtil.EnemiesInRadius(map, fromCell, jumpRadius, caster))
            {
                if (hit.Contains(p)) continue;
                if (!GenSight.LineOfSight(fromCell, p.Position, map, true)) continue;
                float d = (p.Position - fromCell).LengthHorizontal;
                int stacks = ACMarks.GetStacks(p);
                // marked pawns are strongly preferred
                float score = d - stacks * 3f;
                if (score < bestScore) { bestScore = score; best = p; }
            }
            return best;
        }
    }

    /// <summary>Maelstrom: a vortex opens on a cell, drags every enemy toward its eye for about a second, then collapses in a crushing burst.</summary>
    public class Seq_Maelstrom : AC_Seq
    {
        private Pawn caster;
        private IntVec3 center;
        private float radius;
        private float damage;
        private float burnChance; // kept for save compatibility; unused
        private const int Telegraph = 18;
        private const int PullEnd = 78;
        private const int PullEvery = 8;

        public Seq_Maelstrom() { }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref caster, "caster");
            Scribe_Values.Look(ref center, "center");
            Scribe_Values.Look(ref radius, "radius", 4.5f);
            Scribe_Values.Look(ref damage, "damage", 22f);
            Scribe_Values.Look(ref burnChance, "burnChance", 0.5f);
        }

        public Seq_Maelstrom(Pawn caster, IntVec3 center, float radius, float damage, float burnChance)
        {
            this.caster = caster;
            this.center = center;
            this.radius = radius;
            this.damage = damage;
            this.burnChance = burnChance;
        }

        public override bool Tick(Map map)
        {
            Vector3 pos = center.ToVector3Shifted();
            if (age == 1)
            {
                ACFx.Sfx(AC_DefOf.AC_Sound_Pull, center, map);
                ACFx.Flip(map, pos, AC_MoteDefOf.AC_Mote_Ripple, radius * 2.0f, 0f);
            }
            if (age == Telegraph) ACFx.Flip(map, pos, AC_MoteDefOf.AC_Mote_Vortex, radius * 2.3f, 0f);
            if (age < Telegraph)
            {
                if (age % 4 == 0)
                {
                    float t = (float)age / Telegraph;
                    ACFx.Ring(map, pos, AC_DefOf.AC_Bubble, radius * (1.05f - 0.6f * t), 8, 0.7f, age * 9f);
                }
                return false;
            }

            if (age < PullEnd)
            {
                if (age % 20 == 0) ACFx.Flip(map, pos, AC_MoteDefOf.AC_Mote_Vortex, radius * 2.3f, age * 3f);
                if (age % PullEvery == 0)
                {
                    foreach (Pawn p in ACUtil.EnemiesInRadius(map, center, radius, caster))
                    {
                        ACUtil.Pull(p, center);
                        if (age % 24 == 0) ACUtil.Strike(p, caster, DamageDefOf.Blunt, damage * 0.18f, 0.2f, false, 0f);
                    }
                    ACFx.Burst(map, pos, 2, radius * 0.8f, AC_DefOf.AC_Bubble, 0.8f);
                }
                return false;
            }

            // collapse
            ACFx.Sfx(AC_DefOf.AC_Sound_Flare, center, map);
            ACFx.Flip(map, pos, AC_MoteDefOf.AC_Mote_Burst, radius * 2.4f, Rand.Range(0f, 360f));
            ACFx.Flip(map, pos, AC_MoteDefOf.AC_Mote_Ripple, radius * 2.6f, 0f);
            ACFx.Burst(map, pos, 14, radius * 0.9f, AC_DefOf.AC_Bubble, 0.9f);
            int hit = 0;
            foreach (Pawn p in ACUtil.EnemiesInRadius(map, center, radius, caster))
            {
                ACUtil.Strike(p, caster, DamageDefOf.Blunt, damage, 0.35f, true, 0.3f);
                ACFx.Fleck(map, p.DrawPos, AC_DefOf.AC_SplashHit, 1.2f, Rand.Range(0f, 360f));
                hit++;
            }
            ACMarks.ApplyRiptide(caster);
            ACTide.Add(caster, 3f * hit);
            return true;
        }
    }

    /// <summary>AbyssalDescent (ultimate): cut-in charge -> dome darkness (allies warded) -> burst.</summary>
    public class Seq_AbyssalDescent : AC_Seq
    {
        private Pawn caster;
        private IntVec3 center;
        private float radius;
        private int chargeTicks;
        private int domeTicks;
        private float damage;
        private float allyWardRadius;
        private int phase; // 0 charge, 1 dome, 2 finish
        private int phaseStart;

        public Seq_AbyssalDescent() { }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref caster, "caster");
            Scribe_Values.Look(ref center, "center");
            Scribe_Values.Look(ref radius, "radius", 9.9f);
            Scribe_Values.Look(ref chargeTicks, "chargeTicks", 60);
            Scribe_Values.Look(ref domeTicks, "domeTicks", 90);
            Scribe_Values.Look(ref damage, "damage", 38f);
            Scribe_Values.Look(ref allyWardRadius, "allyWardRadius", 9.9f);
            Scribe_Values.Look(ref phase, "phase", 0);
            Scribe_Values.Look(ref phaseStart, "phaseStart", 0);
        }

        public Seq_AbyssalDescent(Pawn caster, IntVec3 center, float radius, int chargeTicks, int domeTicks, float damage, float allyWardRadius)
        {
            this.caster = caster;
            this.center = center;
            this.radius = radius;
            this.chargeTicks = Math.Max(10, chargeTicks);
            this.domeTicks = Math.Max(20, domeTicks);
            this.damage = damage;
            this.allyWardRadius = allyWardRadius;
        }

        public override void Abort(Map map)
        {
            AC_CutInManager.Instance?.EndDome();
        }

        public override bool Tick(Map map)
        {
            if (caster == null || caster.Dead || !caster.Spawned || caster.Map != map)
            {
                AC_CutInManager.Instance?.EndDome();
                return true;
            }
            Vector3 pos = center.ToVector3Shifted();
            int local = age - phaseStart;

            if (loaded)
            {
                loaded = false;
                // the darkness overlay lives in a GameComponent that is not saved: restore it for the remaining dome time
                if (phase == 1) AC_CutInManager.Instance?.BeginDome(Math.Max(10, domeTicks - local + 10));
            }

            switch (phase)
            {
                case 0:
                    if (age == 1)
                    {
                        AC_CutInManager.Instance?.TriggerCutIn(Mathf.Max(0.9f, chargeTicks / 60f * 1.2f));
                        ACFx.Sfx(AC_DefOf.AC_Sound_UltCharge, caster.Position, map);
                        ACUtil.Face(caster, pos);
                    }
                    if (local % 6 == 0)
                    {
                        float t = (float)local / chargeTicks;
                        ACFx.Flip(map, caster.DrawPos, AC_MoteDefOf.AC_Mote_Ripple, 1.2f + t * 2.4f, 0f);
                        ACFx.Fleck(map, caster.DrawPos, AC_DefOf.AC_PearlGlint, 0.7f + t, Rand.Range(0f, 360f));
                        ACFx.Ring(map, pos, AC_DefOf.AC_Bubble, radius * (1f - 0.7f * t), 10, 0.7f, local * 7f);
                    }
                    if (local >= chargeTicks)
                    {
                        EnterDome(map, pos);
                    }
                    return false;

                case 1:
                    if (local % 8 == 0)
                    {
                        ACFx.Ring(map, pos, AC_DefOf.AC_DomeRim, radius * 0.95f, 14, 1.2f, local * 3f);
                        ACFx.Flip(map, pos, AC_MoteDefOf.AC_Mote_Vortex, radius * 1.8f, local * 2f);
                        ACFx.Burst(map, pos, 3, radius * 0.8f, AC_DefOf.AC_TideWisp, 1.1f);
                    }
                    if (local % 20 == 0)
                    {
                        // keep wards fresh on allies standing within the protected zone
                        foreach (Pawn a in ACUtil.AlliesInRadius(map, center, allyWardRadius, caster)) ACMarks.ApplyWard(a);
                    }
                    if (local >= domeTicks)
                    {
                        Detonate(map, pos);
                        phase = 2;
                        phaseStart = age;
                    }
                    return false;

                default:
                    if (local == 24)
                    {
                        ACFx.Sfx(AC_DefOf.AC_Sound_UltFinish, center, map);
                        ACFx.Fleck(map, pos, AC_DefOf.AC_PearlGlint, radius * 0.45f, 0f);
                    }
                    return local >= 30;
            }
        }

        private void EnterDome(Map map, Vector3 pos)
        {
            phase = 1;
            phaseStart = age;
            AC_CutInManager.Instance?.BeginDome(domeTicks + 10);
            ACFx.Fleck(map, pos, AC_DefOf.AC_MoonDisc, radius * 1.3f, 0f);
            ACFx.Fleck(map, pos, AC_DefOf.AC_DomeRim, radius * 2f, 0f);
            foreach (Pawn a in ACUtil.AlliesInRadius(map, center, allyWardRadius, caster))
            {
                ACMarks.ApplyWard(a);
                ACFx.Sfx(AC_DefOf.AC_Sound_Ward, a.Position, map);
            }
            // enemies inside the dome get a mark so the burst has teeth even without prior setup
            foreach (Pawn e in ACUtil.EnemiesInRadius(map, center, radius, caster)) ACMarks.AddStack(e, caster, 1);
        }

        private void Detonate(Map map, Vector3 pos)
        {
            AC_CutInManager.Instance?.EndDome();
            AC_CutInManager.Instance?.TriggerFlash();
            ACFx.Sfx(AC_DefOf.AC_Sound_UltBurst, center, map);
            ACFx.Sfx(AC_DefOf.AC_Sound_Wave, center, map);
            ACFx.Flip(map, pos, AC_MoteDefOf.AC_Mote_Burst, radius * 3.2f, Rand.Range(0f, 360f));
            ACFx.Flip(map, pos, AC_MoteDefOf.AC_Mote_Ripple, radius * 3.4f, 0f);
            for (int w = 0; w < 4; w++) ACFx.Flip(map, pos, AC_MoteDefOf.AC_Mote_Wave, radius * 2.4f, w * 90f + 20f);
            ACFx.Ring(map, pos, AC_DefOf.AC_TideArc, radius * 0.7f, 12, 2f);
            ACFx.Burst(map, pos, 24, radius, AC_DefOf.AC_Bubble, 1.1f);

            foreach (Pawn e in ACUtil.EnemiesInRadius(map, center, radius, caster))
            {
                ACUtil.Strike(e, caster, DamageDefOf.Blunt, damage, 0.5f, true, 0.35f);
                if (!e.Dead) ACUtil.Push(e, center, 4);
                ACFx.Fleck(map, e.DrawPos, AC_DefOf.AC_SplashHit, 1.4f, Rand.Range(0f, 360f));
                ACFx.Fleck(map, e.DrawPos, AC_DefOf.AC_PearlGlint, 1.0f, Rand.Range(0f, 360f));
            }
            foreach (Pawn a in ACUtil.AlliesInRadius(map, center, allyWardRadius, caster)) ACMarks.ApplyWard(a);
            ACMarks.ApplyRiptide(caster);
        }
    }
}
