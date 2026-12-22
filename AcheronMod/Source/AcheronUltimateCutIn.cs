// Acheron's Blade and Coat - ultimate cut-in (screen space, cinematic).
//  0.0  grab the blade and spin: ring burst, warped world
//  0.8  energy gathers into her: converging rings, lightning that re-forms every frame, streaks pulled in
//  2.5  blackout; one thin, instant slash across the screen (impact frames)
//  2.7  the world splits along the cut; the edge brightens exponentially and cracks spread
//  3.2  the world shatters like glass; behind it: a ray-traced black hole
//  5.2  the black hole condenses to a point
//  5.9  one black-and-white frame, then the blast: white-hot core, red energy cloud, light streaks,
//       filaments, shockwaves, overexposure that fades out slowly
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    [StaticConstructorOnStartup]
    public static class AcheronUltTex
    {
        public static readonly Texture2D RingBurst = Get("RingBurst");
        public static readonly Texture2D Warp = Get("Warp");
        public static readonly Texture2D Ripple = Get("Ripple");
        public static readonly Texture2D Streaks = Get("Streaks");
        public static readonly Texture2D Shockwave = Get("Shockwave");
        public static readonly Texture2D Glow = Get("Glow");
        public static readonly Texture2D RadialBlur = Get("RadialBlur");
        public static readonly Texture2D ImpactA = Get("ImpactA");
        public static readonly Texture2D ImpactB = Get("ImpactB");
        public static readonly Texture2D ImpactC = Get("ImpactC");
        public static readonly Texture2D ImpactBW = Get("ImpactBW");
        public static readonly Texture2D SpeedRing = Get("SpeedRing");
        public static readonly Texture2D Flare = Get("Flare");
        public static readonly Texture2D OverBloom = Get("OverBloom");
        public static readonly Texture2D SlashLine = Get("SlashLine");
        public static readonly Texture2D SparkStreak = Get("SparkStreak");
        public static readonly Texture2D Converge = Get("Converge");
        public static readonly Texture2D ExplCloud = Get("ExplCloud");
        public static readonly Texture2D ExplStreaks = Get("ExplStreaks");
        public static readonly Texture2D ExplFilaments = Get("ExplFilaments");
        public static readonly Texture2D[] Bolts = { Get("Bolt0"), Get("Bolt1"), Get("Bolt2"), Get("Bolt3") };
        public static readonly Texture2D Vignette = Get("Vignette");
        // her katana (the same textures as the weapon): drawn blade and sheathed
        public static readonly Texture2D Katana = ContentFinder<Texture2D>.Get("Things/Acheron/Katana", false);
        public static readonly Texture2D KatanaSheathed = ContentFinder<Texture2D>.Get("Things/Acheron/KatanaSheathed", false);
        public static readonly Texture2D CutScabbard = ContentFinder<Texture2D>.Get("UI/Acheron/Ult/CutScabbard", false) ?? KatanaSheathed;
        // the pictures (AcheronCine: unpacked while they play); the numbers are tools/pack_cine.py's
        public static readonly AcheronClip IntroClip = new AcheronClip(0, AcheronUltimateCutIn.IntroTexFrames);
        public static readonly AcheronClip SlashClip = new AcheronClip(1, AcheronUltimateCutIn.ClipFrames);      // only 0, 1, 20 and 21
        // the black hole's finale at 60 fps
        public static readonly AcheronClip SingClip = new AcheronClip(5, AcheronUltimateCutIn.SingFrames);
        // the swing, the burst and the crystal (D_000 .. 279 at 120 fps, then every second one = 60 fps), up to the extra scene
        public static readonly AcheronClip StrikeClip = new AcheronClip(2, AcheronUltimateCutIn.StrikeFrames);
        // the extra scene at 60 fps
        public static readonly AcheronClip MidClip60 = new AcheronClip(3, AcheronUltimateCutIn.Mid60Frames);
        public static readonly AcheronClip MidOver = new AcheronClip(4, AcheronUltimateCutIn.OverFrames);
        public static readonly Texture2D[] Hole = new Texture2D[AcheronBlackHole.Frames];
        public static readonly Material ShardMat;
        public static readonly Material RimMat;

        static AcheronUltTex()
        {
            for (int i = 0; i < AcheronBlackHole.Frames; i++)
            {
                Hole[i] = ContentFinder<Texture2D>.Get("Things/Acheron/Fx/BHR/BHR_" + i.ToString("00"), true);
            }
            ShardMat = new Material(ShaderDatabase.Transparent);
            RimMat = new Material(ShaderDatabase.Transparent);
            RimMat.mainTexture = BaseContent.WhiteTex;
            AcheronUltimateCutIn.Prewarm();
        }

        private static Texture2D Get(string n)
        {
            return ContentFinder<Texture2D>.Get("UI/Acheron/Ult/" + n, true);
        }
    }

    public partial class AcheronUltimateCutIn
    {
        // intro (pre-rendered + the caster's own portrait): blade sparks, the pawn spinning in the world, red vortex,
        // ring tunnel, eclipse, edge-on disc, portrait close-up, ink flash, manga frames
        public const int IntroFrames = 102;
        public const float IntroFps = 30f;
        public const int IntroTexFrames = 204;                  // the opening clip's textures, 60 fps
        public const float IntroTexFps = 60f;
        public const float CaptureAt = SlashAt - 0.13f;
        public const float SlashAt = IntroFrames / IntroFps;     // the slash cut (pre-rendered clip) starts
        public const int ClipFrames = 177;                       // SC_00..131 the original clip, SC_132..176 the slash that replaces the red burst (1.0-1.75 s)
        public const float ClipFps = 60f;
        // after the slash: one continuous pre-rendered clip (crystal burst, explosion, aftermath,
        // light bars, the ring / black hole forms, energy converges, sphere, collapse, star, whiteout)
        public const float SlashLen = 2.2f;                      // the slash part's length (fixed: the music is synced to it)
        public const float AfterAt = SlashAt + SlashLen;
        public const int AfterFrames = 310;                      // (30 per second: the length of everything after the slash is counted in these)
        public const int SingFrames = 476;                       // SingClip: the finale, 60 per second, right after the extra scene
        public const float AfterFps = 30f;
        // the extra scene (after the reference with the final BGM) played between AfterClip frames 71 and 72
        public const int MidAt = 72, MidFrames = 183;
        // StrikeClip: frame k is shown from 0.201 + k / 120 s after the cut; k 0 .. 279, then 280, 282 .. 526
        public const int StrikeFrames = 404, StrikeDense = 280;
        public const float StrikeFrom = 0.201f;
        public static int StrikeName(int i) { return i < StrikeDense ? i : StrikeDense + (i - StrikeDense) * 2; }
        public const int Mid60From = 0, Mid60Frames = 366;      // MidClip60: Mid 0 .. 182.5, every half frame
        public const int OverFrom = 77, OverFrames = 90;       // MidOver (with alpha, every half frame): what is in front of her (flying glass, light, the close-up opening)
        public const float AfterEnd = AfterAt + (AfterFrames + MidFrames) / AfterFps;
        // the final BGM starts here (cut-in seconds); measured against the reference's audio
        public const float MusicAt = 0.93f;
        public const float WhiteAt = AfterAt;                       // the cut cracks into crystal
        public const float SplitAt = AfterAt + 10f / AfterFps;      // crystal burst
        public const float ShatterAt = AfterAt + 58f / AfterFps;    // the big burst
        public const float CondenseAt = AfterAt + (80f + MidFrames) / AfterFps;  // the ring (black hole) forms
        public const float ConvergeAt = AfterAt + (163f + MidFrames) / AfterFps;  // energy pours into it
        public const float ExplodeAt = AfterAt + (226f + MidFrames) / AfterFps;   // the condensed core lights up (15.83 s after the cut)
        public const float Length = AfterEnd + 1.4f;
        private const float SlashAngle = -24f;   // degrees, screen space

        private struct Shard
        {
            public Vector2[] pts;
            public Vector2 center;
            public Vector2 vel;
            public float spin;
            public float depth;
            public float side;      // which side of the cut (+1 / -1)
        }

        private struct Particle
        {
            public float angle, speed, size, delay, life;
        }

        private readonly Pawn caster;
        private float elapsed;
        private float lastFrame = -1f;
        private readonly float createdRealtime = Time.realtimeSinceStartup;
        private RenderTexture captured;
        private bool captureRequested;
        private List<Shard> shards;
        private readonly List<Particle> inward = new List<Particle>();
        private readonly List<Particle> embers = new List<Particle>();
        private readonly List<Particle> splatter = new List<Particle>();

        public AcheronUltimateCutIn(Pawn caster)
        {
            this.caster = caster;
            for (int i = 0; i < 90; i++)
            {
                Particle p = new Particle();
                p.angle = Rand.Range(0f, 360f); p.speed = Rand.Range(0.7f, 1.3f);
                p.size = Rand.Range(0.05f, 0.16f); p.delay = Rand.Range(0f, 0.6f); p.life = Rand.Range(0.4f, 0.7f);
                inward.Add(p);
            }
            for (int i = 0; i < 80; i++)
            {
                Particle p = new Particle();
                p.angle = Rand.Range(0f, 1f);          // where along the swing it is thrown off (0..1)
                p.speed = Rand.Range(0.15f, 0.55f);
                p.size = Rand.Range(0.05f, 0.16f);
                p.delay = Rand.Range(-25f, 25f);       // spread angle off the radial direction
                p.life = Rand.Range(0f, 360f);         // sprite rotation
                splatter.Add(p);
            }
            for (int i = 0; i < 140; i++)
            {
                Particle p = new Particle();
                p.angle = Rand.Range(0f, 360f); p.speed = Rand.Range(0.5f, 1.6f);
                p.size = Rand.Range(0.04f, 0.14f); p.delay = Rand.Range(0f, 0.35f); p.life = Rand.Range(0.8f, 1.8f);
                embers.Add(p);
            }
        }

        public float Time_ { get { return elapsed; } }
        public bool PastEnd { get { return elapsed >= AfterEnd; } }
        public bool Finished
        {
            get { return elapsed > Length || Time.realtimeSinceStartup - createdRealtime > 60f; }
        }

        public void Dispose()
        {
            if (captured != null)
            {
                captured.Release();
                Object.Destroy(captured);
                captured = null;
            }
        }

        // ------------------------------------------------------------ capture (called from Update)

        public void UpdateCapture()
        {
            if (captured != null || !captureRequested) return;
            Camera cam = Find.Camera;
            if (cam == null) return;
            RenderTexture rt = new RenderTexture(Screen.width, Screen.height, 24);
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;
            captured = rt;
            BuildShards();
        }

        private void BuildShards()
        {
            shards = new List<Shard>();
            float W = Screen.width, H = Screen.height;
            Vector2 c = new Vector2(W * 0.5f, H * 0.5f);
            float diag = Mathf.Sqrt(W * W + H * H);
            float la = SlashAngle * Mathf.Deg2Rad;
            Vector2 lineDir = new Vector2(Mathf.Cos(la), Mathf.Sin(la));
            Vector2 normal = new Vector2(-lineDir.y, lineDir.x);
            float[] radii = { 0f, 0.05f, 0.12f, 0.22f, 0.35f, 0.52f, 0.8f };
            int sectors = 18;
            Vector2[,] p = new Vector2[radii.Length, sectors];
            for (int i = 0; i < radii.Length; i++)
            {
                for (int j = 0; j < sectors; j++)
                {
                    float a = (j + (i == 0 ? 0f : Rand.Range(-0.35f, 0.35f))) / sectors * Mathf.PI * 2f + la;
                    float r = radii[i] * diag * (i == 0 ? 0f : Rand.Range(0.88f, 1.12f));
                    p[i, j] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                }
            }
            for (int i = 0; i < radii.Length - 1; i++)
            {
                for (int j = 0; j < sectors; j++)
                {
                    int jn = (j + 1) % sectors;
                    Shard s = new Shard();
                    s.pts = i == 0 ? new[] { p[0, j], p[1, j], p[1, jn] } : new[] { p[i, j], p[i + 1, j], p[i + 1, jn], p[i, jn] };
                    Vector2 cen = Vector2.zero;
                    foreach (Vector2 v in s.pts) cen += v;
                    s.center = cen / s.pts.Length;
                    s.side = Vector2.Dot(s.center - c, normal) >= 0f ? 1f : -1f;
                    Vector2 dir = (s.center - c).normalized;
                    if (dir == Vector2.zero) dir = normal;
                    s.vel = dir * Rand.Range(600f, 1400f) * (1f + i * 0.25f) + normal * s.side * Rand.Range(150f, 400f);
                    s.spin = Rand.Range(-280f, 280f);
                    s.depth = Rand.Range(0.4f, 1.4f);
                    shards.Add(s);
                }
            }
        }

        // ------------------------------------------------------------ helpers

        private static float Fade(float t, float a, float b, float fi, float fo)
        {
            if (t < a || t > b) return 0f;
            float v = 1f;
            if (fi > 0f) v = Mathf.Min(v, (t - a) / fi);
            if (fo > 0f) v = Mathf.Min(v, (b - t) / fo);
            return Ease(v);
        }

        /// <summary>Smootherstep: zero slope at both ends, like an auto-bezier key.</summary>
        private static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * x * (x * (x * 6f - 15f) + 10f); }
        private static float EaseOut(float x) { x = Mathf.Clamp01(x); float k = 1f - x; return 1f - k * k * k * k; }

        private static float Phase(float t, float a, float b)
        {
            return Mathf.Clamp01((t - a) / Mathf.Max(0.0001f, b - a));
        }

        private static float ExpRamp(float u, float k)
        {
            return (Mathf.Exp(k * Mathf.Clamp01(u)) - 1f) / (Mathf.Exp(k) - 1f);
        }

        private static Rect Around(Vector2 c, float size)
        {
            return new Rect(c.x - size / 2f, c.y - size / 2f, size, size);
        }

        private static Rect Box(Vector2 c, float w, float h)
        {
            return new Rect(c.x - w / 2f, c.y - h / 2f, w, h);
        }

        private const float FadeInTime = 0.4f;
        // test runs (-acherontestshots): the cut-in's own frames at a few moments
        private static readonly bool CutShots = GenCommandLine.CommandLineArgPassed("acherontestshots");
        // (seconds after the cut, e.g. -acheronshots=6.0,6.4; SlashAt is added)
        private static readonly float[] CutShotTimes = ShotTimes();
        private static float[] ShotTimes()
        {
            string v;
            List<float> l = new List<float>();
            if (GenCommandLine.TryGetCommandLineArg("acheronshots", out v))
                foreach (string p in v.Split(',')) { float f; if (float.TryParse(p, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f)) l.Add(SlashAt + f); }
            return l.Count > 0 ? l.ToArray() : new[] { SlashAt + 0.9f, SlashAt + 2.6f, SlashAt + 3.8f, SlashAt + 4.5f, SlashAt + 5.3f, SlashAt + 5.85f, SlashAt + 6.1f, SlashAt + 6.4f, SlashAt + 6.94f, SlashAt + 7.3f, SlashAt + 9.5f, SlashAt + 10.6f };
        }
        private float lastShotT = -1f;
        private bool musicStarted, hitLogged;
        private static float fadeA = 1f, zoomMul = 1f;

        private static Rect Cover(Texture tex, float scale, Vector2 center)
        {
            scale *= zoomMul;
            float sw = UI.screenWidth, sh = UI.screenHeight;
            float aspect = tex != null ? (float)tex.width / tex.height : 1920f / 816f;
            float w = sw, h = sw / aspect;
            if (h < sh) { h = sh; w = sh * aspect; }
            w *= scale; h *= scale;
            return new Rect(center.x - w / 2f, center.y - h / 2f, w, h);
        }

        private static void Alpha(Rect r, Texture t, float a)
        {
            a *= fadeA;
            if (a <= 0.001f || t == null) return;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
            GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
        }

        private static void AlphaTint(Rect r, Texture t, Color tint, float a)
        {
            if (a <= 0.001f || t == null) return;
            GUI.color = new Color(tint.r, tint.g, tint.b, Mathf.Clamp01(a));
            GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
        }

        private static void AddTint(Rect r, Texture t, Color tint, float a)
        {
            a *= fadeA;
            if (a <= 0.001f || t == null) return;
            Material m = AcheronCutInTex.Additive;
            if (m == null) { Alpha(r, t, a); return; }
            Color c = new Color(tint.r * a, tint.g * a, tint.b * a, a);
            m.color = c;
            Graphics.DrawTexture(r, t, new Rect(0f, 0f, 1f, 1f), 0, 0, 0, 0, c, m);
        }

        private static void Add(Rect r, Texture t, float a)
        {
            AddTint(r, t, Color.white, a);
        }

        private static void Rotated(Rect r, float angle, System.Action draw)
        {
            Matrix4x4 saved = GUI.matrix;
            Vector2 pv = r.center;
            GUI.matrix = saved * Matrix4x4.TRS(new Vector3(pv.x, pv.y, 0f), Quaternion.Euler(0f, 0f, angle), Vector3.one)
                * Matrix4x4.TRS(new Vector3(-pv.x, -pv.y, 0f), Quaternion.identity, Vector3.one);
            draw();
            GUI.matrix = saved;
        }

        private static void Fill(Color c)
        {
            c.a *= fadeA;
            if (c.a <= 0.001f) return;
            GUI.color = c;
            GUI.DrawTexture(new Rect(0f, 0f, UI.screenWidth, UI.screenHeight), BaseContent.WhiteTex);
            GUI.color = Color.white;
        }

        private static void HoleFrame(Rect r, float seconds, float alpha)
        {
            Texture2D[] frames = AcheronUltTex.Hole;
            float f = Mathf.Repeat(seconds * AcheronBlackHole.Fps, frames.Length);
            int a = (int)f, b = (a + 1) % frames.Length;
            Alpha(r, frames[a], alpha);
            Alpha(r, frames[b], alpha * (f - a));
        }

        private static float R(float lo, float hi)
        {
            return UnityEngine.Random.Range(lo, hi);
        }

        private static float Hit(float t, float at, float amp, float len) { return t < at || t > at + len ? 0f : amp * (1f - Phase(t, at, at + len)); }

        private static float ShakeAmp(float t)
        {
            float amp = 0f;
            amp = Mathf.Max(amp, 9f * Fade(t, 0.1f, 1.1f, 0.1f, 0.5f));
            if (t > 0.8f && t < SlashAt) amp = Mathf.Max(amp, 4f + 10f * Phase(t, 1.2f, SlashAt));
            if (t >= SlashAt + 0.1f) amp = Mathf.Max(amp, 38f * (1f - Phase(t, SlashAt + 0.1f, SlashAt + 0.4f)));
            amp = Mathf.Max(amp, Hit(t, SlashAt + 1.961f, 13f, 0.40f));                              // the burst of the cut
            amp = Mathf.Max(amp, Hit(t, ShatterAt, 20f, 0.5f));                                      // the crystal breaks
            float s = t - SlashAt;
            for (int i = 0; i < SingHit.GetLength(0); i++) amp = Mathf.Max(amp, Hit(s, SingHit[i, 0], SingHit[i, 1], SingHit[i, 2]));
            amp = Mathf.Max(amp, 2f * S5(s, 14.9f, 15.4f) * (1f - Phase(s, 15.50f, 15.60f)));         // it all falls into one point
            amp = Mathf.Max(amp, 1.2f * S5(s, 17.0f, 18.2f) * (1f - Phase(s, 18.25f, 18.35f)));         // the pressure
            amp = Mathf.Max(amp, Hit(t, AfterAt + (MidAt + 30.6f) / AfterFps, 5f, 0.10f));           // the glass in the BGM: cracks of light
            amp = Mathf.Max(amp, Hit(t, AfterAt + (MidAt + 33.5f) / AfterFps, 34f, 0.50f));          // the bang
            amp = Mathf.Max(amp, Hit(t, AfterAt + (MidAt + ClickF) / AfterFps, 8f, 0.28f));          // the click
            return amp;
        }

        // when (seconds after the cut), how far (pixels), how long
        private static readonly float[,] SingHit = { { 10.93f, 3f, 0.20f }, { 11.44f, 6f, 0.30f }, { 12.03f, 5f, 0.25f }, { 13.05f, 4f, 0.25f }, { 15.83f, 16f, 0.50f },
            { 16.50f, 2.5f, 0.18f }, { 16.99f, 3f, 0.18f }, { 17.30f, 3.5f, 0.18f }, { 17.51f, 3f, 0.16f }, { 17.92f, 4f, 0.18f }, { 18.19f, 4f, 0.15f } };      // (the clip itself shakes, too)
        private static bool SoftShake(float t) { return t > SlashAt + 0.45f; }
        private Vector2 Shake(float t)
        {
            float amp = ShakeAmp(t);
            if (SoftShake(t)) return new Vector2(Mathf.Sin(t * 74f), Mathf.Cos(t * 63f + 1f)) * amp;
            return new Vector2(R(-amp, amp), R(-amp, amp));
        }

        // ------------------------------------------------------------ draw (OnGUI)

        public void Draw()
        {
            float now = Time.realtimeSinceStartup;
            if (lastFrame >= 0f)
            {
                float dt = Mathf.Min(now - lastFrame, 0.1f);
                bool musicOn = musicStarted && AcheronFinalMusic.Position > 0.05f && elapsed < AfterEnd;
                if (musicOn) { if (!Find.TickManager.Paused) elapsed += Mathf.Min(now - lastFrame, 0.5f); }   // real time, like the music
                else if (elapsed >= ExplodeAt + 0.3f) elapsed += dt;   // the fade-out always finishes, paused or not
                else if (!Find.TickManager.Paused) elapsed += dt * Mathf.Max(1f, Find.TickManager.TickRateMultiplier);
            }
            lastFrame = now;
            if (Event.current.type != EventType.Repaint) return;

            if (!musicStarted && elapsed >= MusicAt) { musicStarted = true; AcheronFinalMusic.Play(elapsed - MusicAt); }
            // once the BGM runs, the cut-in follows the music's own clock, so every beat lands exactly
            float mpos = musicStarted ? AcheronFinalMusic.Position : -1f;
            if (mpos > 0.05f && elapsed < AfterEnd)
            {
                // the audio position updates in coarse steps: nudge toward it gently instead of snapping (no jitter)
                float diff = MusicAt + mpos - elapsed;
                if (Mathf.Abs(diff) > 0.3f) elapsed += diff;
                else elapsed += diff * 0.03f;
                if (CutShots && !hitLogged && elapsed >= AfterAt + (MidAt + 30.6f) / AfterFps)
                { hitLogged = true; Log.Message("[Acheron] glass hit: cut-in " + elapsed.ToString("0.000") + " music " + AcheronFinalMusic.Position.ToString("0.000") + " (expected 8.09)"); }
            }
            float t = elapsed;
            if (CutShots)
                for (int i = 0; i < CutShotTimes.Length; i++)
                    if (lastShotT < CutShotTimes[i] && t >= CutShotTimes[i])
                    {
                        string dir = System.IO.Path.Combine(GenFilePaths.SaveDataFolderPath, "AcheronShots");
                        System.IO.Directory.CreateDirectory(dir);
                        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "cut_" + i.ToString("00") + ".png"));
                    }
            lastShotT = t;
            // it takes over from the prep stance: fades in and pushes in from a little closer
            float fin = AcheronFinalBlast.Ease(t / FadeInTime);
            fadeA = fin;
            zoomMul = 1f + 0.22f * (1f - fin);
            float sw = UI.screenWidth, sh = UI.screenHeight;
            if (SoftShake(t)) zoomMul *= 1f + 2.1f * ShakeAmp(t) / sh;
            Vector2 shake = Shake(t);
            Vector2 screenC = new Vector2(sw * 0.5f, sh * 0.5f) + shake;
            Vector2 pawnC = screenC;
            if (caster != null && caster.Spawned && caster.Map == Find.CurrentMap) pawnC = caster.DrawPos.MapToUIPosition() + shake;
            if (t > 0.5f && t < SlashAt + 8f) Portrait(Rot4.West);                  // made early and kept, so that nothing has to wait when she appears
            if (t >= AfterEnd) { DrawFadeOut(t, screenC); return; }
            if (t >= AfterAt) { DrawAfter(t, screenC); return; }
            if (t >= SlashAt) { DrawSwing(t, screenC); return; }
            DrawIntro(t, screenC);
        }

        // ---- intro: segment boundaries in clip frames (overlay segments are RGBA drawn over the world / portrait)
        private static int IntroSeg(int f)
        {
            if (f < 9) return 0;     // A blade sparks
            if (f < 19) return 1;    // B overlay over the world (the pawn spins in the map)
            if (f < 32) return 2;    // C red vortex
            if (f < 40) return 3;    // D ring tunnel
            if (f < 49) return 4;    // E eclipse
            if (f < 65) return 5;    // F edge-on disc
            if (f < 88) return 6;    // G overlay over the portrait close-up
            if (f < 92) return 7;    // H ink flash
            return 8;                // I overlay over the grey portrait (manga frames)
        }

        private Texture Portrait(Rot4 rot, float zoom, float up)
        {
            if (caster == null) return null;
            return PortraitsCache.Get(caster, new Vector2(512f, 512f), rot, new Vector3(0f, 0f, up), zoom, true, true, true, true, null, null, false, null);
        }

        private static void DrawGray(Rect r, Texture tex, float a)
        {
            a *= fadeA;
            if (tex == null || a <= 0.001f) return;
            GUI.color = new Color(1f, 1f, 1f, a);
            GenUI.DrawTextureWithMaterial(r, tex, TexUI.GrayscaleGUI);
            GUI.color = Color.white;
        }

        /// <summary>The spin shot without her: a white smear whirling round the centre (after the reference's
        /// spinning hair), her red blade carving an arc through it, dust specks flung outward, a soft core glow.</summary>
        private void DrawSpinStaging(Vector2 c, float size, float f, float alpha)
        {
            float th = f * 34f;
            Color red = new Color(1f, 0.12f, 0.2f);
            // the white smear: a few copies of the speed ring turned through the spin, fading behind
            for (int k = 0; k < 4; k++)
            {
                Rect sr = Around(c, size * (1.05f + 0.1f * k));
                float a = (0.34f - 0.07f * k) * alpha;
                Rotated(sr, -th * 0.9f + k * 14f, delegate { AlphaTint(sr, AcheronUltTex.SpeedRing, new Color(0.92f, 0.92f, 0.96f), a * 1.6f * fadeA); });
            }
            // the red blade's arc: a long red streak curving round, the blade itself at its head
            for (int k = 0; k < 22; k++)
            {
                float ang = -th * 1.25f - k * 2.5f;
                Rect ar = Box(c, size * 1.5f, size * 0.9f);
                float a = 0.32f * Mathf.Pow(1f - k / 22f, 1.5f) * alpha;
                Rotated(ar, ang, delegate { AlphaTint(Box(c + new Vector2(size * 0.42f, 0f), size * 0.62f, size * 0.06f), AcheronUltTex.SlashLine, red, a * 1.6f * fadeA); });
            }
            float head = (-th * 1.25f) * Mathf.Deg2Rad;
            Vector2 tipDir = new Vector2(Mathf.Cos(head), Mathf.Sin(head));
            // dust specks flung outward
            System.Random rr = new System.Random(77);
            for (int i = 0; i < 40; i++)
            {
                float a0 = (float)rr.NextDouble() * 360f, sp = 0.35f + (float)rr.NextDouble() * 0.6f;
                float d = size * (0.2f + Mathf.Repeat(sp * (f - 9f) * 0.08f + (float)rr.NextDouble(), 1f) * 0.8f);
                float r0 = (a0 - th * 0.6f) * Mathf.Deg2Rad;
                Vector2 q = c + new Vector2(Mathf.Cos(r0), Mathf.Sin(r0) * 0.75f) * d;
                Add(Around(q, size * 0.012f), AcheronUltTex.Glow, 0.8f * alpha);
            }
            AddTint(Around(c, size * 0.5f), AcheronUltTex.Glow, new Color(1f, 0.85f, 0.88f), 0.35f * alpha);
        }

        /// <summary>Her katana drawn by its grip: angle in screen degrees (0 = right, 90 = down) from pommel to tip,
        /// length = pommel-to-tip in pixels. gray = drawn in the grey of the portrait shots with a little colour.</summary>
        private static void DrawSword(Texture tex, Vector2 grip, float angle, float length, float alpha, bool gray)
        {
            if (tex == null || alpha <= 0.001f) return;
            float q = length / 1.18f;                          // the texture's side for that sword length
            Rect r = new Rect(grip.x - 0.17f * q, grip.y - 0.83f * q, q, q);   // the grip sits at uv (0.17, 0.17)
            Matrix4x4 saved = GUI.matrix;
            // rotate in GUI space (GUIUtility.RotateAroundPivot misplaces the pivot when the UI is scaled)
            GUI.matrix = saved * Matrix4x4.TRS(new Vector3(grip.x, grip.y, 0f), Quaternion.Euler(0f, 0f, angle + 45f), Vector3.one)
                * Matrix4x4.TRS(new Vector3(-grip.x, -grip.y, 0f), Quaternion.identity, Vector3.one);
            if (gray) { DrawGray(r, tex, alpha); Alpha(r, tex, 0.35f * alpha); }
            else Alpha(r, tex, alpha);
            GUI.matrix = saved;
        }

        /// <summary>Her sprite turning on the spot (facing cycles through the four sides, squashed mid-turn),
        /// motion-blur ghosts trailing the turn, a soft rim glow and her blade orbiting her as a red ring.</summary>
        private void DrawSpinningPawn(Vector2 c, float size, float f, float alpha)
        {
            float th = f * 34f;                                  // degrees turned (clip frames at 30 fps)
            int q = Mathf.FloorToInt(th / 90f) & 3;
            Rot4 facing = q == 0 ? Rot4.South : q == 1 ? Rot4.East : q == 2 ? Rot4.North : Rot4.West;
            float ph = (th % 90f) / 90f;
            float sx = 0.5f + 0.5f * Mathf.Abs(Mathf.Cos(ph * Mathf.PI));
            Texture me = Portrait(facing, 1.0f, 0f);
            if (me == null) return;
            Color red = new Color(1f, 0.12f, 0.2f);
            float orbit = th * Mathf.Deg2Rad;
            // the back half of the blade's orbit, behind her
            Rect ring = Box(c + new Vector2(0f, size * 0.06f), size * 1.75f, size * 0.42f);
            AddTint(ring, AcheronUltTex.SpeedRing, red, 0.9f * alpha);
            AddTint(ring, AcheronUltTex.SpeedRing, Color.white, 0.25f * alpha);
            // glow behind her
            AddTint(Around(c, size * 1.1f), AcheronUltTex.Glow, new Color(0.75f, 0.7f, 0.9f), 0.22f * alpha);
            // the blade on the far side of its orbit passes behind her
            float frontS = Mathf.Sin(orbit);
            if (frontS <= 0f) OrbitBlade(c, size, orbit, 0.7f * alpha);
            // motion-blur ghosts trailing the turn
            for (int k = 8; k >= 1; k--)
            {
                float off = k * size * 0.012f * (1.3f - sx);
                float ga = 0.07f * alpha * (1f - k / 9f);
                DrawGray(Box(c + new Vector2(off, 0f), size * sx, size), me, ga);
                DrawGray(Box(c - new Vector2(off * 0.6f, 0f), size * sx, size), me, ga * 0.6f);
            }
            Rect mr = Box(c, size * sx, size);
            DrawGray(mr, me, alpha);
            Alpha(mr, me, 0.28f * alpha);
            // the near side of the orbit: the blade sweeps in front of her
            if (frontS > 0f) OrbitBlade(c, size, orbit, alpha);
        }

        /// <summary>Her drawn katana at a point on its orbit, held out from her, foreshortened when it points at or
        /// away from the camera, with a red smear trailing it.</summary>
        private void OrbitBlade(Vector2 c, float size, float orbit, float alpha)
        {
            float cx = Mathf.Cos(orbit), sy = Mathf.Sin(orbit);
            Vector2 grip = c + new Vector2(cx * size * 0.16f, size * 0.1f + sy * size * 0.04f);
            float ang = cx >= 0f ? -6f + 10f * sy : 186f - 10f * sy;
            float len = size * 1.0f * (0.4f + 0.6f * Mathf.Abs(cx));
            Rect smear = Box(grip + new Vector2(cx * len * 0.5f, 0f), len * 1.1f, size * 0.07f);
            Rotated(smear, ang, delegate { AddTint(smear, AcheronUltTex.SlashLine, new Color(1f, 0.12f, 0.2f), 1.1f * alpha); });
            DrawSword(AcheronUltTex.Katana, grip, ang, len, alpha, false);
        }

        /// <summary>Close on her (side view): a slow push-in, a red rim on the lit side, a faint chromatic split and
        /// glitch frames that slice and shift her.</summary>
        private void DrawCloseUp(float f, float k, float sw, float sh)
        {
            Fill(new Color(0.03f, 0.03f, 0.035f, 1f));
            Texture face = Portrait(Rot4.East, 1.6f, 0.3f);
            if (face == null) return;
            float size = sh * (1.3f + 0.2f * k);
            Vector2 pc = new Vector2(sw * (0.62f - 0.05f * k), sh * 0.52f);
            Rect fr = Around(pc, size);
            AddTint(Around(pc + new Vector2(-size * 0.06f, 0f), size * 0.95f), AcheronUltTex.Glow, new Color(0.95f, 0.1f, 0.18f), 0.4f);
            // red rim (a red copy just behind, offset toward the light) and a cool split on the other side
            AlphaTint(new Rect(fr.x - size * 0.014f, fr.y - size * 0.004f, fr.width, fr.height), face, new Color(1f, 0.1f, 0.2f), 0.95f);
            AlphaTint(new Rect(fr.x + size * 0.008f, fr.y, fr.width, fr.height), face, new Color(0.55f, 0.8f, 1f), 0.35f);
            int fi = (int)f;
            bool glitch = fi == 70 || fi == 71 || fi == 79 || fi == 80 || fi == 85;
            Vector2 hilt = new Vector2(pc.x + size * 0.2f, pc.y + size * 0.22f);
            if (!glitch)
            {
                DrawGray(fr, face, 1f);
                Alpha(fr, face, 0.25f);
                DrawSword(AcheronUltTex.KatanaSheathed, hilt, 163f, size * 0.95f, 1f, true);
                return;
            }
            // glitch: the picture cut into bands that jump sideways, one band in a while flipped to red
            System.Random rr = new System.Random(fi * 31);
            float y = 0f;
            while (y < sh)
            {
                float h = sh * (0.03f + 0.09f * (float)rr.NextDouble());
                float dx = ((float)rr.NextDouble() - 0.5f) * sh * 0.12f;
                Rect band = new Rect(0f, y, sw, h);
                GUI.BeginGroup(band);
                Rect inner = new Rect(fr.x + dx, fr.y - y, fr.width, fr.height);
                if (rr.NextDouble() < 0.18) AlphaTint(inner, face, new Color(1f, 0.1f, 0.2f), 1f);
                else { DrawGray(inner, face, 1f); Alpha(inner, face, 0.2f); }
                GUI.EndGroup();
                y += h;
            }
            DrawSword(AcheronUltTex.KatanaSheathed, hilt + new Vector2(sh * 0.02f, 0f), 163f, size * 0.95f, 1f, true);
        }

        /// <summary>Manga frames: first one big grey panel of her, then the page splits into two bordered panels,
        /// her face on the left and an extreme close-up of her eyes on the right.</summary>
        private void DrawMangaPanels(float f, float k, float sw, float sh)
        {
            Texture face = Portrait(Rot4.South, 1.9f, 0.35f);
            Fill(new Color(0.96f, 0.96f, 0.97f, 1f));
            if (face == null) return;
            if (f < 96f)
            {
                Vector2 pc = new Vector2(sw * (0.55f - 0.05f * k), sh * 0.55f);
                float size = sh * (1.6f + 0.25f * k);
                Rect fr = Around(pc, size);
                DrawGray(fr, face, 1f);
                DrawGray(fr, face, 0.6f);
                DrawSword(AcheronUltTex.KatanaSheathed, pc + new Vector2(size * 0.16f, size * 0.1f), 165f, size * 0.8f, 1f, true);
                return;
            }
            float g = sh * 0.025f;                               // gutter
            float split = sw * 0.46f;
            Rect left = new Rect(g, g, split - g * 1.5f, sh - g * 2f);
            Rect right = new Rect(split + g * 0.5f, g, sw - split - g * 1.5f, sh - g * 2f);
            Panel(left, face, new Vector2(left.width * 0.5f, left.height * 0.58f), sh * 1.5f, true);
            float e = Phase(f, 96f, 102f);
            float zs = sh * (3.4f + 0.4f * e);
            Panel(right, face, new Vector2(right.width * 0.5f, right.height * 0.5f - 0.18f * zs), zs);
        }

        private void Panel(Rect area, Texture face, Vector2 centreInPanel, float size, bool blade = false)
        {
            GUI.color = new Color(0.08f, 0.08f, 0.09f, fadeA);
            GUI.DrawTexture(new Rect(area.x - 3f, area.y - 3f, area.width + 6f, area.height + 6f), BaseContent.WhiteTex);
            GUI.color = new Color(0.9f, 0.9f, 0.92f, fadeA);
            GUI.DrawTexture(area, BaseContent.WhiteTex);
            GUI.color = Color.white;
            GUI.BeginGroup(area);
            Rect fr = Around(centreInPanel, size);
            DrawGray(fr, face, 1f);
            DrawGray(fr, face, 0.6f);
            // the drawn blade held level across the panel in front of her, its red edge kept in colour
            GUI.EndGroup();
            if (blade) DrawSword(AcheronUltTex.Katana, new Vector2(area.x + area.width * 0.12f, area.y + area.height * 0.86f), -8f, area.width * 0.95f, 1f, false);
        }

        private void DrawIntro(float t, Vector2 c)
        {
            float sw = UI.screenWidth, sh = UI.screenHeight;
            AcheronClip clip = AcheronUltTex.IntroClip;
            float f = Mathf.Clamp(t * IntroFps, 0f, IntroFrames - 1);
            int seg = IntroSeg((int)f);
            // the textures run at 60 fps (twice the frames of the 30 fps staging logic): smoother motion
            float ft = Mathf.Clamp(t * IntroTexFps, 0f, IntroTexFrames - 1);
            int a = (int)ft, b = Mathf.Min(a + 1, IntroTexFrames - 1);
            float blend = 0f;                                  // 60 fps frames: no cross-fade (it halves fast streaks)
            Rect r = Cover(clip[a], 1.02f, c);

            if (seg == 1)
            {
                // the pawn (her own RimWorld sprite) spins on the spot: front, side, back, side, squashed through each
                // turn, smeared by motion blur, her blade orbiting her as a red ring
                Fill(new Color(0.02f, 0.02f, 0.025f, 0.9f));
                float spin = Phase(f, 9f, 19f);
                AddTint(Cover(AcheronUltTex.RadialBlur, 1.1f, c), AcheronUltTex.RadialBlur, new Color(0.7f, 0.7f, 0.75f), 0.18f);
                DrawSpinStaging(c, sh * (1.08f - 0.3f * spin), f, 1f);
                Alpha(r, clip[a], 1f);
                if (blend > 0f) Alpha(r, clip[b], blend);
                return;
            }
            if (seg == 6 || seg == 8)
            {
                float k = seg == 6 ? Phase(f, 65f, 88f) : Phase(f, 92f, 102f);
                if (seg == 8) DrawMangaPanels(f, k, sw, sh);      // seg 6 (her first close-up) is now the black hole itself
                Alpha(r, clip[a], 1f);
                if (blend > 0f) Alpha(r, clip[b], blend);
                return;
            }
            Fill(new Color(0f, 0f, 0f, 1f));
            Alpha(r, clip[a], 1f);
            if (blend > 0f) Alpha(r, clip[b], blend);
            if (seg == 2)
            {
                // the pawn, small, at the eye of the vortex, swallowed as it zooms in
                float fa = 1f - Phase(f, 19f, 26f);
                if (fa > 0f) DrawSpinStaging(c, sh * (0.78f - 0.62f * (1f - fa)), f, fa);
            }
        }

        // ---- 0.0 - 2.58: spin, ring burst, energy gathering
        private void DrawGather(float t, Vector2 pawnC, Vector2 screenC)
        {
            float sw = UI.screenWidth, sh = UI.screenHeight;
            Fill(new Color(0.04f, 0f, 0.01f, 0.4f * Fade(t, 0f, SlashAt, 0.2f, 0f)));

            // ring burst, rotating and breathing
            float ringU = Phase(t, 0.15f, 1.05f);
            float ringA = Fade(t, 0.15f, 1.05f, 0.04f, 0.4f);
            Rect rr = Around(pawnC, sh * (0.25f + 1.7f * Mathf.Pow(ringU, 0.55f)));
            Rotated(rr, t * 70f, delegate { Add(rr, AcheronUltTex.RingBurst, ringA); });
            Rect wr = Cover(AcheronUltTex.Warp, 1.08f + 0.06f * Mathf.Sin(t * 11f), screenC);
            Rotated(wr, Mathf.Sin(t * 3f) * 4f, delegate { Alpha(wr, AcheronUltTex.Warp, 0.42f * Fade(t, 0.3f, 1.15f, 0.12f, 0.35f)); });

            // energy gathers: converging rings (ease-in, faster as they close)
            float gatherA = Fade(t, 0.8f, SlashAt - 0.05f, 0.25f, 0.1f);
            for (int k = 0; k < 4; k++)
            {
                if (t < 0.8f + k * 0.18f) continue;
                float u = Mathf.Repeat((t - 0.8f - k * 0.18f) / 0.72f, 1f);
                float e = u * u * u;
                Rect cr = Around(pawnC, sh * (2.3f - 2.15f * e));
                float a = gatherA * Mathf.Sin(u * Mathf.PI);
                float rot = -t * 90f + k * 40f;
                Rotated(cr, rot, delegate { Add(cr, AcheronUltTex.Converge, a); });
            }

            // streak particles pulled into her, pointing at the centre
            Matrix4x4 saved = GUI.matrix;
            foreach (Particle p in inward)
            {
                float lt = t - 0.8f - p.delay;
                if (lt < 0f) continue;
                float u = Mathf.Repeat(lt / p.life, 1f);
                float rad = p.angle * Mathf.Deg2Rad;
                float dist = sh * 1.1f * p.speed * (1f - u * u);
                Vector2 pos = pawnC + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * dist;
                float len = sh * p.size * (0.6f + 1.4f * u);
                GUIUtility.RotateAroundPivot(p.angle + 180f, pos);
                Add(Box(pos, len, len * 0.14f), AcheronUltTex.SparkStreak, gatherA * Mathf.Sin(u * Mathf.PI) * 1.2f);
                GUI.matrix = saved;
            }

            // lightning that re-forms every couple of frames
            int frame = Mathf.FloorToInt(t * 15f);
            UnityEngine.Random.State st = UnityEngine.Random.state;
            UnityEngine.Random.InitState(frame * 7919 + 17);
            int bi = UnityEngine.Random.Range(0, 4);
            float brot = UnityEngine.Random.Range(-30f, 30f);
            float bsc = UnityEngine.Random.Range(0.9f, 1.15f);
            float bal = UnityEngine.Random.Range(0.55f, 1f);
            UnityEngine.Random.state = st;
            float boltA = Fade(t, 1.0f, SlashAt - 0.05f, 0.1f, 0.1f) * bal;
            Rect br = Cover(AcheronUltTex.Bolts[bi], bsc, pawnC);
            Rotated(br, brot, delegate { Add(br, AcheronUltTex.Bolts[bi], boltA); });
            int bj = (bi + 2) % 4;
            Rect br2 = Cover(AcheronUltTex.Bolts[bj], bsc * 0.8f, pawnC);
            Rotated(br2, -brot * 1.5f + 90f, delegate { Add(br2, AcheronUltTex.Bolts[bj], boltA * 0.6f); });

            // the gathered core grows and pulses
            float core = Phase(t, 0.9f, SlashAt);
            float pulse = 0.85f + 0.15f * Mathf.Sin(t * 22f);
            Add(Around(pawnC, sh * (0.12f + 0.45f * core) * pulse), AcheronUltTex.OverBloom, gatherA * (0.4f + 0.8f * core));
            Add(Box(pawnC, sw * (0.3f + 0.8f * core), sh * 0.12f), AcheronUltTex.Flare, gatherA * core * 0.8f);

            // blackout right before the cut
            Fill(new Color(0f, 0f, 0f, Phase(t, SlashAt - 0.08f, SlashAt)));
        }

        // ---- the slash cut: a pre-rendered clip (grey smoke, red mist, serrated blade stroke with glow,
        //      glitching red-white lightning, splatter), played full screen with frame blending,
        //      a slow push-in and a slight tilt, then the whiteout
        private void DrawSwing(float t, Vector2 c)
        {
            float s = t - SlashAt;
            Fill(new Color(0f, 0f, 0f, 1f));
            if (s >= StrikeFrom) { DrawStrikeClip(s, c); return; }
            AcheronClip clip = AcheronUltTex.SlashClip;
            float f = s < 0.0705f ? Mathf.Clamp01(s / 0.07f) : 20f + Mathf.Clamp01((s - 0.071f) / 0.129f);        // white burst, then the dark blur
            int a = (int)f, b = Mathf.Min(a + 1, a < 20 ? 1 : 21);
            Rect r = Cover(clip[a], 1.03f + 0.03f * s, c);
            Alpha(r, clip[a], Ease(s / 0.05f));
            if (b != a) Alpha(r, clip[b], (f - a) * Ease(s / 0.05f));
        }

        /// <summary>The one take from the held blade to the squeezed crystal (s = seconds after the cut). The picture is
        /// wider than the screen: it follows the point of the sword sideways (held left, then right, then the middle).</summary>
        private void DrawStrikeClip(float s, Vector2 c)
        {
            int k = Mathf.Max(0, Mathf.RoundToInt((s - StrikeFrom) * 120f));
            int i = k < StrikeDense ? k : Mathf.Min(StrikeFrames - 1, StrikeDense + (int)((s - 2.5333f) * 60f + 0.001f));
            Texture tex = AcheronUltTex.StrikeClip[Mathf.Clamp(i, 0, StrikeFrames - 1)];
            if (tex == null) return;
            float zoom = k <= 240 ? 1.03f + 0.03f * s : 1.02f + 0.004f * (s - SlashLen) * (1f - Phase(s, 4.1f, 4.5f));
            Rect r = Cover(tex, zoom, c);
            float spare = Mathf.Max(0f, (r.width - UI.screenWidth) * 0.5f - Mathf.Abs(c.x - UI.screenWidth * 0.5f));
            r.x -= spare * (-0.6f + 1.5f * S5(s, 0.34f, 0.62f) - 0.9f * S5(s, 1.42f, 1.86f));
            Alpha(r, tex, 1f);
        }

        // ---- after the slash: the second pre-rendered clip, frame-blended, with a slow push-in and a live
        //      bloom pulse while the black hole gathers energy
        /// <summary>The extra scene: pre-rendered backgrounds with her own portrait drawn into shots B, C, G, H.</summary>
        private void DrawMid(float f, Vector2 c)
        {
            float sw = UI.screenWidth, sh = UI.screenHeight;
            Texture tex = AcheronUltTex.MidClip60[Mathf.Clamp((int)((f - Mid60From) * 2f + 0.001f), 0, Mid60Frames - 1)];
            if (tex == null) return;
            Rect r = Cover(tex, 1.02f, c);
            Alpha(r, tex, 1f);
            // the light of the bang opens (38 .. 47) on her in the floating debris; she sheathes her blade (AcheronSheathRig.cs)
            // while the camera comes closer and closer and then goes on past her: one shot, one direction
            DrawHer(f, r);
            int over = (int)(f * 2f + 0.001f) - OverFrom;
            Texture front = over >= 0 && over < OverFrames ? AcheronUltTex.MidOver[over] : null;
            if (front != null) Alpha(r, front, 1f);
        }

        /// <summary>How far the sword's centre line sits off the texture diagonal at s (uv units, toward the spine
        /// side), read once from the installed PNG (the textures differ: the drawn blade, the shipped or a personal
        /// scabbard).</summary>
        private static readonly Dictionary<string, Texture2D> measured = new Dictionary<string, Texture2D>();
        private static float CentreOffset(string rel, float s)
        {
            try
            {
                ModContentPack mod = null;
                foreach (ModContentPack m in LoadedModManager.RunningModsListForReading)
                    if (m.assemblies != null && m.assemblies.loadedAssemblies.Contains(typeof(AcheronUltTex).Assembly)) { mod = m; break; }
                if (mod == null) return 0f;
                string path = System.IO.Path.Combine(mod.RootDir, rel);
                Texture2D t;
                if (!measured.TryGetValue(path, out t))
                {
                    if (!System.IO.File.Exists(path)) return 0f;
                    t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    t.LoadImage(System.IO.File.ReadAllBytes(path));
                    measured[path] = t;
                }
                float sum = 0f; int n = 0;
                Vector2 c = new Vector2(0.07f, 0.07f) + new Vector2(0.7031f, 0.7110f) * s * 1.2658f;
                Vector2 nv = new Vector2(-0.7110f, 0.7031f);
                for (float tt = -0.25f; tt <= 0.25f; tt += 0.002f)
                {
                    Vector2 uv = c + nv * tt;
                    int x = (int)(uv.x * t.width), y = (int)(uv.y * t.height);
                    if (x < 0 || y < 0 || x >= t.width || y >= t.height) continue;
                    if (t.GetPixel(x, y).a > 0.5f) { sum += tt; n++; }
                }
                return n > 0 ? sum / n : 0f;
            }
            catch (System.Exception e) { Log.Warning("[Acheron] sword centre: " + e.Message); return 0f; }
        }

        private static Vector2 Dir(float ang) { return new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad)); }

        /// <summary>A sword texture placed by the point at texture position s (0 pommel .. 1 tip), scaled by k along
        /// its length about that point.</summary>
        private static void DrawSwordAt(Texture tex, Vector2 pt, float s, float angle, float length, float k, float alpha)
        {
            if (tex == null || alpha <= 0.001f) return;
            float pxS = 1.2658f * length / 1.18f;
            Vector2 grip = pt - Dir(angle) * (s - 0.1117f) * pxS;
            Matrix4x4 saved = GUI.matrix;
            if (Mathf.Abs(k - 1f) > 0.001f)
                GUI.matrix = saved * Matrix4x4.TRS(new Vector3(pt.x, pt.y, 0f), Quaternion.Euler(0f, 0f, angle), Vector3.one)
                    * Matrix4x4.Scale(new Vector3(k, 1f, 1f))
                    * Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, -angle), Vector3.one)
                    * Matrix4x4.TRS(new Vector3(-pt.x, -pt.y, 0f), Quaternion.identity, Vector3.one);
            DrawSword(tex, grip, angle, length, alpha, false);
            GUI.matrix = saved;
        }

        /// <summary>The sword texture drawn by its point at texture position s (as DrawSwordAt), keeping only the part
        /// between s0 and s1 along the sword (the crop is a uv square, so the cut is a small notch across the blade).</summary>
        private static void DrawSwordPart(Texture tex, Vector2 pt, float s, float angle, float length, float s0, float s1, float alpha, float off = 0f)
        {
            alpha *= fadeA;
            if (tex == null || alpha <= 0.001f || s1 <= s0) return;
            float q = length / 1.18f;
            float pxS = 1.2658f * q;
            Vector2 grip = pt - Dir(angle) * (s - 0.1117f) * pxS;
            Rect r = new Rect(grip.x - 0.17f * q, grip.y - 0.83f * q, q, q);
            // a sword off the diagonal by off crosses the uv square's edge later: move the cut back by that much
            float c0 = Mathf.Clamp01(0.07f + 0.895f * s0 - 0.707f * Mathf.Abs(off)), c1 = Mathf.Clamp01(0.07f + 0.895f * s1 + 0.707f * Mathf.Abs(off));
            if (s0 <= 0f) c0 = 0f;
            if (s1 >= 1f) c1 = 1f;
            // uv (u, v) -> GUI (r.x + u q, r.y + (1 - v) q)
            Rect sub = new Rect(r.x + c0 * q, r.y + (1f - c1) * q, (c1 - c0) * q, (c1 - c0) * q);
            Matrix4x4 saved = GUI.matrix;
            GUI.matrix = saved * Matrix4x4.TRS(new Vector3(grip.x, grip.y, 0f), Quaternion.Euler(0f, 0f, angle + 45f), Vector3.one)
                * Matrix4x4.TRS(new Vector3(-grip.x, -grip.y, 0f), Quaternion.identity, Vector3.one);
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            GUI.DrawTextureWithTexCoords(sub, tex, new Rect(c0, c0, c1 - c0, c1 - c0), true);
            GUI.color = Color.white;
            GUI.matrix = saved;
        }

        /// <summary>A parabola through the sword's centre line between s0 and s1 (both swords are curved).</summary>
        internal static Vector3 CentreFit(string rel, float s0, float s1, Vector3 fallback)
        {
            const int N = 16;
            double[,] m = new double[3, 4];
            bool any = false;
            for (int i = 0; i < N; i++)
            {
                float s = Mathf.Lerp(s0, s1, i / (N - 1f)), o = CentreOffset(rel, s);
                if (o != 0f) any = true;
                double[] b = { 1.0, s, s * s };
                for (int r = 0; r < 3; r++) { for (int c = 0; c < 3; c++) m[r, c] += b[r] * b[c]; m[r, 3] += b[r] * o; }
            }
            if (!any) return fallback;
            for (int p = 0; p < 3; p++)
            {
                if (System.Math.Abs(m[p, p]) < 1e-12) return fallback;
                for (int r = 0; r < 3; r++)
                {
                    if (r == p) continue;
                    double k = m[r, p] / m[p, p];
                    for (int c = p; c < 4; c++) m[r, c] -= k * m[p, c];
                }
            }
            return new Vector3((float)(m[0, 3] / m[0, 0]), (float)(m[1, 3] / m[1, 1]), (float)(m[2, 3] / m[2, 2]));
        }
        internal static float FitAt(Vector3 c, float s) { return c.x + c.y * s + c.z * s * s; }
        internal static float FitSlope(Vector3 c, float s) { return Mathf.Atan((c.y + 2f * c.z * s) / 1.2658f) * Mathf.Rad2Deg; }    // degrees the centre line leans off the diagonal

        /// <summary>Her portrait in horizontal strips that sway with the wind: the hair (top) moves most, a gust
        /// rippling down her. mode 0 = tint, 1 = grey, 2 = tint over the grey.</summary>
        private void DrawWindy(Rect r, Texture tex, float t, float alpha, int mode, Color tint, float a)
        {
            if (tex == null || alpha <= 0.001f) return;
            const int N = 30;
            float sh = UI.screenHeight;
            for (int j = 0; j < N; j++)
            {
                float v = (j + 0.5f) / N;
                float hair = Mathf.Pow(Mathf.Clamp01(1f - v * 1.25f), 1.4f);           // most at the top
                float gust = 0.6f + 0.4f * Mathf.Sin(t * 2.3f);
                float dx = sh * 0.018f * hair * gust * (Mathf.Sin(t * 9f + v * 9f) + 0.5f * Mathf.Sin(t * 17f + v * 21f)) - sh * 0.01f * hair * gust;
                float y0 = Mathf.Round(r.y + r.height * j / N), y1 = Mathf.Round(r.y + r.height * (j + 1) / N);
                Rect band = new Rect(r.x - sh * 0.05f, y0, r.width + sh * 0.1f, y1 - y0);          // exact, no overlap
                GUI.BeginGroup(band);
                Rect inner = new Rect(r.x - band.x + dx, r.y - band.y, r.width, r.height);
                if (mode == 1) DrawGray(inner, tex, alpha * a);
                else AlphaTint(inner, tex, tint, alpha * a);
                GUI.EndGroup();
            }
        }

        private void DrawAfter(float t, Vector2 c)
        {
            float s = t - AfterAt;
            Fill(new Color(0f, 0f, 0f, 1f));
            float raw = s * AfterFps;
            if (raw < MidAt) { DrawStrikeClip(t - SlashAt, c); return; }
            if (raw < MidAt + MidFrames) { DrawMid(raw - MidAt, c); return; }
            float q = raw - MidAt - MidFrames;                                           // frames (30 per second) since the finale began
            int k = Mathf.Clamp((int)(q * 2f + 0.001f), 0, SingFrames - 1);
            Texture tex = AcheronUltTex.SingClip[k];
            if (tex != null) Alpha(Cover(tex, 1.02f, c), tex, 1f);
            // the clip ends in white; this only makes it the white that the fade-out starts with
            Fill(new Color(1f, 0.97f, 0.96f, Phase(q, SingFrames * 0.5f - 1.0f, SingFrames * 0.5f - 0.3f)));
        }

        // ---- the white of the detonation eases back to the (now empty) world
        private void DrawFadeOut(float t, Vector2 c)
        {
            // the black hole's last spark stays as a red core in the white, which opens onto the dome in the world
            float e = t - AfterEnd;
            float white = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((e - 0.06f) / 0.6f));
            Fill(new Color(1f, 0.97f, 0.96f, white));
            float core = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e / 0.75f));
            Add(Around(c, UI.screenHeight * (0.22f + e * 1.1f)), AcheronUltTex.Glow, 1.0f * core);
            Add(Around(c, UI.screenHeight * (0.7f + e * 2.5f)), AcheronUltTex.Glow, 0.45f * core);
        }

        // ---- split: the world splits along the cut and the edge burns brighter (exponentially) until it breaks
        private void DrawSplit(float t, Vector2 c)
        {
            float sw = UI.screenWidth, sh = UI.screenHeight;
            float s = t - SplitAt;
            float diag = Mathf.Sqrt(sw * sw + sh * sh) * 1.15f;
            Fill(new Color(0f, 0f, 0f, 1f));

            float glowK = ExpRamp(Phase(t, SplitAt, ShatterAt), 5f);
            if (captured != null && shards != null) DrawShards(0f, 4f + 22f * glowK, 1f, glowK);

            float thick = sh * (0.025f + 0.09f * glowK);
            Rect lr = Box(c, diag, thick);
            Rect lr3 = Box(c, diag, thick * 3f);
            float la = 0.6f + glowK * 1.4f;
            Rotated(lr, SlashAngle, delegate
            {
                Add(lr, AcheronUltTex.SlashLine, la);
                Add(lr3, AcheronUltTex.SlashLine, glowK * 0.8f);
            });
            Rect fr = Box(c, sw * (0.8f + glowK), sh * (0.15f + 0.2f * glowK));
            Rotated(fr, SlashAngle, delegate { Add(fr, AcheronUltTex.Flare, 0.5f + glowK); });
            Alpha(Cover(AcheronUltTex.Vignette, 1.02f, c), AcheronUltTex.Vignette, 0.7f);
            Fill(new Color(1f, 0.98f, 0.97f, Fade(t, WhiteAt, SplitAt + 0.18f, 0.07f, 0.2f)));
            Fill(new Color(1f, 0.92f, 0.92f, glowK * 0.55f));
        }

        // ---- shards fly, the black hole, condensing
        private void DrawShatter(float t, Vector2 c)
        {
            float sw = UI.screenWidth, sh = UI.screenHeight;
            Fill(new Color(0f, 0f, 0f, 1f));
            float condense = Phase(t, CondenseAt, ExplodeAt);
            float ce = condense * condense * condense;
            float dolly = 1.22f - 0.18f * Mathf.SmoothStep(0f, 1f, Phase(t, ShatterAt, ShatterAt + 1.2f)) + 0.05f * Phase(t, ShatterAt + 1.2f, CondenseAt);
            float scale = dolly * (1f - 0.985f * ce);
            HoleFrame(Cover(AcheronUltTex.Hole[0], scale, c), (t - ShatterAt) * (1f + condense * 4f), 1f);

            if (condense > 0f)
            {
                for (int k = 0; k < 3; k++)
                {
                    float u = Mathf.Repeat((t - CondenseAt - k * 0.12f) / 0.35f, 1f);
                    Rect cr = Around(c, sh * (2.0f - 1.9f * u * u));
                    float a = condense * Mathf.Sin(u * Mathf.PI);
                    float rot = t * 160f + k * 50f;
                    Rotated(cr, rot, delegate { Add(cr, AcheronUltTex.Converge, a); });
                }
                Add(Around(c, sh * (0.1f + 0.7f * ce)), AcheronUltTex.OverBloom, condense * 1.3f);
                Add(Box(c, sw * (0.4f + 1.2f * ce), sh * 0.14f), AcheronUltTex.Flare, condense);
            }

            float st = t - ShatterAt;
            if (captured != null && shards != null && st < 1.9f) DrawShards(st, 26f, Mathf.Clamp01(1f - (st - 1.1f) / 0.7f), Mathf.Clamp01(1f - st * 1.5f));
            Add(Around(c, sw * (0.3f + 2.4f * Phase(t, ShatterAt, ShatterAt + 0.6f))), AcheronUltTex.SpeedRing, 1f - Phase(t, ShatterAt, ShatterAt + 0.6f));
            Fill(new Color(1f, 0.95f, 0.93f, Fade(t, ShatterAt, ShatterAt + 0.22f, 0.01f, 0.2f)));
        }

        private void DrawShards(float fly, float gap, float alpha, float rimGlow)
        {
            float W = Screen.width, H = Screen.height;
            float flyT = Mathf.Max(0f, fly - 0.05f);
            float la = SlashAngle * Mathf.Deg2Rad;
            Vector2 normal = new Vector2(-Mathf.Sin(la), Mathf.Cos(la));
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, W, H, 0f);

            AcheronUltTex.RimMat.color = new Color(1f, 0.55f + 0.4f * rimGlow, 0.6f + 0.35f * rimGlow, alpha * (0.5f + 0.5f * rimGlow));
            AcheronUltTex.RimMat.SetPass(0);
            GL.Begin(GL.TRIANGLES);
            foreach (Shard s in shards) EmitShard(s, flyT, 1.03f + 0.02f * rimGlow, false, W, H, normal * s.side * gap * 0.5f);
            GL.End();

            AcheronUltTex.ShardMat.mainTexture = captured;
            AcheronUltTex.ShardMat.color = new Color(1f, 1f, 1f, alpha);
            AcheronUltTex.ShardMat.SetPass(0);
            GL.Begin(GL.TRIANGLES);
            foreach (Shard s in shards) EmitShard(s, flyT, 0.985f, true, W, H, normal * s.side * gap * 0.5f);
            GL.End();
            GL.PopMatrix();
        }

        private static void EmitShard(Shard s, float fly, float inset, bool textured, float W, float H, Vector2 split)
        {
            float rot = s.spin * fly * Mathf.Deg2Rad;
            float scale = (1f + fly * fly * 0.9f * s.depth) * inset;
            Vector2 off = s.vel * fly + new Vector2(0f, 600f * fly * fly) + split;
            float cs = Mathf.Cos(rot), sn = Mathf.Sin(rot);
            int n = s.pts.Length;
            Vector2[] tp = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 d = (s.pts[i] - s.center) * scale;
                tp[i] = s.center + new Vector2(d.x * cs - d.y * sn, d.x * sn + d.y * cs) + off;
            }
            for (int i = 1; i < n - 1; i++)
            {
                Vert(s.pts[0], tp[0], textured, W, H); Vert(s.pts[i], tp[i], textured, W, H); Vert(s.pts[i + 1], tp[i + 1], textured, W, H);
                Vert(s.pts[0], tp[0], textured, W, H); Vert(s.pts[i + 1], tp[i + 1], textured, W, H); Vert(s.pts[i], tp[i], textured, W, H);
            }
        }

        private static void Vert(Vector2 src, Vector2 dst, bool textured, float W, float H)
        {
            if (textured) GL.TexCoord2(src.x / W, 1f - src.y / H);
            else GL.TexCoord2(0.5f, 0.5f);
            GL.Vertex3(dst.x, dst.y, 0f);
        }

        // ---- 5.9 -: the blast
        private void DrawExplosion(float t, Vector2 c)
        {
            float sw = UI.screenWidth, sh = UI.screenHeight;
            float e = t - ExplodeAt;
            float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((e - 0.5f) / (Length - ExplodeAt - 0.5f)));

            // one black-and-white frame
            if (e < 1f / 30f)
            {
                Alpha(Cover(AcheronUltTex.ImpactBW, 1.05f, c), AcheronUltTex.ImpactBW, 1f);
                return;
            }

            // overexposure: pure white, then easing back to the (now empty) world
            float white = e < 0.42f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((e - 0.42f) / 2.3f));
            Fill(new Color(1f, 0.97f, 0.95f, white));

            // red energy cloud billowing out (soft, alpha-blended)
            float cu = Phase(e, 0.03f, 2.0f);
            Rect cr = Around(c, sh * (0.5f + 2.6f * Mathf.Pow(cu, 0.45f)));
            float cloudA = (1f - cu) * 0.85f * fadeOut * (0.5f + 0.5f * (1f - white));
            Rotated(cr, e * 12f, delegate { Alpha(cr, AcheronUltTex.ExplCloud, cloudA); });

            // white-hot core and bloom
            float pulse = 0.9f + 0.1f * Mathf.Sin(e * 40f);
            Add(Around(c, sh * (0.55f + e * 0.5f) * pulse), AcheronUltTex.OverBloom, 1.4f * fadeOut);
            Add(Around(c, sh * (1.6f + e * 1.4f)), AcheronUltTex.OverBloom, 0.8f * fadeOut);
            Add(Around(c, sh * (1.2f + e * 2f)), AcheronUltTex.Glow, Mathf.Clamp01(1.3f - e * 0.5f) * fadeOut);

            // horizontal light streaks and the anamorphic flare
            AddTint(Box(c, sw * (1.3f + e * 0.6f), sh * (0.45f + e * 0.1f)), AcheronUltTex.ExplStreaks, new Color(1f, 0.85f, 0.8f), 1.2f * fadeOut);
            Add(Box(c, sw * 1.6f, sh * 0.16f), AcheronUltTex.Flare, 1.2f * fadeOut);

            // filaments flicker as they shoot out
            int f = Mathf.FloorToInt(e * 20f);
            Rect fr = Around(c, sh * (0.8f + e * 1.2f));
            float frot = (f % 4) * 23f - 30f;
            float filA = (f % 2 == 0 ? 1f : 0.55f) * Mathf.Clamp01(1.2f - e * 0.8f) * fadeOut;
            Rotated(fr, frot, delegate { Add(fr, AcheronUltTex.ExplFilaments, filA); });

            // bright ring burst through the radial warp (chromatic offsets)
            float ru = Phase(e, 0.03f, 1.0f);
            if (ru < 1f)
            {
                float rs = sh * (0.4f + 3.2f * Mathf.Pow(ru, 0.5f));
                float ra = (1f - ru) * 1.2f * fadeOut;
                AddTint(Around(c + new Vector2(7f, 0f), rs), AcheronUltTex.RingBurst, new Color(1f, 0.2f, 0.2f), ra);
                AddTint(Around(c - new Vector2(7f, 0f), rs), AcheronUltTex.RingBurst, new Color(0.3f, 0.9f, 1f), ra * 0.5f);
                Add(Around(c, rs), AcheronUltTex.RingBurst, ra);
            }
            Alpha(Cover(AcheronUltTex.Warp, 1.05f + e * 0.4f, c), AcheronUltTex.Warp, Fade(e, 0.05f, 1.4f, 0.05f, 1.0f) * 0.35f * fadeOut);

            // speedline shockwaves and chromatic rings
            for (int k = 0; k < 3; k++)
            {
                float u = Phase(e, 0.03f + k * 0.14f, 1.0f + k * 0.3f);
                if (e > 0.03f + k * 0.14f && u < 1f)
                {
                    float size = sw * (0.2f + 2.8f * Mathf.Pow(u, 0.5f));
                    Add(Around(c, size), AcheronUltTex.SpeedRing, (1f - u) * 1.1f * fadeOut);
                    Add(Around(c, size * 0.93f), AcheronUltTex.Shockwave, (1f - u) * fadeOut);
                }
            }

            // motion blur and embers flying out
            Add(Cover(AcheronUltTex.RadialBlur, 1f + e * 1.6f, c), AcheronUltTex.RadialBlur, Mathf.Clamp01(1f - e / 1.5f) * fadeOut);
            Matrix4x4 saved = GUI.matrix;
            foreach (Particle p in embers)
            {
                float lt = e - p.delay;
                if (lt < 0f || lt > p.life) continue;
                float u = lt / p.life;
                float rad = p.angle * Mathf.Deg2Rad;
                Vector2 pos = c + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad) * 0.75f) * (sh * 1.5f * p.speed * (1f - (1f - u) * (1f - u)));
                float len = sh * p.size * (1.6f - u);
                GUIUtility.RotateAroundPivot(p.angle, pos);
                Add(Box(pos, len, len * 0.12f), AcheronUltTex.SparkStreak, (1f - u) * 1.3f * fadeOut);
                GUI.matrix = saved;
            }
        }
    }
}
