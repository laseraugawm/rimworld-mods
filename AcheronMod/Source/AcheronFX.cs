// Acheron's Blade and Coat - timed sequences and screen effects (darkness, grayscale).
using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    /// <summary>
    /// Runs actions a number of ticks later (for multi-step skill/ultimate sequences)
    /// and draws the darkened ground during the ultimate. Sequences are not saved:
    /// if the game is saved mid-sequence, the rest of it is skipped.
    /// </summary>
    [StaticConstructorOnStartup]
    public class MapComponent_AcheronFX : MapComponent
    {
        private class Step
        {
            public int tick;
            public Action action;
        }

        private readonly List<Step> steps = new List<Step>();
        private int darkUntil = -1;
        private int darkStart = -1;
        private Color darkColor = new Color(0.02f, 0f, 0.05f, 0.82f);
        private static Material darkMat;

        private AcheronCutIn cutIn;
        private AcheronUltimateCutIn ultCutIn;

        public void PlayUltimate(Pawn caster)
        {
            if (ultCutIn != null) ultCutIn.Dispose();
            ultCutIn = new AcheronUltimateCutIn(caster);
        }

        public MapComponent_AcheronFX(Map map) : base(map)
        {
        }

        private AcheronPrep prep;

        /// <summary>The ultimate's prep stance (grey world, BGM, the blade drawn in place); onDone runs when it ends.</summary>
        public void StartPrep(Pawn caster, Action onDone)
        {
            if (prep != null) prep.Dispose();
            prep = new AcheronPrep(caster, onDone);
            AcheronCine.Begin();                                  // the cut-in's first pictures are unpacked during the stance
        }

        private readonly List<AcheronWorldBlackHole> blackHoles = new List<AcheronWorldBlackHole>();
        private readonly List<AcheronRefractFX> refracts = new List<AcheronRefractFX>();
        private readonly List<AcheronDomeBurst> domes = new List<AcheronDomeBurst>();
        private readonly List<AcheronFinalBlast> finals = new List<AcheronFinalBlast>();

        // ---- camera focus for the ultimate's in-world finale (restored afterwards)
        private bool camSaved;
        private Vector3 camPos, camFocus;
        private float camSize, camFocusSize;
        public bool CameraFocused { get { return camSaved; } }

        public void FocusCamera(Vector3 pos, float size)
        {
            if (Find.CurrentMap != map || Find.CameraDriver == null) return;
            CameraDriver d = Find.CameraDriver;
            Vector3 root = HarmonyLib.Traverse.Create(d).Field("rootPos").GetValue<Vector3>();
            if (!camSaved) { camPos = root; camSize = d.RootSize; camSaved = true; }
            camFocus = new Vector3(pos.x, root.y, pos.z);
            camFocusSize = size;
            d.SetRootPosAndSize(camFocus, size);
        }

        public float FocusSize { get { return camFocusSize; } }

        public void ZoomFocusedTo(float size)
        {
            if (!camSaved || Find.CurrentMap != map) return;
            Find.CameraDriver.SetRootPosAndSize(camFocus, size);
        }

        public void ZoomFocused(float factor)
        {
            if (!camSaved || Find.CurrentMap != map) return;
            Find.CameraDriver.SetRootPosAndSize(camFocus, camFocusSize * factor);
        }

        public void RestoreCamera()
        {
            if (!camSaved) return;
            camSaved = false;
            if (Find.CurrentMap == map) Find.CameraDriver.SetRootPosAndSize(camPos, camSize);
        }

        /// <summary>The in-world final explosion (custom shaders; no-op without them).</summary>
        public AcheronFinalBlast AddFinalBlast(Vector3 pos)
        {
            if (!AcheronShaders.BlastAvailable) return null;
            AcheronFinalBlast b = new AcheronFinalBlast(map, this, pos);
            finals.Add(b);
            return b;
        }


        /// <summary>The in-world dome burst (custom shaders; no-op without them).</summary>
        public void AddDomeBurst(Vector3 pos, float radius)
        {
            if (!AcheronShaders.FxAvailable) return;
            domes.Add(new AcheronDomeBurst(map, this, pos, radius));
        }
        private static readonly bool testUlt = GenCommandLine.CommandLineArgPassed("acherontestult");
        private static readonly bool testMelt = GenCommandLine.CommandLineArgPassed("acherontestlethal");
        private static readonly bool testDome = GenCommandLine.CommandLineArgPassed("acherontestdome");
        private static readonly bool testMode = testUlt || testDome || GenCommandLine.CommandLineArgPassed("acherontest");
        private float nextTest;
        private int testStep;

        /// <summary>Test runs only (-acherontestult): the test colonist wears the mod's own clothes.</summary>
        private static void DressForTest(Pawn p)
        {
            foreach (string n in new[] { "Acheron_Outfit", "Acheron_Coat", "Acheron_Hair" })
            {
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(n);
                if (d == null || p.apparel == null) continue;
                bool worn = false;
                foreach (Apparel w in p.apparel.WornApparel) if (w.def == d) worn = true;
                if (worn) continue;
                Apparel a = ThingMaker.MakeThing(d, d.MadeFromStuff ? GenStuff.DefaultStuffFor(d) : null) as Apparel;
                if (a != null) p.apparel.Wear(a, false);
            }
            PortraitsCache.SetDirty(p);
        }

        /// <summary>Expanding refraction ring (custom shader; no-op without it).</summary>
        public void AddShock(Vector3 pos, float size, float strength, float seconds)
        {
            if (!AcheronShaders.Available) return;
            AcheronRefractFX f = new AcheronRefractFX();
            f.pos = pos; f.size = size; f.strength = strength; f.duration = seconds;
            refracts.Add(f);
        }

        /// <summary>Heat haze inside the sword-trail arc (custom shader; no-op without it).</summary>
        public void AddHaze(Vector3 pos, float angle, float size, float strength, float seconds)
        {
            if (AcheronShaders.Haze == null) return;
            AcheronRefractFX f = new AcheronRefractFX();
            f.haze = true; f.pos = pos; f.angle = angle; f.size = size; f.strength = strength; f.duration = seconds;
            refracts.Add(f);
        }

        public void PlayCutIn(float customFps)
        {
            cutIn = new AcheronCutIn(customFps);
        }

        /// <summary>Game-time seconds since last frame (0 while paused, faster at higher speed).</summary>
        public static float GameDelta
        {
            get
            {
                if (Find.TickManager == null || Find.TickManager.Paused) return 0f;
                return Mathf.Min(Time.deltaTime, 0.1f) * Find.TickManager.TickRateMultiplier / AcheronTime.Factor;   // our own effects ignore the stopped time
            }
        }

        public void AddBlackHole(Vector3 pos, float size, float seconds)
        {
            AcheronWorldBlackHole bh = new AcheronWorldBlackHole();
            bh.pos = pos;
            bh.size = size;
            bh.duration = seconds;
            blackHoles.Add(bh);
        }

        public override void MapComponentOnGUI()
        {
            if (prep != null && Find.CurrentMap == map) prep.DrawGUI();
            if (Find.CurrentMap == map) AcheronSlashFx.DreamGUI(map);      // the stance's finish, under the cut-in

            if (ultCutIn != null)
            {
                if (ultCutIn.Finished)
                {
                    ultCutIn.Dispose();
                    ultCutIn = null;
                }
                else if (Find.CurrentMap == map)
                {
                    ultCutIn.Draw();
                }
            }
            if (cutIn == null) return;
            if (cutIn.Finished)
            {
                cutIn = null;
                return;
            }
            if (Find.CurrentMap == map) cutIn.Draw();
        }

        public static MapComponent_AcheronFX For(Map map)
        {
            return map == null ? null : map.GetComponent<MapComponent_AcheronFX>();
        }

        public void Schedule(int delayTicks, Action action)
        {
            Step s = new Step();
            s.tick = Find.TickManager.TicksGame + Math.Max(0, delayTicks);
            s.action = action;
            steps.Add(s);
        }

        /// <summary>Darkens the ground (pawns, items and effects stay visible) for a while.</summary>
        public void Darken(int ticks, Color color)
        {
            darkStart = Find.TickManager.TicksGame;
            darkUntil = darkStart + ticks;
            darkColor = color;
        }

        public override void MapComponentTick()
        {
            // skills taken out of the mod are removed from pawns that still have them (old saves)
            if (Find.TickManager.TicksGame % 300 == 7)
            {
                IReadOnlyList<Pawn> ps = map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < ps.Count; i++) { CompGrantAbilities.StripRetired(ps[i]); CompGrantAbilities.GrantMissing(ps[i]); }
            }
            if (steps.Count == 0) return;
            int now = Find.TickManager.TicksGame;
            for (int i = 0; i < steps.Count; i++)
            {
                if (steps[i].tick > now) continue;
                Step s = steps[i];
                steps.RemoveAt(i);
                i--;
                try
                {
                    s.action();
                }
                catch (Exception e)
                {
                    Log.Error("[Acheron] sequence step failed: " + e);
                }
            }
        }

        public override void MapComponentUpdate()
        {
            AcheronScreen.EnsureCamera();
            AcheronFinalMusic.Update();
            AcheronCine.Tick();
            AcheronErase.UpdateAll(map);
            if (AcheronPerf.On) { if (ultCutIn != null && !ultCutIn.Finished && !ultCutIn.PastEnd) AcheronPerf.Frame("cut-in", ultCutIn.Time_); else if (finals.Count > 0) AcheronPerf.Frame("final blast", finals[0].Time_); else if (AcheronSlashFx.Active) AcheronPerf.Frame("technique", 0f); else AcheronPerf.Frame(ultCutIn == null ? null : "fade", 0f); }
            if (Find.CurrentMap != map) return;
            AcheronSlashFx.UpdateAll();
            AcheronTechnique.TestTick(map);
            AcheronFollowUp.TestTick(map);
            AcheronDream.TestTick(map);
            // test mode: launch with -acherontest to cycle the refraction effects at the screen centre
            if (testMode && nextTest == 0f) nextTest = Time.realtimeSinceStartup + 5f;    // let the camera settle on the new map first
            if (testUlt && Time.realtimeSinceStartup > nextTest)
            {
                nextTest = Time.realtimeSinceStartup + (testMelt ? 900f : 60f);       // (a lethal test leaves its crater to look at)
                Pawn who = null;
                foreach (Pawn p in map.mapPawns.FreeColonistsSpawned) if (who == null || (who.gender != Gender.Female && p.gender == Gender.Female)) who = p;
                if (who != null)
                {
                    DressForTest(who);
                    Find.CameraDriver.JumpToCurrentMapLoc(who.Position);
                    if (testMelt) CompAbilityEffect_AcheronUltimate.Run(who, true, true, null, true);
                    else CompAbilityEffect_AcheronUltimate.Run(who, false, true, null, false);
                }
            }
            else if (testDome && Time.realtimeSinceStartup > nextTest)
            {
                nextTest = Time.realtimeSinceStartup + 11f;
                AddDomeBurst(Find.CameraDriver.MapPosition.ToVector3Shifted(), 7f);
            }
            else if (testMode && !testUlt && !testDome && Time.realtimeSinceStartup > nextTest)
            {
                nextTest = Time.realtimeSinceStartup + 6f;
                Vector3 tc = Find.CameraDriver.MapPosition.ToVector3Shifted();
                int k = testStep++ % 4;
                if (k == 3) AddDomeBurst(tc, 7f);
                else if (k == 0) AddBlackHole(tc, 6f, 3.5f);
                else if (k == 1) AddShock(tc, 22f, 0.05f, 1.6f);
                else { for (int i = 0; i < 3; i++) AcheronUtility.SlashAt(map, tc + new Vector3(i * 2.5f - 2.5f, 0f, 0f), 30f + i * 50f, 4f); }
            }
            if (prep != null)
            {
                prep.Update();
                if (prep.Done) { prep.Dispose(); prep = null; }
                else
                {
                    try { prep.Draw(false); }      // queued after the grayscale image effect, so she stays in colour
                    catch (Exception e) { Log.ErrorOnce("[Acheron] prep draw failed: " + e, 0x4ac1); }
                }

            }
            if (ultCutIn != null) ultCutIn.UpdateCapture();
            if (refracts.Count > 0)
            {
                float rdt = testMode ? Mathf.Min(Time.deltaTime, 0.1f) : GameDelta;
                for (int i = refracts.Count - 1; i >= 0; i--)
                {
                    refracts[i].Draw(rdt);
                    if (refracts[i].Finished) refracts.RemoveAt(i);
                }
            }
            if (domes.Count > 0)
            {
                float ddt = testMode ? Mathf.Min(Time.deltaTime, 0.1f) : GameDelta;
                for (int i = domes.Count - 1; i >= 0; i--)
                {
                    domes[i].Draw(ddt);
                    if (domes[i].Finished) { domes[i].Dispose(); domes.RemoveAt(i); }
                }
            }
            if (finals.Count > 0)
            {
                float fdt = testMode ? Mathf.Min(Time.deltaTime, 0.1f) : GameDelta;
                for (int i = finals.Count - 1; i >= 0; i--)
                {
                    finals[i].Draw(fdt);
                    if (finals[i].Finished) { finals[i].Dispose(); finals.RemoveAt(i); }
                }
            }
            if (blackHoles.Count > 0)
            {
                float dt = testMode ? Mathf.Min(Time.deltaTime, 0.1f) : GameDelta;
                for (int i = blackHoles.Count - 1; i >= 0; i--)
                {
                    blackHoles[i].Draw(dt);
                    if (blackHoles[i].Finished) blackHoles.RemoveAt(i);
                }
            }
            int now = Find.TickManager.TicksGame;
            if (now >= darkUntil) return;

            // Fade in over 20 ticks and out over the last 30.
            float a = darkColor.a;
            a *= Mathf.Clamp01((now - darkStart) / 20f);
            a *= Mathf.Clamp01((darkUntil - now) / 30f);
            Color c = new Color(darkColor.r, darkColor.g, darkColor.b, a);

            Vector3 center = Find.Camera.transform.position;
            center.y = AltitudeLayer.Filth.AltitudeFor() + 0.02f;
            Matrix4x4 m = Matrix4x4.TRS(center, Quaternion.identity, new Vector3(400f, 1f, 400f));
            if (darkMat == null)
            {
                darkMat = new Material(ShaderDatabase.Transparent);
                darkMat.mainTexture = BaseContent.WhiteTex;
            }
            darkMat.color = c;
            Graphics.DrawMesh(MeshPool.plane10, m, darkMat, 0);
        }
    }

    /// <summary>The ultimate's final BGM (Sounds/Acheron/FinalBgm, if present): it runs on past the cut-in through the
    /// final blast, pauses with the game and is cleaned up when it ends.</summary>
    [StaticConstructorOnStartup]
    public static class AcheronFinalMusic
    {
        private static GameObject go;
        private static AudioSource src;

        private static int hasBgm = -1;
        /// <summary>True when the final BGM is installed (the user's personal copy).</summary>
        public static bool HasBgm
        {
            get
            {
                if (hasBgm < 0) hasBgm = ContentFinder<AudioClip>.Get("Acheron/FinalBgm", false) != null ? 1 : 0;
                return hasBgm == 1;
            }
        }

        public static void Play(float offset)
        {
            AudioClip clip = ContentFinder<AudioClip>.Get("Acheron/FinalBgm", false);
            if (clip == null) return;
            Stop();
            go = new GameObject("AcheronFinalBgm");
            UnityEngine.Object.DontDestroyOnLoad(go);
            src = go.AddComponent<AudioSource>();
            src.clip = clip; src.spatialBlend = 0f; src.loop = false;
            src.volume = Mathf.Clamp01(Prefs.VolumeGame * 1.1f);
            src.time = Mathf.Clamp(offset, 0f, clip.length - 0.05f);
            src.Play();
            if (Find.MusicManagerPlay != null) Find.MusicManagerPlay.ForceSilenceFor(clip.length + 10f);
        }

        /// <summary>Seconds into the BGM while it is playing (or paused), else -1.</summary>
        public static float Position { get { return src != null && src.clip != null ? src.time : -1f; } }

        public static void Update()
        {
            if (src == null) return;
            bool paused = Find.TickManager == null || Find.TickManager.Paused;
            if (paused && src.isPlaying) src.Pause();
            else if (!paused && !src.isPlaying && src.time > 0f && src.time < src.clip.length - 0.05f) src.UnPause();
            else if (!paused && !src.isPlaying) Stop();
            if (src != null) src.volume = Mathf.Clamp01(Prefs.VolumeGame * 1.1f);
        }

        public static void Stop()
        {
            if (go != null) UnityEngine.Object.Destroy(go);
            go = null; src = null;
        }
    }

    /// <summary>Full-screen grayscale for the technique, done as a camera image effect.</summary>
    [StaticConstructorOnStartup]
    public static class AcheronScreen
    {
        public static int grayUntil = -1;
        private static Material grayMat;
        private static bool shaderMissing;

        public static bool GrayActive
        {
            get { return Current.Game != null && Find.TickManager != null && Find.TickManager.TicksGame < grayUntil; }
        }

        public static Material GrayMaterial
        {
            get
            {
                if (grayMat == null && !shaderMissing)
                {
                    Shader s = ShaderDatabase.LoadShader("Misc/GrayscaleGUI");
                    if (s == null)
                    {
                        shaderMissing = true;
                        Log.Warning("[Acheron] grayscale shader not found; using dark overlay instead.");
                    }
                    else
                    {
                        grayMat = new Material(s);
                    }
                }
                return grayMat;
            }
        }

        public static void Grayscale(int ticks, Map map)
        {
            grayUntil = Find.TickManager.TicksGame + ticks;
            if (GrayMaterial == null)
            {
                MapComponent_AcheronFX fx = MapComponent_AcheronFX.For(map);
                if (fx != null) fx.Darken(ticks, new Color(0.15f, 0.15f, 0.15f, 0.6f));
            }
        }

        // the grey wave: grey flows out from a point in a ring (radius in screen heights)
        private static Vector3 waveCenter;
        private static float waveStart = -1f;
        public static bool WaveActive { get { return waveStart >= 0f; } }
        public static Vector3 WaveCenter { get { return waveCenter; } }
        public static float WaveRadius { get { return waveStart < 0f ? 10f : 2.6f * (1f - Mathf.Exp(-(Time.realtimeSinceStartup - waveStart) / 0.55f)); } }
        public static float WaveAge { get { return waveStart < 0f ? 99f : Time.realtimeSinceStartup - waveStart; } }
        public static void StartWave(Vector3 world) { waveCenter = world; waveStart = Time.realtimeSinceStartup; }

        public static void EnsureCamera()
        {
#if WAYLITH
            AcheronLater.Tick();
            DrawGrayGrab();
            return;
#endif
            Camera cam = Find.Camera;
            if (cam == null) return;
            AcheronGrayscaleCam c = cam.GetComponent<AcheronGrayscaleCam>();
            if (c == null) c = cam.gameObject.AddComponent<AcheronGrayscaleCam>();
            if (!GrayActive) waveStart = -1f;
            bool want = GrayActive && (GrayMaterial != null || AcheronShaders.GrayWave != null);
            if (c.enabled != want) c.enabled = want;
        }

#if WAYLITH
        // RimWorld 1.7: no camera image effects, so the grey is a quad over the camera's view reading the picture so far
        private static Mesh grayQuad;
        private static void DrawGrayGrab()
        {
            Material w = AcheronShaders.GrayGrab;
            Camera cam = Find.Camera;
            if (!GrayActive) { waveStart = -1f; return; }
            if (w == null || cam == null)
            {
                return;
            }
            if (grayQuad == null)
            {
                grayQuad = new Mesh();
                grayQuad.vertices = new Vector3[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
                grayQuad.uv = new Vector2[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
                grayQuad.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
                grayQuad.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            }
            float h = cam.orthographicSize * 2f, wd = h * cam.aspect;
            // the map camera looks straight down: viewport position from the camera's centre and size (x east, y north)
            Vector3 cp = cam.transform.position;
            Vector3 v = WaveActive ? new Vector3(0.5f + (WaveCenter.x - cp.x) / wd, 0.5f + (WaveCenter.z - cp.z) / h, 0f) : new Vector3(0.5f, 0.5f, 0f);
            w.SetVector("_Center", new Vector4(v.x, v.y, 0f, 0f));
            w.SetFloat("_Radius", WaveRadius);
            w.SetFloat("_Aspect", cam.aspect);
            w.SetFloat("_Width", 0.07f);
            w.SetFloat("_Ripple", 0.03f * Mathf.Exp(-WaveAge / 0.9f));
            Vector3 c = cam.transform.position; c.y = Mathf.Min(AltitudeLayer.MetaOverlays.AltitudeFor(), c.y - 1f);   // under the camera; the queue sets the order
            Graphics.DrawMesh(grayQuad, Matrix4x4.TRS(c, Quaternion.identity, new Vector3(wd * 1.02f, 1f, h * 1.02f)), w, 0, null, 0, null, UnityEngine.Rendering.ShadowCastingMode.Off, false, 4400);
        }
#endif
    }

    /// <summary>RimWorld 1.7 has no Object.Destroy(obj, delay): objects queued here are destroyed once their time is up.</summary>
    public static class AcheronLater
    {
        private static readonly List<KeyValuePair<UnityEngine.Object, float>> queue = new List<KeyValuePair<UnityEngine.Object, float>>();
        public static void Destroy(UnityEngine.Object o, float delay)
        {
            if (o != null) queue.Add(new KeyValuePair<UnityEngine.Object, float>(o, Time.realtimeSinceStartup + delay));
        }
        public static void Tick()
        {
            for (int i = queue.Count - 1; i >= 0; i--)
                if (Time.realtimeSinceStartup >= queue[i].Value)
                {
                    if (queue[i].Key != null) UnityEngine.Object.Destroy(queue[i].Key);
                    queue.RemoveAt(i);
                }
        }
    }

    public class AcheronGrayscaleCam : MonoBehaviour
    {
        private void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            Material m = AcheronScreen.GrayMaterial;
            Material w = AcheronShaders.GrayWave;
            if (w != null && AcheronScreen.GrayActive)
            {
                Camera cam = GetComponent<Camera>();
                Vector3 v = AcheronScreen.WaveActive ? cam.WorldToViewportPoint(AcheronScreen.WaveCenter) : new Vector3(0.5f, 0.5f, 0f);
                w.SetVector("_Center", new Vector4(v.x, v.y, 0f, 0f));
                w.SetFloat("_Radius", AcheronScreen.WaveRadius);
                w.SetFloat("_Aspect", cam.aspect);
                w.SetFloat("_Width", 0.07f);
                w.SetFloat("_Ripple", 0.03f * Mathf.Exp(-AcheronScreen.WaveAge / 0.9f));
                Graphics.Blit(src, dst, w);
            }
            else if (m != null && AcheronScreen.GrayActive) Graphics.Blit(src, dst, m);
            else Graphics.Blit(src, dst);

        }
    }
}
