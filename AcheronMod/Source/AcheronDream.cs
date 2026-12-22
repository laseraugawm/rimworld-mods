// Acheron's Blade and Coat - the Dream ultimate (uses 9 Dream Fragments).
// Time stops; she draws, and behind a sheet of red silk the world becomes a black mirror sea under a giant black hole. Every
// hostile creature within pullRadius is pulled in: on the map they are set down right in front of her, in the scene they
// stand before her under the black hole. Three attacks, each on the player's button, every blow landing on all of them;
// then the last cut breaks the black hole and all of them take the final blow. The picture is AcheronSlashFx.Dream.
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    public class CompProperties_AcheronDream : CompProperties_AbilityEffect
    {
        public int requiredStacks = 9;
        public float cutDamage = 35f;          // each cut of attacks 1 and 2
        public float bloomDamage = 60f;        // the cut that makes the flower bloom
        public float areaDamage = 70f;         // the great cut of attack 3
        public float finaleDamage = 160f;      // the last blow, on every creature pulled in
        public float pullRadius = 16f;         // hostile creatures this near are pulled in
        public int maxPulled = 12;
        // (no longer used; kept so old defs still load)
        public float areaRadius = 9f, finaleRadius = 14f, reach = 14f;
        public float armorPenetration = 0.8f;

        public CompProperties_AcheronDream()
        {
            compClass = typeof(CompAbilityEffect_AcheronDream);
        }
    }

    public class CompAbilityEffect_AcheronDream : CompAbilityEffect_AcheronBase
    {
        public new CompProperties_AcheronDream Props { get { return (CompProperties_AcheronDream)props; } }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) { return true; }

        public override bool GizmoDisabled(out string reason)
        {
            int have = AcheronUtility.GetStacks(parent.pawn);
            if (have < Props.requiredStacks)
            {
                reason = "Acheron_NeedStacks".Translate(have, Props.requiredStacks);
                return true;
            }
            if (AcheronSlashFx.DreamActive) { reason = ""; return true; }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            AcheronDream.Perform(parent.pawn, Props, true);
        }
    }

    public static class AcheronDream
    {
        /// <summary>Spends the fragments and plays the whole ultimate. lethal=false: the picture only (tests, dev).</summary>
        public static void Perform(Pawn caster, CompProperties_AcheronDream props, bool spend)
        {
            Map map = caster == null ? null : caster.Map;
            MapComponent_AcheronFX fx = MapComponent_AcheronFX.For(map);
            if (map == null || fx == null || AcheronSlashFx.DreamActive) return;
            if (spend) Spend(caster, props.requiredStacks);
            AcheronUtility.SetInvulnerable(caster, true);
            if (caster.pather != null) caster.pather.StopDead();
            if (Find.TickManager.CurTimeSpeed > TimeSpeed.Normal) Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
                if (p != caster && p.HostileTo(caster) && p.stances != null && p.stances.stunner != null)
                    p.stances.stunner.StunFor(240, caster, false, false);
            if (Find.CurrentMap == map) fx.FocusCamera(caster.DrawPos + new Vector3(0f, 0f, 0.6f), 6.5f);
            CompAcheronKatana katana = AcheronUtility.KatanaComp(caster);
            if (katana != null) katana.DrawBlade(caster);

            IntVec3 home = caster.Position;
            HashSet<Pawn> struck = new HashSet<Pawn>();
            List<Pawn> pulled = new List<Pawn>();
            AcheronSlashFx.DreamHooks h = new AcheronSlashFx.DreamHooks();
            // the stage opens: the nearest hostile creatures in reach are pulled out of where they stood and set down in
            // front of her (east of her, nearest first), held still
            h.pull = delegate
            {
                if (caster.Dead || !caster.Spawned) return pulled;
                List<Pawn> near = Enemies(caster, map, home.ToVector3Shifted(), props.pullRadius);
                HashSet<IntVec3> taken = new HashSet<IntVec3>();
                taken.Add(home);
                for (int i = 0; i < near.Count && pulled.Count < props.maxPulled; i++)
                {
                    Pawn p = near[i];
                    IntVec3 want = home + new IntVec3(3 + (i / 3) * 2, 0, (i % 3) * 2 - 2);
                    IntVec3 cell = IntVec3.Invalid;
                    for (int k = 0; k < 60 && !cell.IsValid; k++)
                    {
                        IntVec3 c = want + GenRadial.RadialPattern[k];
                        if (c.InBounds(map) && c.Standable(map) && !taken.Contains(c) && c.GetFirstPawn(map) == null) cell = c;
                    }
                    try
                    {
                        if (cell.IsValid)
                        {
                            taken.Add(cell);
                            if (p.pather != null) p.pather.StopDead();
                            p.Position = cell;
                            p.Notify_Teleported(true, true);
                        }
                        if (p.stances != null && p.stances.stunner != null) p.stances.stunner.StunFor(300, caster, false, false);
                    }
                    catch (System.Exception e) { Log.Warning("[Acheron] dream ultimate: could not pull " + p + ": " + e.Message); }
                    pulled.Add(p);
                }
                return pulled;
            };
            h.strike = delegate(int attack, int hit, Pawn p)
            {
                if (caster.Dead || p == null || p.Dead) return;
                float dmg = attack == 2 ? props.areaDamage : (attack == 0 && hit == 1) || (attack == 1 && hit == 2) ? props.bloomDamage : props.cutDamage;
                AcheronUtility.Strike(caster, p, dmg, props.armorPenetration);
                struck.Add(p);
            };
            h.finale = delegate
            {
                if (caster.Dead) return;
                foreach (Pawn p in pulled) if (p != null && p.Spawned && !p.Dead) { AcheronUtility.Strike(caster, p, props.finaleDamage, props.armorPenetration); struck.Add(p); }
            };
            h.end = delegate
            {
                if (caster != null) AcheronUtility.SetInvulnerable(caster, false);
                MapComponent_AcheronFX f2 = MapComponent_AcheronFX.For(map);
                if (f2 != null) f2.RestoreCamera();
                if (caster != null && !caster.Dead && katana != null && caster.Spawned) katana.SheatheBlade(caster);
                Log.Message("[Acheron] dream ultimate done: " + pulled.Count + " pulled, " + struck.Count + " struck");
            };
            Messages.Message("Acheron_DreamMessage".Translate(caster.LabelShort), new TargetInfo(caster.Position, map, false), MessageTypeDefOf.NeutralEvent, false);
            AcheronSlashFx.StartDream(map, caster, h);
        }

        private static List<Pawn> Enemies(Pawn caster, Map map, Vector3 at, float radius)
        {
            List<Pawn> list = AcheronUtility.HostilePawnsInRadius(caster, map, at.ToIntVec3(), radius).Where(p => p != null && p.Spawned && !p.Dead).ToList();
            list.Sort((a, b) => (a.DrawPos - at).sqrMagnitude.CompareTo((b.DrawPos - at).sqrMagnitude));
            return list;
        }

        private static void Spend(Pawn pawn, int n)
        {
            if (pawn == null || pawn.health == null) return;
            Hediff hd = pawn.health.hediffSet.GetFirstHediffOfDef(AcheronDefOf.Acheron_SlashedDream);
            if (hd == null) return;
            if (hd.Severity - n < 0.5f) AcheronUtility.ClearStacks(pawn);
            else hd.Severity -= n;
        }

        // ---- test runs (-acherontestdream): enemies round her, she casts it; the waits are pressed automatically
        private static readonly bool test = GenCommandLine.CommandLineArgPassed("acherontestdream");
        private static float testNext;
        private static int testStep;

        public static void TestTick(Map map)
        {
            if (!test || testStep >= 3 || Time.realtimeSinceStartup < testNext) return;
            Pawn who = null;
            foreach (Pawn p in map.mapPawns.FreeColonistsSpawned) if (who == null || (who.gender != Gender.Female && p.gender == Gender.Female)) who = p;
            if (who == null) return;
            if (testNext == 0f) { testNext = Time.realtimeSinceStartup + 6f; return; }
            if (testStep == 0)
            {
                ThingDef kd = DefDatabase<ThingDef>.GetNamed("Acheron_Katana");
                if (AcheronUtility.KatanaComp(who) == null)
                {
                    ThingWithComps k = (ThingWithComps)ThingMaker.MakeThing(kd, GenStuff.DefaultStuffFor(kd));
                    if (who.equipment.Primary != null) who.equipment.DestroyEquipment(who.equipment.Primary);
                    who.equipment.AddEquipment(k);
                }
                Faction enemy = Find.FactionManager.RandomEnemyFaction(false, false, true, TechLevel.Undefined);
                for (int i = 0; i < 6; i++)
                {
                    Pawn f = PawnGenerator.GeneratePawn(PawnKindDefOf.Villager, enemy);
                    float a = (i * 60f + 20f) * Mathf.Deg2Rad;
                    IntVec3 c = (who.Position.ToVector3Shifted() + new Vector3(Mathf.Cos(a) * (i < 2 ? 3.5f : 5.5f), 0f, Mathf.Sin(a) * (i < 2 ? 2.2f : 3.5f))).ToIntVec3();
                    c = CellFinder.StandableCellNear(c, map, 3f);
                    GenSpawn.Spawn(f, c, map);
                    if (f.stances != null) f.stances.stunner.StunFor(3000, who, false, false);
                }
                if (who.drafter != null) who.drafter.Drafted = true;
                Find.CameraDriver.SetRootPosAndSize(who.DrawPos, 7f);
                testStep = 1; testNext = Time.realtimeSinceStartup + 2f;
                return;
            }
            if (testStep == 1)
            {
                CompProperties_AcheronDream props = new CompProperties_AcheronDream();
                AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail("Acheron_DreamBloom");
                if (def != null && def.comps != null) foreach (var c in def.comps) if (c is CompProperties_AcheronDream) props = (CompProperties_AcheronDream)c;
                Log.Message("[Acheron] dream test: cast (ability " + (def != null && who.abilities.GetAbility(def) != null ? "granted" : "missing") + ")");
                Perform(who, props, false);
                testStep = 2; testNext = Time.realtimeSinceStartup + 1f;
                return;
            }
            if (!AcheronSlashFx.DreamActive) { testStep = 3; Log.Message("[Acheron] dream test done"); }
            else testNext = Time.realtimeSinceStartup + 0.5f;
        }
    }
}
