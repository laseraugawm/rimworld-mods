// Acheron's Blade and Coat - the final strike without a freeze. Erasing everything at once stopped the game for seconds.
// Here it is made cheap first, then spread over many frames, each with a small share of time:
//   - the game keeps its things in long lists and looks through them for every thing that goes (that was nearly all of
//     the time): what will be erased is moved to the end of these lists once, and is then taken off from the end
//   - the path finder is not told about every single cell; it works the whole map out once, while the screen is white
//   - outside the circle, whether roofs still hold is looked at once for each cell when all is broken, not again and
//     again for every rock
//   - fog and roofs go first: removing a wall or a rock then does not make the game flood the fog away or look for
//     collapsing roofs
//   - regions and rooms are not rebuilt after every single thing but once per share, and the work goes area by area
//     (only when something left behind does not fit on its cell they are needed at once, to find a place for it)
//   - the map's picture is not redrawn while it changes (nothing can be seen disappearing, and no part is drawn twice);
//     it is redrawn bit by bit while the blast covers the screen
// Buildings and rocks outside the circle are damaged in the same way, those in sight first; on a map full of rock the
// ones out of sight go on for a few seconds after the blast, a little in each frame. Creatures are killed at the moment of the strike,
// as before. Saving the game finishes everything that is left first.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using RimWorld;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    public class AcheronErase
    {
        private static readonly List<AcheronErase> all = new List<AcheronErase>();

        private readonly Map map;
        private readonly Pawn caster;
        private readonly Vector3 centre;
        private readonly float radius;
        private readonly bool annihilate, spare;
        private readonly TerrainDef waste;
        private readonly TerrainDef craterGlass, craterSlope, craterRim;   // the crater's floor, walls and rim (else all becomes waste)
        private bool craterMade;
        private int ejected;
        private List<ThingDef> chunks;
        private readonly Func<float> time;                  // seconds since the blast began
        private readonly float strikeAt, coverFrom, coverTo; // the screen is covered from .. to (at the end it is all white)

        private int step, next;
        private bool struck, hold, told;
        private float span;
        private List<int> cells;                            // inside the circle
        private List<Thing> things, outside;
        private readonly List<IntVec3> roofs = new List<IntVec3>(), bare = new List<IntVec3>();          // roofs to look at; cells that held one
        private bool[] asked;
        private int lateFrames, lateSlow, fell;
        private float lateSum, lateWorst;
        private bool late;                                  // a map full of rock: what is out of sight goes on after the blast
        private int nextRoof, nextBare;
        private int nextOutside, willBreak, broken;          // how many will break outside, how many have
        private float spent;                                // ms for those
        private List<Pawn> pawns;
        private Pawn wounded;
        private int wounds;
        private float woundsLeft;
        private List<List<Thing>> lists;                    // the game's long lists that still have to be arranged
        private Dictionary<Thing, int> order;
        private bool pathsWait;
        private Section[,] sections;
        private int sectionAt;
        private readonly float born = Time.realtimeSinceStartup;
        private readonly Stopwatch watch = new Stopwatch();
        private float total, longest;
        private int frames;

        public bool Done { get; private set; }
        public static bool Going { get { return all.Count > 0; } }

        public AcheronErase(Pawn caster, Map map, Vector3 centre, float radius, bool annihilate, bool spare, TerrainDef waste, Func<float> time, float strikeAt, float coverFrom, float coverTo)
        {
            this.caster = caster; this.map = map; this.centre = centre; this.radius = radius; this.annihilate = annihilate; this.spare = spare; this.waste = waste;
            this.time = time; this.strikeAt = strikeAt; this.coverFrom = coverFrom; this.coverTo = coverTo;
            float far = 0f;
            foreach (Vector2 c in new[] { new Vector2(0f, 0f), new Vector2(map.Size.x, 0f), new Vector2(0f, map.Size.z), new Vector2(map.Size.x, map.Size.z) })
                far = Mathf.Max(far, Vector2.Distance(c, new Vector2(centre.x, centre.z)));
            span = Mathf.Max(1f, far - radius);
            hold = pathsWait = annihilate && coverTo > coverFrom;
            if (!annihilate) step = Creatures;
            craterGlass = DefDatabase<TerrainDef>.GetNamedSilentFail("Acheron_CraterGlass");
            craterSlope = DefDatabase<TerrainDef>.GetNamedSilentFail("Acheron_CraterSlope");
            craterRim = DefDatabase<TerrainDef>.GetNamedSilentFail("Acheron_CraterRim");
            all.Add(this);
        }

        /// <summary>The moment at which everything dies.</summary>
        public void Strike() { struck = true; }

        // ---------------------------------------------------------------- the map's picture waits
        private static bool redraw;
        /// <summary>Harmony, before Section.TryUpdate: false while that map is being erased.</summary>
        public static bool MayRedraw(Section s)
        {
            if (all.Count == 0 || redraw) return true;
            for (int i = 0; i < all.Count; i++) if (all[i].hold && all[i].map == s.map) return false;
            return true;
        }

        /// <summary>Harmony, in ListerThings.Remove instead of List.Remove: the same, but while something is being erased
        /// the list is searched from its end (where the things to be erased are).</summary>
        public static bool RemoveThing(List<Thing> list, Thing t)
        {
            if (!quick) return list.Remove(t);
            int i = list.LastIndexOf(t);
            if (i < 0) return false;
            list.RemoveAt(i);
            return true;
        }
        private static bool quick;

        /// <summary>Harmony, before PathFinderMapData.Notify_CellDelta: false while that map is being erased.</summary>
        public static bool TellPaths(Map map)
        {
            for (int i = 0; i < all.Count; i++) if (all[i].pathsWait && all[i].map == map) return false;
            return true;
        }

        private void PathsGoOn()
        {
            if (!pathsWait) return;
            pathsWait = false;
            AcheronHarmony.RecomputePaths(map);
        }

        /// <summary>Harmony, before the game looks for a place for something that a broken rock or building leaves behind.
        /// On its own cell, when that is empty, it always finds the best place (its rules would find the same one): true.
        /// For any other place it must know the regions as they are now, so they are rebuilt.</summary>
        public static bool DropsHere(IntVec3 c, Rot4 rot, Map map, Thing thing, Predicate<IntVec3> extraValidator)
        {
            if (breaking == null || breaking != map) return false;
            if (c.InBounds(map) && thing.def.category == ThingCategory.Item && thing.def.size.x == 1 && thing.def.size.z == 1
                && GenSpawn.CanSpawnAt(thing.def, c, map, rot) && (extraValidator == null || extraValidator(c)))
            {
                List<Thing> here = c.GetThingList(map);
                bool empty = true;
                for (int i = 0; i < here.Count && empty; i++) empty = here[i].def.category == ThingCategory.Filth || here[i].def.category == ThingCategory.Mote;
                if (empty) { dropsHere++; return true; }
            }
            dropsElse++;
            map.regionAndRoomUpdater.Enabled = true;          // until the next thing
            return false;
        }
        private static int dropsHere, dropsElse;

        /// <summary>Harmony, before RoofCollapseCellsFinder.Notify_RoofHolderDespawned: true when the roofs around it will be
        /// looked at later. The game looks at 150 cells around every single rock; here each cell is looked at once, when all
        /// are broken. What holds a roof only becomes less, so the same roofs fall.</summary>
        public static bool RoofsLater(Thing t, Map map)
        {
            if (breaking == null || breaking != map || working == null) return false;
            foreach (IntVec3 c in t.OccupiedRect())
                working.bare.Add(c);
            for (int i = 0; i < RoofCollapseUtility.RoofSupportRadialCellsCount; i++)
            {
                IntVec3 c = t.Position + GenRadial.RadialPattern[i];
                if (!c.InBounds(map)) continue;
                int n = map.cellIndices.CellToIndex(c);
                if (working.asked[n] || map.roofGrid.RoofAt(n) == null) continue;
                working.asked[n] = true;
                working.roofs.Add(c);
            }
            return true;
        }
        private static AcheronErase working;

        private bool RoofsSome(float part)
        {
            // (what falls costs the game more than looking, and that comes later: after the blast only a few in a frame)
            int most = part < 1e6f && step == Late ? fell + 8 : int.MaxValue;
            for (; nextRoof < roofs.Count; nextRoof++)
            {
                if (Over(part) || fell >= most) return false;
                IntVec3 c = roofs[nextRoof];
                RoofDef r = map.roofGrid.RoofAt(c);
                if (r == null || !r.canCollapse || map.roofCollapseBuffer.IsMarkedToCollapse(c) || RoofCollapseUtility.WithinRangeOfRoofHolder(c, map)) continue;
                map.roofCollapseBuffer.MarkToCollapse(c);
                fell++;
                bare.Add(c);
            }
            // roofs that are no longer joined to anything that holds them
            for (; nextBare < bare.Count; nextBare += 40)
            {
                if (Over(part)) return false;
                RoofCollapseCellsFinder.CheckCollapseFlyingRoofs(bare.GetRange(nextBare, Mathf.Min(40, bare.Count - nextBare)), map);
            }
            return true;
        }
        private static Map breaking;

        // ---------------------------------------------------------------- the work
        private const int Fog = 0, Roofs = 1, Things = 2, Ground = 3, Creatures = 4, Rest = 5, Outside = 6, Redraw = 7, Paths = 8, Late = 9, End = 10;

        /// <summary>Once a frame.</summary>
        public static void UpdateAll(Map map)
        {
            for (int i = all.Count - 1; i >= 0; i--)
            {
                AcheronErase e = all[i];
                if (e.map != map) { if (Find.Maps == null || !Find.Maps.Contains(e.map)) all.RemoveAt(i); continue; }
                float t = e.time();
                if (AcheronPerf.On && t >= e.coverTo && !e.told) { e.told = true; AcheronPerf.Note("erase: at the end of the cover: step " + e.step + ", " + e.next + " of " + (e.things != null ? e.things.Count : -1)); AcheronPerf.Totals("until then"); }
                if (e.pathsWait && t >= e.coverTo - 0.45f) e.PathsGoOn();               // all white: nobody sees the moment this takes
                if (t >= e.coverTo || Time.realtimeSinceStartup - e.born > 30f) { e.hold = false; e.PathsGoOn(); }          // whatever happens, the map is drawn again
                // before the strike there are seconds of time; under the cover there is less to see; late work must end
                // (a part of a frame's time, so that a slow computer, which has fewer frames, is ready in time as well)
                float frame = Mathf.Clamp(Time.smoothDeltaTime * 1000f, 6f, 25f);
                float share = frame * (t < e.strikeAt ? 0.26f : t < e.coverTo - 0.5f ? 0.35f : 0.6f);
                if (!e.hold) share = frame * 0.35f;
                e.Work(share, t);
                if (AcheronPerf.On && e.step >= Late && Time.realtimeSinceStartup - e.born > 5.5f)
                {
                    float ms = Time.unscaledDeltaTime * 1000f;
                    e.lateFrames++; e.lateSum += ms; e.lateWorst = Mathf.Max(e.lateWorst, ms); if (ms > 25f) e.lateSlow++;
                    if (e.Done || ms > 30f) AcheronPerf.Note("erase: after the blast: " + e.lateFrames + " frames, average " + (e.lateSum / e.lateFrames).ToString("0.0") + " ms, slower than 25 ms: " + e.lateSlow + ", slowest " + e.lateWorst.ToString("0") + " ms; now " + ms.ToString("0") + " ms, rocks " + e.nextOutside + ", roofs " + e.nextRoof + " of " + e.roofs.Count + ", fallen " + e.fell);
                }
                if (e.Done) all.RemoveAt(i);
            }
        }

        /// <summary>Before the game is saved: nothing may be half done.</summary>
        public static void FinishAll()
        {
            for (int i = all.Count - 1; i >= 0; i--)
            {
                AcheronErase e = all[i];
                e.struck = true;
                e.hold = false;
                e.PathsGoOn();
                if (e.late && e.step > Outside) e.step = Late;
                if ((e.step < Redraw || e.step == Late) && Find.Maps != null && Find.Maps.Contains(e.map)) e.Work(1e9f, 1e9f);
            }
            all.Clear();
        }

        private bool Quiet() { return step == Things || step == Rest || step == Roofs || step == Ground || step == Outside || step == Late || (step == Creatures && !struck); }
        private bool Over(float share) { return watch.Elapsed.TotalMilliseconds >= share; }

        private void Work(float share, float t)
        {
            watch.Reset(); watch.Start();
            RegionAndRoomUpdater rooms = map.regionAndRoomUpdater;
            bool enabled = rooms.Enabled;
            bool quiet = Quiet();
            try
            {
                if (quiet) rooms.Enabled = false;            // once, after this share, instead of after every thing
                quick = true;
                while (!Done && !Over(share))
                {
                    if (Quiet() != quiet) break;                  // the next step begins with the next frame
                    if (!Step(share, t)) break;
                }
            }
            catch (Exception e)
            {
                Log.Warning("[Acheron] final strike, step " + step + ": " + e.Message);
                step++; next = 0;
                if (step >= End) Finish();
            }
            finally { rooms.Enabled = enabled; quick = false; }
            float ms = (float)watch.Elapsed.TotalMilliseconds;
            total += ms; frames++;
            if (ms > longest) longest = ms;
            if (share > 1e6f && !Done && (step < Redraw || step == Late)) Work(share, t);          // saving: go on until it is finished
        }

        private void Next(string what)
        {
            AcheronPerf.Note("erase: " + what + " done at " + time().ToString("0.00") + " s, " + total.ToString("0") + " ms so far in " + frames + " frames, longest share " + longest.ToString("0.0") + " ms");
            AcheronPerf.Totals(what);
            step++; next = 0;
        }

        /// <summary>Does a part of the present step; false: nothing to do in this frame.</summary>
        private bool Step(float share, float t)
        {
            switch (step)
            {
                case Fog:
                    for (int n = map.cellIndices.NumGridCells; next < n; next++)
                    {
                        if ((next & 63) == 0 && Over(share)) return false;
                        if (map.fogGrid.IsFogged(next)) map.fogGrid.Unfog(map.cellIndices.IndexToCell(next));
                    }
                    Next("fog"); return true;

                case Roofs:
                    if (cells == null) { FindCells(); return true; }
                    for (; next < cells.Count; next++)
                    {
                        if ((next & 31) == 0 && Over(share)) return false;
                        IntVec3 c = map.cellIndices.IndexToCell(cells[next]);
                        if (map.roofGrid.RoofAt(c) != null) map.roofGrid.SetRoof(c, null);
                    }
                    Next("roofs"); return true;

                case Things:
                case Rest:
                    if (things == null) { FindThings(); return true; }
                    if (lists != null) { if (Over(share)) return false; Arrange(); return true; }
                    for (; next < things.Count; next++)
                    {
                        if (Over(share)) return false;
                        Thing x = things[next];
                        if (!x.Spawned || x.Destroyed || x.Map != map) continue;
                        try { x.Destroy(DestroyMode.Vanish); }
                        catch (Exception e) { Log.Warning("[Acheron] final strike failed on " + x + ": " + e.Message); }
                    }
                    things = null;
                    Next(step == Things ? "things" : "what was left"); return true;

                case Ground:
                    bool crater = craterGlass != null && craterSlope != null && craterRim != null;
                    if (crater && !craterMade)
                    {
                        craterMade = true;
                        MapComponent_AcheronCrater cm = MapComponent_AcheronCrater.For(map);
                        if (cm != null) cm.Add(centre, radius);
                    }
                    for (; next < cells.Count; next++)
                    {
                        if ((next & 15) == 0 && Over(share)) return false;
                        IntVec3 c = map.cellIndices.IndexToCell(cells[next]);
                        try
                        {
                            TerrainDef to = crater ? CraterTerrain(c) : waste;
                            if (to != null && map.terrainGrid.TerrainAt(c) != to) map.terrainGrid.SetTerrain(c, to);
                            map.snowGrid.SetDepth(c, 0f);
                        }
                        catch (Exception) { }
                    }
                    if (crater && !Ejecta(share)) return false;
                    Next("ground"); return true;

                case Creatures:
                    if (!struck) { if (annihilate) OutsideSome(share); return false; }          // the time until the strike is used for what comes later
                    if (pawns == null) { FindPawns(); return true; }
                    for (; next < pawns.Count; next++)
                    {
                        if (Over(share)) return false;
                        Pawn p = pawns[next];
                        if (p.Dead || !p.Spawned || p.Map != map) continue;
                        float d = Flat(p.DrawPos);
                        try
                        {
                            if (d <= radius) p.Kill(new DamageInfo(DamageDefOf.Bomb, 99999f, 99f, -1f, caster), null);
                            else
                            {
                                // a big animal's wounds may take more than one share
                                if (wounded != p) { wounded = p; wounds = 0; woundsLeft = AcheronUtility.FalloffDamage(d, radius, span); }
                                while (woundsLeft > 0.5f && wounds < 60 && !p.Dead && p.Spawned)
                                {
                                    if (Over(share)) return false;
                                    wounds++;
                                    woundsLeft = AcheronUtility.BlastWound(p, woundsLeft, caster);
                                }
                            }
                        }
                        catch (Exception e) { Log.Warning("[Acheron] final strike failed on " + p + ": " + e.Message); }
                        if (AcheronPerf.On && watch.Elapsed.TotalMilliseconds > 12.0) AcheronPerf.Note("erase: " + p.def.defName + (p.Faction != null ? " of " + p.Faction.def.defName : "") + " took until " + watch.Elapsed.TotalMilliseconds.ToString("0") + " ms of this share");
                    }
                    Next("creatures");
                    if (!annihilate) Finish();
                    return true;

                case Outside:
                    if (!OutsideSome(share))
                    {
                        if (!hold || share > 1e6f || t < coverTo - 1.1f) return false;
                        late = true;          // what is in sight is done (it comes first): the picture must be ready in time
                        Next("outside, " + nextOutside + " of " + (outside == null ? -1 : outside.Count) + ","); return true;
                    }
                    OutsideNote();
                    Next("outside"); return true;

                case Redraw:
                    if (hold && t < coverFrom) return false;
                    if (!RedrawSome(share, t)) return false;
                    return true;

                case Paths:
                    if (pathsWait) return false;
                    Next("paths");
                    if (!late) Finish();
                    return true;

                case Late:
                    if (!OutsideSome(share)) return false;
                    OutsideNote();
                    Finish();
                    return true;
            }
            Finish();
            return false;
        }

        /// <summary>Damages some of what stands outside the circle; true when all is done. A rock that breaks makes the game
        /// work out its regions anew, which costs more than the breaking: so only little at a time.</summary>
        private bool OutsideSome(float share)
        {
            if (outside == null) { FindOutside(); return false; }
            if (lists != null) { Arrange(); return false; }
            float part = share;
            if (share < 1e6f)
            {
                // how much time the rest will need (from what it took so far) over the frames that are left until it must
                // be done: a map full of rock takes a little in every frame, and an open one next to nothing
                float left = Mathf.Max(0, willBreak - broken) * (broken < 30 ? 1.2f : spent / broken) + 0.004f * (outside.Count - nextOutside) + 0.015f * (roofs.Count - nextRoof);
                float frame = Mathf.Clamp(Time.smoothDeltaTime * 1000f, 6f, 25f), until = hold ? coverTo - 1.0f : coverTo;
                float framesLeft = Mathf.Max(6f, (until - time()) * 1000f / frame);
                part = Mathf.Clamp(left / framesLeft * 1.25f, 0.5f, step == Late && time() > coverTo - 0.2f ? 2.5f : time() < strikeAt ? 5f : 8f);
            }
            float began = (float)watch.Elapsed.TotalMilliseconds;
            try { return OutsideUntil(part); }
            finally { spent += (float)watch.Elapsed.TotalMilliseconds - began; }
        }

        private bool OutsideUntil(float part)
        {
            for (; nextOutside < outside.Count; nextOutside++)
            {
                if (Over(part)) return false;
                Thing x = outside[nextOutside];
                if (!x.Spawned || x.Destroyed || x.Map != map) continue;
                // (see DropsHere; furniture and machines may do anything when they break, rock and walls do not)
                map.regionAndRoomUpdater.Enabled = !(x is Mineable || x.def.IsWall || x.def.building.isNaturalRock);
                breaking = map; working = this;
                try { x.TakeDamage(new DamageInfo(DamageDefOf.Bomb, AcheronUtility.FalloffDamage(Flat(x.DrawPos), radius, span), 1f, -1f, caster)); }
                catch (Exception e) { Log.Warning("[Acheron] final strike failed on " + x + ": " + e.Message); }
                finally { breaking = null; working = null; }
                if (x.Destroyed) broken++;
            }
            return RoofsSome(part);
        }

        private void OutsideNote()
        {
            AcheronPerf.Note("erase: outside " + outside.Count + " things, " + willBreak + " expected to break, " + broken + " broke, " + spent.ToString("0") + " ms; " + roofs.Count + " roofs looked at; dropped on the spot " + dropsHere + ", elsewhere " + dropsElse);
            dropsHere = dropsElse = 0;
        }

        private void Finish()
        {
            Done = true; hold = false;
            PathsGoOn();
            AcheronPerf.Note("erase: all done at " + time().ToString("0.00") + " s, " + total.ToString("0") + " ms in " + frames + " frames, longest share " + longest.ToString("0.0") + " ms");
        }

        // ---------------------------------------------------------------- what there is to do
        private float Flat(Vector3 a) { float dx = a.x - centre.x, dz = a.z - centre.z; return Mathf.Sqrt(dx * dx + dz * dz); }

        /// <summary>The crater's ground at a cell: glass on the floor, the charred wall, rubble on the rim; the rings wander a little.</summary>
        private TerrainDef CraterTerrain(IntVec3 c)
        {
            float d = Flat(c.ToVector3Shifted()) / radius + 0.07f * (Mathf.PerlinNoise(c.x * 0.06f + 31.7f, c.z * 0.06f + 7.3f) - 0.5f)
                    + 0.03f * (Mathf.PerlinNoise(c.x * 0.25f + 3.1f, c.z * 0.25f + 91.4f) - 0.5f);
            return d < 0.6f ? craterGlass : d < 0.9f ? craterSlope : craterRim;
        }

        /// <summary>Rubble and rock thrown out past the rim (outside the circle, so nothing that is erased later takes it away).</summary>
        private bool Ejecta(float share)
        {
            if (chunks == null)
            {
                chunks = new List<ThingDef>();
                try
                {
                    foreach (ThingDef rock in Find.World.NaturalRockTypesIn(map.Tile))
                        if (rock.building != null && rock.building.mineableThing != null) chunks.Add(rock.building.mineableThing);
                }
                catch (Exception) { }
            }
            int n = Mathf.RoundToInt(radius * 2.5f);
            for (; ejected < n; ejected++)
            {
                if ((ejected & 7) == 0 && Over(share)) return false;
                float a = Rand.Range(0f, Mathf.PI * 2f), d = radius * (1.02f + 0.4f * Rand.Value * Rand.Value);
                IntVec3 c = new Vector3(centre.x + Mathf.Cos(a) * d, 0f, centre.z + Mathf.Sin(a) * d).ToIntVec3();
                try
                {
                    if (!c.InBounds(map) || c.GetEdifice(map) != null || !c.Standable(map)) continue;
                    FilthMaker.TryMakeFilth(c, map, ThingDefOf.Filth_RubbleRock, Rand.RangeInclusive(1, 3));
                    if (chunks.Count > 0 && Rand.Chance(0.12f) && c.GetFirstItem(map) == null) GenSpawn.Spawn(chunks.RandomElement(), c, map);
                }
                catch (Exception) { }
            }
            return true;
        }

        private void FindCells()
        {
            cells = new List<int>();
            float r2 = radius * radius;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(centre.x - radius)), x1 = Mathf.Min(map.Size.x - 1, Mathf.CeilToInt(centre.x + radius));
            int z0 = Mathf.Max(0, Mathf.FloorToInt(centre.z - radius)), z1 = Mathf.Min(map.Size.z - 1, Mathf.CeilToInt(centre.z + radius));
            // area by area (12 x 12, as the game's regions), so that each is rebuilt only a few times
            for (int bz = z0 / 12; bz <= z1 / 12; bz++)
                for (int bx = x0 / 12; bx <= x1 / 12; bx++)
                    for (int z = Mathf.Max(z0, bz * 12); z <= Mathf.Min(z1, bz * 12 + 11); z++)
                        for (int x = Mathf.Max(x0, bx * 12); x <= Mathf.Min(x1, bx * 12 + 11); x++)
                        {
                            float dx = x + 0.5f - centre.x, dz = z + 0.5f - centre.z;
                            if (dx * dx + dz * dz <= r2) cells.Add(map.cellIndices.CellToIndex(x, z));
                        }
        }

        private void FindThings()
        {
            List<Thing> from = map.listerThings.AllThings;
            int w = map.Size.x / 12 + 1, h = map.Size.z / 12 + 1;
            List<Thing>[] areas = new List<Thing>[w * h];
            for (int i = 0; i < from.Count; i++)
            {
                Thing x = from[i];
                if (x == caster || x is Pawn || !x.def.destroyable || !x.Spawned || Flat(x.DrawPos) > radius) continue;
                int a = Mathf.Clamp(x.Position.x / 12, 0, w - 1) + w * Mathf.Clamp(x.Position.z / 12, 0, h - 1);
                if (areas[a] == null) areas[a] = new List<Thing>();
                areas[a].Add(x);
            }
            things = new List<Thing>();
            foreach (List<Thing> l in areas) if (l != null) things.AddRange(l);
            PlanArranging(things);
        }

        private void PlanArranging(List<Thing> things)
        {
            if (things.Count < 400) return;                 // not worth arranging anything
            order = new Dictionary<Thing, int>(things.Count);
            for (int i = 0; i < things.Count; i++) order[things[i]] = i;
            lists = AcheronHarmony.LongLists(map, 300);
        }

        /// <summary>One of the game's lists: first what stays (in its order), then what will be erased, the first at the
        /// very end. The order of these lists has no meaning for the game.</summary>
        private void Arrange()
        {
            if (lists.Count == 0) { lists = null; order = null; return; }
            List<Thing> l = lists[lists.Count - 1];
            lists.RemoveAt(lists.Count - 1);
            List<Thing> gone = new List<Thing>();
            List<int> at = new List<int>();
            int w = 0, n = l.Count, o;
            for (int i = 0; i < n; i++)
            {
                Thing x = l[i];
                if (order.TryGetValue(x, out o)) { gone.Add(x); at.Add(-o); }
                else l[w++] = x;
            }
            if (gone.Count == 0) return;
            Thing[] g = gone.ToArray();
            Array.Sort(at.ToArray(), g);
            for (int i = 0; i < g.Length; i++) l[w + i] = g[i];
        }

        private void FindOutside()
        {
            outside = new List<Thing>();
            asked = new bool[map.cellIndices.NumGridCells];
            List<Thing> from = map.listerThings.AllThings;
            for (int i = 0; i < from.Count; i++)
            {
                Thing x = from[i];
                if (x is Building && x.def.useHitPoints && x.def.destroyable && x.Spawned && Flat(x.DrawPos) > radius) outside.Add(x);
            }
            // what is in sight first, then the nearest, in rings six cells wide, each ring area by area
            CellRect view = Find.CameraDriver.CurrentViewRect.ExpandedBy(4);
            Thing[] t = outside.ToArray();
            long[] key = new long[t.Length];
            for (int i = 0; i < t.Length; i++) key[i] = ((view.Contains(t[i].Position) ? 0L : 1L + (long)(Flat(t[i].DrawPos) / 6f)) << 20) + (t[i].Position.x / 12) * 1000 + t[i].Position.z / 12;
            Array.Sort(key, t);
            outside = new List<Thing>(t);
            DamageDef bomb = DamageDefOf.Bomb;              // (it counts several times for rock and walls)
            for (int i = 0; i < t.Length; i++)
            {
                float factor = bomb.buildingDamageFactor * (t[i].def.passability == Traversability.Impassable ? bomb.buildingDamageFactorImpassable : bomb.buildingDamageFactorPassable);
                if (t[i].HitPoints <= factor * AcheronUtility.FalloffDamage(Flat(t[i].DrawPos), radius, span)) willBreak++;
            }
            AcheronPerf.Note("erase: outside there are " + outside.Count + " things, " + willBreak + " will break (" + time().ToString("0.00") + " s)");
            PlanArranging(outside);
        }

        private void FindPawns()
        {
            pawns = new List<Pawn>();
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned)
            {
                if (p == caster || p.Dead) continue;
                if (spare && p.Faction == Faction.OfPlayer) continue;
                if (!annihilate && !p.HostileTo(caster)) continue;
                pawns.Add(p);
            }
            pawns.Sort(delegate(Pawn a, Pawn b) { return Flat(a.DrawPos).CompareTo(Flat(b.DrawPos)); });      // the nearest first, like the wave
        }

        // ---------------------------------------------------------------- redrawing: what can be seen first, then the rest
        private bool RedrawSome(float share, float t)
        {
            if (sections == null)
            {
                sections = AcheronHarmony.SectionsOf(map.mapDrawer);
                if (sections == null) { Next("redrawing"); return true; }
            }
            CellRect view = Find.CameraDriver.CurrentViewRect;
            bool covered = t < coverTo;
            redraw = true;
            try
            {
                int w = sections.GetLength(0), n = sections.Length;
                // the ones in sight (the rest can wait behind the picture of the blast)
                if (sectionAt == 0)
                {
                    foreach (Section s in sections)
                    {
                        if (s.dirtyFlags == 0 || !s.CellRect.Overlaps(view)) continue;
                        if (Over(share) && covered) return false;
                        s.TryUpdate(s.CellRect);
                    }
                }
                for (; sectionAt < n; sectionAt++)
                {
                    if (Over(share)) return false;
                    Section s = sections[sectionAt % w, sectionAt / w];
                    if (s.dirtyFlags != 0) s.TryUpdate(s.CellRect);
                }
            }
            finally { redraw = false; }
            Next("redrawing");
            return true;
        }
    }
}
