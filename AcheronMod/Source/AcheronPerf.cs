// Acheron's Blade and Coat - test runs only (-acherontestperf): writes the slow frames of the ultimate to the log.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Debug = UnityEngine.Debug;

namespace AcheronMod
{
    public static class AcheronPerf
    {
        public static readonly bool On = GenCommandLine.CommandLineArgPassed("acherontestperf");
        private static string phase;
        private static float last = -1f;
        private static readonly List<float> times = new List<float>(), at = new List<float>();

        /// <summary>Once a frame: which part is running (null: none) and its time.</summary>
        public static void Frame(string part, float t)
        {
            if (!On) return;
            if (Profile && !patched) PatchAll();
            float now = Time.realtimeSinceStartup;
            if (Profile) { if (((part == "final blast" || AcheronErase.Going) && (now - last) > 0.028f) || (now - last) > 0.05f) Note("profile slow frame " + ((now - last) * 1000f).ToString("0") + " ms (memory cleaned up " + (GC.CollectionCount(0) - gcs) + " times) at " + t.ToString("0.00") + ":" + Top(sum, 12)); gcs = GC.CollectionCount(0); sum.Clear(); if (part == "final blast" && phase != part) all.Clear(); }
            if (part != phase) { Report(); phase = part; last = now; return; }
            if (part != null) { times.Add((now - last) * 1000f); at.Add(t); }
            last = now;
        }

        // ---- -acherontestrock: the quick test always gets the same world and a mountainous place in it (the worst case)
        public static void PatchTestMap(Harmony h)
        {
            if (!On || !GenCommandLine.CommandLineArgPassed("acherontestrock")) return;
            h.Patch(AccessTools.Method(typeof(GenText), "RandomSeedString"), null, new HarmonyMethod(typeof(AcheronPerf), "Seed_Postfix"));
            h.Patch(AccessTools.Method(typeof(GameInitData), "ChooseRandomStartingTile"), null, new HarmonyMethod(typeof(AcheronPerf), "Tile_Postfix"));
        }
        private static void Seed_Postfix(ref string __result) { __result = "acheron"; }
        private static void Tile_Postfix(GameInitData __instance)
        {
            Rand.PushState(7);
            try
            {
                for (int i = 0; i < 500; i++)
                {
                    RimWorld.Planet.PlanetTile t = RimWorld.Planet.TileFinder.RandomStartingTile();
                    if (Find.WorldGrid[t].hilliness != RimWorld.Planet.Hilliness.Mountainous) continue;
                    __instance.startingTile = t;
                    Note("test map: mountainous tile " + t + " after " + (i + 1) + " tries");
                    return;
                }
                Note("test map: no mountainous tile found");
            }
            finally { Rand.PopState(); }
        }

        // ---- -acherontestprofile: how long some of the game's own methods take (inclusive), per slow frame and in all
        private static readonly bool Profile = GenCommandLine.CommandLineArgPassed("acherontestprofile");
        private static bool patched;
        private static int gcs;
        private static readonly Dictionary<MethodBase, long> sum = new Dictionary<MethodBase, long>(), all = new Dictionary<MethodBase, long>();
        private static void Pre(out long __state) { __state = Stopwatch.GetTimestamp(); }
        private static void Post(long __state, MethodBase __originalMethod)
        {
            long d = Stopwatch.GetTimestamp() - __state, x;
            sum.TryGetValue(__originalMethod, out x); sum[__originalMethod] = x + d;
            all.TryGetValue(__originalMethod, out x); all[__originalMethod] = x + d;
        }
        private static string Top(Dictionary<MethodBase, long> d, int n)
        {
            List<KeyValuePair<MethodBase, long>> l = new List<KeyValuePair<MethodBase, long>>(d);
            l.Sort(delegate(KeyValuePair<MethodBase, long> a, KeyValuePair<MethodBase, long> b) { return b.Value.CompareTo(a.Value); });
            StringBuilder t = new StringBuilder();
            for (int i = 0; i < Math.Min(n, l.Count); i++) t.Append(" ").Append(l[i].Key.DeclaringType.Name).Append(".").Append(l[i].Key.Name).Append("=").Append((l[i].Value * 1000.0 / Stopwatch.Frequency).ToString("0.0"));
            return t.ToString();
        }
        public static void Totals(string what) { if (Profile) { Note("profile " + what + ":" + Top(all, 46)); all.Clear(); } }
        private static void PatchAll()
        {
            patched = true;
            Harmony h = new Harmony("AcheronFan.Perf");
            HarmonyMethod pre = new HarmonyMethod(typeof(AcheronPerf), "Pre"), post = new HarmonyMethod(typeof(AcheronPerf), "Post");
            string[] names = { "Verse.Pawn:Kill", "Verse.Pawn:MakeCorpse", "Verse.Pawn:DropAndForbidEverything", "RimWorld.PawnDiedOrDownedThoughtsUtility:TryGiveThoughts", "RimWorld.TaleRecorder:RecordTale", "Verse.LetterStack:ReceiveLetter", "Verse.Pawn_HealthTracker:NotifyPlayerOfKilled", "RimWorld.Faction:Notify_MemberDied", "Verse.AI.Group.Lord:Notify_PawnLost", "Verse.Corpse:SpawnSetup", "Verse.Pawn:DeSpawn", "RimWorld.StoryWatcher:Notify_PawnEvent", "Verse.PawnRenderTree:SetDirty", "Verse.DeathActionWorker:PawnDied", "RimWorld.SocialCardUtility:Recache", "RimWorld.ColonistBar:CheckRecacheEntries", "Verse.Pawn_HealthTracker:SetDead", "RimWorld.BillUtility:Notify_ColonistUnavailable", "RimWorld.QuestManager:Notify_PawnKilled", "RimWorld.GameEnder:CheckOrUpdateGameOver", "RimWorld.Planet.WorldPawns:PassToWorld", "RimWorld.PortraitsCache:SetDirty", "RimWorld.PortraitsCache:PortraitsCacheUpdate", "RimWorld.GlobalTextureAtlasManager:GlobalTextureAtlasManagerUpdate", "Verse.LetterStack:LettersOnGUI", "Verse.UIRoot_Play:UIRootOnGUI", "Verse.UIRoot_Play:UIRootUpdate", "RimWorld.AlertsReadout:AlertsReadoutUpdate", "Verse.Thing:TakeDamage", "Verse.Thing:Kill", "Verse.Thing:PreApplyDamage", "Verse.DamageWorker:Apply", "RimWorld.ImpactSoundUtility:PlayImpactSound", "Verse.Sound.SoundStarter:PlayOneShot", "Verse.Sound.SoundStarter:PlayOneShotOnCamera", "Verse.GenPlace:TryPlaceThing", "Verse.GenPlace:TryFindPlaceSpotNear", "Verse.GenPlace:TryPlaceDirect", "Verse.GenSpawn:Spawn", "Verse.Thing:SpawnSetup", "RimWorld.FilthMaker:TryMakeFilth", "Verse.ThingMaker:MakeThing", "RimWorld.HistoryEventsManager:RecordEvent", "Verse.RoofCollapseUtility:WithinRangeOfRoofHolder", "Verse.RoofCollapseCellsFinder:CheckCollapseFlyingRoofs", "RimWorld.ForbidUtility:SetForbidden", "Verse.Building:Destroy", "Verse.RegionAndRoomUpdater:RegenerateNewRegionsFromDirtyCells", "Verse.RegionAndRoomUpdater:CreateOrUpdateRooms", "Verse.MapEvents:Notify_RegionsRoomsChanged", "Verse.ListerThings:Add", "RimWorld.StatExtension:GetStatValue", "Verse.Effecter:Trigger", "Verse.ListerThings:Remove", "Verse.RegionListersUpdater:DeregisterInRegions", "Verse.ThingGrid:Deregister", "Verse.CoverGrid:DeRegister", "Verse.MapDrawer:MapMeshDirty", "Verse.AI.ReservationManager:ReleaseAllForTarget",
                "Verse.AI.PhysicalInteractionReservationManager:ReleaseAllForTarget", "Verse.DesignationManager:RemoveAllDesignationsOn", "Verse.MapEvents:Notify_ThingDespawned", "Verse.MapEvents:Notify_BuildingDespawned", "Verse.RoofCollapseCellsFinder:Notify_RoofHolderDespawned",
                "Verse.TickManager:DeRegisterAllTickabilityFor", "Verse.GenLeaving:DoLeavingsFor", "Verse.FogGrid:Notify_FogBlockerRemoved", "Verse.RegionDirtyer:Notify_ThingAffectingRegionsDespawned", "Verse.ListerBuildings:Remove", "Verse.GlowGrid:LightBlockerRemoved", "Verse.EdificeGrid:DeRegister",
                "Verse.Thing:DeSpawn", "Verse.Thing:Destroy", "Verse.Building:DeSpawn", "RimWorld.Plant:DeSpawn", "Verse.AI.AttackTargetsCache:Notify_ThingDespawned", "RimWorld.ListerHaulables:Notify_DeSpawned", "RimWorld.ListerMergeables:Notify_DeSpawned", "Verse.ListerFilthInHomeArea:Notify_FilthDespawned",
                "Verse.DynamicDrawManager:DeRegisterDrawable", "Verse.TooltipGiverList:Notify_ThingDespawned", "RimWorld.GenConstruct:GetAttachedBuildings", "RimWorld.SmoothSurfaceDesignatorUtility:Notify_BuildingDespawned", "Verse.ExitMapGrid:Notify_LOSBlockerDespawned", "RimWorld.StoryState:Notify_None", "Verse.Pathing:RecalculatePerceivedPathCostUnderThing",
                "Verse.GlowGrid:GlowGridUpdate_First", "Verse.RegionAndRoomUpdater:TryRebuildDirtyRegionsAndRooms", "Verse.MapDrawer:MapMeshDrawerUpdate_First", "Verse.TickManager:DoSingleTick", "Verse.Map:MapUpdate", "Verse.Map:MapPreTick", "Verse.Map:MapPostTick", "Verse.PathFinder:PathFinderTick", "Verse.PathFinderMapData:GatherData", "Verse.DynamicDrawManager:DrawDynamicThings", "Verse.MapDrawer:DrawMapMesh",
                "Verse.SteadyEnvironmentEffects:SteadyEnvironmentEffectsTick", "Verse.RoofGrid:RoofGridUpdate", "RimWorld.ExitMapGrid:ExitMapGridUpdate", "RimWorld.WaterInfo:SetTextures", "Verse.Section:TryUpdate", "Verse.RoofCollapseBufferResolver:CollapseRoofsMarkedToCollapse", "Verse.RealTime:Update", "Verse.TickManager:TickManagerUpdate", "RimWorld.FireWatcher:FireWatcherTick", "Verse.PathFinder:PushRequest", "Verse.WildAnimalSpawner:WildAnimalSpawnerTick", "RimWorld.WildPlantSpawner:WildPlantSpawnerTick",
                "Verse.ThingOwner`1:Remove", "Verse.ThingOwner`1:NotifyRemoved", "Verse.OverlayDrawer:DisposeHandle", "Verse.LinkGrid:Notify_LinkerCreatedOrDestroyed", "Verse.Room:Notify_ContainedThingSpawnedOrDespawned", "Verse.Reachability:ClearCache", "Verse.QuestUtility:SendQuestTargetSignals", "Verse.AnimalPenManager:Notify_BuildingDespawned", "Verse.AvoidGrid:Notify_BuildingDespawned", "Verse.LordManager:Notify_BuildingDespawned", "Verse.Flood:Notify_BuildingChanged", "Verse.DesignationManager:Notify_BuildingDespawned", "Verse.ListerBuildingsRepairable:Notify_BuildingDeSpawned", "Verse.ListerArtificialBuildingsForMeditation:Notify_BuildingDeSpawned", "Verse.ListerBuldingOfDefInProximity:Notify_BuildingDeSpawned", "Verse.ListerBuildingWithTagInProximity:Notify_BuildingDeSpawned", "Verse.AttackTargetsCache:Notify_ThingDespawned", "Verse.PhysicalInteractionReservationManager:ReleaseAllForTarget", "Verse.EnrouteManager:Notify_ContainerDespawned", "Verse.StealAIDebugDrawer:Notify_ThingChanged", "Verse.Thing:DirtyMapMesh", "Verse.Thing:RemoveAllReservationsAndDesignationsOnThis", "Verse.Thing:get_OccupiedRect", "Verse.District:Notify_RoofChanged", "Verse.Building:get_MaxItemsInCell", "Verse.HaulDestinationManager:RemoveHaulDestination", "Verse.TerrainGrid:SetTerrain", "Verse.PathFinderMapData:Notify_CellDelta", "Verse.Pathing:RecalculatePerceivedPathCostAt", "Verse.RegionGrid:GetValidRegionAt_NoRebuild", "Verse.SpatialThingGrouper:Notify_ThingDespawned", "Verse.Mineable:Destroy", "Verse.ListerThings:EverListable", "Verse.GenAdj:OccupiedRect", "Verse.Selector:IsSelected", "Verse.SignalManager:DeregisterReceiver", "Verse.TickList:DeregisterThing" };
            int n = 0;
            foreach (string x in names)
            {
                try
                {
                    string[] q = x.Split(':');
                    Type t = AccessTools.TypeByName(q[0]) ?? AccessTools.TypeByName(q[0].Substring(q[0].LastIndexOf('.') + 1));
                    if (t == null) continue;
                    foreach (MethodInfo m in AccessTools.GetDeclaredMethods(t)) if (m.Name == q[1] && !m.IsAbstract && !m.IsGenericMethod) { h.Patch(m, pre, post); n++; }
                }
                catch (Exception e) { Note("profile cannot patch " + x + ": " + e.Message); }
            }
            Note("profile: " + n + " methods");
        }

        public static void Note(string s) { if (On) Log.Message("[Acheron] perf " + s); }

        private static void Report()
        {
            if (times.Count > 5)
            {
                List<float> s = new List<float>(times);
                s.Sort();
                float sum = 0f; int slow = 0;
                foreach (float x in s) { sum += x; if (x > 25f) slow++; }
                StringBuilder b = new StringBuilder();
                List<int> o = new List<int>();
                for (int i = 0; i < times.Count; i++) o.Add(i);
                o.Sort((x, y) => times[y].CompareTo(times[x]));
                for (int i = 0; i < Mathf.Min(8, o.Count); i++) b.Append(" ").Append(times[o[i]].ToString("0")).Append("@").Append(at[o[i]].ToString("0.00"));
                Note(phase + ": " + times.Count + " frames, average " + (sum / times.Count).ToString("0.0") + " ms, 99% under " + s[(int)(s.Count * 0.99f)].ToString("0.0") + ", slower than 25 ms: " + slow + ", slowest (ms@s):" + b);
            }
            times.Clear(); at.Clear();
        }
    }
}
