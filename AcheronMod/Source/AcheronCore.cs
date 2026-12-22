// Acheron's Blade and Coat - core: defs, Arasaka stacks, katana state, helpers.
// C# 5 so it compiles with the csc that ships with Windows (.NET Framework 4).
using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace AcheronMod
{
    [DefOf]
    public static class AcheronDefOf
    {
        public static HediffDef Acheron_SlashedDream; // shown in game as "Arasaka"
        public static HediffDef Acheron_Transcendence; // invulnerable during the ultimate
        public static SoundDef Acheron_UltShatter;
        public static SoundDef Acheron_UltCondense;
        public static SoundDef Acheron_UltExplode;

        public static FleckDef Acheron_FleckSlash;
        public static FleckDef Acheron_FleckSpaceTear;
        public static FleckDef Acheron_FleckBlackHole;
        public static FleckDef Acheron_FleckBlackHoleRing;
        public static FleckDef Acheron_FleckAfterimage;
        public static FleckDef Acheron_FleckSpeedLine;
        public static FleckDef Acheron_FleckPillar;
        public static FleckDef Acheron_FleckShard;
        public static FleckDef Acheron_FleckInkBurst;
        public static FleckDef Acheron_FleckNeonArc;
        public static FleckDef Acheron_FleckVoid;
        public static FleckDef Acheron_FleckBloom;
        public static FleckDef Acheron_FleckPetal;
        public static SoundDef Acheron_FollowUpRush;
        public static SoundDef Acheron_FollowUpStrike;
        public static SoundDef Acheron_FollowUpBloom;

        public static SoundDef Acheron_Draw;
        public static SoundDef Acheron_Sheathe;
        public static SoundDef Acheron_Slash;
        public static SoundDef Acheron_Dash;
        public static SoundDef Acheron_Technique;
        public static SoundDef Acheron_UltStart;
        public static SoundDef Acheron_UltBlackHole;
        public static SoundDef Acheron_UltBurst;

        static AcheronDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(AcheronDefOf));
        }
    }

    [StaticConstructorOnStartup]
    public static class AcheronTex
    {
        public static readonly Texture2D DrawIcon = ContentFinder<Texture2D>.Get("UI/Acheron/Draw", true);
        public static readonly Texture2D SheatheIcon = ContentFinder<Texture2D>.Get("UI/Acheron/Sheathe", true);
        public static readonly Graphic Sheathed = GraphicDatabase.Get<Graphic_Single>(
            "Things/Acheron/KatanaSheathed", ShaderDatabase.Cutout, new Vector2(1.3f, 1.3f), Color.white);
    }

    /// <summary>Hediff whose severity is a whole-number stack count, shown as "n/max".</summary>
    public class Hediff_Stacks : HediffWithComps
    {
        public int Stacks
        {
            get { return Mathf.RoundToInt(Severity); }
        }

        public override string LabelInBrackets
        {
            get { return Stacks + "/" + Mathf.RoundToInt(def.maxSeverity); }
        }
    }

    public static class AcheronUtility
    {
        public const int MaxStacks = 9;

        // ---------------- Katana ----------------

        public static CompAcheronKatana KatanaComp(Pawn pawn)
        {
            if (pawn == null || pawn.equipment == null) return null;
            ThingWithComps eq = pawn.equipment.Primary;
            return eq == null ? null : eq.GetComp<CompAcheronKatana>();
        }

        public static bool HasKatana(Pawn pawn)
        {
            return KatanaComp(pawn) != null;
        }

        /// <summary>The katana always stays sheathed now (it is drawn only for a cut, by the effect itself).</summary>
        public static void EnsureDrawn(Pawn pawn) { }

        // ---------------- Arasaka stacks ----------------

        public static int GetStacks(Pawn pawn)
        {
            if (pawn == null || pawn.health == null) return 0;
            Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(AcheronDefOf.Acheron_SlashedDream);
            return h == null ? 0 : Mathf.RoundToInt(h.Severity);
        }

        public static void AddStacks(Pawn pawn, int amount)
        {
            if (pawn == null || pawn.Dead || pawn.health == null || amount <= 0) return;
            Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(AcheronDefOf.Acheron_SlashedDream);
            int before = h == null ? 0 : Mathf.RoundToInt(h.Severity);
            if (before >= MaxStacks) return;
            int after = Mathf.Min(MaxStacks, before + amount);
            if (h == null)
            {
                h = HediffMaker.MakeHediff(AcheronDefOf.Acheron_SlashedDream, pawn);
                h.Severity = after;
                pawn.health.AddHediff(h);
            }
            else
            {
                h.Severity = after;
            }

            if (pawn.Spawned)
            {
                bool full = after >= MaxStacks;
                MoteMaker.ThrowText(pawn.DrawPos + new Vector3(0f, 0f, 0.6f), pawn.Map,
                    "Acheron_StackMote".Translate(after, MaxStacks),
                    full ? new Color(1f, 0.25f, 0.3f) : new Color(0.8f, 0.6f, 1f));
                if (full)
                {
                    Fleck(pawn.Map, pawn.DrawPos, AcheronDefOf.Acheron_FleckBlackHoleRing, 1.6f, 0f, 120f);
                }
            }
        }

        public static void ClearStacks(Pawn pawn)
        {
            if (pawn == null || pawn.health == null) return;
            Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(AcheronDefOf.Acheron_SlashedDream);
            if (h != null) pawn.health.RemoveHediff(h);
        }

        // ---------------- Ultimate ----------------

        public static bool IsInvulnerable(Pawn p)
        {
            return p != null && p.health != null && p.health.hediffSet != null
                && p.health.hediffSet.HasHediff(AcheronDefOf.Acheron_Transcendence);
        }

        public static void SetInvulnerable(Pawn p, bool on)
        {
            if (p == null || p.health == null) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(AcheronDefOf.Acheron_Transcendence);
            if (on && h == null) p.health.AddHediff(AcheronDefOf.Acheron_Transcendence);
            if (!on && h != null) p.health.RemoveHediff(h);
        }

        /// <summary>Kills every creature except the caster, erases every thing and roof, and leaves bare wasteland.</summary>
        public static void Annihilate(Pawn caster, bool spareColonists, TerrainDef wasteland)
        {
            Map map = caster.Map;
            if (map == null) return;
            DamageInfo dinfo = new DamageInfo(DamageDefOf.Bomb, 99999f, 99f, -1f, caster);

            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p == caster || p.Dead) continue;
                if (spareColonists && p.Faction == Faction.OfPlayer) continue;
                try { p.Kill(dinfo, null); }
                catch (Exception e) { Log.Warning("[Acheron] could not kill " + p + ": " + e.Message); }
            }

            foreach (Thing t in map.listerThings.AllThings.ToList())
            {
                if (t == caster || !t.Spawned || t.Destroyed || !t.def.destroyable) continue;
                if (spareColonists)
                {
                    Pawn tp = t as Pawn;
                    if (tp != null && tp.Faction == Faction.OfPlayer) continue;
                }
                try { t.Destroy(DestroyMode.Vanish); }
                catch (Exception e) { Log.Warning("[Acheron] could not erase " + t + ": " + e.Message); }
            }

            foreach (IntVec3 c in map.AllCells)
            {
                try
                {
                    if (wasteland != null) map.terrainGrid.SetTerrain(c, wasteland);
                    map.roofGrid.SetRoof(c, null);
                    map.snowGrid.SetDepth(c, 0f);
                }
                catch (Exception) { }
            }
            map.fogGrid.ClearAllFog();
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>1000 at the circle's edge, falling in a straight line to 100 at the farthest corner of the map.</summary>
        public static float FalloffDamage(float d, float radius, float span)
        {
            return Mathf.Lerp(1000f, 100f, Mathf.Clamp01((d - radius) / span));
        }

        /// <summary>Deals the damage as many blast wounds spread over the body (one 1000 hit would only take a limb).
        /// This is one of them; returns what is left.</summary>
        public static float BlastWound(Pawn p, float left, Pawn caster)
        {
            float d = Mathf.Min(40f, left);
            p.TakeDamage(new DamageInfo(Rand.Chance(0.5f) ? DamageDefOf.Bomb : DamageDefOf.Burn, d, 1f, -1f, caster));
            return left - d;
        }

        // ---------------- Combat ----------------

        public static bool IsValidEnemy(Pawn caster, Pawn p)
        {
            return p != null && p != caster && p.Spawned && !p.Dead && p.HostileTo(caster);
        }

        public static List<Pawn> HostilePawnsInRadius(Pawn caster, Map map, IntVec3 center, float radius)
        {
            List<Pawn> result = new List<Pawn>();
            if (map == null) return result;
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(center, map, radius, true))
            {
                Pawn p = t as Pawn;
                if (IsValidEnemy(caster, p)) result.Add(p);
            }
            return result;
        }

        public static void Strike(Pawn caster, Thing target, float amount, float armorPen)
        {
            if (target == null || target.Destroyed || amount <= 0f) return;
            Pawn tp = target as Pawn;
            if (tp != null && tp.Dead) return;
            ThingDef weapon = null;
            if (caster != null && caster.equipment != null && caster.equipment.Primary != null)
            {
                weapon = caster.equipment.Primary.def;
            }
            target.TakeDamage(new DamageInfo(DamageDefOf.Cut, amount, armorPen, -1f, caster, null, weapon));
        }

        /// <summary>Free standable cell next to the target, closest to 'from'.</summary>
        public static IntVec3 CellNextTo(Thing target, IntVec3 from, Pawn mover)
        {
            Map map = target.Map;
            IntVec3 best = IntVec3.Invalid;
            float bestDist = float.MaxValue;
            foreach (IntVec3 c in GenAdj.CellsAdjacent8Way(target))
            {
                if (!c.InBounds(map) || !c.Standable(map)) continue;
                Pawn other = c.GetFirstPawn(map);
                if (other != null && other != mover) continue;
                float d = c.DistanceToSquared(from);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = c;
                }
            }
            return best;
        }

        public static void Teleport(Pawn pawn, IntVec3 cell)
        {
            if (pawn == null || !pawn.Spawned || !cell.IsValid) return;
            pawn.Position = cell;
            pawn.Notify_Teleported(false, true);
        }

        // ---------------- Effects ----------------

        public static void Fleck(Map map, Vector3 pos, FleckDef def, float scale, float rotation, float rotationRate)
        {
            if (map == null || def == null || !pos.ToIntVec3().InBounds(map)) return;
            FleckCreationData data = FleckMaker.GetDataStatic(pos, map, def, scale);
            data.rotation = rotation;
            data.rotationRate = rotationRate;
            map.flecks.CreateFleck(data);
        }

        /// <summary>A fleck that flies off in a direction (shards, petals).</summary>
        public static void FleckThrown(Map map, Vector3 pos, FleckDef def, float scale, float moveAngle, float speed, float rotationRate)
        {
            if (map == null || def == null || !pos.ToIntVec3().InBounds(map)) return;
            FleckCreationData data = FleckMaker.GetDataStatic(pos, map, def, scale);
            data.rotation = Rand.Range(0f, 360f);
            data.rotationRate = rotationRate;
            data.velocityAngle = moveAngle;
            data.velocitySpeed = speed;
            map.flecks.CreateFleck(data);
        }

        /// <summary>The ultimate's sound effects: muted when the user's own BGM (FinalBgm) is installed, so only the
        /// music plays; without it (the Workshop build) they play as before.</summary>
        public static void UltSound(SoundDef def, IntVec3 cell, Map map)
        {
            if (AcheronFinalMusic.HasBgm) return;
            Sound(def, cell, map);
        }

        public static void Sound(SoundDef def, IntVec3 cell, Map map)
        {
            if (def == null || map == null) return;
            def.PlayOneShot(new TargetInfo(cell, map, false));
        }

        public static float Angle(Vector3 from, Vector3 to)
        {
            return (to - from).AngleFlat();
        }

        /// <summary>One sword trail. The texture's arc runs left-right, so the angle is the swing direction.</summary>
        public static void SlashAt(Map map, Vector3 pos, float angle, float scale)
        {
            Fleck(map, pos, AcheronDefOf.Acheron_FleckSlash, scale, angle - 90f, 0f);
            FleckMaker.ThrowMicroSparks(pos, map);
            MapComponent_AcheronFX fx = MapComponent_AcheronFX.For(map);
            if (fx != null) fx.AddHaze(pos, angle - 90f, scale * 1.3f, 0.013f, 0.45f);
        }

        /// <summary>A rip in space: black crack with violet glow.</summary>
        public static void SpaceTear(Map map, Vector3 pos, float angle, float scale)
        {
            Fleck(map, pos, AcheronDefOf.Acheron_FleckSpaceTear, scale, angle - 90f, 0f);
            Fleck(map, pos, AcheronDefOf.Acheron_FleckSlash, scale * 0.9f, angle - 90f, 0f);
        }

        public static void Afterimages(Map map, Vector3 from, Vector3 to, int count)
        {
            for (int i = 0; i <= count; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, (float)i / count);
                Fleck(map, p, AcheronDefOf.Acheron_FleckAfterimage, 1.6f, 0f, 0f);
            }
        }
    }

    // ===================================================================
    // Katana comp: drawn / sheathed state
    // ===================================================================
    public class CompProperties_AcheronKatana : CompProperties
    {
        public CompProperties_AcheronKatana()
        {
            compClass = typeof(CompAcheronKatana);
        }
    }

    public class CompAcheronKatana : ThingComp
    {
        public bool drawn;                 // only during the ultimate; otherwise always in the scabbard
        private int charges = AcheronTechnique.MaxCharges, chargeTick, combo, comboTick = -9999;
        public int lastTechTick;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref charges, "acheronCharges", AcheronTechnique.MaxCharges);
            Scribe_Values.Look(ref chargeTick, "acheronChargeTick", 0);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) drawn = false;
        }

        private void Refill()
        {
            int now = Find.TickManager.TicksGame;
            if (charges >= AcheronTechnique.MaxCharges) { charges = AcheronTechnique.MaxCharges; chargeTick = now; return; }
            int gained = (now - chargeTick) / AcheronTechnique.RechargeTicks;
            if (gained <= 0) return;
            charges += gained; chargeTick += gained * AcheronTechnique.RechargeTicks;
            if (charges >= AcheronTechnique.MaxCharges) { charges = AcheronTechnique.MaxCharges; chargeTick = now; }
        }

        /// <summary>Technique charges left (one comes back every 2 seconds, up to 5).</summary>
        public int Charges { get { if (Find.TickManager == null) return charges; Refill(); return charges; } }

        /// <summary>0..1 towards the next charge.</summary>
        public float RefillProgress { get { Refill(); return charges >= AcheronTechnique.MaxCharges ? 1f : Mathf.Clamp01((Find.TickManager.TicksGame - chargeTick) / (float)AcheronTechnique.RechargeTicks); } }

        public bool TryUseCharge()
        {
            Refill();
            if (charges <= 0) return false;
            if (charges >= AcheronTechnique.MaxCharges) chargeTick = Find.TickManager.TicksGame;
            charges--;
            return true;
        }

        /// <summary>The place of this cut in a chain (a pause of 3 s starts a new chain).</summary>
        public int NextCombo()
        {
            // the four cuts take turns, also between separate attacks (so every swing looks different from the last)
            comboTick = Find.TickManager.TicksGame;
            int c = combo;
            combo = (combo + 1) % 4;
            return c;
        }

        public void DrawBlade(Pawn pawn)
        {
            drawn = true;
            if (pawn == null || !pawn.Spawned) return;
            Map map = pawn.Map;
            float angle = Rand.Range(20f, 160f);
            AcheronUtility.SpaceTear(map, pawn.DrawPos + new Vector3(0f, 0f, 0.3f), angle, 3.2f);
            AcheronUtility.Sound(AcheronDefOf.Acheron_Draw, pawn.Position, map);
        }

        public void SheatheBlade(Pawn pawn)
        {
            drawn = false;
            if (pawn == null || !pawn.Spawned) return;
            AcheronUtility.Sound(AcheronDefOf.Acheron_Sheathe, pawn.Position, pawn.Map);
        }

        public Gizmo ToggleGizmo(Pawn pawn)
        {
            Command_Action cmd = new Command_Action();
            if (drawn)
            {
                cmd.defaultLabel = "Acheron_SheatheLabel".Translate();
                cmd.defaultDesc = "Acheron_SheatheDesc".Translate();
                cmd.icon = AcheronTex.SheatheIcon;
                cmd.action = delegate { SheatheBlade(pawn); };
            }
            else
            {
                cmd.defaultLabel = "Acheron_DrawLabel".Translate();
                cmd.defaultDesc = "Acheron_DrawDesc".Translate();
                cmd.icon = AcheronTex.DrawIcon;
                cmd.action = delegate { DrawBlade(pawn); };
            }
            return cmd;
        }
    }

    // ===================================================================
    // Ability granting (katana)
    // ===================================================================
    public class CompProperties_GrantAbilities : CompProperties
    {
        public List<AbilityDef> abilities = new List<AbilityDef>();

        public CompProperties_GrantAbilities()
        {
            compClass = typeof(CompGrantAbilities);
        }
    }

    public class CompGrantAbilities : ThingComp
    {
        public CompProperties_GrantAbilities Props
        {
            get { return (CompProperties_GrantAbilities)props; }
        }

        /// <summary>Skills taken out of the mod: never granted (even by a Def kept from an older version) and taken away
        /// from anyone who still has them.</summary>
        public static readonly string[] Retired = { "Acheron_SpecialFollowUp" };

        public static bool IsRetired(AbilityDef def) { return def != null && System.Array.IndexOf(Retired, def.defName) >= 0; }

        public static void StripRetired(Pawn pawn)
        {
            if (pawn == null || pawn.abilities == null) return;
            for (int i = 0; i < Retired.Length; i++)
            {
                AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(Retired[i]);
                if (def != null && pawn.abilities.GetAbility(def) != null) pawn.abilities.RemoveAbility(def);
            }
        }

        /// <summary>Skills added to the mod later: given to anyone already holding the katana (old saves).</summary>
        public static void GrantMissing(Pawn pawn)
        {
            if (pawn == null || pawn.abilities == null || pawn.equipment == null || pawn.equipment.Primary == null) return;
            CompGrantAbilities g = pawn.equipment.Primary.TryGetComp<CompGrantAbilities>();
            if (g == null) return;
            foreach (AbilityDef def in g.Props.abilities)
                if (def != null && !IsRetired(def) && pawn.abilities.GetAbility(def) == null) pawn.abilities.GainAbility(def);
        }

        public override void Notify_Equipped(Pawn pawn)
        {
            base.Notify_Equipped(pawn);
            if (pawn == null || pawn.abilities == null) return;
            foreach (AbilityDef def in Props.abilities)
            {
                if (IsRetired(def)) continue;
                if (pawn.abilities.GetAbility(def) == null) pawn.abilities.GainAbility(def);
            }
            StripRetired(pawn);
        }

        public override void Notify_Unequipped(Pawn pawn)
        {
            base.Notify_Unequipped(pawn);
            if (pawn == null || pawn.abilities == null) return;
            foreach (AbilityDef def in Props.abilities)
            {
                pawn.abilities.RemoveAbility(def);
            }
        }
    }

    // ===================================================================
    // Technique uses per in-game day
    // ===================================================================
    public class GameComponent_AcheronUses : GameComponent
    {
        private Dictionary<string, int> uses = new Dictionary<string, int>();
        private int day = -1;

        public GameComponent_AcheronUses(Game game)
        {
        }

        public static GameComponent_AcheronUses Get()
        {
            return Current.Game == null ? null : Current.Game.GetComponent<GameComponent_AcheronUses>();
        }

        private void ResetIfNewDay()
        {
            int today = GenDate.DaysPassed;
            if (today != day)
            {
                day = today;
                uses.Clear();
            }
        }

        public int UsesToday(Pawn pawn)
        {
            ResetIfNewDay();
            int n;
            return uses.TryGetValue(pawn.ThingID, out n) ? n : 0;
        }

        public void AddUse(Pawn pawn)
        {
            ResetIfNewDay();
            uses[pawn.ThingID] = UsesToday(pawn) + 1;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref day, "day", -1);
            Scribe_Collections.Look(ref uses, "uses", LookMode.Value, LookMode.Value);
            if (uses == null) uses = new Dictionary<string, int>();
        }
    }
}
