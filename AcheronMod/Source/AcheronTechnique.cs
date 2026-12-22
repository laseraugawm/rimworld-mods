// Acheron's Blade and Coat - the technique as her basic attack.
// The katana always stays in its scabbard. Every melee attack on a creature becomes the technique while she has a charge:
// she vanishes, reappears beside the target on the side the cut needs, draws, cuts once in a big curved sweep
// (across, straight down, diagonal, rising from the ground; they take turns) and the target dies (bosses and huge creatures take a heavy wound instead). Up to 5 charges; one comes
// back every 2 seconds. With none left she hits with the sheathed blade. The ability button does the same from a
// distance. The picture of the cut is AcheronSlashFx.
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace AcheronMod
{
    public static class AcheronTechnique
    {
        public const int MaxCharges = 5, RechargeTicks = 120;
        /// <summary>How soon she may attack again after a technique (a chain of five takes about 3 seconds).</summary>
        public const int ChainTicks = 38;
        public const float BossDamage = 160f;

        /// <summary>Normal enemies die outright; bosses and huge creatures are only badly hurt.</summary>
        public static bool DiesOutright(Pawn p)
        {
            if (p.kindDef != null && p.kindDef.isBoss) return false;
            return p.BodySize <= 3.5f;
        }

        /// <summary>Starts the technique on victim. Returns false if it could not (nothing is used up then).</summary>
        public static bool Perform(Pawn caster, Pawn victim)
        {
            Map map = caster.Map;
            MapComponent_AcheronFX fx = MapComponent_AcheronFX.For(map);
            CompAcheronKatana comp = AcheronUtility.KatanaComp(caster);
            if (map == null || fx == null || comp == null || victim == null || victim.Dead || !victim.Spawned || victim.Map != map) return false;
            if (!comp.TryUseCharge()) return false;

            IntVec3 home = caster.Position;
            Vector3 from = caster.DrawPos;
            int combo = comp.NextCombo();
            float phi; bool ccw;
            IntVec3 land = Landing(caster, victim, combo, out phi, out ccw);
            AcheronUtility.Sound(AcheronDefOf.Acheron_Dash, home, map);
            if (land.IsValid && land != home) AcheronUtility.Teleport(caster, land);
            Vector3 to = caster.Position.ToVector3Shifted();
            caster.Rotation = AcheronSlashFx.FaceFor(to, victim.DrawPos, ccw);
            float angle = AcheronUtility.Angle(to, victim.DrawPos);
            // the hit lands on the cut's own clock (the world is slowed while it plays)
            AcheronSlashFx.Start(map, caster, from, to, victim.DrawPos, combo, phi, ccw, delegate
            {
                if (caster.Dead || !caster.Spawned) return;
                AcheronUtility.Sound(AcheronDefOf.Acheron_Technique, caster.Position, map);
                if (victim.Dead || !victim.Spawned || victim.Map != map) return;
                ThingDef weapon = caster.equipment != null && caster.equipment.Primary != null ? caster.equipment.Primary.def : null;
                if (DiesOutright(victim)) victim.Kill(new DamageInfo(DamageDefOf.Cut, 9999f, 99f, angle, caster, null, weapon), null);
                else
                {
                    victim.TakeDamage(new DamageInfo(DamageDefOf.Cut, BossDamage, 1.5f, angle, caster, null, weapon));
                    AcheronUtility.AddStacks(caster, 1);
                }
            });
            // the world loses its colour at once (it stays grey through a chain); the cut dims and vignettes the rest
            AcheronScreen.grayUntil = Mathf.Max(AcheronScreen.grayUntil, Find.TickManager.TicksGame + 62);

            // after the last cut of a chain the blade goes back with a click
            int stamp = Find.TickManager.TicksGame;
            comp.lastTechTick = stamp;
            fx.Schedule(ChainTicks + 24, delegate
            {
                if (comp.lastTechTick == stamp && caster.Spawned && !caster.Dead) AcheronUtility.Sound(AcheronDefOf.Acheron_Sheathe, caster.Position, map);
            });
            return true;
        }

        /// <summary>Where she reappears: on the side of the target the cut needs (diagonal: lower left / right of it,
        /// downward: beside it, across: below it); mirrored if that cell is taken, else any free cell next to it.
        /// phi is the direction from her to the target, ccw whether the swing turns counter-clockwise.</summary>
        private static IntVec3 Landing(Pawn caster, Pawn victim, int combo, out float phi, out bool ccw)
        {
            Map map = caster.Map;
            IntVec3 tc = victim.Position;
            float basePhi; bool baseCcw;
            AcheronSlashFx.StyleOf(combo, out basePhi, out baseCcw);
            for (int m = 0; m < 2; m++)
            {
                float p = m == 0 ? basePhi : (basePhi == 90f ? 270f : 180f - basePhi);
                bool cc = m == 0 ? baseCcw : !baseCcw;
                IntVec3 cell = tc - new IntVec3(Mathf.RoundToInt(Mathf.Cos(p * Mathf.Deg2Rad)), 0, Mathf.RoundToInt(Mathf.Sin(p * Mathf.Deg2Rad)));
                if (Free(cell, caster, map)) { phi = p; ccw = cc; return cell; }
            }
            IntVec3 best = IntVec3.Invalid;
            foreach (IntVec3 cell in GenAdj.CellsAdjacent8Way(victim))
                if (Free(cell, caster, map) && (!best.IsValid || cell.DistanceToSquared(caster.Position) < best.DistanceToSquared(caster.Position))) best = cell;
            IntVec3 stand = best.IsValid ? best : caster.Position;
            phi = stand == tc ? basePhi : Mathf.Atan2(tc.z - stand.z, tc.x - stand.x) * Mathf.Rad2Deg;
            ccw = best.IsValid ? Rand.Bool : baseCcw;
            return stand;
        }

        private static bool Free(IntVec3 c, Pawn caster, Map map)
        {
            if (c == caster.Position) return true;
            if (!c.InBounds(map) || !c.Standable(map)) return false;
            Pawn other = c.GetFirstPawn(map);
            return other == null || other == caster;
        }

        // ---- test runs (-acherontesttech): enemies around her; she attacks them with plain melee orders, one after another
        private static readonly bool test = GenCommandLine.CommandLineArgPassed("acherontesttech");
        private static float testNext;
        private static int testStep, kills;
        private static List<Pawn> foes;

        public static void TestTick(Map map)
        {
            if (!test || Time.realtimeSinceStartup < testNext) return;
            Pawn who = null;
            foreach (Pawn p in map.mapPawns.FreeColonistsSpawned) if (who == null || (who.gender != Gender.Female && p.gender == Gender.Female)) who = p;
            if (who == null) return;
            if (testNext == 0f) { testNext = Time.realtimeSinceStartup + 6f; return; }
            if (foes == null)
            {
                // equip the katana and spawn 7 hostile people around her
                if (AcheronUtility.KatanaComp(who) == null)
                {
                    ThingWithComps k = (ThingWithComps)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Acheron_Katana"), GenStuff.DefaultStuffFor(DefDatabase<ThingDef>.GetNamed("Acheron_Katana")));
                    if (who.equipment.Primary != null) who.equipment.DestroyEquipment(who.equipment.Primary);
                    who.equipment.AddEquipment(k);
                }
                Faction enemy = Find.FactionManager.RandomEnemyFaction(false, false, true, TechLevel.Undefined);
                foes = new List<Pawn>();
                for (int i = 0; i < 7; i++)
                {
                    Pawn f = PawnGenerator.GeneratePawn(PawnKindDefOf.Villager, enemy);
                    float a = i * Mathf.PI * 2f / 7f;
                    IntVec3 c = (who.Position.ToVector3Shifted() + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (i % 2 == 0 ? 2.2f : 4.5f)).ToIntVec3();
                    c = CellFinder.StandableCellNear(c, map, 3f);
                    GenSpawn.Spawn(f, c, map);
                    if (f.stances != null) f.stances.stunner.StunFor(3000, who, false, false);
                    foes.Add(f);
                }
                if (who.drafter != null) who.drafter.Drafted = true;
                Find.CameraDriver.SetRootPosAndSize(who.DrawPos, 14f);
                Log.Message("[Acheron] tech test: " + foes.Count + " foes, charges " + AcheronUtility.KatanaComp(who).Charges);
                testNext = Time.realtimeSinceStartup + 1.5f;
                return;
            }
            // the next living foe, attacked with an ordinary melee order (the technique takes over when a charge is left)
            if (who.CurJob != null && who.CurJob.def == JobDefOf.AttackMelee && who.CurJob.targetA.Thing is Pawn && !((Pawn)who.CurJob.targetA.Thing).Dead) return;
            Pawn next = null;
            foreach (Pawn f in foes) if (!f.Dead && f.Spawned && (next == null || f.Position.DistanceToSquared(who.Position) < next.Position.DistanceToSquared(who.Position))) next = f;
            int dead = 0; foreach (Pawn f in foes) if (f.Dead) dead++;
            if (dead != kills) { kills = dead; Log.Message("[Acheron] tech test: " + dead + " down, charges " + AcheronUtility.KatanaComp(who).Charges + " at tick " + Find.TickManager.TicksGame); }
            if (next == null || testStep > 40) { if (testStep < 999) { testStep = 999; Log.Message("[Acheron] tech test done: " + dead + " down"); } return; }
            testStep++;
            who.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.AttackMelee, next), Verse.AI.JobTag.Misc);
            testNext = Time.realtimeSinceStartup + 0.1f;
        }

        /// <summary>After a technique swing: she may attack again soon (the verb's own long cooldown is cut short).</summary>
        public static void ShortenCooldown(Pawn caster)
        {
            MapComponent_AcheronFX fx = MapComponent_AcheronFX.For(caster.Map);
            if (fx == null) return;
            fx.Schedule(1, delegate
            {
                if (caster.stances == null) return;
                Stance_Busy b = caster.stances.curStance as Stance_Busy;
                if (b != null && b.ticksLeft > ChainTicks) b.ticksLeft = ChainTicks;
            });
        }
    }

    /// <summary>The technique's charges, shown next to her other buttons.</summary>
    [StaticConstructorOnStartup]
    public class Gizmo_AcheronCharges : Gizmo
    {
        private static readonly Texture2D Full = SolidColorMaterials.NewSolidColorTexture(new Color(0.86f, 0.16f, 0.2f));
        private static readonly Texture2D Empty = SolidColorMaterials.NewSolidColorTexture(new Color(0.16f, 0.1f, 0.12f));
        private static readonly Texture2D Bar = SolidColorMaterials.NewSolidColorTexture(new Color(1f, 0.62f, 0.52f));
        private readonly CompAcheronKatana comp;

        public Gizmo_AcheronCharges(CompAcheronKatana comp) { this.comp = comp; Order = -95f; }

        public override float GetWidth(float maxWidth) { return 136f; }

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            Rect r = new Rect(topLeft.x, topLeft.y, GetWidth(maxWidth), 75f);
            Widgets.DrawWindowBackground(r);
            Rect inner = r.ContractedBy(7f);
            int n = comp.Charges;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 24f), "Acheron_ChargesLabel".Translate(n, AcheronTechnique.MaxCharges));
            float w = (inner.width - 4f * 4f) / AcheronTechnique.MaxCharges;
            for (int i = 0; i < AcheronTechnique.MaxCharges; i++)
                GUI.DrawTexture(new Rect(inner.x + i * (w + 4f), inner.y + 28f, w, 14f), i < n ? Full : Empty);
            if (n < AcheronTechnique.MaxCharges)
                GUI.DrawTexture(new Rect(inner.x, inner.y + 48f, inner.width * comp.RefillProgress, 4f), Bar);
            Text.Anchor = TextAnchor.UpperLeft;
            TooltipHandler.TipRegion(r, "Acheron_ChargesDesc".Translate(AcheronTechnique.MaxCharges, AcheronTechnique.RechargeTicks / 60f));
            return new GizmoResult(GizmoState.Clear);
        }
    }
}
