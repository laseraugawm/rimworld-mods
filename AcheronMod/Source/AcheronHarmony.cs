// Acheron's Blade and Coat - Harmony patches.
//  - katana melee attacks cannot miss or be dodged
//  - every katana melee attack: the technique while there is a charge, else a blow with the sheathed blade; +1 Arasaka
//  - +1 Arasaka when hit by an enemy, +1 when killing an enemy
//  - the technique's charges next to her buttons
//  - sheathed katana is drawn as the scabbard
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    [StaticConstructorOnStartup]
    public static class AcheronHarmony
    {
        static AcheronHarmony()
        {
            Harmony h = new Harmony("AcheronFan.AcheronBladeCoat");
            Type me = typeof(AcheronHarmony);
            AcheronPerf.PatchTestMap(h);

            Patch(h, typeof(Verb_MeleeAttack), "GetNonMissChance", null, "NonMiss_Postfix");
            Patch(h, typeof(Verb_MeleeAttack), "GetDodgeChance", null, "Dodge_Postfix");
            Patch(h, typeof(Verb_MeleeAttack), "TryCastShot", "Melee_Prefix", "Melee_Postfix");
            Patch(h, typeof(Pawn), "PostApplyDamage", null, "PostApplyDamage_Postfix");
            Patch(h, typeof(Pawn), "PreApplyDamage", "PreApplyDamage_Prefix", null);
            Patch(h, typeof(Pawn), "Kill", "Kill_Prefix", "Kill_Postfix");
            Patch(h, typeof(Pawn), "GetGizmos", null, "GetGizmos_Postfix");
            Patch(h, typeof(PawnRenderUtility), "DrawEquipmentAiming", "DrawEquipment_Prefix", null);
            Patch(h, typeof(PawnRenderer), "RenderPawnAt", "RenderPawnAt_Prefix", null);
            Patch(h, typeof(Section), "TryUpdate", "SectionTryUpdate_Prefix", null);
            Patch(h, typeof(GameDataSaveLoader), "SaveGame", "SaveGame_Prefix", null);
            Patch(h, typeof(GenPlace), "TryFindPlaceSpotNear", "PlaceSpot_Prefix", null);
            Patch(h, typeof(RoofCollapseCellsFinder), "Notify_RoofHolderDespawned", "RoofHolder_Prefix", null);
            Patch(h, typeof(TickManager), "get_TickRateMultiplier", null, "TickRate_Postfix");
            try
            {
                foreach (MethodInfo m in AccessTools.GetDeclaredMethods(typeof(GenMapUI)))
                    if (m.Name == "DrawThingLabel" || m.Name == "DrawPawnLabel" || m.Name == "DrawText") h.Patch(m, new HarmonyMethod(me, "MapLabel_Prefix"));
            }
            catch (Exception e) { Log.Warning("[Acheron] map label patch failed: " + e.Message); }
            if (gatherField != null)                         // (without it the path finder is told everything as always)
                foreach (MethodInfo m in AccessTools.GetDeclaredMethods(typeof(PathFinderMapData)))
                    if (m.Name == "Notify_CellDelta") h.Patch(m, new HarmonyMethod(me, "CellDelta_Prefix"));
            try { h.Patch(AccessTools.Method(typeof(ListerThings), "Remove"), null, null, new HarmonyMethod(me, "ListerRemove_Transpiler")); }
            catch (Exception e) { Log.Warning("[Acheron] erasing will be slower: " + e.Message); }
        }

        // ---- the final strike (AcheronErase): the map's picture waits until everything is erased; saving finishes it first
        private static readonly FieldInfo sectionsField = AccessTools.Field(typeof(MapDrawer), "sections");
        public static Section[,] SectionsOf(MapDrawer d) { return sectionsField == null ? null : sectionsField.GetValue(d) as Section[,]; }
        private static bool SectionTryUpdate_Prefix(Section __instance, ref bool __result)
        {
            if (AcheronErase.MayRedraw(__instance)) return true;
            __result = false;
            return false;
        }
        // ---- the ultimate's stopped time (AcheronTime)
        private static bool MapLabel_Prefix() { return !AcheronSlashFx.DreamStage; }
        private static void TickRate_Postfix(ref float __result) { if (__result > 0f) __result *= AcheronTime.Factor; }
        private static void SaveGame_Prefix() { AcheronErase.FinishAll(); }
        private static bool RoofHolder_Prefix(Thing t, Map map) { return !AcheronErase.RoofsLater(t, map); }
        private static bool PlaceSpot_Prefix(IntVec3 center, Rot4 rot, Map map, Thing thing, ref IntVec3 bestSpot, Predicate<IntVec3> extraValidator, ref bool __result)
        {
            if (!AcheronErase.DropsHere(center, rot, map, thing, extraValidator)) return true;
            bestSpot = center;
            __result = true;
            return false;
        }

        private static readonly FieldInfo gatherField = AccessTools.Field(typeof(PathFinderMapData), "lastGatherTick");
        private static bool CellDelta_Prefix(Map ___map) { return AcheronErase.TellPaths(___map); }
        /// <summary>The path finder works the whole map out anew the next time it needs it.</summary>
        public static void RecomputePaths(Map map)
        {
            FieldInfo f = null;
            foreach (FieldInfo x in AccessTools.GetDeclaredFields(typeof(PathFinder))) if (x.FieldType == typeof(PathFinderMapData)) f = x;
            object data = f == null ? null : f.GetValue(map.pathFinder);
            if (data != null && gatherField != null) gatherField.SetValue(data, -1);
            else Log.Warning("[Acheron] the path finder could not be refreshed");
        }

        private static IEnumerable<CodeInstruction> ListerRemove_Transpiler(IEnumerable<CodeInstruction> code)
        {
            MethodInfo old = AccessTools.Method(typeof(List<Thing>), "Remove"), mine = AccessTools.Method(typeof(AcheronErase), "RemoveThing");
            foreach (CodeInstruction c in code)
            {
                if (c.operand as MethodInfo == old) { c.opcode = System.Reflection.Emit.OpCodes.Call; c.operand = mine; }
                yield return c;
            }
        }

        /// <summary>The map's lists of things with more than that many entries.</summary>
        public static List<List<Thing>> LongLists(Map map, int more)
        {
            List<List<Thing>> l = new List<List<Thing>>();
            Dictionary<ThingDef, List<Thing>> byDef = AccessTools.Field(typeof(ListerThings), "listsByDef").GetValue(map.listerThings) as Dictionary<ThingDef, List<Thing>>;
            List<Thing>[] byGroup = AccessTools.Field(typeof(ListerThings), "listsByGroup").GetValue(map.listerThings) as List<Thing>[];
            FieldInfo inner = AccessTools.Field(typeof(ThingOwner<Thing>), "innerList");
            List<Thing> spawned = inner == null ? null : inner.GetValue(map.spawnedThings) as List<Thing>;
            if (byDef != null) foreach (List<Thing> x in byDef.Values) if (x != null && x.Count > more && !l.Contains(x)) l.Add(x);
            if (byGroup != null) foreach (List<Thing> x in byGroup) if (x != null && x.Count > more && !l.Contains(x)) l.Add(x);
            if (spawned != null && spawned.Count > more) l.Add(spawned);
            return l;
        }

        private static void Patch(Harmony h, Type type, string method, string prefix, string postfix)
        {
            MethodInfo target = AccessTools.Method(type, method);
            if (target == null)
            {
                Log.Warning("[Acheron] could not find " + type.Name + "." + method + "; that feature is off.");
                return;
            }
            HarmonyMethod pre = prefix == null ? null : new HarmonyMethod(typeof(AcheronHarmony), prefix);
            HarmonyMethod post = postfix == null ? null : new HarmonyMethod(typeof(AcheronHarmony), postfix);
            try
            {
                h.Patch(target, pre, post);
            }
            catch (Exception e)
            {
                Log.Error("[Acheron] patch failed for " + type.Name + "." + method + ": " + e);
            }
        }

        private static bool KatanaVerb(Verb verb)
        {
            return verb != null && AcheronUtility.HasKatana(verb.CasterPawn);
        }

        // ---------- cannot miss / cannot be dodged ----------

        public static void NonMiss_Postfix(Verb_MeleeAttack __instance, ref float __result)
        {
            if (KatanaVerb(__instance)) __result = 1f;
        }

        public static void Dodge_Postfix(Verb_MeleeAttack __instance, ref float __result)
        {
            if (KatanaVerb(__instance)) __result = 0f;
        }

        // ---------- each melee swing ----------

        // her basic attack: the technique while she has a charge, otherwise a blow with the sheathed blade
        public static bool Melee_Prefix(Verb_MeleeAttack __instance, ref bool __result, out bool __state)
        {
            __state = false;
            if (!KatanaVerb(__instance)) return true;
            Pawn caster = __instance.CasterPawn;
            Pawn victim = __instance.CurrentTarget.Thing as Pawn;
            if (caster == null || caster.Map == null || victim == null || victim.Dead) return true;
            if (!AcheronTechnique.Perform(caster, victim)) return true;
            __state = true;
            __result = true;
            return false;
        }

        public static void Melee_Postfix(Verb_MeleeAttack __instance, bool __result, bool __state)
        {
            if (!__result || !KatanaVerb(__instance)) return;
            Pawn caster = __instance.CasterPawn;
            if (__state) { AcheronTechnique.ShortenCooldown(caster); return; }
            LocalTargetInfo t = __instance.CurrentTarget;
            if (caster.Map == null || !t.IsValid) return;
            Vector3 targetPos = t.HasThing ? t.Thing.DrawPos : t.CenterVector3;
            FleckMaker.ThrowMicroSparks(targetPos, caster.Map);
            if (t.Thing is Pawn) AcheronUtility.AddStacks(caster, 1);
        }

        // ---------- +1 when hit ----------

        public static void PostApplyDamage_Postfix(Pawn __instance, DamageInfo dinfo, float totalDamageDealt)
        {
            if (totalDamageDealt <= 0f || __instance.Dead || dinfo.Def == null || !dinfo.Def.harmsHealth) return;
            if (!AcheronUtility.HasKatana(__instance)) return;
            Thing inst = dinfo.Instigator;
            if (inst == null || inst == __instance || !inst.HostileTo(__instance)) return;
            AcheronUtility.AddStacks(__instance, 1);
        }

        // ---------- +1 on kill ----------

        // ---------- invulnerable during the ultimate ----------

        public static bool PreApplyDamage_Prefix(Pawn __instance, ref bool absorbed)
        {
            if (AcheronUtility.IsInvulnerable(__instance))
            {
                absorbed = true;
                return false;
            }
            return true;
        }

        public static bool Kill_Prefix(Pawn __instance, DamageInfo? dinfo, out Pawn __state)
        {
            __state = null;
            if (AcheronUtility.IsInvulnerable(__instance)) return false;
            if (__instance.Dead || !dinfo.HasValue) return true;
            Pawn killer = dinfo.Value.Instigator as Pawn;
            if (killer != null && killer != __instance && AcheronUtility.HasKatana(killer) && __instance.HostileTo(killer))
            {
                __state = killer;
            }
            return true;
        }

        public static void Kill_Postfix(Pawn __instance, Pawn __state)
        {
            if (__state != null && __instance.Dead) AcheronUtility.AddStacks(__state, 1);
        }

        // ---------- draw / sheathe button ----------

        public static void GetGizmos_Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            if (!__instance.IsColonistPlayerControlled) return;
            CompAcheronKatana comp = AcheronUtility.KatanaComp(__instance);
            if (comp == null) return;
            List<Gizmo> list = new List<Gizmo>(__result);
            list.Add(new Gizmo_AcheronCharges(comp));
            __result = list;
        }

        // ---------- during the ultimate's prep stance her own puppet is drawn instead ----------

        public static bool RenderPawnAt_Prefix(Pawn ___pawn)
        {
            return !AcheronPrep.Hides(___pawn) && !AcheronSlashFx.Hides(___pawn);
        }

        // ---------- sheathed katana is drawn as the scabbard ----------

        public static bool DrawEquipment_Prefix(Thing eq, Vector3 drawLoc, float aimAngle)
        {
            ThingWithComps twc = eq as ThingWithComps;
            if (twc == null) return true;
            CompAcheronKatana comp = twc.GetComp<CompAcheronKatana>();
            if (comp == null || comp.drawn) return true;

            Pawn holder = null;
            Pawn_EquipmentTracker tracker = eq.ParentHolder as Pawn_EquipmentTracker;
            if (tracker != null) holder = tracker.pawn;
            bool west = holder != null && holder.Rotation == Rot4.West;

            // Worn at the hip, blade pointing back and slightly down.
            Material mat = AcheronTex.Sheathed.MatSingle;
            Mesh mesh = west ? MeshPool.GridPlaneFlip(new Vector2(1.25f, 1.25f)) : MeshPool.GridPlane(new Vector2(1.25f, 1.25f));
            float angle = west ? -55f : 55f;
            Vector3 loc = drawLoc + new Vector3(0f, 0f, -0.18f);
            Graphics.DrawMesh(mesh, loc, Quaternion.AngleAxis(angle, Vector3.up), mat, 0);
            return false;
        }
    }
}
