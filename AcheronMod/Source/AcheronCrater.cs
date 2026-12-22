// Acheron's Blade and Coat - the crater the ultimate leaves behind.
// The ground inside the blast becomes crater terrain (AcheronErase: fused glass on the floor, charred walls, rubble on
// the rim). On top of it this draws one big picture per crater that gives it its depth: the bowl's light and shadow,
// the raised rim, rays of thrown-out earth reaching far past it and long fractures. The fissures glow hot at first and
// cool down over about a minute of game time while smoke rises from the floor. Craters are saved with the map.
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    [StaticConstructorOnStartup]
    public class MapComponent_AcheronCrater : MapComponent
    {
        public class Crater : IExposable
        {
            public Vector3 centre;
            public float radius;
            public int born;
            public void ExposeData()
            {
                Scribe_Values.Look(ref centre, "centre");
                Scribe_Values.Look(ref radius, "radius");
                Scribe_Values.Look(ref born, "born");
            }
        }

        /// <summary>The pictures cover this many radii around the centre (the rays reach that far).</summary>
        public const float Ext = 1.6f;
        private const int CoolTicks = 3600, SmokeTicks = 4200, MaxCraters = 8;

        private List<Crater> craters = new List<Crater>();
        private static Material shadeMat, glowMat;
        private static MaterialPropertyBlock block;
        private static bool triedLoad;

        public MapComponent_AcheronCrater(Map map) : base(map) { }

        public static MapComponent_AcheronCrater For(Map map) { return map == null ? null : map.GetComponent<MapComponent_AcheronCrater>(); }

        public void Add(Vector3 centre, float radius)
        {
            craters.Add(new Crater { centre = new Vector3(centre.x, 0f, centre.z), radius = radius, born = Find.TickManager.TicksGame });
            while (craters.Count > MaxCraters) craters.RemoveAt(0);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref craters, "acheronCraters", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && craters == null) craters = new List<Crater>();
        }

        private static bool Load()
        {
            if (triedLoad) return shadeMat != null;
            triedLoad = true;
            Texture2D shade = ContentFinder<Texture2D>.Get("Acheron/Crater/CraterShade", false);
            Texture2D glow = ContentFinder<Texture2D>.Get("Acheron/Crater/CraterGlow", false);
            if (shade == null) { Log.Warning("[Acheron] crater picture missing; the crater has terrain only."); return false; }
            shade.wrapMode = TextureWrapMode.Clamp;
            shadeMat = new Material(ShaderDatabase.Transparent) { mainTexture = shade, color = Color.white };
            if (glow != null)
            {
                glow.wrapMode = TextureWrapMode.Clamp;
                glowMat = new Material(ShaderDatabase.MoteGlow) { mainTexture = glow, color = Color.white };
            }
            block = new MaterialPropertyBlock();
            return true;
        }

        public override void MapComponentUpdate()
        {
            if (craters.Count == 0 || Find.CurrentMap != map || !Load()) return;
            float y = AltitudeLayer.TerrainScatter.AltitudeFor();
            int now = Find.TickManager.TicksGame;
            CellRect view = Find.CameraDriver.CurrentViewRect;
            for (int i = 0; i < craters.Count; i++)
            {
                Crater c = craters[i];
                float half = c.radius * Ext;
                if (c.centre.x + half < view.minX || c.centre.x - half > view.maxX + 1 || c.centre.z + half < view.minZ || c.centre.z - half > view.maxZ + 1) continue;
                Matrix4x4 m = Matrix4x4.TRS(new Vector3(c.centre.x, y + 0.001f * i, c.centre.z), Quaternion.identity, new Vector3(half * 2f, 1f, half * 2f));
                Graphics.DrawMesh(MeshPool.plane10, m, shadeMat, 0);
                if (glowMat == null) continue;
                float k = 1f - Mathf.Clamp01((now - c.born) / (float)CoolTicks);
                if (k <= 0f) continue;
                // hot coral-ivory at first, deepening to crimson as it cools, then gone
                float e = k * k * (3f - 2f * k);
                Color col = Color.Lerp(new Color(0.75f, 0.12f, 0.1f), new Color(1f, 0.92f, 0.85f), e) * (e * 1.1f);
                col.a = e;
                block.SetColor(ShaderPropertyIDs.Color, col);
                m = Matrix4x4.TRS(new Vector3(c.centre.x, y + 0.005f + 0.001f * i, c.centre.z), Quaternion.identity, new Vector3(half * 2f, 1f, half * 2f));
                Graphics.DrawMesh(MeshPool.plane10, m, glowMat, 0, null, 0, block);
            }
        }

        // test runs (-acherontestshots): the whole crater from above, hot and then cooled
        private static readonly bool testShots = GenCommandLine.CommandLineArgPassed("acherontestshots");
        private static readonly int[] ShotAges = { 420, 1500, 4300 };
        private int shot;

        private void TestShot(Crater c, int age)
        {
            if (!testShots || shot >= ShotAges.Length || Find.CurrentMap != map) return;
            if (age >= ShotAges[shot] - 20) Find.CameraDriver.SetRootPosAndSize(c.centre, Mathf.Min(c.radius * 1.15f, 60f));
            if (age < ShotAges[shot]) return;
            string dir = System.IO.Path.Combine(GenFilePaths.SaveDataFolderPath, "AcheronShots");
            System.IO.Directory.CreateDirectory(dir);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "crater_" + shot + ".png"));
            Log.Message("[Acheron] crater shot " + shot + " at age " + age + " ticks, radius " + c.radius.ToString("0"));
            shot++;
        }

        public override void MapComponentTick()
        {
            if (craters.Count == 0) return;
            int now = Find.TickManager.TicksGame;
            TestShot(craters[craters.Count - 1], now - craters[craters.Count - 1].born);
            for (int i = 0; i < craters.Count; i++)
            {
                Crater c = craters[i];
                int age = now - c.born;
                if (age < 0 || age >= SmokeTicks) continue;
                // smoke rises from the cooling floor, thinning out
                float left = 1f - age / (float)SmokeTicks;
                float chance = Mathf.Clamp(c.radius / 90f, 0.25f, 1f) * left * left;
                while (Rand.Value < chance)
                {
                    chance -= 1f;
                    float a = Rand.Range(0f, Mathf.PI * 2f), d = c.radius * 0.8f * Mathf.Sqrt(Rand.Value);
                    Vector3 p = c.centre + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                    if (!p.ToIntVec3().InBounds(map)) continue;
                    FleckMaker.ThrowSmoke(p, map, Rand.Range(1.6f, 3.6f) * (0.6f + 0.4f * left));
                }
            }
        }
    }
}
