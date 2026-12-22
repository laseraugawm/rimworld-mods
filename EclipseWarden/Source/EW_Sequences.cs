using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace EclipseWarden
{
    /// <summary>Umbral Step: caster slides cell by cell along a line, marking enemies along the way and at the landing point.</summary>
    public class Seq_UmbralDash : EW_Seq
    {
        private Pawn caster;
        private List<IntVec3> path = new List<IntVec3>();
        private int markStacks;
        private HashSet<Pawn> marked = new HashSet<Pawn>();
        private List<Pawn> markedList; // save buffer for the set
        private int index;

        public Seq_UmbralDash() { }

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

        public Seq_UmbralDash(Pawn caster, List<IntVec3> path, int markStacks)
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
                EWUtil.Teleport(caster, c);
                EWFx.Fleck(map, from, EW_DefOf.EW_ShadowWisp, Rand.Range(0.9f, 1.3f), Rand.Range(0f, 360f));
                if (Rand.Chance(0.5f)) EWFx.Fleck(map, from, EW_DefOf.EW_SlashCrescentThin, 1.2f, (caster.DrawPos - from).AngleFlat());
                MarkNearby(map, c, 1.5f);
            }

            if (index >= path.Count)
            {
                Vector3 pos = caster.DrawPos;
                EWFx.Fleck(map, pos, EW_DefOf.EW_UmbraBurst, 1.4f, Rand.Range(0f, 360f));
                EWFx.Fleck(map, pos, EW_DefOf.EW_CoronaRing, 1.1f, 0f);
                EWFx.Fleck(map, pos, EW_DefOf.EW_GlintStar, 1.0f, Rand.Range(0f, 360f));
                EWFx.Sfx(EW_DefOf.EW_Sound_Step, caster.Position, map);
                MarkNearby(map, caster.Position, 2.2f);
                EWMarks.ApplyAfterglow(caster);
                return true;
            }
            return false;
        }

        private void MarkNearby(Map map, IntVec3 center, float radius)
        {
            foreach (Pawn p in EWUtil.EnemiesInRadius(map, center, radius, caster))
            {
                if (!marked.Add(p)) continue;
                EWMarks.AddStack(p, caster, markStacks);
                EWFx.Fleck(map, p.DrawPos, EW_DefOf.EW_HitSpark, 1.0f, Rand.Range(0f, 360f));
                EWFx.Sfx(EW_DefOf.EW_Sound_SlashLight, p.Position, map);
            }
        }
    }

    /// <summary>Corona Flurry: closes in on the target and lands N rapid cuts, the last one heavier.</summary>
    public class Seq_CoronaFlurry : EW_Seq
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

        public Seq_CoronaFlurry() { }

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

        public Seq_CoronaFlurry(Pawn caster, Pawn target, int hits, float damage, int interval, int markStacks)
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
                    && EWUtil.TryFindAdjacentStandable(map, target.Position, caster.Position, out IntVec3 land))
                {
                    EWFx.Fleck(map, caster.DrawPos, EW_DefOf.EW_ShadowWisp, 1.3f, Rand.Range(0f, 360f));
                    EWUtil.Teleport(caster, land);
                    EWFx.Sfx(EW_DefOf.EW_Sound_Step, land, map);
                }
            }
            EWUtil.Face(caster, target.DrawPos);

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
            EWUtil.Strike(target, caster, DamageDefOf.Cut, dmg, 0.3f, false, 0f);
            EWFx.Fleck(map, pos, EW_DefOf.EW_SlashCrescent, last ? 1.6f : 1.2f, rot);
            EWFx.Fleck(map, pos, EW_DefOf.EW_SlashCrescentThin, 1.3f, rot + 30f);
            EWFx.Fleck(map, pos, EW_DefOf.EW_HitSpark, last ? 1.3f : 0.9f, Rand.Range(0f, 360f));
            EWFx.Sfx(last ? EW_DefOf.EW_Sound_SlashHeavy : EW_DefOf.EW_Sound_SlashLight, target.Position, map);
            if (last)
            {
                EWFx.Fleck(map, pos, EW_DefOf.EW_CoronaFlare, 1.3f, Rand.Range(0f, 360f));
                EWFx.Fleck(map, pos, EW_DefOf.EW_GlintStar, 1.1f, Rand.Range(0f, 360f));
            }
        }

        private void Finish(Map map)
        {
            if (landed > 0 && target != null && !target.Dead) EWMarks.AddStack(target, caster, markStacks);
        }
    }

    /// <summary>Penumbra Chain: arcs between enemies, each jump detonating the mark on the pawn it lands on.</summary>
    public class Seq_PenumbraChain : EW_Seq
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

        public Seq_PenumbraChain() { }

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

        public Seq_PenumbraChain(Pawn caster, Pawn first, int maxJumps, float jumpRadius, float damage, bool consumeMarks)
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
            EWFx.ArcLine(map, lastPos, pos, 1f);
            EWFx.Fleck(map, pos, EW_DefOf.EW_UmbraBurst, 1.0f, Rand.Range(0f, 360f));
            EWFx.Fleck(map, pos, EW_DefOf.EW_HitSpark, 1.2f, Rand.Range(0f, 360f));
            EWFx.Sfx(EW_DefOf.EW_Sound_Chain, current.Position, map);
            // damage first so the amp-patch applies, then (if not consuming) refresh the mark
            float dealt = EWUtil.Strike(current, caster, DamageDefOf.Burn, damage, 0.4f, consumeMarks, 0.35f);
            if (!consumeMarks && !current.Dead) EWMarks.AddStack(current, caster, 1);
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
            foreach (Pawn p in EWUtil.EnemiesInRadius(map, fromCell, jumpRadius, caster))
            {
                if (hit.Contains(p)) continue;
                if (!GenSight.LineOfSight(fromCell, p.Position, map, true)) continue;
                float d = (p.Position - fromCell).LengthHorizontal;
                int stacks = EWMarks.GetStacks(p);
                // marked pawns are strongly preferred
                float score = d - stacks * 3f;
                if (score < bestScore) { bestScore = score; best = p; }
            }
            return best;
        }
    }

    /// <summary>Solar Flare: short telegraph then a burning explosion on a cell.</summary>
    public class Seq_SolarFlare : EW_Seq
    {
        private Pawn caster;
        private IntVec3 center;
        private float radius;
        private float damage;
        private float burnChance;
        private const int Telegraph = 18;

        public Seq_SolarFlare() { }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref caster, "caster");
            Scribe_Values.Look(ref center, "center");
            Scribe_Values.Look(ref radius, "radius", 4.5f);
            Scribe_Values.Look(ref damage, "damage", 22f);
            Scribe_Values.Look(ref burnChance, "burnChance", 0.5f);
        }

        public Seq_SolarFlare(Pawn caster, IntVec3 center, float radius, float damage, float burnChance)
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
                EWFx.Sfx(EW_DefOf.EW_Sound_Flare, center, map);
                EWFx.Fleck(map, pos, EW_DefOf.EW_CoronaRing, radius * 0.9f, 0f);
            }
            if (age < Telegraph)
            {
                if (age % 4 == 0)
                {
                    float t = (float)age / Telegraph;
                    EWFx.Ring(map, pos, EW_DefOf.EW_Ember, radius * (1.05f - 0.6f * t), 8, 0.7f, age * 9f);
                    EWFx.Fleck(map, pos, EW_DefOf.EW_CoronaFlare, 0.5f + t * 0.8f, Rand.Range(0f, 360f));
                }
                return false;
            }

            // detonation
            EWFx.Sfx(EW_DefOf.EW_Sound_Flare, center, map);
            EWFx.Fleck(map, pos, EW_DefOf.EW_CoronaFlare, radius * 0.95f, Rand.Range(0f, 360f));
            EWFx.Fleck(map, pos, EW_DefOf.EW_CoronaRing, radius * 1.1f, 0f);
            EWFx.Fleck(map, pos, EW_DefOf.EW_GlintStar, radius * 0.6f, Rand.Range(0f, 360f));
            EWFx.Burst(map, pos, 14, radius * 0.9f, EW_DefOf.EW_Ember, 0.9f);

            foreach (Pawn p in EWUtil.EnemiesInRadius(map, center, radius, caster))
            {
                EWUtil.Strike(p, caster, DamageDefOf.Burn, damage, 0.35f, true, 0.3f);
                if (!p.Dead && Rand.Chance(burnChance)) p.TryAttachFire(0.35f, caster);
                EWFx.Fleck(map, p.DrawPos, EW_DefOf.EW_HitSpark, 1.2f, Rand.Range(0f, 360f));
            }
            EWMarks.ApplyAfterglow(caster);
            return true;
        }
    }

    /// <summary>Totality (ultimate): cut-in charge -> dome darkness (allies warded) -> burst.</summary>
    public class Seq_Totality : EW_Seq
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

        public Seq_Totality() { }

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

        public Seq_Totality(Pawn caster, IntVec3 center, float radius, int chargeTicks, int domeTicks, float damage, float allyWardRadius)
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
            EW_CutInManager.Instance?.EndDome();
        }

        public override bool Tick(Map map)
        {
            if (caster == null || caster.Dead || !caster.Spawned || caster.Map != map)
            {
                EW_CutInManager.Instance?.EndDome();
                return true;
            }
            Vector3 pos = center.ToVector3Shifted();
            int local = age - phaseStart;

            if (loaded)
            {
                loaded = false;
                // the darkness overlay lives in a GameComponent that is not saved: restore it for the remaining dome time
                if (phase == 1) EW_CutInManager.Instance?.BeginDome(Math.Max(10, domeTicks - local + 10));
            }

            switch (phase)
            {
                case 0:
                    if (age == 1)
                    {
                        EW_CutInManager.Instance?.TriggerCutIn(Mathf.Max(0.9f, chargeTicks / 60f * 1.2f));
                        EWFx.Sfx(EW_DefOf.EW_Sound_UltCharge, caster.Position, map);
                        EWUtil.Face(caster, pos);
                    }
                    if (local % 6 == 0)
                    {
                        float t = (float)local / chargeTicks;
                        EWFx.Ring(map, caster.DrawPos, EW_DefOf.EW_CoronaRing, 0.1f, 1, 1.2f + t * 1.6f);
                        EWFx.Fleck(map, caster.DrawPos, EW_DefOf.EW_GlintStar, 0.7f + t, Rand.Range(0f, 360f));
                        EWFx.Ring(map, pos, EW_DefOf.EW_Ember, radius * (1f - 0.7f * t), 10, 0.7f, local * 7f);
                    }
                    if (local >= chargeTicks)
                    {
                        EnterDome(map, pos);
                    }
                    return false;

                case 1:
                    if (local % 8 == 0)
                    {
                        EWFx.Ring(map, pos, EW_DefOf.EW_DomeRim, radius * 0.95f, 14, 1.2f, local * 3f);
                        EWFx.Fleck(map, pos, EW_DefOf.EW_EclipseDisc, radius * 0.5f, 0f);
                        EWFx.Burst(map, pos, 3, radius * 0.8f, EW_DefOf.EW_ShadowWisp, 1.1f);
                    }
                    if (local % 20 == 0)
                    {
                        // keep wards fresh on allies standing within the protected zone
                        foreach (Pawn a in EWUtil.AlliesInRadius(map, center, allyWardRadius, caster)) EWMarks.ApplyWard(a);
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
                        EWFx.Sfx(EW_DefOf.EW_Sound_UltFinish, center, map);
                        EWFx.Fleck(map, pos, EW_DefOf.EW_GlintStar, radius * 0.45f, 0f);
                    }
                    return local >= 30;
            }
        }

        private void EnterDome(Map map, Vector3 pos)
        {
            phase = 1;
            phaseStart = age;
            EW_CutInManager.Instance?.BeginDome(domeTicks + 10);
            EWFx.Fleck(map, pos, EW_DefOf.EW_EclipseDisc, radius * 1.3f, 0f);
            EWFx.Fleck(map, pos, EW_DefOf.EW_DomeRim, radius * 2f, 0f);
            foreach (Pawn a in EWUtil.AlliesInRadius(map, center, allyWardRadius, caster))
            {
                EWMarks.ApplyWard(a);
                EWFx.Sfx(EW_DefOf.EW_Sound_Ward, a.Position, map);
            }
            // enemies inside the dome get a mark so the burst has teeth even without prior setup
            foreach (Pawn e in EWUtil.EnemiesInRadius(map, center, radius, caster)) EWMarks.AddStack(e, caster, 1);
        }

        private void Detonate(Map map, Vector3 pos)
        {
            EW_CutInManager.Instance?.EndDome();
            EW_CutInManager.Instance?.TriggerFlash();
            EWFx.Sfx(EW_DefOf.EW_Sound_UltBurst, center, map);
            EWFx.Fleck(map, pos, EW_DefOf.EW_CoronaFlare, radius * 2.2f, Rand.Range(0f, 360f));
            EWFx.Fleck(map, pos, EW_DefOf.EW_CoronaRing, radius * 2.4f, 0f);
            EWFx.Fleck(map, pos, EW_DefOf.EW_UmbraBurst, radius * 1.6f, Rand.Range(0f, 360f));
            EWFx.Ring(map, pos, EW_DefOf.EW_LightningArc, radius * 0.7f, 12, 2f);
            EWFx.Burst(map, pos, 24, radius, EW_DefOf.EW_Ember, 1.1f);

            foreach (Pawn e in EWUtil.EnemiesInRadius(map, center, radius, caster))
            {
                EWUtil.Strike(e, caster, DamageDefOf.Burn, damage, 0.5f, true, 0.35f);
                if (!e.Dead && Rand.Chance(0.5f)) e.TryAttachFire(0.4f, caster);
                EWFx.Fleck(map, e.DrawPos, EW_DefOf.EW_HitSpark, 1.4f, Rand.Range(0f, 360f));
                EWFx.Fleck(map, e.DrawPos, EW_DefOf.EW_GlintStar, 1.0f, Rand.Range(0f, 360f));
            }
            foreach (Pawn a in EWUtil.AlliesInRadius(map, center, allyWardRadius, caster)) EWMarks.ApplyWard(a);
            EWMarks.ApplyAfterglow(caster);
        }
    }
}
