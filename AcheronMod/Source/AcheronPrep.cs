// Acheron's Blade and Coat - the ultimate's prep stance, played in the world before the cut-in.
// The BGM starts, the whole world turns grey, and Acheron (her own RimWorld sprite, still in colour) draws her blade
// in place like a Spine animation: the sprite is put on a deformable mesh with a little bone chain (hips, chest,
// head, coat hem) and the katana and scabbard are separate bones. Timed to the BGM (the reference video starts
// 5.4 s into it); when it ends the cut-in starts, so the intro's first black hole lands as the BGM finishes.
using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    [StaticConstructorOnStartup]
    public class AcheronPrep
    {
        public const float Length = 17.4f;
        // beats (seconds into the BGM)
        private const float GripAt = 5.4f, PushAt = 6.8f, DrawAt = 7.4f, DrawOut = 7.62f, SwingEnd = 7.98f,
            EnergyAt = 8.6f, BoltsAt = 9.0f, RaiseAt = 11.7f, RaiseEnd = 12.25f, StrikeA = 12.0f, StrikeB = 12.45f,
            GuardAt = 13.1f, GuardEnd = 13.5f, SlashAt = 14.6f, SlashEnd = 14.86f, GlintAt = 15.1f, StanceAt = 16.4f,
            FinalAt = 17.05f, FinalEnd = 17.3f;

        public static AcheronPrep Active;
        private static readonly bool TestShots = GenCommandLine.CommandLineArgPassed("acherontestshots");
        private static readonly float[] ShotTimes = PrepShotTimes();
        private static float[] PrepShotTimes()
        {
            string v; List<float> l = new List<float>();
            if (GenCommandLine.TryGetCommandLineArg("acheronprepshots", out v))
                foreach (string q in v.Split(',')) { float f; if (float.TryParse(q, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f)) l.Add(f); }
            return l.Count > 0 ? l.ToArray() : new[] { 16.2f, 16.5f, 16.8f, 16.94f, 17.0f, 17.1f };
        }

        private readonly Pawn caster;
        private readonly Map map;
        private readonly Action onDone;
        private readonly Vector3 root;
        private float t, lastT;
        private bool done;
        private readonly float bornReal = Time.realtimeSinceStartup;
        private readonly int bornTick = Find.TickManager.TicksGame;
        private GameObject audioGo;
        private AudioSource audio;
        private readonly System.Random rng = new System.Random();

        // ---- rendering
        private static Material puppetMat, katanaMat, sheathMat, glowMat, lineMat, solidMat;
        private Mesh stormMesh, blackMesh;
        // the moment before the swing (after the reference): sparks streaming past, red speed lines, flash, ink frames
        private const float PreFrom = 15.6f, LinesFrom = 16.45f, FlashAt = 16.93f;
        private static Texture2D dotTex, lineTex;
        private const int GX = 10, GY = 14;
        private const float EyeY = 0.25f;             // her eyes' height on the portrait sprite (cells above its centre)
        private Mesh puppet, katana, sheath, glow, rainMesh, boltMesh;
        private readonly Vector3[] pv = new Vector3[(GX + 1) * (GY + 1)];
        private const float SpriteSize = 2f;      // the portrait covers 2x2 cells around her
        private const float SwordSize = 1.18f;    // the katana texture's quad (cells)
        private const float OutDist = 0.99f * SwordSize;   // how far the grip travels to clear the scabbard
        private static readonly Vector2 SpriteOffset = new Vector2(0f, 0f);

        private class P { public Vector2 p, v; public float age, life, size, stretch; public Color c; public bool streak; public float drag; }
        private class Bolt { public List<Vector2> pts = new List<Vector2>(); public float age, life, width; public Color c; }
        private readonly List<P> parts = new List<P>();
        private readonly List<Bolt> bolts = new List<Bolt>();
        private readonly List<Vector2> rain = new List<Vector2>();
        private float gust, nextBolt, flash;
        private int fired;
        private bool waveStarted, handedOff, camLogged;
        /// <summary>How long the stance keeps drawing under the cut-in while it fades in.</summary>
        public const float Overlap = 0.45f;
        private const float WaveAt = 0.45f;

        /// <summary>She stays exactly where she stood, facing the camera, for the whole stance.</summary>
        private void Hold()
        {
            if (caster == null || !caster.Spawned || caster.Dead) return;
            if (caster.pather != null && caster.pather.Moving) caster.pather.StopDead();
            if (caster.jobs != null && (caster.CurJobDef != JobDefOf.Wait_MaintainPosture))
            {
                Verse.AI.Job j = JobMaker.MakeJob(JobDefOf.Wait_MaintainPosture);
                j.expiryInterval = Mathf.RoundToInt((Length + 2f) * 60f);
                caster.jobs.StartJob(j, Verse.AI.JobCondition.InterruptForced, null, false, true);
            }
            caster.Rotation = Rot4.South;
        }
        private bool logged;

        public static bool Hides(Pawn p) { return Active != null && !Active.done && Active.caster == p; }
        public bool Done { get { return done; } }

        public AcheronPrep(Pawn caster, Action onDone)
        {
            this.caster = caster; this.map = caster.Map; this.onDone = onDone;
            if (caster.pather != null) caster.pather.StopDead();
            root = caster.Position.ToVector3Shifted();
            root.y = caster.DrawPos.y;
            Active = this;
            Hold();
            AudioClip clip = ContentFinder<AudioClip>.Get("Acheron/PrepBgm", false);
            if (clip != null)
            {
                audioGo = new GameObject("AcheronPrepBgm");
                UnityEngine.Object.DontDestroyOnLoad(audioGo);
                audio = audioGo.AddComponent<AudioSource>();
                audio.clip = clip; audio.spatialBlend = 0f; audio.loop = false;
                audio.volume = Mathf.Clamp01(Prefs.VolumeGame * 1.1f);
                audio.Play();
            }
            if (Find.MusicManagerPlay != null) Find.MusicManagerPlay.ForceSilenceFor(Length + 25f);
            MapComponent_AcheronFX fx = MapComponent_AcheronFX.For(map);
            if (fx != null) fx.FocusCamera(root + new Vector3(0f, 0f, 0.25f), 7.4f);
            for (int i = 0; i < 260; i++) rain.Add(new Vector2((float)rng.NextDouble(), (float)rng.NextDouble()));
        }

        private float Rf(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
        private static float Ease(float x) { return AcheronFinalBlast.Ease(x); }
        private static float R(float a, float b, float x) { return Ease((x - a) / (b - a)); }
        private bool Once(int bit, float at) { if (t < at || (fired & (1 << bit)) != 0) return false; fired |= 1 << bit; return true; }

        // ------------------------------------------------------------------ clock
        /// <summary>Called every frame. Follows the BGM's own clock, so the moves stay on the beat.</summary>
        public void Update()
        {
            if (done) return;
            bool paused = Find.TickManager == null || Find.TickManager.Paused;
            if (Find.TickManager != null && Find.TickManager.CurTimeSpeed > TimeSpeed.Normal) Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            if (audio != null)
            {
                if (paused && audio.isPlaying) audio.Pause();
                else if (!paused && !audio.isPlaying && audio.time < audio.clip.length - 0.05f && t < Length) audio.UnPause();
                audio.volume = Mathf.Clamp01(Prefs.VolumeGame * 1.1f);
            }
            lastT = t;
            if (!paused)
            {
                if (audio != null && audio.isPlaying) t = Mathf.Max(t, audio.time);
                else t += Mathf.Min(Time.deltaTime, 0.1f);
            }
            float dt = Mathf.Max(0f, t - lastT);
            // test runs (-acherontestshots): grab the game's own frames at the key beats
            if (TestShots)
                for (int i = 0; i < ShotTimes.Length; i++)
                    if (lastT < ShotTimes[i] && t >= ShotTimes[i])
                    {
                        string dir = System.IO.Path.Combine(GenFilePaths.SaveDataFolderPath, "AcheronShots");
                        System.IO.Directory.CreateDirectory(dir);
                        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "prep_" + i.ToString("00") + ".png"));
                    }
            // the music's first hit: a wave flows out of her and the world turns grey behind it
            if (t >= WaveAt)
            {
                if (!waveStarted)
                {
                    waveStarted = true;
                    AcheronScreen.StartWave(root);
                    MapComponent_AcheronFX wfx = MapComponent_AcheronFX.For(map);
                    if (wfx != null) wfx.AddShock(root, 46f, 0.07f, 1.6f);
                    Find.CameraDriver.shaker.DoShake(0.9f);
                    gust = 0.8f;
                }
                AcheronScreen.grayUntil = Mathf.Max(AcheronScreen.grayUntil, Find.TickManager.TicksGame + 120);
            }
            Hold();
            Events();
            Simulate(dt);
            // the camera creeps in on her through the whole stance, and leans in hard on the draw and the slashes
            MapComponent_AcheronFX fx = MapComponent_AcheronFX.For(map);
            if (fx != null && fx.CameraFocused && !handedOff)
            {
                // (never closer than 6: below that RimWorld stops drawing pawns at all)
                float z = Mathf.Lerp(7.4f, 6.3f, R(0f, Length, t)) * (1f - 0.04f * Punch(DrawOut) - 0.035f * Punch(SlashEnd) - 0.045f * Punch(FinalEnd));
                // the moment before the swing: push in on her upper body (the reference's close-up)
                float push = R(PreFrom, FlashAt - 0.05f, t);
                z = Mathf.Lerp(z, 6.0f, push);
                fx.FocusCamera(root + new Vector3(0f, 0f, 0.25f + 0.3f * push), Mathf.Max(6.0f, z));
                if (TestShots && !camLogged && t > 16f) { camLogged = true; Log.Message("[Acheron] prep cam: wanted " + z + " root " + Find.CameraDriver.RootSize + " ortho " + Find.Camera.orthographicSize + " focused " + fx.CameraFocused); }
            }
            if (!handedOff && (t >= Length || caster == null || !caster.Spawned || caster.Dead))
            {
                handedOff = true;
                AcheronPerf.Note("stance: " + (Find.TickManager.TicksGame - bornTick) + " ticks passed in " + t.ToString("0.0") + " s (normal speed: " + Mathf.RoundToInt(t * 60f) + ")");
                if (onDone != null && caster != null && caster.Spawned && !caster.Dead) onDone();
            }
            if (t >= Length + Overlap || caster == null || !caster.Spawned || caster.Dead)
            {
                done = true;
                if (Active == this) Active = null;
            }
        }

        /// <summary>How fast the world around her runs (AcheronTime): it sinks almost to a standstill behind the first wave
        /// and stays there through the stance; she alone moves at full speed. Back to 1 when the cut-in takes over.</summary>
        public float TimeFactor { get { return handedOff || done || Time.realtimeSinceStartup - bornReal > Length + 60f ? 1f : Mathf.Lerp(1f, AcheronTime.Deep, R(0.1f, WaveAt + 1.2f, t)); } }

        private float Punch(float at) { float e = t - at; return e < 0f ? 0f : Mathf.Exp(-e / 0.25f) * Mathf.Clamp01(e / 0.04f); }

        public void Dispose()
        {
            StopCommands();
            if (spriteRT != null) { spriteRT.Release(); UnityEngine.Object.Destroy(spriteRT); spriteRT = null; }
            if (audioGo != null)
            {
                // let the tail ring out under the cut-in
                float left = audio != null && audio.clip != null ? audio.clip.length - audio.time : 0f;
#if WAYLITH
                AcheronLater.Destroy(audioGo, Mathf.Max(0.1f, left + 0.2f));   // 1.7 has no Destroy(obj, delay)
#else
                UnityEngine.Object.Destroy(audioGo, Mathf.Max(0.1f, left + 0.2f));
#endif
                audioGo = null;
            }
        }

        // ------------------------------------------------------------------ the animation (one pose per instant)
        private struct Pose
        {
            public float lean, crouch, head, swordAng, out_, sheathAng, energy;
            public Vector2 hand;
        }

        // her left hip is on screen right; the scabbard hangs from it, hilt forward
        private static readonly Vector2 HipHilt = new Vector2(0.1f, -0.16f);
        private const float SheathAng = -38f;

        private static Vector2 Dir(float deg) { float r = deg * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(r), Mathf.Sin(r)); }
        private static float Lerp(float a, float b, float k) { return a + (b - a) * k; }
        private static Vector2 Lerp(Vector2 a, Vector2 b, float k) { return a + (b - a) * k; }

        private Pose PoseAt(float s)
        {
            Pose p = new Pose();
            float breath = Mathf.Sin(s * 2.3f);
            p.crouch = 1f + 0.008f * breath; p.lean = 0f; p.head = 0f;
            p.sheathAng = SheathAng; p.out_ = 0f; p.energy = 0f;
            p.swordAng = SheathAng; p.hand = HipHilt;

            // grip: she settles low, head down, thumb pushes the guard
            float g = R(GripAt, GripAt + 1.2f, s);
            p.crouch -= 0.06f * g; p.lean += 5f * g; p.head -= 6f * g;
            p.sheathAng = Lerp(SheathAng, SheathAng + 9f, g);
            p.out_ = 0.07f * R(PushAt, PushAt + 0.25f, s);
            p.swordAng = p.sheathAng;

            // a beat before the draw: she sinks a little deeper and pushes the hilt back in (anticipation)
            float ant = R(DrawAt - 0.2f, DrawAt - 0.03f, s) * (1f - R(DrawAt - 0.03f, DrawAt + 0.05f, s));
            p.crouch -= 0.025f * ant; p.lean += 3f * ant; p.out_ -= 0.04f * ant;
            // the draw: the blade rips out of the scabbard up and to the left ...
            float d = R(DrawAt, DrawOut, s);
            p.out_ = Lerp(p.out_, 1f, d);
            // ... then whips round over her head into a level guard across her chest
            float w = RB(DrawOut, SwingEnd, s, 1.1f);          // overshoots the guard a little and settles
            Vector2 outHand = p.hand - Dir(p.sheathAng) * OutDist;
            p.hand = Lerp(p.hand, outHand, d);
            Vector2 guardHand = new Vector2(0.42f, 0.08f);
            Vector2 arc = new Vector2(Mathf.Sin(w * Mathf.PI) * -0.1f, Mathf.Sin(w * Mathf.PI) * 0.45f);
            p.hand = Lerp(p.hand, guardHand, w) + arc;
            p.swordAng = Lerp(p.sheathAng, 180f, w);
            p.lean = Lerp(p.lean, -7f, d) ; p.lean = Lerp(p.lean, 2f, w);
            p.crouch = Lerp(p.crouch, 0.97f, w);
            p.head = Lerp(p.head, 0f, w);
            p.energy = R(EnergyAt, EnergyAt + 1.6f, s);

            // the level guard breathes
            float hold = R(SwingEnd, SwingEnd + 0.4f, s) * (1f - R(RaiseAt, RaiseEnd, s));
            p.swordAng += hold * 1.5f * breath;
            p.hand.y += hold * 0.015f * breath;

            // raised: the blade stands up in front of her (lightning strikes it)
            float r = RB(RaiseAt, RaiseEnd, s, 0.9f);
            p.hand = Lerp(p.hand, new Vector2(0.12f, 0.02f), r);
            p.swordAng = Lerp(p.swordAng, 90f, r);
            p.crouch = Lerp(p.crouch, 1.035f, r);
            p.lean = Lerp(p.lean, 0f, r);

            // guard across the face
            float c = RB(GuardAt, GuardEnd, s, 0.7f);
            p.hand = Lerp(p.hand, new Vector2(0.3f, 0.42f), c);
            p.swordAng = Lerp(p.swordAng, 208f, c);
            p.head = Lerp(p.head, 8f, c);
            p.crouch = Lerp(p.crouch, 0.98f, c);
            p.lean = Lerp(p.lean, 4f, c);

            // wind-up: the blade lifts back over her shoulder just before the cut
            float wu = R(SlashAt - 0.3f, SlashAt - 0.02f, s) * (1f - R(SlashAt - 0.02f, SlashAt + 0.06f, s));
            p.swordAng += 14f * wu; p.hand += new Vector2(-0.05f, 0.06f) * wu; p.lean += 3f * wu;
            // the slash: a diagonal cut down and to the right, carried past its end and pulled back
            float k = RB(SlashAt, SlashEnd + 0.12f, s, 1.3f);
            p.hand = Lerp(p.hand, new Vector2(0.55f, -0.22f), k);
            p.swordAng = Lerp(p.swordAng, -32f, k);
            p.head = Lerp(p.head, -3f, k);
            p.lean = Lerp(p.lean, -8f, k);
            p.crouch = Lerp(p.crouch, 0.95f, k);

            // the final stance: blade low at her side, then one last cut
            float f = R(StanceAt, StanceAt + 0.5f, s);
            p.hand = Lerp(p.hand, new Vector2(0.5f, -0.18f), f);
            p.swordAng = Lerp(p.swordAng, -62f, f);
            p.lean = Lerp(p.lean, 5f, f);
            p.crouch = Lerp(p.crouch, 0.96f, f);
            float u = R(FinalAt - 0.2f, FinalAt, s) * (1f - R(FinalAt, FinalEnd, s));
            p.hand += new Vector2(-0.25f, 0.4f) * u;
            p.swordAng += 150f * u;
            float fin = R(FinalAt, FinalEnd, s);
            p.hand = Lerp(p.hand, new Vector2(0.6f, -0.3f), fin);
            p.swordAng = Lerp(p.swordAng, -40f, fin);
            // lightning strikes knock the blade back for an instant
            foreach (float at in new[] { StrikeA, StrikeB })
                if (s > at) { float e = (s - at); float kick = Mathf.Exp(-e / 0.07f) * Mathf.Clamp01(e / 0.02f); p.swordAng -= 7f * kick; p.hand.y -= 0.03f * kick; }
            p.out_ = Mathf.Clamp01(p.out_);
            return p;
        }

        /// <summary>Where the blade's tip and grip are (cells, relative to her).</summary>
        private void Blade(Pose p, out Vector2 grip, out Vector2 tip)
        {
            grip = p.hand;
            tip = BladeAt(grip, p.swordAng, 0.99f);
        }

        // the blade's centreline measured from the katana texture: s = length fraction (0 pommel, 0.22 the blade's
        // base, 1 the tip), offset across the axis in texture uv (negative = toward the edge side)
        private static readonly float[] BS = { 0.22f, 0.3f, 0.4f, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 0.97f, 1.0f };
        private static readonly float[] BW = { 0.001f, -0.021f, -0.028f, -0.034f, -0.038f, -0.046f, -0.045f, -0.026f, -0.005f, 0.0015f };
        private const float GripS = 0.112f, MouthS = 0.22f;

        /// <summary>A point on the blade: s along it (0.22 base .. 1 tip), held at `grip` pointing along `ang`.</summary>
        private static Vector2 BladeAt(Vector2 grip, float ang, float s)
        {
            float w = BW[0];
            if (s >= BS[BS.Length - 1]) w = BW[BW.Length - 1];
            else if (s > BS[0])
                for (int i = 1; i < BS.Length; i++)
                    if (s <= BS[i]) { w = Mathf.Lerp(BW[i - 1], BW[i], (s - BS[i - 1]) / (BS[i] - BS[i - 1])); break; }
            return grip + Dir(ang) * ((s - GripS) * 1.2658f * SwordSize) + Dir(ang + 90f) * (w * SwordSize);
        }

        // the scabbard picture (a personal one may differ) need not lie on its texture's diagonal like the katana does:
        // while the blade is inside / sliding out it is moved onto the scabbard's own centre line (measured from the PNGs)
        private static float bladeShift, bladeTurn, mouthOff = -0.035f;
        private static bool swordsMeasured;
        private static void MeasureSwords()
        {
            if (swordsMeasured) return;
            swordsMeasured = true;
            try
            {
                Vector3 fk = AcheronUltimateCutIn.CentreFit("Textures/Things/Acheron/Katana.png", 0.30f, 0.90f, Vector3.zero);
                Vector3 fs = AcheronUltimateCutIn.CentreFit("Textures/Things/Acheron/KatanaSheathed.png", 0.30f, 0.85f, Vector3.zero);
                const float at = 0.5f;
                bladeShift = (AcheronUltimateCutIn.FitAt(fs, at) - AcheronUltimateCutIn.FitAt(fk, at)) * SwordSize;
                bladeTurn = AcheronUltimateCutIn.FitSlope(fs, at) - AcheronUltimateCutIn.FitSlope(fk, at);
                if (fs != Vector3.zero) mouthOff = AcheronUltimateCutIn.FitAt(fs, MouthS);
                Log.Message("[Acheron] prep swords: blade moved " + bladeShift.ToString("0.000") + " cells, turned " + bladeTurn.ToString("0.0") + " deg, mouth " + mouthOff.ToString("0.000"));
            }
            catch (Exception e) { Log.Warning("[Acheron] prep swords: " + e.Message); }
            AcheronUltimateCutIn.FreeMeasured();
        }

        /// <summary>The scabbard's mouth (where the blade comes out), from the sheathed texture.</summary>
        private static Vector2 Mouth(float sheathAng)
        {
            return HipHilt + Dir(sheathAng) * ((MouthS - GripS) * 1.2658f * SwordSize) + Dir(sheathAng + 90f) * (mouthOff * SwordSize);
        }

        private static float BackOut(float x, float o)
        {
            x = Mathf.Clamp01(x) - 1f;
            return 1f + (o + 1f) * x * x * x + o * x * x;
        }
        private static float RB(float a, float b, float x, float o) { return BackOut((x - a) / (b - a), o); }

        // ------------------------------------------------------------------ events and particles
        private void Events()
        {
            Pose p = PoseAt(t);
            Vector2 grip, tip; Blade(p, out grip, out tip);
            Vector2 mouth = Mouth(p.sheathAng);
            if (Once(0, PushAt)) Burst(mouth, 10, 1.2f, new Color(0.75f, 0.6f, 1f), 0.25f);
            if (Once(1, DrawAt))
            {
                Burst(mouth, 70, 3.6f, new Color(1f, 0.85f, 0.85f), 0.45f);        // sparks spraying off the scabbard mouth
                Find.CameraDriver.shaker.DoShake(1.2f); flash = 0.5f; gust = 1f;
            }
            if (Once(2, DrawOut)) { Burst(tip, 40, 3.5f, new Color(1f, 0.25f, 0.3f), 0.5f); flash = 0.35f; }
            if (Once(3, StrikeA)) { Strike(tip); }
            if (Once(4, StrikeB)) { Strike(tip); }
            if (Once(5, SlashAt + 0.12f)) { Burst(BladeAt(grip, p.swordAng, 0.65f), 60, 3.4f, new Color(1f, 0.2f, 0.28f), 0.5f); Find.CameraDriver.shaker.DoShake(1.6f); flash = 0.7f; gust = 1.2f; }
            if (Once(6, FinalEnd - 0.08f)) { Burst(tip, 80, 5f, new Color(1f, 0.3f, 0.35f), 0.5f); Find.CameraDriver.shaker.DoShake(2f); flash = 1f; gust = 1.4f; }
            if (Once(7, GripAt)) gust = 0.6f;
            if (Once(8, FlashAt)) { flash = 1.3f; Find.CameraDriver.shaker.DoShake(1.8f); Burst(BladeAt(grip, p.swordAng, 0.6f), 60, 3.2f, new Color(1f, 0.92f, 0.94f), 0.4f); }
            if (Once(9, FlashAt + 0.05f)) Strike(tip);
        }

        private void Strike(Vector2 tip)
        {
            Bolt b = new Bolt();
            Vector2 a = tip + new Vector2(Rf(-1.5f, 1.5f), 6f);
            Jag(b.pts, a, tip, 14, 0.35f);
            b.life = 0.3f; b.width = 0.09f; b.c = new Color(1f, 0.25f, 0.32f);
            bolts.Add(b);
            Burst(tip, 35, 3f, new Color(1f, 0.6f, 0.65f), 0.4f);
            Find.CameraDriver.shaker.DoShake(1.4f); flash = 0.8f;
        }

        private void Jag(List<Vector2> pts, Vector2 a, Vector2 b, int n, float amp)
        {
            Vector2 d = b - a, nrm = new Vector2(-d.y, d.x).normalized;
            for (int i = 0; i <= n; i++)
            {
                float k = i / (float)n;
                float off = (i == 0 || i == n) ? 0f : Rf(-amp, amp) * Mathf.Sin(k * Mathf.PI);
                pts.Add(a + d * k + nrm * off);
            }
        }

        private void Burst(Vector2 at, int n, float speed, Color c, float life)
        {
            for (int i = 0; i < n; i++)
            {
                P q = new P();
                float ang = Rf(0f, 6.283f);
                q.p = at; q.v = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Rf(0.2f, 1f) * speed;
                q.life = Rf(0.5f, 1f) * life; q.size = Rf(0.03f, 0.07f); q.c = c; q.streak = true; q.stretch = 0.06f; q.drag = 2.5f;
                parts.Add(q);
            }
        }

        private void Simulate(float dt)
        {
            if (dt <= 0f) return;
            gust *= Mathf.Exp(-dt / 0.5f);
            gust = Mathf.Max(gust, 1.3f * R(PreFrom, FlashAt, t) * (1f - R(FinalEnd, FinalEnd + 0.2f, t)));
            flash *= Mathf.Exp(-dt / 0.12f);
            Pose p = PoseAt(t);
            Vector2 grip, tip; Blade(p, out grip, out tip);
            // red petals and embers drifting off the blade once it holds energy, red mist round her later on
            float emit = p.energy * 26f + (t > RaiseAt ? 14f : 0f);
            float n = emit * dt;
            while (n > 0f)
            {
                if (rng.NextDouble() < n)
                {
                    P q = new P();
                    q.p = BladeAt(grip, p.swordAng, Rf(0.3f, 1f)) + new Vector2(Rf(-0.03f, 0.03f), Rf(-0.03f, 0.03f));
                    q.v = new Vector2(Rf(-0.3f, 0.5f), Rf(0.15f, 0.6f));
                    q.life = Rf(0.8f, 1.8f); q.size = Rf(0.03f, 0.08f); q.drag = 0.4f;
                    q.c = rng.NextDouble() < 0.7 ? new Color(1f, 0.12f, 0.2f) : new Color(1f, 0.55f, 0.6f);
                    parts.Add(q);
                }
                n -= 1f;
            }
            if (t > GuardAt && rng.NextDouble() < dt * 6f)
            {
                P m = new P();
                m.p = new Vector2(Rf(-0.6f, 0.6f), Rf(-0.6f, 0.4f)); m.v = new Vector2(Rf(-0.1f, 0.1f), Rf(0.05f, 0.2f));
                m.life = Rf(1.2f, 2f); m.size = Rf(0.4f, 0.8f); m.c = new Color(0.9f, 0.05f, 0.12f, 0.18f); m.drag = 0.2f;
                parts.Add(m);
            }
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                P q = parts[i];
                q.age += dt;
                if (q.age >= q.life) { parts.RemoveAt(i); continue; }
                q.v *= Mathf.Exp(-q.drag * dt);
                q.p += q.v * dt;
            }
            // lightning crackling round the blade while it holds the charge
            if (t > BoltsAt && t < SlashAt + 0.5f && t > nextBolt)
            {
                nextBolt = t + Rf(0.06f, 0.22f);
                Bolt b = new Bolt();
                Vector2 a = BladeAt(grip, p.swordAng, Rf(0.3f, 1f));
                Vector2 e = a + new Vector2(Rf(-0.55f, 0.55f), Rf(-0.45f, 0.45f));
                Jag(b.pts, a, e, 7, 0.12f);
                b.life = Rf(0.08f, 0.16f); b.width = Rf(0.02f, 0.035f);
                b.c = rng.NextDouble() < 0.6 ? new Color(1f, 0.15f, 0.25f) : new Color(0.75f, 0.55f, 1f);
                bolts.Add(b);
            }
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                bolts[i].age += dt;
                if (bolts[i].age >= bolts[i].life) bolts.RemoveAt(i);
            }
        }

        // ------------------------------------------------------------------ drawing
        private static void EnsureMats()
        {
            if (glowMat != null || AcheronShaders.SpriteShader == null) return;
            const int N = 64;
            dotTex = new Texture2D(N, N, TextureFormat.RGBA32, false); dotTex.wrapMode = TextureWrapMode.Clamp;
            lineTex = new Texture2D(4, N, TextureFormat.RGBA32, false); lineTex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < N; y++)
            {
                float v = Mathf.Abs((y + 0.5f) / N * 2f - 1f);
                float l = Mathf.Exp(-v * v * 9f);
                for (int x = 0; x < 4; x++) lineTex.SetPixel(x, y, new Color(1f, 1f, 1f, l));
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    dotTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Exp(-d * d * 5f) * 1.2f - 0.02f)));
                }
            }
            dotTex.Apply(); lineTex.Apply();
            puppetMat = Sprite(null, false, 0.82f);
            solidMat = Sprite(null, false, 1f);
            katanaMat = Sprite(ContentFinder<Texture2D>.Get("Things/Acheron/Katana", false), false, 1f);
            sheathMat = Sprite(ContentFinder<Texture2D>.Get("Things/Acheron/KatanaSheathed", false), false, 1f);
            MeasureSwords();
            glowMat = Sprite(dotTex, true, 1f);
            lineMat = Sprite(lineTex, true, 1f);
        }

        private RenderTexture spriteRT;

        /// <summary>Her look, captured once at the start into our own texture (re-rendering her portrait every
        /// frame would churn the pawn render caches other pawns are drawn from).</summary>
        private Texture Sprite()
        {
            if (spriteRT != null && spriteRT.IsCreated()) return spriteRT;
            RenderTexture src = PortraitsCache.Get(caster, new Vector2(512f, 512f), Rot4.South, Vector3.zero, 1f, true, false, true, true, null, null, false, null);
            if (src == null) return null;
            if (spriteRT == null) spriteRT = new RenderTexture(512, 512, 0, RenderTextureFormat.ARGB32);
            RenderTexture prev = RenderTexture.active;
            Graphics.Blit(src, spriteRT);
            RenderTexture.active = prev;
            return spriteRT;
        }

        private static Material Sprite(Texture tex, bool additive, float sat)
        {
            Shader sh = AcheronShaders.SpriteShader;
#if WAYLITH
            if (additive && AcheronShaders.SpriteAddShader != null) sh = AcheronShaders.SpriteAddShader;
#endif
            Material m = new Material(sh);
            if (tex != null) m.mainTexture = tex;
            m.SetFloat("_Sat", sat);
            m.SetFloat("_SrcBlend", 5f);                       // BlendMode SrcAlpha
            m.SetFloat("_DstBlend", additive ? 1f : 10f);      // BlendMode One / OneMinusSrcAlpha
            return m;
        }

        private static readonly List<Vector3> V = new List<Vector3>();
        private static readonly List<Vector2> U = new List<Vector2>();
        private static readonly List<Color> C = new List<Color>();
        private static readonly List<int> I = new List<int>();
        private static void Begin() { V.Clear(); U.Clear(); C.Clear(); I.Clear(); }
        private static void End(ref Mesh m)
        {
            if (m == null) { m = new Mesh(); m.MarkDynamic(); }
            m.Clear();
            m.SetVertices(V); m.SetUVs(0, U); m.SetColors(C); m.SetTriangles(I, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        }
        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col, float y)
        {
            int k = V.Count;
            V.Add(W(a, y)); V.Add(W(b, y)); V.Add(W(c, y)); V.Add(W(d, y));
            U.Add(new Vector2(0f, 0f)); U.Add(new Vector2(1f, 0f)); U.Add(new Vector2(1f, 1f)); U.Add(new Vector2(0f, 1f));
            C.Add(col); C.Add(col); C.Add(col); C.Add(col);
            I.Add(k); I.Add(k + 2); I.Add(k + 1); I.Add(k); I.Add(k + 3); I.Add(k + 2);
        }
        private static Camera screenCam;     // set while drawing straight onto the image: vertices go in viewport space
        private Vector3 W(Vector2 local, float y)
        {
            Vector3 w = new Vector3(root.x + local.x, y, root.z + local.y);
            if (screenCam == null) return w;
            Vector3 v = screenCam.WorldToViewportPoint(w);
            return new Vector3(v.x, v.y, 0f);
        }
        private void Dot(Vector2 at, float size, Color c, float y)
        {
            float h = size * 0.5f;
            Quad(at + new Vector2(-h, -h), at + new Vector2(h, -h), at + new Vector2(h, h), at + new Vector2(-h, h), c, y);
        }
        private void Seg(Vector2 a, Vector2 b, float width, Color c, float y)
        {
            Vector2 d = b - a; if (d.sqrMagnitude < 1e-8f) return;
            Vector2 n = new Vector2(-d.y, d.x).normalized * width * 0.5f;
            Quad(a - n, b - n, b + n, a + n, c, y);
        }

        /// <summary>The katana (or scabbard) texture placed as a bone: grip at 'grip', pointing along 'ang'.
        /// clipFrom > 0 drops the part of the texture below that point on its axis (the scabbard's hilt).</summary>
        private void SwordQuad(Vector2 grip, float ang, float clipFrom, Color col, float y, float clipTo = 0f)
        {
            // in the texture the hilt is bottom-left and the tip top-right (45 deg); the grip is at uv (0.16, 0.16)
            float rot = ang - 45f;
            Vector2 ex = Dir(rot) * SwordSize, ey = Dir(rot + 90f) * SwordSize;
            Vector2 o = grip - ex * 0.17f - ey * 0.17f;       // uv (0,0); the grip centre is at uv (0.17, 0.17)
            // polygon of the unit square clipped to u + v >= 2 * clipFrom
            List<Vector2> poly = new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            if (clipFrom > 0f)
            {
                float c = 2f * clipFrom;
                List<Vector2> o2 = new List<Vector2>();
                for (int i = 0; i < poly.Count; i++)
                {
                    Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                    float fa = a.x + a.y - c, fb = b.x + b.y - c;
                    if (fa >= 0f) o2.Add(a);
                    if ((fa >= 0f) != (fb >= 0f)) o2.Add(Vector2.Lerp(a, b, fa / (fa - fb)));
                }
                poly = o2;
            }
            if (clipTo > 0f)
            {
                // keep u + v <= 2 * clipTo (the part of the blade still inside the scabbard is hidden)
                float c = 2f * clipTo;
                List<Vector2> o3 = new List<Vector2>();
                for (int i = 0; i < poly.Count; i++)
                {
                    Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                    float fa = c - (a.x + a.y), fb = c - (b.x + b.y);
                    if (fa >= 0f) o3.Add(a);
                    if ((fa >= 0f) != (fb >= 0f)) o3.Add(Vector2.Lerp(a, b, fa / (fa - fb)));
                }
                poly = o3;
            }
            if (poly.Count < 3) return;
            int k = V.Count;
            foreach (Vector2 uv in poly) { V.Add(W(o + ex * uv.x + ey * uv.y, y)); U.Add(uv); C.Add(col); }
            for (int i = 1; i < poly.Count - 1; i++) { I.Add(k); I.Add(k + i + 1); I.Add(k + i); }
        }

        /// <summary>Draws the puppet and its effects. world=true: queued into the scene (no grayscale effect);
        /// otherwise drawn immediately with the current camera (after the grayscale image effect).</summary>
        public void Draw(bool now)
        {
            if (done || caster == null || map != Find.CurrentMap) return;
            EnsureMats();
            screenCam = null;
            BeginCommands();
            if (glowMat == null) return;
            Pose p = PoseAt(t);
            float y = root.y + 0.25f;          // just above her own layer (always in front of the camera's near plane)
            Texture tex = Sprite();
            Vector2 grip, tip; Blade(p, out grip, out tip);

            // --- rain over the grey world (behind her)
            Begin();
            Camera cam = Find.Camera;
            float vh = cam.orthographicSize, vw = vh * cam.aspect;
            Vector3 cc = cam.transform.position;
            for (int i = 0; i < rain.Count; i++)
            {
                Vector2 r0 = rain[i];
                float fall = Mathf.Repeat(r0.y - t * (1.6f + r0.x * 0.4f), 1f);
                Vector2 at = new Vector2(cc.x - root.x + (r0.x * 2f - 1f) * vw * 1.1f, cc.z - root.z + (fall * 2f - 1f) * vh * 1.1f);
                Seg(at, at + new Vector2(-0.08f, -0.55f) * (vh / 6f), 0.025f * (vh / 6f), new Color(0.8f, 0.82f, 0.86f, 0.22f), y);
            }
            End(ref rainMesh);
            Emit(rainMesh, lineMat, now);

            // --- the moment before the swing: the world drops to black for two ink frames (she stays lit)
            if ((t > FlashAt + 0.03f && t < FlashAt + 0.06f) || (t > FlashAt + 0.09f && t < FlashAt + 0.115f))
            {
                Begin();
                Vector2 c0 = new Vector2(cc.x - root.x, cc.z - root.z);
                Seg(c0 + new Vector2(-vw * 1.2f, 0f), c0 + new Vector2(vw * 1.2f, 0f), vh * 2.4f, new Color(0f, 0f, 0f, 0.88f), y + 0.0005f);
                End(ref blackMesh);
                Emit(blackMesh, solidMat, now);
            }
            // --- sparks streaming past on the wind, then red and white speed lines sweeping across
            float pre = R(PreFrom, FlashAt - 0.1f, t) * (1f - R(FinalEnd + 0.05f, FinalEnd + 0.3f, t));
            if (pre > 0.001f)
            {
                Begin();
                Vector2 c0 = new Vector2(cc.x - root.x, cc.z - root.z);
                int count = (int)(260 * pre);
                for (int i = 0; i < count; i++)
                {
                    float h1 = Mathf.Repeat(i * 0.6180339f, 1f), h2 = Mathf.Repeat(i * 0.7548776f + 0.3f, 1f), h3 = Mathf.Repeat(i * 0.5698403f, 1f);
                    float speed = 0.9f + 1.3f * h3;
                    float x = Mathf.Repeat(h1 + t * speed * 0.45f, 1f) * 2f - 1f;
                    float yv = (h2 * 2f - 1f) + x * 0.25f;                    // drifting up as they go (a diagonal stream)
                    Vector2 at = c0 + new Vector2(x * vw * 1.15f, yv * vh * 0.9f);
                    float len = vh * (0.025f + 0.05f * h3) * (1f + 1.5f * R(LinesFrom, FlashAt, t));
                    Color col = h3 > 0.55f ? new Color(1f, 0.2f, 0.28f, 0.75f) : new Color(1f, 0.95f, 0.96f, 0.7f);
                    Seg(at, at + new Vector2(len, len * 0.25f), vh * 0.004f, col, y + 0.0095f);
                }
                float lines = R(LinesFrom, FlashAt, t) * (1f - R(FinalEnd, FinalEnd + 0.25f, t));
                int nl = (int)(26 * lines);
                for (int i = 0; i < nl; i++)
                {
                    float h1 = Mathf.Repeat(i * 0.381966f + 0.1f, 1f), h2 = Mathf.Repeat(i * 0.7548776f, 1f);
                    float x = Mathf.Repeat(h1 + t * (2.2f + 1.5f * h2), 1f) * 3f - 1.5f;
                    float yv = (h2 * 2f - 1f) * 0.85f;
                    Vector2 at = c0 + new Vector2(x * vw, yv * vh);
                    float len = vw * (0.4f + 0.7f * h2) * lines;
                    float wd = vh * (0.006f + 0.02f * h1) * (0.5f + lines);
                    Color col = (i % 3 == 0) ? new Color(1f, 0.95f, 0.95f, 0.55f) : new Color(1f, 0.1f, 0.2f, 0.75f);
                    Seg(at, at + new Vector2(len, len * 0.04f), wd, col, y + 0.0096f);
                }
                End(ref stormMesh);
                Emit(stormMesh, lineMat, now);
            }

            // --- her body: the portrait on a deformable grid, bones: hips (lean), chest (breath), head (tilt), coat hem (sway)
            if (tex != null)
            {
                puppetMat.mainTexture = tex;
                Begin();
                float half = SpriteSize * 0.5f;
                float pivot = -0.62f;                     // her feet
                float sway = 0.035f * Mathf.Sin(t * 2.1f) + 0.09f * gust * Mathf.Sin(t * 13f);
                float breath = 1f + 0.012f * Mathf.Sin(t * 2.3f);
                for (int gy = 0; gy <= GY; gy++)
                    for (int gx = 0; gx <= GX; gx++)
                    {
                        float u = gx / (float)GX, v = gy / (float)GY;
                        float lx = (u * 2f - 1f) * half, ly = (v * 2f - 1f) * half;
                        // chest breathes
                        float chest = Mathf.Exp(-Mathf.Pow((ly - 0.15f) / 0.25f, 2f));
                        lx *= 1f + (breath - 1f) * chest;
                        // coat hem sways below the waist, more at the bottom
                        float hem = Mathf.Clamp01((-0.05f - ly) / 0.6f);
                        lx += sway * hem * hem * (0.6f + 0.4f * Mathf.Sign(lx));
                        // head tilts round the neck
                        float hw = Mathf.Clamp01((ly - 0.3f) / 0.15f);
                        Vector2 q = new Vector2(lx, ly);
                        if (hw > 0f) q = Rot(q, new Vector2(0f, 0.32f), p.head * hw);
                        // crouch (squash toward the feet) and lean from the hips up
                        q.y = pivot + (q.y - pivot) * p.crouch;
                        float lw = Mathf.Clamp01((q.y - pivot) / 1.2f);
                        q = Rot(q, new Vector2(0f, pivot), p.lean * (0.35f + 0.65f * lw));
                        V.Add(W(q + SpriteOffset, y + 0.001f)); U.Add(new Vector2(u, v)); C.Add(Color.white);
                    }
                for (int gy = 0; gy < GY; gy++)
                    for (int gx = 0; gx < GX; gx++)
                    {
                        int a = gy * (GX + 1) + gx, b = a + 1, c = a + GX + 1, d = c + 1;
                        I.Add(a); I.Add(c); I.Add(b); I.Add(b); I.Add(c); I.Add(d);
                    }
                End(ref puppet);
                Emit(puppet, puppetMat, now);
            }

            // --- the scabbard, worn at the front of her hip (hilt cut off once the blade has left it)
            Begin();
            SwordQuad(HipHilt, p.sheathAng, p.out_ > 0.02f ? 0.266f : 0f, Color.white, y);
            End(ref sheath);
            Emit(sheath, sheathMat, now);

            // --- the katana in her hand, drawn out along its scabbard
            Begin();
            Vector2 kgrip = p.out_ < 1f && t < DrawOut + 0.01f ? HipHilt - Dir(p.sheathAng) * (p.out_ * OutDist) : grip;
            float kang = t < DrawOut + 0.01f ? p.sheathAng : p.swordAng;
            // while it slides out, only the part past the scabbard's mouth shows (uv: u+v = 0.14 + 1.79 s along the sword)
            float clipTo = 0f;
            if (t < DrawOut + 0.01f && p.out_ < 0.999f)
            {
                float mouthS = 0.22f + p.out_ * OutDist / (1.265f * SwordSize);
                clipTo = (0.14f + 1.79f * mouthS) * 0.5f;
            }
            // on the scabbard's own line while inside it, easing back onto the hand's line during the swing to the guard
            float onLine = t < DrawOut + 0.01f ? 1f : 1f - Mathf.Clamp01(RB(DrawOut, SwingEnd, t, 0f));
            kgrip += Dir(kang + 90f) * (bladeShift * onLine);
            kang += bladeTurn * onLine;
            if (p.out_ > 0.001f || t >= DrawOut) SwordQuad(kgrip, kang, 0f, Color.white, y + 0.003f, clipTo);
            End(ref katana);
            if (p.out_ > 0.001f || t >= DrawOut) Emit(katana, katanaMat, now);

            // --- glow: blade energy, trail, particles, lightning, flashes
            Begin();
            float eyeA = R(PreFrom, PreFrom + 0.5f, t) * (1f - R(FinalEnd, FinalEnd + 0.3f, t));
            if (eyeA > 0f)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 eye = SpriteOffset + new Vector2(side * 0.09f - 0.012f, EyeY);
                    Dot(eye, 0.09f, new Color(1f, 0.1f, 0.2f, 0.9f * eyeA * (0.8f + 0.2f * Mathf.Sin(t * 17f))), y + 0.0062f);
                    Dot(eye, 0.035f, new Color(1f, 0.85f, 0.88f, eyeA), y + 0.0064f);
                }
            Vector2 bladeA = BladeAt(kgrip, kang, 0.26f), bladeB = BladeAt(kgrip, kang, 0.99f);
            if (p.energy > 0f)
            {
                // red charge running from the guard to the tip, then pulsing along the edge
                float run = Mathf.Clamp01((t - EnergyAt) / 1.6f);
                float pulse = 0.75f + 0.25f * Mathf.Sin(t * 11f);
                float sEnd = Mathf.Lerp(0.26f, 0.99f, run);
                Vector2 e = BladeAt(kgrip, kang, sEnd);
                const int NS = 12;
                for (int i = 0; i < NS; i++)
                {
                    float sa = Mathf.Lerp(0.26f, sEnd, i / (float)NS), sb = Mathf.Lerp(0.26f, sEnd, (i + 1) / (float)NS);
                    Vector2 a0 = BladeAt(kgrip, kang, sa), a1 = BladeAt(kgrip, kang, sb);
                    Seg(a0, a1, 0.12f, new Color(1f, 0.08f, 0.18f, 0.55f * p.energy * pulse), y + 0.004f);
                    Seg(a0, a1, 0.035f, new Color(1f, 0.7f, 0.75f, 0.8f * p.energy), y + 0.0045f);
                }
                Dot(e, 0.26f, new Color(1f, 0.25f, 0.35f, 0.8f * (1f - Mathf.Clamp01((t - EnergyAt - 1.6f) / 0.4f)) * p.energy), y + 0.005f);
            }
            if (t > PushAt && t < PushAt + 0.4f) Dot(Mouth(p.sheathAng), 0.3f, new Color(0.8f, 0.6f, 1f, 1f - (t - PushAt) / 0.4f), y + 0.005f);
            // a white glint sliding down the blade
            if (t > GlintAt && t < GlintAt + 0.6f)
            {
                float gk = (t - GlintAt) / 0.6f;
                Dot(BladeAt(kgrip, kang, Mathf.Lerp(0.26f, 0.99f, gk)), 0.3f * Mathf.Sin(gk * Mathf.PI), new Color(1f, 1f, 1f, 1f), y + 0.006f);
            }
            // motion trail of the tip through every fast move
            Trail(y + 0.004f);
            foreach (P q in parts)
            {
                float a = 1f - q.age / q.life;
                Color c = q.c; c.a *= a;
                if (q.streak) Seg(q.p, q.p - q.v * q.stretch, q.size, c, y + 0.007f);
                else Dot(q.p, q.size * (1f + q.age), c, y + 0.007f);
            }
            End(ref glow);
            Emit(glow, glowMat, now);
            Begin();
            foreach (Bolt b in bolts)
            {
                float a = 1f - b.age / b.life;
                for (int i = 0; i < b.pts.Count - 1; i++)
                {
                    Seg(b.pts[i], b.pts[i + 1], b.width * 3f, new Color(b.c.r, b.c.g, b.c.b, 0.5f * a), y + 0.008f);
                    Seg(b.pts[i], b.pts[i + 1], b.width, new Color(1f, 0.9f, 0.92f, a), y + 0.0085f);
                }
            }
            // the last cut: a red beam tears in from the upper left to her blade, the cut-in's first shot continues it
            if (false)
            {
                float bk = Mathf.Clamp01((t - (FinalEnd - 0.1f)) / 0.12f);
                Vector2 end = tip;
                Vector2 start = end + new Vector2(-1f, 1.45f).normalized * vh * 3.2f;
                Vector2 head = Vector2.Lerp(start, end, Ease(bk));
                float wgrow = 0.25f + 0.55f * Ease((t - FinalEnd) / 0.4f);
                Seg(start, head, wgrow * 2.6f, new Color(1f, 0.08f, 0.2f, 0.55f), y + 0.0092f);
                Seg(start, head, wgrow, new Color(1f, 0.25f, 0.35f, 0.95f), y + 0.0094f);
                Seg(start, head, wgrow * 0.3f, new Color(1f, 0.92f, 0.94f, 1f), y + 0.0096f);
            }
            // flash: the whole view lifts toward red-white for an instant
            if (flash > 0.01f)
            {
                Vector2 c0 = new Vector2(cc.x - root.x, cc.z - root.z);
                Seg(c0 + new Vector2(-vw * 1.2f, 0f), c0 + new Vector2(vw * 1.2f, 0f), vh * 2.4f * 3f, new Color(1f, 0.35f, 0.4f, 0.35f * flash), y + 0.009f);
            }
            End(ref boltMesh);
            Emit(boltMesh, lineMat, now);
        }

        // the cut-in's first frame (IC_000, 960 x 408): a wide red blade from the top edge down to its tip, sparks there
        private static readonly Vector2 BeamTop = new Vector2(230f, -40f), BeamTip = new Vector2(380f, 244f), Sparks = new Vector2(408f, 240f);
        private const float BeamWidth = 150f, DarkFrom = 16.95f, BeamFrom = 17.02f, BeamLand = 17.2f;

        /// <summary>Screen-space finish of the stance, drawn under the cut-in: the world sinks toward black and the
        /// red blade of the cut-in's first shot slides in exactly where that shot has it (same zoom as the cut-in's
        /// fade-in), so the cut lands on a matching picture.</summary>
        // the close-up cut before the swing (after the reference): her face large, sparks streaming past, red
        // speed lines, then a white flash and a black silhouette before the world comes back for the last cut
        private const float CloseFrom = 16.15f, CloseTo = FlashAt + 0.07f;

        private static void StreakGUI(Vector2 a, Vector2 b, float w, Color c, Texture tex)
        {
            Vector2 d = b - a; float len = d.magnitude;
            if (len < 1f || c.a <= 0.003f) return;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Matrix4x4 saved = GUI.matrix;
            GUI.matrix = saved * Matrix4x4.TRS(new Vector3(a.x, a.y, 0f), Quaternion.Euler(0f, 0f, ang), Vector3.one);
            GUI.color = c;
            GUI.DrawTexture(new Rect(0f, -w * 0.5f, len, w), tex);
            GUI.matrix = saved;
            GUI.color = Color.white;
        }

        private void DrawCloseUp()
        {
            float sw = UI.screenWidth, sh = UI.screenHeight;
            float k = Mathf.Clamp01((t - CloseFrom) / (FlashAt - CloseFrom));
            float ink = t >= FlashAt ? 1f : 0f;
            // dark backdrop with a faint grey haze
            GUI.color = ink > 0f ? new Color(0.97f, 0.96f, 0.96f, 1f) : new Color(0.025f, 0.025f, 0.03f, 1f);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), BaseContent.WhiteTex);
            Vector2 pc = new Vector2(sw * (0.6f - 0.03f * k), sh * 0.56f);
            if (ink <= 0f)
            {
                GUI.color = new Color(0.45f, 0.45f, 0.5f, 0.28f);
                GUI.DrawTexture(new Rect(pc.x - sh * 0.9f, pc.y - sh * 0.9f, sh * 1.8f, sh * 1.8f), AcheronUltTex.Glow);
            }
            Texture face = PortraitsCache.Get(caster, new Vector2(512f, 512f), Rot4.East, new Vector3(0f, 0f, 0.3f), 1.6f, true, true, true, true, null, null, false, null);
            float size = sh * (1.32f + 0.14f * k);
            float jit = sh * 0.004f * Mathf.Sin(t * 53f) * k;                 // the wind shaking her
            Rect fr = new Rect(pc.x - size / 2f + jit, pc.y - size / 2f, size, size);
            if (face != null)
            {
                if (ink > 0f)
                {
                    GUI.color = Color.black;                                    // the ink frame: a black silhouette on white
                    GUI.DrawTexture(fr, face);
                }
                else
                {
                    GUI.color = new Color(1f, 0.1f, 0.2f, 0.9f);               // a red rim on her back side
                    GUI.DrawTexture(new Rect(fr.x - size * 0.013f, fr.y - size * 0.004f, fr.width, fr.height), face);
                    GUI.color = Color.white;
                    GenUI.DrawTextureWithMaterial(fr, face, TexUI.GrayscaleGUI);
                    GUI.color = new Color(1f, 1f, 1f, 0.2f);
                    GUI.DrawTexture(fr, face);
                }
            }
            // sparks streaming diagonally past on the wind, thickening as the moment builds
            int count = (int)(60 + 260 * k);
            for (int i = 0; i < count; i++)
            {
                float h1 = Mathf.Repeat(i * 0.6180339f, 1f), h2 = Mathf.Repeat(i * 0.7548776f + 0.3f, 1f), h3 = Mathf.Repeat(i * 0.5698403f, 1f);
                float speed = 0.6f + 1.1f * h3;
                float x = (Mathf.Repeat(h1 + t * speed * 0.7f, 1.2f) - 0.1f) * sw;
                float y = h2 * sh * 1.3f - (x / sw) * sh * 0.35f;
                float len = sh * (0.02f + 0.05f * h3) * (1f + 1.2f * k);
                Color c = ink > 0f ? new Color(0f, 0f, 0f, 0.8f) : (h3 > 0.6f ? new Color(1f, 0.15f, 0.25f, 0.85f) : new Color(1f, 0.95f, 0.96f, 0.75f));
                StreakGUI(new Vector2(x, y), new Vector2(x + len, y - len * 0.28f), sh * (0.003f + 0.004f * h3), c, AcheronUltTex.SparkStreak);
            }
            // red and white speed lines sweeping across
            float lines = Mathf.Clamp01((t - (CloseFrom + 0.3f)) / 0.45f);
            int nl = (int)(24 * lines);
            for (int i = 0; i < nl; i++)
            {
                float h1 = Mathf.Repeat(i * 0.381966f + 0.1f, 1f), h2 = Mathf.Repeat(i * 0.7548776f, 1f);
                float x = (Mathf.Repeat(h1 + t * (1.8f + 1.4f * h2), 2.4f) - 1.2f) * sw;
                float y = sh * (0.1f + 0.85f * h2);
                float len = sw * (0.35f + 0.6f * h2) * lines;
                float wd = sh * (0.004f + 0.018f * h1) * (0.4f + lines);
                Color c = ink > 0f ? new Color(0f, 0f, 0f, 0.9f) : ((i % 3 == 0) ? new Color(1f, 0.95f, 0.95f, 0.6f) : new Color(1f, 0.08f, 0.2f, 0.85f));
                StreakGUI(new Vector2(x, y), new Vector2(x + len, y + len * 0.03f), wd, c, BaseContent.WhiteTex);
            }
            // the cut in: a white pop; the build to the flash: the frame washes toward white
            float pop = Mathf.Exp(-(t - CloseFrom) / 0.05f) + (ink > 0f ? 0f : Mathf.Clamp01((t - (FlashAt - 0.06f)) / 0.06f));
            if (pop > 0.01f)
            {
                GUI.color = new Color(1f, 0.96f, 0.96f, Mathf.Clamp01(pop));
                GUI.DrawTexture(new Rect(0f, 0f, sw, sh), BaseContent.WhiteTex);
            }
            GUI.color = Color.white;
        }

        public void DrawGUI()
        {
            if (!done && Event.current.type == EventType.Repaint && t >= CloseFrom && t < CloseTo) { DrawCloseUp(); return; }
            if (done || t < DarkFrom || Event.current.type != EventType.Repaint) return;
            float sw = UI.screenWidth, sh = UI.screenHeight;
            float dark = Ease((t - DarkFrom) / 0.4f) * 0.93f;
            GUI.color = new Color(0.02f, 0.018f, 0.022f, dark);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), BaseContent.WhiteTex);
            if (t < BeamFrom) { GUI.color = Color.white; return; }
            // the cut-in's cover rect at its fade-in zoom
            float zoom = 1.02f * (1f + 0.22f * (1f - Ease((t - Length) / 0.4f)));
            float aspect = 960f / 408f;
            float w = sw, h = sw / aspect;
            if (h < sh) { h = sh; w = sh * aspect; }
            w *= zoom; h *= zoom;
            Vector2 c = new Vector2(sw * 0.5f, sh * 0.5f);
            System.Func<Vector2, Vector2> px = delegate(Vector2 q) { return new Vector2(c.x + (q.x / 960f - 0.5f) * w, c.y + (q.y / 408f - 0.5f) * h); };
            float k = Ease((t - BeamFrom) / (BeamLand - BeamFrom));
            // once the cut-in is running its blade slides right and down; this one slides with it and fades out
            float cf = Mathf.Max(0f, t - Length) * 30f;
            Vector2 slide = new Vector2(30.5f, 12.5f) * cf;
            float beamA = 1f - Ease((t - Length) / 0.35f);
            if (beamA <= 0.01f) { GUI.color = Color.white; return; }
            Vector2 top = px(BeamTop + slide), tip = px(BeamTip + slide);
            Vector2 dir = (tip - top).normalized;
            Vector2 head = Vector2.Lerp(top - dir * sh * 0.6f, tip, k);
            float len = (head - (top - dir * sh * 0.6f)).magnitude;
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            float bw = BeamWidth / 408f * h;
            Vector2 mid = (head + (top - dir * sh * 0.6f)) * 0.5f;
            Rect band = new Rect(mid.x - len * 0.5f, mid.y - bw * 0.5f, len, bw);
            Matrix4x4 saved = GUI.matrix;
            GUIUtility.RotateAroundPivot(ang, mid);
            GUI.color = new Color(0.62f, 0.02f, 0.1f, 0.45f * beamA);
            GUI.DrawTexture(new Rect(band.x, band.y - bw * 0.25f, band.width, bw * 1.5f), BaseContent.WhiteTex);   // a darker fringe
            GUI.color = new Color(1f, 0.11f, 0.26f, beamA);
            GUI.DrawTexture(band, BaseContent.WhiteTex);
            GUI.color = new Color(1f, 0.85f, 0.88f, 0.9f * beamA);
            GUI.DrawTexture(new Rect(band.x, band.yMax - bw * 0.06f, band.width, bw * 0.05f), BaseContent.WhiteTex);   // the hot edge
            GUI.matrix = saved;
            // sparks bursting where it lands
            if (k > 0.85f)
            {
                float e = Mathf.Clamp01((t - BeamLand) / 0.25f);
                Vector2 sp = px(Sparks + slide);
                float r = sh * (0.08f + 0.18f * e);
                GUI.color = new Color(1f, 0.95f, 0.9f, (1f - 0.5f * e) * beamA);
                GUI.DrawTexture(new Rect(sp.x - r, sp.y - r, r * 2f, r * 2f), AcheronUltTex.Glow);
                for (int i = 0; i < 9; i++)
                {
                    float a = -70f + i * 18f + Mathf.Sin(i * 7.3f) * 8f;
                    float l = sh * (0.12f + 0.2f * e) * (0.6f + 0.4f * Mathf.Abs(Mathf.Sin(i * 3.1f)));
                    Matrix4x4 m2 = GUI.matrix;
                    GUIUtility.RotateAroundPivot(a, sp);
                    GUI.color = new Color(1f, 0.85f, 0.75f, 0.8f * (1f - e) * beamA);
                    GUI.DrawTexture(new Rect(sp.x, sp.y - sh * 0.004f, l, sh * 0.008f), AcheronUltTex.SparkStreak);
                    GUI.matrix = m2;
                }
                // the impact lifts the whole frame for an instant
                GUI.color = new Color(1f, 0.9f, 0.92f, 0.35f * Mathf.Exp(-(t - BeamLand) / 0.06f));
                GUI.DrawTexture(new Rect(0f, 0f, sw, sh), BaseContent.WhiteTex);
            }
            GUI.color = Color.white;
        }

        private void Trail(float y)
        {
            const int N = 14;
            const float span = 0.13f;
            Vector2 prevA = Vector2.zero, prevB = Vector2.zero;
            float speed = 0f;
            for (int i = 0; i <= N; i++)
            {
                float s = t - span * i / N;
                Pose q = PoseAt(s);
                Vector2 g, tp;
                if (s < DrawOut) { g = HipHilt - Dir(q.sheathAng) * (q.out_ * OutDist); tp = BladeAt(g, q.sheathAng, 0.99f); }
                else Blade(q, out g, out tp);
                Vector2 a = Vector2.Lerp(g, tp, 0.35f);
                if (i == 1) speed = (tp - prevB).magnitude / (span / N);
                if (i > 0)
                {
                    float k = Mathf.Clamp01((speed - 4f) / 10f);
                    if (k > 0f)
                    {
                        float fade = 1f - i / (float)N;
                        Color c = new Color(1f, 0.2f + 0.6f * fade, 0.3f + 0.5f * fade, 0.85f * fade * k);
                        int v = V.Count;
                        V.Add(W(prevA, y)); V.Add(W(prevB, y)); V.Add(W(tp, y)); V.Add(W(a, y));
                        U.Add(new Vector2(0.5f, 0.5f)); U.Add(new Vector2(0.5f, 0.5f)); U.Add(new Vector2(0.5f, 0.5f)); U.Add(new Vector2(0.5f, 0.5f));
                        C.Add(c); C.Add(c); C.Add(c); C.Add(c);
                        I.Add(v); I.Add(v + 2); I.Add(v + 1); I.Add(v); I.Add(v + 3); I.Add(v + 2);
                    }
                }
                prevA = a; prevB = tp;
            }
        }

        private static Vector2 Rot(Vector2 q, Vector2 pivot, float deg)
        {
            Vector2 d = Dir(deg);
            Vector2 r = q - pivot;
            return pivot + new Vector2(r.x * d.x - r.y * d.y, r.x * d.y + r.y * d.x);
        }

        // everything is recorded into a command buffer that runs after the camera's image effects (the grayscale)
        private static UnityEngine.Rendering.CommandBuffer cmd;
        private static Camera cmdCam;
        private static int emitOrder;
        private static void BeginCommands()
        {
            emitOrder = 0;
#if WAYLITH
            return;
#endif
            Camera cam = Find.Camera;
            if (cmd == null) { cmd = new UnityEngine.Rendering.CommandBuffer(); cmd.name = "AcheronPrep"; }
            if (cmdCam != cam)
            {
                if (cmdCam != null) cmdCam.RemoveCommandBuffer(UnityEngine.Rendering.CameraEvent.AfterImageEffects, cmd);
                cmdCam = cam;
                if (cam != null) cam.AddCommandBuffer(UnityEngine.Rendering.CameraEvent.AfterImageEffects, cmd);
            }
            cmd.Clear();
        }

        public static void StopCommands()
        {
            if (cmdCam != null && cmd != null) cmdCam.RemoveCommandBuffer(UnityEngine.Rendering.CameraEvent.AfterImageEffects, cmd);
            cmdCam = null;
            if (cmd != null) cmd.Clear();
        }

        private static void Emit(Mesh m, Material mat, bool now)
        {
#if WAYLITH
            // RimWorld 1.7 has no command buffers: queue with the map, in call order, over the grey (queue 4400)
            if (m == null || mat == null) return;
            Graphics.DrawMesh(m, Matrix4x4.identity, mat, 0, null, 0, null, UnityEngine.Rendering.ShadowCastingMode.Off, false, 4800 + Mathf.Min(emitOrder++, 190));
#else
            if (m == null || mat == null || cmd == null) return;
            cmd.DrawMesh(m, Matrix4x4.identity, mat, 0, 0);
#endif
        }
    }
}
