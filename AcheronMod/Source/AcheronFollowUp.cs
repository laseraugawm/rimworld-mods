// Acheron's Blade and Coat - special follow-up attack, played out on the map.
//  An area attack aimed at an enemy or at the ground (range ring, area ring and marks on who it will hit while aiming).
//  She draws where she stands, sweeps the blade across once and the stroke flies as far as the skill reaches. Where it hit, space
//  cracks into glass; at the click of her sheath it shatters, a black hole shows behind it (the big hit on every enemy
//  nearby and along the stroke), extra cuts land on random enemies while it hangs open, then it closes.
//  The picture is AcheronSlashFx.Special (AcheronSpecialFx.cs).
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    public class CompProperties_AcheronFollowUp : CompProperties_AbilityEffect
    {
        public float radius = 7.9f;
        public float mainDamage = 30f;
        public float extraDamage = 12f;
        public int extraHits = 4;
        public float armorPenetration = 0.7f;
        /// <summary>Kept so older Defs still load; the attack is drawn on the map now, without a cut-in.</summary>
        public float customCutInFps = 24f;

        public CompProperties_AcheronFollowUp()
        {
            compClass = typeof(CompAbilityEffect_AcheronFollowUp);
        }
    }

    public class CompAbilityEffect_AcheronFollowUp : CompAbilityEffect_AcheronBase
    {
        public new CompProperties_AcheronFollowUp Props
        {
            get { return (CompProperties_AcheronFollowUp)props; }
        }

        private float Range { get { return parent.def.verbProperties != null ? parent.def.verbProperties.range : 14.9f; } }

        /// <summary>An area attack: it can be aimed at an enemy or at the ground.</summary>
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (!target.IsValid || parent.pawn == null || parent.pawn.Map == null) return false;
            if (!target.Cell.InBounds(parent.pawn.Map)) return false;
            return target.Thing != parent.pawn && target.Cell != parent.pawn.Position;
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            AcheronFollowUp.Perform(parent.pawn, AcheronFollowUp.Aim(target), target.Cell, Props.radius, Range, Props.mainDamage, Props.extraDamage, Props.extraHits, Props.armorPenetration);
        }

        /// <summary>While aiming: the area round the aimed spot, the path of the stroke, and a mark on every enemy it would hit.</summary>
        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            AcheronFollowUp.DrawAim(parent.pawn, target, Props.radius, Range);
        }
    }

    [StaticConstructorOnStartup]
    public static class AcheronFollowUp
    {
        /// <summary>Half the width of the stroke: enemies this close to its line are hit by the shatter too.</summary>
        public const float StrokeHalfWidth = 1.3f;
        public static readonly Color AreaColor = new Color(1f, 0.25f, 0.3f);

        static AcheronFollowUp()
        {
            // it is aimed like an area attack: the ground is a target too (set here so Defs kept from older versions work)
            try
            {
                AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail("Acheron_SpecialFollowUp");
                if (def != null && def.verbProperties != null && def.verbProperties.targetParams != null)
                {
                    def.verbProperties.targetParams.canTargetLocations = true;
                    def.verbProperties.targetParams.canTargetPawns = true;
                }
            }
            catch (System.Exception e) { Log.Warning("[Acheron] special follow-up: could not set ground targeting (" + e.Message + ")"); }
        }

        /// <summary>The aiming picture: the area round the aimed spot, the stroke's path, a mark on every enemy it would hit.</summary>
        public static void DrawAim(Pawn caster, LocalTargetInfo target, float radius, float range)
        {
            if (caster == null || caster.Map == null || !target.IsValid || !target.Cell.InBounds(caster.Map)) return;
            GenDraw.DrawRadiusRing(target.Cell, radius, AreaColor);
            Vector3 from = caster.DrawPos, at = Aim(target), dir; float reach;
            Line(from, at, range, out dir, out reach);
            Vector3 side = new Vector3(-dir.z, 0f, dir.x) * StrokeHalfWidth;
            Vector3 a = from + dir * 0.6f, b = from + dir * reach;
            a.y = b.y = AltitudeLayer.MetaOverlays.AltitudeFor();
            GenDraw.DrawLineBetween(a + side, b + side, SimpleColor.Red, 0.12f);
            GenDraw.DrawLineBetween(a - side, b - side, SimpleColor.Red, 0.12f);
            GenDraw.DrawLineBetween(b + side, b - side, SimpleColor.Red, 0.12f);
            foreach (Pawn p in Victims(caster, caster.Map, target.Cell, from, dir, reach, radius))
                GenDraw.DrawTargetHighlight(p);
        }

        /// <summary>Where a target is on the map: the pawn if one was picked, else the middle of the cell.</summary>
        public static Vector3 Aim(LocalTargetInfo target)
        {
            Pawn p = target.Pawn;
            return p != null && p.Spawned ? p.DrawPos : target.Cell.ToVector3Shifted();
        }

        /// <summary>The stroke's direction and how far it flies.</summary>
        public static void Line(Vector3 from, Vector3 at, float range, out Vector3 dir, out float reach)
        {
            dir = at - from; dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.right;
            reach = Mathf.Max(range, dir.magnitude + 2f);
            dir.Normalize();
        }

        /// <summary>Every enemy the shatter hits: round the aimed spot and along the stroke.</summary>
        public static HashSet<Pawn> Victims(Pawn caster, Map map, IntVec3 center, Vector3 from, Vector3 dir, float reach, float radius)
        {
            HashSet<Pawn> hit = new HashSet<Pawn>(AcheronUtility.HostilePawnsInRadius(caster, map, center, radius));
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned)
            {
                if (hit.Contains(p) || !AcheronUtility.IsValidEnemy(caster, p)) continue;
                Vector3 r = p.DrawPos - from; r.y = 0f;
                float along = Vector3.Dot(r, dir);
                if (along < 0f || along > reach) continue;
                if ((r - dir * along).magnitude <= StrokeHalfWidth) hit.Add(p);
            }
            return hit;
        }

        public static bool Perform(Pawn caster, Vector3 at, IntVec3 center, float radius, float range, float mainDamage, float extraDamage, int extraHits, float armorPen)
        {
            Map map = caster == null ? null : caster.Map;
            if (map == null || !center.InBounds(map)) return false;
            if (Find.TickManager.CurTimeSpeed > TimeSpeed.Normal) Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;

            Vector3 from = caster.DrawPos, dir; float reach;
            Line(from, at, range, out dir, out reach);
            caster.Rotation = AcheronSlashFx.SpecialFacing(new Vector2(dir.x, dir.z));
            if (caster.pather != null) caster.pather.StopDead();

            AcheronSlashFx.StartSpecial(map, caster, at, range, delegate
            {
                // the shatter: every enemy round the hit and along the stroke
                if (caster.Dead || !caster.Spawned) return;
                HashSet<Pawn> hit = Victims(caster, map, center, from, dir, reach, radius);
                foreach (Pawn p in hit) AcheronUtility.Strike(caster, p, mainDamage, armorPen);
                if (hit.Count > 0) AcheronUtility.AddStacks(caster, 1);
            }, delegate(int i)
            {
                // the extra cuts while the hole hangs open
                if (caster.Dead || !caster.Spawned) return Vector3.zero;
                List<Pawn> enemies = AcheronUtility.HostilePawnsInRadius(caster, map, center, radius);
                if (enemies.Count == 0) return Vector3.zero;
                Pawn p = enemies.RandomElement();
                Vector3 pos = p.DrawPos;
                AcheronUtility.Strike(caster, p, extraDamage, armorPen);
                return pos;
            }, extraHits);
            return true;
        }

        // ---- test runs (-acherontestspecial): she casts it at the ground at several angles (-acherontestangles=0,90,...),
        //      enemies round the aimed spot and along the stroke each time
        private static readonly bool test = GenCommandLine.CommandLineArgPassed("acherontestspecial");
        private static float testNext;
        private static int testStep, testCast;
        private static List<Pawn> foes;
        private static float[] testAngles;
        private static IntVec3 testCell;
        private static float testAimUntil;
        private static bool testAimShot;
        private static readonly bool testShots = GenCommandLine.CommandLineArgPassed("acherontestshots");

        public static void TestTick(Map map)
        {
            if (!test || testStep == 3 || Time.realtimeSinceStartup < testNext) return;
            Pawn who = null;
            foreach (Pawn p in map.mapPawns.FreeColonistsSpawned) if (who == null || (who.gender != Gender.Female && p.gender == Gender.Female)) who = p;
            if (who == null) return;
            if (testNext == 0f)
            {
                testNext = Time.realtimeSinceStartup + 6f;
                string arg; List<float> list = new List<float>();
                if (GenCommandLine.TryGetCommandLineArg("acherontestangles", out arg))
                    foreach (string part in arg.Split(',')) { float v; if (float.TryParse(part, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) list.Add(v); }
                if (list.Count == 0) list.Add(8f);
                testAngles = list.ToArray();
                return;
            }
            if (testStep == 0)
            {
                if (AcheronUtility.KatanaComp(who) == null)
                {
                    ThingDef kd = DefDatabase<ThingDef>.GetNamed("Acheron_Katana");
                    ThingWithComps k = (ThingWithComps)ThingMaker.MakeThing(kd, GenStuff.DefaultStuffFor(kd));
                    if (who.equipment.Primary != null) who.equipment.DestroyEquipment(who.equipment.Primary);
                    who.equipment.AddEquipment(k);
                }
                if (who.drafter != null) who.drafter.Drafted = true;
                Find.CameraDriver.SetRootPosAndSize(who.DrawPos, 14f);
                foes = new List<Pawn>();
                testStep = 1; testNext = Time.realtimeSinceStartup + 1f;
                return;
            }
            if (testStep == 1)
            {
                // fresh enemies for this angle: round the aimed spot and one on the stroke's path
                foreach (Pawn f in foes) if (!f.Destroyed) f.Destroy(DestroyMode.Vanish);
                foes.Clear();
                float ang = testAngles[testCast] * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)), nrm = new Vector3(-dir.z, 0f, dir.x);
                Vector3 aim = who.DrawPos + dir * 7.5f;
                Faction enemy = Find.FactionManager.RandomEnemyFaction(false, false, true, TechLevel.Undefined);
                Vector3[] offs = { dir * 0.6f + nrm * 0.5f, dir * 3f + nrm * 1.5f, dir * 5.5f - nrm * 0.4f, dir * 1f + nrm * 3.4f, dir * -2f - nrm * 2.6f, dir * -4f + nrm * 0.3f };
                foreach (Vector3 off in offs)
                {
                    Pawn f = PawnGenerator.GeneratePawn(PawnKindDefOf.Villager, enemy);
                    IntVec3 c = CellFinder.StandableCellNear((aim + off).ToIntVec3(), map, 2f);
                    GenSpawn.Spawn(f, c, map);
                    if (f.stances != null) f.stances.stunner.StunFor(3000, who, false, false);
                    foes.Add(f);
                }
                testCell = aim.ToIntVec3();
                testAimUntil = Time.realtimeSinceStartup + (testShots ? 1.2f : 0f); testAimShot = false;
                testStep = 4;
                return;
            }
            if (testStep == 4)
            {
                // the aiming picture, as the player sees it before casting
                if (Time.realtimeSinceStartup < testAimUntil)
                {
                    GenDraw.DrawRadiusRing(who.Position, 14.9f);
                    DrawAim(who, new LocalTargetInfo(testCell), 7.9f, 14.9f);
                    if (!testAimShot && Time.realtimeSinceStartup > testAimUntil - 0.5f)
                    {
                        testAimShot = true;
                        Vector3 mid = (who.DrawPos + testCell.ToVector3Shifted()) * 0.5f;
                        Find.CameraDriver.SetRootPosAndSize(mid, 14f);
                    }
                    if (testAimShot && Time.realtimeSinceStartup > testAimUntil - 0.25f && testAimUntil > 0f)
                    {
                        string dirp = System.IO.Path.Combine(GenFilePaths.SaveDataFolderPath, "AcheronShots");
                        System.IO.Directory.CreateDirectory(dirp);
                        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dirp, "spec_aim_" + testCast + ".png"));
                        testAimUntil = -testAimUntil;      // taken; keep drawing until the time is up
                    }
                    return;
                }
                if (testAimUntil < 0f && Time.realtimeSinceStartup < -testAimUntil)
                {
                    GenDraw.DrawRadiusRing(who.Position, 14.9f);
                    DrawAim(who, new LocalTargetInfo(testCell), 7.9f, 14.9f);
                    return;
                }
                IntVec3 cell = testCell;
                bool ok = Perform(who, cell.ToVector3Shifted(), cell, 7.9f, 14.9f, 30f, 12f, 4, 0.7f);
                Log.Message("[Acheron] special test: cast " + testCast + " at " + testAngles[testCast] + " deg, " + foes.Count + " foes: " + ok);
                testStep = 2; testNext = Time.realtimeSinceStartup + 1f;
                return;
            }
            if (!AcheronSlashFx.SpecialActive)
            {
                int dead = 0, hurt = 0;
                foreach (Pawn f in foes) { if (f.Dead) dead++; else if (f.health.hediffSet.hediffs.Count > 0) hurt++; }
                testCast++;
                if (testCast < testAngles.Length)
                {
                    Log.Message("[Acheron] special test cast " + (testCast - 1) + ": " + dead + " down, " + hurt + " hurt of " + foes.Count);
                    testStep = 1; testNext = Time.realtimeSinceStartup + 0.8f;
                    return;
                }
                Log.Message("[Acheron] special test done: " + dead + " down, " + hurt + " hurt of " + foes.Count);
                testStep = 3;
            }
        }
    }
}
