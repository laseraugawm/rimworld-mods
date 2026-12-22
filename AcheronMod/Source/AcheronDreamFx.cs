// Acheron's Blade and Coat - the Dream ultimate's picture: a staged scene in a 3D space of its own, drawn over the map.
//  Time stops. On the field she draws and holds the blade high; a red ring runs out of her, the field darkens, a red silk
//  sheet sweeps across - and behind it the world is another: a black mirror sea under a giant black hole. The creatures in
//  reach have been pulled in and stand far off before her under the hole. The scene has its own perspective camera (C#
//  projects every point; the sea and sky are ray-traced in AcheronDreamSea with the same camera), she and they are flat
//  sprites standing in it (cards turned to the camera), with reflections in the water. Shot by shot:
//    wait 1   low beside her, she large on the left, blade levelled; they small on the horizon, marked red
//    attack 1 she whirls, one great cut flies out over the water to them; cut to behind her: the flower opens on them
//    attack 2 wide from the side: she runs straight through them; cut to above and behind her: the flower
//    attack 3 high and wide: she leaps back at them, one enormous cut, lightning, glass; cut close on her
//    finale   one cut; far behind her the hole stands whole behind them, beams go through it, it fills with red crystal
//             and breaks: white, black shards, red space, white - and the field is back.
//  Her motion is a keyframed puppet (her portrait on a bendable grid); every layer is built flat in her own 2D frame and then
//  set on the stage (Place). Everything runs in real seconds.
using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    public partial class AcheronSlashFx
    {
        private static readonly List<Dream> dreams = new List<Dream>();
        private static readonly Batch seaB = new Batch(), lilyB = new Batch(), cutB = new Batch(), dburstB = new Batch(), trailB = new Batch(), dslashB = new Batch();
        private static Mesh seaMesh, lilyMesh, cutMesh, dburstMesh, trailMesh, dslashMesh;
        private static readonly Batch clipB = new Batch(), gradeB = new Batch();
        private static Material gradeMat; private static Mesh gradeMesh;
        private static Mesh clipMesh;
        private static Material clipFxMat;
        private static Material cutMat, dburstMat, trailMat, dslashMat;
        /// <summary>Which of the nine first attacks is used (0..8); -acherona1vars plays them all, one after the other.</summary>
        public static int FirstVar = 5;
        private static readonly bool a1Vars = GenCommandLine.CommandLineArgPassed("acherona1vars");
        private static Material seaMat, petalMat;
        private static bool dreamMatsTried;
        private static readonly bool dreamShots = GenCommandLine.CommandLineArgPassed("acherontestdream") && GenCommandLine.CommandLineArgPassed("acherontestshots");
        private static readonly bool dreamAuto = GenCommandLine.CommandLineArgPassed("acherontestdream");
        private static readonly bool dreamVars = GenCommandLine.CommandLineArgPassed("acherondreamvars");
        /// <summary>Which of the nine opening draws the ultimate uses (0..8).</summary>
        public static int DreamIntroVariant = 0;

        /// <summary>The ultimate's hooks: pull() when the stage opens - the creatures pulled in (already moved next to her on the
        /// map), in the order they stand before her; strike(attack, hit, pawn) one blow on one of them (every blow lands on all
        /// of them); finale() the last blow; end() when the field is back.</summary>
        public class DreamHooks
        {
            public Func<List<Pawn>> pull;
            public Action<int, int, Pawn> strike;
            public Action finale;
            public Action end;
        }

        public static void StartDream(Map map, Pawn caster, DreamHooks hooks)
        {
            EnsureDreamMats();
            dreams.Add(new Dream(map, caster, hooks));
        }

        public static bool DreamActive { get { return dreams.Count > 0; } }
        /// <summary>The scene covers the current map: the map's own labels are not drawn.</summary>
        public static bool DreamStage
        {
            get { for (int i = 0; i < dreams.Count; i++) if (dreams[i].OnStage && dreams[i].map == Find.CurrentMap) return true; return false; }
        }

        private static float DreamFactor { get { return dreams.Count > 0 ? 0.001f : 1f; } }

        private static bool DreamHides(Pawn p)
        {
            for (int i = 0; i < dreams.Count; i++) if (dreams[i].caster == p) return true;
            return false;
        }

        private static void EnsureDreamMats()
        {
            if (dreamMatsTried) return;
            dreamMatsTried = true;
            if (AcheronShaders.DreamSeaShader != null) seaMat = new Material(AcheronShaders.DreamSeaShader);
            if (AcheronShaders.DreamCutShader != null) cutMat = new Material(AcheronShaders.DreamCutShader);
            if (AcheronShaders.DreamBurstShader != null) dburstMat = new Material(AcheronShaders.DreamBurstShader);
            if (AcheronShaders.DreamTrailShader != null) trailMat = new Material(AcheronShaders.DreamTrailShader);
            if (AcheronShaders.DreamSlashShader != null) dslashMat = new Material(AcheronShaders.DreamSlashShader);
            if (AcheronShaders.ClipFxShader != null) clipFxMat = new Material(AcheronShaders.ClipFxShader);
            if (AcheronShaders.DreamGradeShader != null) { gradeMat = new Material(AcheronShaders.DreamGradeShader); gradeMat.renderQueue = 4799; }
            if (AcheronShaders.PetalShader != null)
            {
                Texture2D atlas = ContentFinder<Texture2D>.Get("Things/Acheron/Fx/LilyAtlas", false);
                if (atlas != null) { petalMat = new Material(AcheronShaders.PetalShader); petalMat.mainTexture = atlas; }
            }
            if (seaMat == null) Log.Warning("[Acheron] dream ultimate: sea shader missing, the field is only darkened.");
            if (petalMat == null) Log.Warning("[Acheron] dream ultimate: petal shader or atlas missing, flowers are drawn plain.");
        }

        private static void UpdateDreams()
        {
            bool paused = Find.TickManager == null || Find.TickManager.Paused;
            float dt = paused ? 0f : Mathf.Min(Time.deltaTime, 0.05f);
            if (dreamShots) dt = Mathf.Min(dt, dreamVars || a1Vars ? 0.012f : 0.034f);
            for (int i = dreams.Count - 1; i >= 0; i--)
            {
                Dream d = dreams[i];
                try { d.Advance(dt); }
                catch (Exception e) { Log.Error("[Acheron] dream ultimate failed: " + e); d.Abort(); }
                if (d.Over || d.map == null || d.map.Disposed) { d.Finish(); dreams.RemoveAt(i); }
            }
        }

        /// <summary>The button while she waits (MapComponentOnGUI): a dark round button with a broken white ring and an E key
        /// cap in the middle, three small marks under it for the three cuts. Click it, or press E (Space / Enter also work).</summary>
        public static void DreamGUI(Map map)
        {
            Dream d = null;
            for (int i = 0; i < dreams.Count; i++) if (dreams[i].map == map && dreams[i].Waiting) d = dreams[i];
            if (d == null) return;
            Event e = Event.current;
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.E || e.keyCode == KeyCode.Space || e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
            {
                d.Press(); e.Use(); return;
            }
            if (e.type != EventType.Repaint && e.type != EventType.MouseDown && e.type != EventType.MouseUp) return;
            EnsureButtonTex();
            float appear = Mathf.Clamp01(d.WaitTime / 0.3f);
            float ease = 1f - (1f - appear) * (1f - appear) * (1f - appear);
            float size = 92f * (0.86f + 0.14f * ease);
            Vector2 c = new Vector2(UI.screenWidth * 0.5f, UI.screenHeight * 0.76f);
            Rect r = new Rect(c.x - size * 0.5f, c.y - size * 0.5f, size, size);
            bool over = Mouse.IsOver(r);
            float breathe = 0.5f + 0.5f * Mathf.Sin(d.WaitTime * 3.2f);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, appear);
            GUI.DrawTexture(r, btnDisc);
            // the ring breathes a little (brighter under the mouse)
            GUI.color = new Color(1f, 1f, 1f, appear * (0.82f + 0.18f * breathe + (over ? 0.1f : 0f)));
            GUI.DrawTexture(r, btnRing);
            // the key cap
            float k = size * 0.36f;
            Rect kr = new Rect(c.x - k * 0.5f, c.y - k * 0.5f, k, k);
            GUI.color = new Color(1f, 1f, 1f, appear);
            GUI.DrawTexture(kr, btnKey);
            GUI.color = new Color(0.05f, 0.04f, 0.05f, appear);
            Text.Font = GameFont.Medium; Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(new Rect(kr.x, kr.y + 1f, kr.width, kr.height), "E");
            Text.Font = GameFont.Small; Text.Anchor = TextAnchor.UpperLeft;
            // three marks: the cuts done, the one now, the ones to come
            for (int i = 0; i < 3; i++)
            {
                Rect pr = new Rect(c.x - 19f + i * 15f, r.yMax + 8f, 8f, 3f);
                Color pc = i < d.NextAttack ? new Color(0.92f, 0.16f, 0.24f, appear) : i == d.NextAttack ? new Color(1f, 0.95f, 0.92f, appear * (0.6f + 0.4f * breathe)) : new Color(1f, 1f, 1f, appear * 0.25f);
                Widgets.DrawBoxSolid(pr, pc);
            }
            GUI.color = old;
            if (Widgets.ButtonInvisible(r)) d.Press();
        }

        private static Texture2D btnDisc, btnRing, btnKey;
        private static void EnsureButtonTex()
        {
            if (btnDisc != null) return;
            const int N = 192;
            btnDisc = new Texture2D(N, N, TextureFormat.RGBA32, false); btnRing = new Texture2D(N, N, TextureFormat.RGBA32, false);
            Color[] dp = new Color[N * N], rp = new Color[N * N];
            float R = N * 0.5f;
            // the ring is broken in four places, on the diagonals but not evenly, like a worn dial
            float[] gaps = { 48f, 138f, 226f, 318f };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = x + 0.5f - R, dy = y + 0.5f - R, dd = Mathf.Sqrt(dx * dx + dy * dy) / R;
                    // disc: dark, a touch of crimson, darker toward the middle, soft edge
                    float da = Mathf.Clamp01((0.9f - dd) / 0.025f);
                    float shade = Mathf.Lerp(0.07f, 0.13f, dd);
                    dp[y * N + x] = new Color(shade * 1.2f, shade * 0.8f, shade * 0.86f, da * 0.82f);
                    // ring
                    float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg; if (ang < 0f) ang += 360f;
                    float gap = 1f;
                    for (int g = 0; g < gaps.Length; g++) { float q = Mathf.Abs(Mathf.DeltaAngle(ang, gaps[g])); gap = Mathf.Min(gap, Mathf.Clamp01((q - 6.5f) / 1.5f)); }
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(dd - 0.86f) / 0.028f);
                    rp[y * N + x] = new Color(1f, 0.98f, 0.97f, ring * ring * (3f - 2f * ring) * gap);
                }
            btnDisc.SetPixels(dp); btnDisc.Apply(); btnRing.SetPixels(rp); btnRing.Apply();
            const int K = 64;
            btnKey = new Texture2D(K, K, TextureFormat.RGBA32, false);
            Color[] kp = new Color[K * K];
            for (int y = 0; y < K; y++)
                for (int x = 0; x < K; x++)
                {
                    // a rounded square cap with one corner clipped, like a key label
                    float cx = Mathf.Abs(x + 0.5f - K * 0.5f), cy = Mathf.Abs(y + 0.5f - K * 0.5f);
                    float rr = 7f, hx = K * 0.5f - 1.5f;
                    float qx = Mathf.Max(cx - (hx - rr), 0f), qy = Mathf.Max(cy - (hx - rr), 0f);
                    float sd = Mathf.Sqrt(qx * qx + qy * qy) - rr;
                    float a = Mathf.Clamp01(0.5f - sd);
                    if (x + (K - 1 - y) < 10f) a *= Mathf.Clamp01(x + (K - 1 - y) - 9f);   // top-left corner clipped
                    kp[y * K + x] = new Color(0.97f, 0.96f, 0.95f, a);
                }
            btnKey.SetPixels(kp); btnKey.Apply();
            btnDisc.filterMode = btnRing.filterMode = btnKey.filterMode = FilterMode.Bilinear;
        }

        private static void BuildDreams(float y)
        {
            for (int i = 0; i < dreams.Count; i++) if (dreams[i].map == Find.CurrentMap) dreams[i].Build(y);
        }

        private static void EmitSea()
        {
            if (seaMat != null) seaMat.SetFloat("_Now", Time.realtimeSinceStartup % 1000f);
            if (petalMat != null) petalMat.SetFloat("_Now", Time.realtimeSinceStartup % 1000f);
            Emit(seaB, ref seaMesh, seaMat);
            if (dreams.Count == 0) foeEmit.Clear();
            for (int i = 0; i < foeEmit.Count; i++) Emit(foeEmit[i].b, ref foeEmit[i].mesh, foeEmit[i].mat);
        }

        private static void EmitLilies() { Emit(lilyB, ref lilyMesh, petalMat); }
        /// <summary>The first attack clip's effects, over everything of the Dream.</summary>
        private static void EmitClipFx() { Emit(clipB, ref clipMesh, clipFxMat); }
        /// <summary>The strongest hit's grade (negative, black and white, grey) over everything of the Dream: last, read
        /// back through the shader's GrabPass (its queue, 4799, is written into the shader).</summary>
        private static void EmitGrade()
        {
            if (gradeB.v.Count == 0 || gradeMat == null) return;
            if (gradeMesh == null) { gradeMesh = new Mesh(); gradeMesh.MarkDynamic(); }
            gradeMesh.Clear();
            gradeMesh.SetVertices(gradeB.v); gradeMesh.SetUVs(0, gradeB.u); gradeMesh.SetColors(gradeB.c); gradeMesh.SetTriangles(gradeB.i, 0);
            gradeMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            Graphics.DrawMesh(gradeMesh, Matrix4x4.identity, gradeMat, 0, null, 0, null, UnityEngine.Rendering.ShadowCastingMode.Off, false, 4799);
        }

        // ================================================================ keyframes
        private class Track
        {
            private readonly List<float> ts = new List<float>(), vs = new List<float>();
            private readonly List<int> es = new List<int>();
            /// <summary>Key at time t with value v; e = easing into it: 0 smooth, 1 snap (ease out), 2 ease in, 3 linear, 4 overshoot.</summary>
            public Track K(float t, float v, int e = 0) { ts.Add(t); vs.Add(v); es.Add(e); return this; }
            public void Clear() { ts.Clear(); vs.Clear(); es.Clear(); }
            public bool Empty { get { return ts.Count == 0; } }
            public float At(float t)
            {
                if (ts.Count == 0) return 0f;
                if (t <= ts[0]) return vs[0];
                for (int i = 1; i < ts.Count; i++)
                    if (t < ts[i]) return Mathf.LerpUnclamped(vs[i - 1], vs[i], Ease((t - ts[i - 1]) / Mathf.Max(1e-4f, ts[i] - ts[i - 1]), es[i]));
                return vs[vs.Count - 1];
            }
        }

        private static float Ease(float k, int e)
        {
            k = Mathf.Clamp01(k);
            switch (e)
            {
                case 1: { float q = 1f - k; return 1f - q * q * q * q; }
                case 2: return k * k * k;
                case 3: return k;
                case 4: { const float c1 = 1.70158f, c3 = c1 + 1f; float q = k - 1f; return 1f + c3 * q * q * q + c1 * q * q; }
                case 5: return k >= 1f ? 1f : 0f;
                default: return k * k * (3f - 2f * k);
            }
        }

        /// <summary>One move: her body (offset, lean, crouch, horizontal scale for spins and stretch, lift), how far she has gone
        /// toward where she stands to cut (dash 0..1), the blade's angle (east-facing; mirrored when she faces west), whether the
        /// blade is out, her back turned; the cuts (when the trail is drawn) and the hits.</summary>
        private class Act
        {
            public float len;
            public readonly Track ox = new Track(), oy = new Track(), lean = new Track(), crouch = new Track(), sx = new Track(), lift = new Track(), dash = new Track(), ang = new Track(), out_ = new Track(), back = new Track();
            public readonly Track vis = new Track(), after = new Track(), run = new Track();   // run: which way along x her after-images run (0: where she faces)
              // vis: how much of her is drawn (0: too fast to be seen); after: her after-images (0..1 leaving, -1..0 arriving)
            public readonly Track yaw = new Track(), hx = new Track(), hy = new Track(), hz = new Track();   // the blade out of her card's plane, her hand moved (AcheronBlade3D.cs)
            public readonly Track edge = new Track(), shorten = new Track();   // edge 0 down, 1 up (turned about the blade's axis); shorten 0 full length .. 0.75 pointing at the camera
            public readonly List<DCut> cuts = new List<DCut>();
            public readonly List<DHit> hits = new List<DHit>();
        }
        private class DCut { public float t0, t1, reach, width; public int seed; public bool big; }
        private class DHit { public float t; public int kind, index; public bool done; }   // kind 0 strike, 1 strike + flower, 2 area, 3 finale

        // the first waiting stance: leaning in a little, the blade levelled at them
        private const float StLean = 8f, StCrouch = 0.9f, StAng = 13f;

        private static Act MakeStance(Act a, float t)
        {
            a.ox.K(t, 0f); a.oy.K(t, 0f); a.lean.K(t, StLean); a.crouch.K(t, StCrouch); a.sx.K(t, 1f); a.lift.K(t, 0f); a.dash.K(t, 0f); a.out_.K(t, 1f); a.back.K(t, 0f);
            return a;
        }

        // ================================================================ the ultimate
        /// <summary>A pulled-in creature standing on the stage: its portrait (or body texture) on a card facing the camera.</summary>
        private class Foe
        {
            public Pawn pawn;
            public Vector3 pos;          // on the stage
            public Texture tex;
            public Material mat;
            public readonly Batch b = new Batch();
            public Mesh mesh;
            public float size = 2f, feet = -0.62f;   // card size and where its feet are (card units from its middle)
            public float hitAt = -9f;
            public int seed;
        }
        private static readonly List<Foe> foeEmit = new List<Foe>();

        private partial class Dream
        {
            public readonly Map map;
            public readonly Pawn caster;
            private readonly DreamHooks hooks;
            private readonly System.Random rng;
            private readonly int seed;
            private enum Ph { Intro, Wait, Attack, Finale, Done }
            private Ph ph = Ph.Intro;
            private float t, pt;                 // total and phase time (real seconds)
            private int attack;                  // the next / current attack (0..2)
            private Act act;
            private bool pressed;
            private readonly Vector2 basePos;    // where she stands on the map (the intro plays there)
            private bool stage;                  // false: still on the field; true: the 3D stage
            private float herX, herX0, herX1, herZ;   // where she is on the stage (x runs from her to the pulled-in enemies)
            private int face = 1;                // which way along x she faces
            private const float E = 13f;         // where the pulled-in enemies stand
            private readonly List<Foe> foes = new List<Foe>();
            public bool Over { get { return ph == Ph.Done; } }
            public bool OnStage { get { return stage && ph != Ph.Done && !(ph == Ph.Finale && pt > 3.45f); } }
            public bool Waiting { get { return ph == Ph.Wait; } }
            public float WaitTime { get { return ph == Ph.Wait ? pt : 0f; } }
            public int NextAttack { get { return attack; } }

            private const float IntroLen = 2.05f, StageAt = 1.69f, FinaleLen = 3.7f;

            private class Slash { public Vector3 w; public float ang, born, life, scale, back = -1f; public int seed; }
            private class Dash { public Vector3 w; public Vector2 off; public float ang, len, wid, born, life, speed; public bool core; }
            private class Spikes { public Vector3 w; public float axis, born, life, size, flat = 1f; public int seed; public bool mark = true; }
            private class Shard { public Vector2 c, v; public float born, life, size, spin, rate; public Vector2[] pts; public int kind; }
            private readonly List<Slash> slashes = new List<Slash>();
            private readonly List<Dash> dashes = new List<Dash>();
            private readonly List<Spikes> bursts = new List<Spikes>();
            private readonly List<Shard> shards = new List<Shard>();
            private const float CutWide = 0.10f, CutClose = 0.34f;     // an attack's two cuts: to the wide side view, then close on the one struck
            private int slashN;
            private float flashWhite, flashRed, camShake;
            private float burstAt = 0.3f;
            private int variant = DreamIntroVariant;

            public Dream(Map map, Pawn caster, DreamHooks hooks)
            {
                this.map = map; this.caster = caster; this.hooks = hooks;
                rng = new System.Random(Rand.Int);
                seed = rng.Next(1, 9999);
                basePos = Flat(caster.DrawPos);
                PreparePortrait(caster, Rot4.East);
                PreparePortrait(caster, Rot4.North);
                act = MakeIntro();
            }

            private float F(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

            public void Press() { if (ph == Ph.Wait) pressed = true; }
            public void Abort() { ph = Ph.Done; }
            public void Finish()
            {
                if (finished) return;
                finished = true;
                CloseClip();
                for (int i = 0; i < foes.Count; i++)
                {
                    if (foes[i].mat != null) UnityEngine.Object.Destroy(foes[i].mat);
                    if (foes[i].mesh != null) UnityEngine.Object.Destroy(foes[i].mesh);
                    RenderTexture rt = foes[i].tex as RenderTexture;
                    if (rt != null) { rt.Release(); UnityEngine.Object.Destroy(rt); }
                }
                foeEmit.Clear();
                if (hooks.end != null) { try { hooks.end(); } catch (Exception e) { Log.Error("[Acheron] dream ultimate end failed: " + e); } }
            }
            private bool finished;

            // ------------------------------------------------ the moves
            private Act MakeIntro()
            {
                Act a = new Act { len = IntroLen };
                a.oy.K(0f, 0f); a.dash.K(0f, 0f); a.back.K(0f, 0f);
                float off = IntroDraw(a, variant);
                // every draw ends with the blade held high, up on her toes, while the world changes round her; then (behind the
                // silk) she settles into the first stance
                a.lean.K(1.55f, -11f).K(1.7f, StLean);
                a.crouch.K(1.55f, 1.04f).K(1.7f, StCrouch);
                a.lift.K(1.5f, 0.24f).K(1.7f, 0f);
                a.ang.K(1.55f, 96f + off).K(1.7f, StAng + off);
                return a;
            }

            /// <summary>The opening draw, nine ways (one look, nine motions). Keys up to ~0.85 s, ending blade high (96 + the
            /// returned whole turns), leaning back (-11), up (crouch 1.04, lift 0.2), ox 0, sx 1.</summary>
            private float IntroDraw(Act a, int v)
            {
                switch (v)
                {
                    case 1:   // 일섬: crouch, blink straight through with a flat cut, blink back
                        a.ox.K(0f, 0f).K(0.16f, 0f).K(0.26f, 1.4f, 1).K(0.56f, 1.4f).K(0.66f, 0f, 1);
                        a.sx.K(0f, 1f).K(0.16f, 1f).K(0.2f, 1.4f).K(0.28f, 1f).K(0.56f, 1f).K(0.6f, 1.3f).K(0.68f, 1f);
                        a.ang.K(0f, -110f).K(0.16f, -116f).K(0.30f, 18f, 1).K(0.52f, 38f).K(0.8f, 96f);
                        a.lean.K(0f, 0f).K(0.16f, 14f).K(0.30f, 26f, 1).K(0.52f, 12f).K(0.8f, -11f);
                        a.crouch.K(0f, 1f).K(0.16f, 0.8f).K(0.30f, 0.84f).K(0.52f, 0.9f).K(0.8f, 1.04f);
                        a.lift.K(0f, 0f).K(0.6f, 0f).K(0.85f, 0.2f);
                        a.out_.K(0f, 0f).K(0.14f, 0f).K(0.16f, 1f);
                        a.cuts.Add(new DCut { t0 = 0.16f, t1 = 0.30f, reach = 1.9f, width = 1.1f, seed = seed + 1, big = true });
                        burstAt = 0.22f; return 0f;
                    case 2:   // 회전 발도: one full turn, the blade drawing a whole circle round her
                        a.ox.K(0f, 0f);
                        a.sx.K(0f, 1f).K(0.12f, 1f).K(0.2f, 0.1f).K(0.28f, -1f).K(0.36f, 0.1f).K(0.44f, 1f);
                        a.ang.K(0f, -110f).K(0.14f, -114f).K(0.44f, 250f, 3).K(0.75f, 456f);
                        a.lean.K(0f, 0f).K(0.12f, 6f).K(0.44f, -6f).K(0.75f, -11f);
                        a.crouch.K(0f, 1f).K(0.12f, 0.86f).K(0.3f, 0.95f).K(0.44f, 1.02f).K(0.75f, 1.04f);
                        a.lift.K(0f, 0f).K(0.22f, 0.16f).K(0.44f, 0.1f).K(0.75f, 0.2f);
                        a.out_.K(0f, 0f).K(0.12f, 0f).K(0.14f, 1f);
                        a.cuts.Add(new DCut { t0 = 0.14f, t1 = 0.44f, reach = 1.7f, width = 1f, seed = seed + 1 });
                        burstAt = 0.3f; return 360f;
                    case 3:   // 십자: a rising cut, over the top, a falling cut across it
                        a.ox.K(0f, 0f); a.sx.K(0f, 1f);
                        a.ang.K(0f, -110f).K(0.12f, -114f).K(0.24f, 60f, 1).K(0.32f, 150f).K(0.42f, -50f, 1).K(0.78f, 96f);
                        a.lean.K(0f, 0f).K(0.12f, 8f).K(0.24f, -2f, 1).K(0.32f, -8f).K(0.42f, 20f, 1).K(0.78f, -11f);
                        a.crouch.K(0f, 1f).K(0.12f, 0.86f).K(0.24f, 1.02f, 1).K(0.32f, 1f).K(0.42f, 0.82f, 1).K(0.78f, 1.04f);
                        a.lift.K(0f, 0f).K(0.24f, 0.1f).K(0.32f, 0.15f).K(0.42f, 0f).K(0.78f, 0.2f);
                        a.out_.K(0f, 0f).K(0.1f, 0f).K(0.12f, 1f);
                        a.cuts.Add(new DCut { t0 = 0.12f, t1 = 0.24f, reach = 1.6f, width = 0.95f, seed = seed + 1 });
                        a.cuts.Add(new DCut { t0 = 0.32f, t1 = 0.42f, reach = 1.9f, width = 1.15f, seed = seed + 2, big = true });
                        burstAt = 0.2f; return 0f;
                    case 4:   // 도약: a deep crouch, a jump, the rising cut in the air, falling back
                        a.ox.K(0f, 0f); a.sx.K(0f, 1f);
                        a.ang.K(0f, -110f).K(0.2f, -125f).K(0.38f, 130f, 1).K(0.75f, 96f);
                        a.lean.K(0f, 0f).K(0.2f, 16f).K(0.38f, -14f, 1).K(0.75f, -11f);
                        a.crouch.K(0f, 1f).K(0.2f, 0.72f).K(0.3f, 1.08f, 1).K(0.75f, 1.04f);
                        a.lift.K(0f, 0f).K(0.2f, 0f).K(0.38f, 0.8f, 1).K(0.75f, 0.2f, 2);
                        a.out_.K(0f, 0f).K(0.2f, 0f).K(0.22f, 1f);
                        a.cuts.Add(new DCut { t0 = 0.22f, t1 = 0.38f, reach = 2.0f, width = 1.2f, seed = seed + 1, big = true });
                        burstAt = 0.26f; return 0f;
                    case 5:   // 정적: a long still gathering, then one instant cut and a follow-through
                        a.ox.K(0f, 0f); a.sx.K(0f, 1f);
                        a.ang.K(0f, -110f).K(0.34f, -118f).K(0.39f, 40f, 1).K(0.5f, 70f, 4).K(0.85f, 96f);
                        a.lean.K(0f, 0f).K(0.34f, 12f).K(0.39f, -6f, 1).K(0.85f, -11f);
                        a.crouch.K(0f, 1f).K(0.34f, 0.82f).K(0.42f, 1.04f, 1);
                        a.lift.K(0f, 0f).K(0.4f, 0f).K(0.85f, 0.2f);
                        a.out_.K(0f, 0f).K(0.33f, 0f).K(0.35f, 1f);
                        a.cuts.Add(new DCut { t0 = 0.34f, t1 = 0.39f, reach = 2.2f, width = 1.2f, seed = seed + 1, big = true });
                        burstAt = 0.37f; return 0f;
                    case 6:   // 내려베기: drawn back over the shoulder, then one overhead cut down
                        a.ox.K(0f, 0f); a.sx.K(0f, 1f);
                        a.ang.K(0f, -110f).K(0.1f, -112f).K(0.22f, -225f).K(0.26f, -228f).K(0.36f, -400f, 1).K(0.75f, -264f);
                        a.lean.K(0f, 0f).K(0.22f, -10f).K(0.36f, 22f, 1).K(0.75f, -11f);
                        a.crouch.K(0f, 1f).K(0.22f, 1.04f).K(0.36f, 0.8f, 1).K(0.75f, 1.04f);
                        a.lift.K(0f, 0f).K(0.22f, 0.18f).K(0.36f, 0f).K(0.75f, 0.2f);
                        a.out_.K(0f, 0f).K(0.08f, 0f).K(0.1f, 1f);
                        a.cuts.Add(new DCut { t0 = 0.26f, t1 = 0.36f, reach = 2.0f, width = 1.2f, seed = seed + 1, big = true });
                        burstAt = 0.32f; return -360f;
                    case 7:   // 찌르기: a lunging thrust, then the blade flicked up out of it
                        a.ox.K(0f, 0f).K(0.16f, 0f).K(0.24f, 0.7f, 1).K(0.5f, 0.6f).K(0.85f, 0f);
                        a.sx.K(0f, 1f).K(0.16f, 1f).K(0.2f, 1.3f).K(0.27f, 1f);
                        a.ang.K(0f, -110f).K(0.12f, -100f).K(0.18f, -8f, 1).K(0.29f, -2f).K(0.38f, 112f, 1).K(0.8f, 96f);
                        a.lean.K(0f, 0f).K(0.12f, 6f).K(0.24f, 22f, 1).K(0.29f, 20f).K(0.38f, -12f, 1).K(0.8f, -11f);
                        a.crouch.K(0f, 1f).K(0.12f, 0.9f).K(0.24f, 0.82f, 1).K(0.29f, 0.84f).K(0.38f, 1.06f, 1).K(0.8f, 1.04f);
                        a.lift.K(0f, 0f).K(0.29f, 0f).K(0.38f, 0.16f, 1).K(0.8f, 0.2f);
                        a.out_.K(0f, 0f).K(0.11f, 0f).K(0.13f, 1f);
                        a.cuts.Add(new DCut { t0 = 0.29f, t1 = 0.38f, reach = 2.1f, width = 1.1f, seed = seed + 1, big = true });
                        burstAt = 0.24f; return 0f;
                    case 8:   // 삼연: three quick draws, up, down, up
                        a.ox.K(0f, 0f).K(0.2f, 0.15f).K(0.31f, 0.3f).K(0.46f, 0.45f).K(0.85f, 0f);
                        a.sx.K(0f, 1f);
                        a.ang.K(0f, -110f).K(0.1f, -112f).K(0.2f, 50f, 1).K(0.24f, 60f).K(0.31f, -60f, 1).K(0.36f, -66f).K(0.46f, 120f, 1).K(0.8f, 96f);
                        a.lean.K(0f, 0f).K(0.1f, 8f).K(0.2f, -4f, 1).K(0.31f, 14f, 1).K(0.36f, 12f).K(0.46f, -12f, 1).K(0.8f, -11f);
                        a.crouch.K(0f, 1f).K(0.1f, 0.88f).K(0.2f, 1f, 1).K(0.31f, 0.84f, 1).K(0.36f, 0.84f).K(0.46f, 1.06f, 1).K(0.8f, 1.04f);
                        a.lift.K(0f, 0f).K(0.36f, 0f).K(0.46f, 0.18f, 1).K(0.8f, 0.2f);
                        a.out_.K(0f, 0f).K(0.08f, 0f).K(0.1f, 1f);
                        a.cuts.Add(new DCut { t0 = 0.1f, t1 = 0.2f, reach = 1.4f, width = 0.85f, seed = seed + 1 });
                        a.cuts.Add(new DCut { t0 = 0.24f, t1 = 0.31f, reach = 1.5f, width = 0.9f, seed = seed + 2 });
                        a.cuts.Add(new DCut { t0 = 0.36f, t1 = 0.46f, reach = 2.0f, width = 1.15f, seed = seed + 3, big = true });
                        burstAt = 0.16f; return 0f;
                    default:  // 발도: hand to the hilt, crouch, a rising cut out of the scabbard
                        a.ox.K(0f, 0f); a.sx.K(0f, 1f);
                        a.lean.K(0f, 0f).K(0.14f, 9f).K(0.36f, -4f, 1).K(0.55f, -11f);
                        a.crouch.K(0f, 1f).K(0.14f, 0.85f).K(0.4f, 1.06f, 1);
                        a.lift.K(0f, 0f).K(0.3f, 0f).K(0.55f, 0.2f);
                        a.ang.K(0f, -110f).K(0.14f, -112f).K(0.36f, 72f, 1).K(0.62f, 96f);
                        a.out_.K(0f, 0f).K(0.12f, 0f).K(0.16f, 1f);
                        a.cuts.Add(new DCut { t0 = 0.14f, t1 = 0.36f, reach = 1.6f, width = 1f, seed = seed + 1 });
                        burstAt = 0.3f; return 0f;
                }
            }

            // how she stands before attack 0, 1, 2 and before the finale: lean, crouch, the blade's angle
            private static readonly float[] WLean = { 8f, 4f, 10f, -6f }, WCrouch = { 0.9f, 0.95f, 0.86f, 1f }, WAng = { 13f, 150f, -150f, 152f };

            private static Act MakeWait(int k)
            {
                Act a = new Act();
                a.ox.K(0f, 0f); a.oy.K(0f, 0f); a.sx.K(0f, 1f); a.lift.K(0f, 0f); a.dash.K(0f, 0f); a.out_.K(0f, 1f); a.back.K(0f, 0f);
                a.lean.K(0f, WLean[k]); a.crouch.K(0f, WCrouch[k]); a.ang.K(0f, WAng[k]);
                return a;
            }

            /// <summary>One attack: she gathers, (cut to the wide side view) rushes straight through them - the cuts are the red
            /// lines thrown across the whole view through the one in the middle - then (cut close on it) the white burst.
            /// Attack 1 two lines, attack 2 three, attack 3 four; behind the last cut she is back where she stood.</summary>
            private Act MakeAttack(int k)
            {
                if (k == 0) return MakeFirst();
                if (k == 1 && stage) { Direction d2 = LoadDirection(1); if (d2 != null) { d1 = d2; return MakeDirected(d2); } }
                Act a = new Act { len = 1.1f };
                a.oy.K(0f, 0f); a.ox.K(0f, 0f); a.back.K(0f, 0f); a.lift.K(0f, 0f); a.out_.K(0f, 1f);
                a.sx.K(0f, 1f).K(CutWide, 1f).K(0.13f, 1.5f).K(0.27f, 1.5f).K(0.30f, 1f);
                a.ang.K(0f, WAng[k]).K(CutWide - 0.001f, 150f).K(0.12f, -18f, 1).K(0.30f, -24f).K(CutClose - 0.001f, -24f).K(CutClose, WAng[k + 1], 3);
                a.lean.K(0f, WLean[k]).K(CutWide - 0.001f, -8f).K(0.13f, 30f, 1).K(0.30f, 26f).K(CutClose - 0.001f, 26f).K(CutClose, WLean[k + 1], 3);
                a.crouch.K(0f, WCrouch[k]).K(0.13f, 0.78f, 1).K(CutClose - 0.001f, 0.8f).K(CutClose, WCrouch[k + 1], 3);
                a.dash.K(0f, 0f).K(0.12f, 0f).K(0.28f, 1f, 3);
                if (k == 0)
                {
                    a.hits.Add(new DHit { t = 0.16f, kind = 0, index = 0 });
                    a.hits.Add(new DHit { t = 0.22f, kind = 4 });
                    a.hits.Add(new DHit { t = 0.37f, kind = 1, index = 1 });
                }
                else if (k == 1)
                {
                    a.hits.Add(new DHit { t = 0.14f, kind = 0, index = 0 });
                    a.hits.Add(new DHit { t = 0.19f, kind = 0, index = 1 });
                    a.hits.Add(new DHit { t = 0.24f, kind = 4 });
                    a.hits.Add(new DHit { t = 0.37f, kind = 1, index = 2 });
                }
                else
                {
                    a.hits.Add(new DHit { t = 0.14f, kind = 4 });
                    a.hits.Add(new DHit { t = 0.18f, kind = 4 });
                    a.hits.Add(new DHit { t = 0.22f, kind = 4 });
                    a.hits.Add(new DHit { t = 0.26f, kind = 4 });
                    a.hits.Add(new DHit { t = 0.37f, kind = 2, index = 0 });
                }
                return a;
            }

            private Act MakeFinale()
            {
                Act a = new Act { len = FinaleLen };
                a.ox.K(0f, 0f); a.oy.K(0f, 0f); a.dash.K(0f, 0f); a.sx.K(0f, 1f); a.lift.K(0f, 0f);
                // close on her: the blade comes off her shoulder in one cut across everything; (cut far back) she stands small
                // with her back to us while the beams go through the black hole and it breaks
                a.back.K(0f, 0f).K(0.179f, 0f).K(0.18f, 1f);
                a.ang.K(0f, 152f).K(0.05f, 160f).K(0.16f, -35f, 1).K(0.179f, -38f).K(0.18f, 20f, 3).K(2.6f, 20f).K(3.0f, -110f);
                a.lean.K(0f, -6f).K(0.05f, -10f).K(0.16f, 22f, 1).K(0.18f, 4f, 3).K(3.0f, 0f);
                a.crouch.K(0f, 1f).K(0.16f, 0.84f, 1).K(0.18f, 1f, 3);
                a.out_.K(0f, 1f).K(2.9f, 1f).K(3.05f, 0f);
                                a.hits.Add(new DHit { t = 1.75f, kind = 3 });
                return a;
            }

            // ------------------------------------------------ per frame
            public void Advance(float dt)
            {
                t += dt; pt += dt;
                bool here = map == Find.CurrentMap;
                if (Find.TickManager != null) AcheronScreen.grayUntil = Mathf.Max(AcheronScreen.grayUntil, Find.TickManager.TicksGame + 4);
                flashWhite = Mathf.Max(0f, flashWhite - dt * 4.5f); flashRed = Mathf.Max(0f, flashRed - dt * 2.2f); camShake = Mathf.Max(0f, camShake - dt * 3.5f);
                TestShot();
                switch (ph)
                {
                    case Ph.Intro:
                        if (pt >= 0.95f && pt - dt < 0.95f && here) Find.CameraDriver.shaker.DoShake(1.1f);
                        if (!stage && pt >= StageAt) EnterStage();
                        if (stage) OpenClip();
                        if (pt >= IntroLen) { ph = Ph.Wait; pt = 0f; }
                        break;
                    case Ph.Wait:
                        if (pressed || pt > 20f || (dreamAuto && pt > 1.3f)) { pressed = false; BeginAttack(); }
                        break;
                    case Ph.Attack:
                        if (Directed)
                        {
                            if (dumpPending) { dumpPending = false; DumpTrack(); }
                            herX = d1x.At(pt); herZ = d1z.At(pt);
                            DirectedCues(here);
                            if (ClipOn) { camShake = 0f; flashRed = 0f; flashWhite = 0f; }
                        }
                        else if (attack == 0)
                        {
                            float dk = act.dash.At(pt);
                            herX = Mathf.Lerp(herX0, herX1, dk); herZ = -1.0f * dk;       // through them, on the camera's side of them
                            if (pt >= 0.165f && pt - dt < 0.165f) StartTrail();
                        }
                        else herX = pt < CutClose ? Mathf.Lerp(herX0, herX1, act.dash.At(pt)) : herX0;     // behind the cut she is back where she stood
                        DoHits(here);
                        if (pt >= act.len)
                        {
                            bool directed = d1 != null;
                            if (attack == 0 || (attack == 1 && directed)) { herX = herX0; herZ = 0f; btOn = false; d1 = null; CloseClip(); }
                            if (attack < 2 && directed) Log.Message("[Acheron] " + ClipName[attack] + " direction done");
                            if (a1Vars && attack == 0 && !directed)
                            {
                                Log.Message("[Acheron] a1 var " + FirstVar + " done");
                                if (FirstVar < A1s.Length - 1) { FirstVar++; ph = Ph.Wait; pt = 0f; shotPh = -1; slashes.Clear(); dashes.Clear(); bursts.Clear(); break; }
                                Log.Message("[Acheron] a1 vars done");
                            }
                            attack++; pt = 0f; if (attack >= 3) BeginFinale(); else ph = Ph.Wait;
                            if (attack == 1 && stage) OpenClip(1);
                            // the second attack begins where the first left her (its first pose is the first's last): she stays
                            // there, and the camera holds the first attack's last view, while she waits for the button
                            if (attack == 1 && stage) { Direction dn = d1 ?? LoadDirection(1); if (dn != null && dn.pose.Count > 0) { herX = dn.pose[0].x; herZ = dn.pose[0].z; } }
                        }
                        break;
                    case Ph.Finale:
                        DoHits(here);
                        FinaleEvents(dt, here);
                        if (pt >= FinaleLen) ph = Ph.Done;
                        break;
                }
            }

            /// <summary>Behind the silk: the field is gone. The creatures in reach are pulled in and stand before her.</summary>
            private void EnterStage()
            {
                stage = true;
                herX = herX0 = herX1 = 0f; herZ = 0f; face = 1;
                List<Pawn> list = null;
                try { if (hooks.pull != null) list = hooks.pull(); } catch (Exception e) { Log.Error("[Acheron] dream ultimate pull failed: " + e); }
                if (list == null) list = new List<Pawn>();
                // where they stand: the first in the middle, the rest round it, a loose crowd facing her
                Vector2[] slot = { new Vector2(0f, 0f), new Vector2(1.3f, 1.5f), new Vector2(1.0f, -1.6f), new Vector2(2.6f, 0.2f), new Vector2(-1.0f, 2.4f), new Vector2(-0.7f, -2.6f),
                                   new Vector2(3.4f, 2.4f), new Vector2(3.2f, -2.2f), new Vector2(4.8f, 0.6f), new Vector2(1.6f, 3.8f), new Vector2(1.4f, -3.9f), new Vector2(5.4f, -1.8f) };
                for (int i = 0; i < list.Count && i < slot.Length; i++)
                {
                    Pawn p = list[i];
                    if (p == null) continue;
                    Foe f = new Foe { pawn = p, pos = new Vector3(E + slot[i].x, 0f, slot[i].y), seed = rng.Next(1, 9999) };
                    try
                    {
                        if (p.RaceProps.Humanlike)
                        {
                            RenderTexture src = PortraitsCache.Get(p, new Vector2(256f, 256f), Rot4.East, Vector3.zero, 1f, true, false, true, true, null, null, false, null);
                            if (src != null)
                            {
                                RenderTexture rt = new RenderTexture(256, 256, 0, RenderTextureFormat.ARGB32);
                                RenderTexture prev = RenderTexture.active; Graphics.Blit(src, rt); RenderTexture.active = prev;
                                f.tex = rt;
                            }
                        }
                        else
                        {
                            Graphic g = p.Drawer.renderer.BodyGraphic;
                            if (g != null) { f.tex = g.MatEast.mainTexture; f.size = Mathf.Clamp(g.drawSize.x, 0.8f, 4.5f); f.feet = -0.36f * f.size; }
                        }
                    }
                    catch (Exception e) { Log.WarningOnce("[Acheron] dream ultimate: no picture for a pulled creature (" + e.Message + ")", 7718311); }
                    if (f.tex == null) continue;
                    f.mat = Sprite(f.tex, false);
                    foes.Add(f);
                }
                Log.Message("[Acheron] dream stage: " + list.Count + " pulled in, " + foes.Count + " shown");
            }

            private Vector3 FoeCentre { get { return foes.Count > 0 ? foes[0].pos : new Vector3(E, 0f, 0f); } }

            private void BeginAttack()
            {
                act = MakeAttack(attack);
                herX0 = herX; herX1 = attack == 0 ? FoeCentre.x + 2.4f : E + 8f; face = 1; slashN = 0;      // straight through them and on
                ph = Ph.Attack; pt = 0f;
            }

            private void BeginFinale()
            {
                ph = Ph.Finale; pt = 0f; act = MakeFinale(); face = 1;
            }

            private void StrikeAll(int hit, bool big, bool here)
            {
                for (int k = 0; k < foes.Count; k++)
                {
                    Foe f = foes[k];
                    f.hitAt = t;
                    if (hooks.strike != null && f.pawn != null && f.pawn.Spawned && !f.pawn.Dead) hooks.strike(attack, hit, f.pawn);
                }
                camShake = Mathf.Max(camShake, big ? 1.2f : 0.5f);
                if (here) Find.CameraDriver.shaker.DoShake(big ? 1.8f : 0.8f);
            }

            // the angles of each attack's lines across the view (the last is the one under the burst)
            private static readonly float[][] SlashAng = { new[] { 24f, 6f, 30f }, new[] { 26f, -8f, 12f, 20f }, new[] { 30f, 10f, 22f, 2f, 18f } };

            /// <summary>One cut: a bundle of red lines through w across the whole view, and red dashes thrown along it.</summary>
            private void AddSlash(Vector3 w, float ang, float scale)
            {
                slashes.Add(new Slash { w = w, ang = ang, born = t, life = F(0.5f, 0.62f), scale = scale, seed = rng.Next(1, 9999) });
                for (int i = 0; i < 14; i++)
                    dashes.Add(new Dash { w = w, off = new Vector2(F(-1.25f, 1.25f), F(-0.36f, 0.34f)), ang = ang * F(0f, 0.5f) + F(-5f, 5f), len = F(0.07f, 0.3f), wid = F(0.007f, 0.02f),
                                          born = t + F(0f, 0.07f), life = F(0.22f, 0.5f), speed = F(0.5f, 2.2f) * (rng.Next(2) == 0 ? 1f : -1f), core = i % 3 == 0 });
            }

            private void DoHits(bool here)
            {
                for (int i = 0; i < act.hits.Count; i++)
                {
                    DHit h = act.hits[i];
                    if (h.done || pt < h.t) continue;
                    h.done = true;
                    try
                    {
                        if (h.kind == 3)
                        {
                            for (int k = 0; k < foes.Count; k++) foes[k].hitAt = t;
                            if (hooks.finale != null) hooks.finale();
                            continue;
                        }
                        if (h.kind == 5 || h.kind == 6) { FirstHit(h, here); continue; }
                        Vector3 c = FoeCentre + new Vector3(0f, 0.7f, 0f);
                        float[] tab = SlashAng[Mathf.Clamp(attack, 0, 2)];
                        float ang = tab[slashN % tab.Length]; slashN++;
                        bool last = h.kind == 1 || h.kind == 2;
                        AddSlash(c, ang, last ? 1.25f : 1f);
                        if (h.kind != 4) StrikeAll(h.index, last, here);
                        if (last)
                        {
                            bursts.Add(new Spikes { w = c, axis = ang, born = t, life = h.kind == 2 ? 0.8f : 0.66f, size = h.kind == 2 ? 0.95f : 0.78f, seed = rng.Next(1, 9999) });
                            flashRed = Mathf.Max(flashRed, h.kind == 2 ? 0.95f : 0.75f);
                        }
                        else flashRed = Mathf.Max(flashRed, 0.22f);
                    }
                    catch (Exception e) { Log.Error("[Acheron] dream ultimate hit failed: " + e); }
                }
            }




            private float shardsAt = -1f, invertAt = -1f;
            private void FinaleEvents(float dt, bool here)
            {
                if (pt >= 0.10f && pt - dt < 0.10f) { AddSlash(HerAnchor + new Vector3(0f, 0.9f, 0f), 16f, 1.35f); flashRed = 1f; camShake = 1.2f; if (here) Find.CameraDriver.shaker.DoShake(1.8f); }
                if (pt >= 0.18f && pt - dt < 0.18f) { herX = 0.5f; herZ = -2.3f; face = 1; }
                if (pt >= 0.8f && shardsAt < 0f)
                {
                    shardsAt = t;
                    if (here) Find.CameraDriver.shaker.DoShake(2.6f);
                    camShake = 1.5f;
                    Vector2 bh = HoleScreen;
                    for (int i = 0; i < 90; i++) shards.Add(NewShard(bh + Polar(F(0f, 360f), F(0f, 0.05f)), F(0.12f, 0.6f), t + F(0.05f, 0.8f), 0));
                }
                if (pt >= 1.9f && invertAt < 0f)
                {
                    invertAt = t;
                    if (here) Find.CameraDriver.shaker.DoShake(3f);
                    for (int i = 0; i < 140; i++) shards.Add(NewShard(new Vector2(0.5f, 0.5f) + Polar(F(0f, 360f), F(0f, 0.1f)), F(0.25f, 1.2f), t + F(0f, 0.25f), i % 4 == 0 ? 2 : 1));
                }
                if (pt >= 3.0f && pt - dt < 3.0f && here) Find.CameraDriver.shaker.DoShake(1.2f);     // the sheath's click
            }

            /// <summary>A shard on the screen: c in screen fractions, its speed and size in screen heights.</summary>
            private Shard NewShard(Vector2 c, float speed, float born, int kind)
            {
                int k = rng.Next(3, 5);
                Vector2[] pts = new Vector2[k];
                float s = F(0.008f, 0.035f) * (kind == 0 ? 1f : 1.6f);
                for (int i = 0; i < k; i++) pts[i] = Polar(i * 360f / k + F(-25f, 25f), s * F(0.5f, 1.2f));
                Vector2 dir = Polar(F(0f, 360f), 1f);
                return new Shard { c = c, v = dir * speed, born = born, life = F(0.7f, 1.4f), size = s, spin = F(0f, 360f), rate = F(-400f, 400f), pts = pts, kind = kind };
            }

            // ------------------------------------------------ her pose (2D, on her own card: x toward where she faces, y up from her feet)
            private float Tau { get { return ph == Ph.Wait ? 0f : pt; } }
            private Act Cur { get { if (ph == Ph.Wait) { if (waitAct == null || waitFor != attack) { waitAct = (attack < 2 && stage ? DirectedWait() : null) ?? MakeWait(attack); waitFor = attack; } return waitAct; } return act; } }
            private Act waitAct; private int waitFor = -1;

            private Vector2 Root(float tau)
            {
                Vector2 r = new Vector2(Cur.ox.At(tau), -Feet + Cur.oy.At(tau));
                if (ph == Ph.Wait) r.y += 0.012f * Mathf.Sin(t * 2.4f);
                return r;
            }
            private float Lift(float tau) { return Cur.lift.At(tau); }
            private float BladeAng(float tau)
            {
                float a = Cur.ang.At(tau);
                if (ph == Ph.Wait) a += 2.5f * Mathf.Sin(t * 1.7f);
                return a;
            }
            private Vector2 Hand(float tau)
            {
                Act a = Cur;
                float lean = -a.lean.At(tau), crouch = a.crouch.At(tau);
                Vector2 sh = Rot(new Vector2(0.16f, 0.2f + (crouch - 1f) * 0.6f), new Vector2(0f, Feet), lean * 0.8f);
                return Root(tau) + new Vector2(0f, Lift(tau)) + sh;
            }
            private Vector2 Grip(float tau) { return Hand(tau) + Polar(BladeAng(tau), GripOff(tau)); }
            /// <summary>How much of the blade's length shows (1 across the view, less when it points into or out of it).</summary>
            private float BladeReach(float tau) { return Mathf.Clamp(1f - Cur.shorten.At(tau), 0.25f, 1f); }
            /// <summary>The blade turned about its own axis: 1 flat with the edge down, -1 flat with the edge up, about 0 edge-on.</summary>
            private float BladeFace(float tau) { return Mathf.Cos(Mathf.Clamp01(Cur.edge.At(tau)) * Mathf.PI); }

            // ------------------------------------------------ the screen and the stage camera
            private Vector2 CamCentre { get { Vector3 p = Find.Camera.transform.position; return new Vector2(p.x, p.z); } }
            private float HalfH { get { return Find.Camera.orthographicSize; } }
            private float Aspect { get { return Find.Camera.aspect; } }
            private Vector2 ScreenToWorld(Vector2 s) { float hh = HalfH, hw = hh * Aspect; return CamCentre + new Vector2((s.x - 0.5f) * 2f * hw, (s.y - 0.5f) * 2f * hh); }
            private Vector2 WorldToScreen(Vector2 w) { float hh = HalfH, hw = hh * Aspect; Vector2 c = CamCentre; return new Vector2((w.x - c.x) / (2f * hw) + 0.5f, (w.y - c.y) / (2f * hh) + 0.5f); }

            private Vector3 cRs = Vector3.right, cUs = Vector3.up;      // the screen's right and up (cR, cU rolled about the view axis); cR stays level: the cards stand on it
            private Vector3 cPos = new Vector3(0f, 1f, -5f), cR = Vector3.right, cU = Vector3.up, cF = Vector3.forward, bhDir = Vector3.forward, bhRight = Vector3.right;
            private float tanH = 0.36f, bhTan = 0.4f;
            private bool camBack;                 // this shot shows her from behind
            private Vector2 HoleScreen { get { return Screen01(cPos + bhDir * 1000f); } }

            private void SetCam(Vector3 pos, Vector3 look, float fov, float bhX, bool back, float bhDeg = 22f, float roll = 0f)
            {
                if (camShake > 0.01f)
                {
                    float k = camShake * 0.06f;
                    pos += new Vector3(Mathf.Sin(t * 71f), Mathf.Sin(t * 83f + 1f), Mathf.Sin(t * 59f + 2f)) * k;
                }
                cPos = pos; cF = (look - pos).normalized;
                cR = Vector3.Cross(Vector3.up, cF).normalized; cU = Vector3.Cross(cF, cR);
                float rc = Mathf.Cos(roll * Mathf.Deg2Rad), rs = Mathf.Sin(roll * Mathf.Deg2Rad);        // roll > 0: the horizon climbs to the right
                cRs = cR * rc - cU * rs; cUs = cR * rs + cU * rc;
                tanH = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
                Vector3 ff = new Vector3(cF.x, 0f, cF.z); float cosP = ff.magnitude; ff /= Mathf.Max(cosP, 1e-4f);
                bhDir = (ff + cR * ((bhX - 0.5f) * 2f * cosP * tanH * Aspect)).normalized;
                bhRight = Vector3.Cross(Vector3.up, bhDir).normalized;
                bhTan = Mathf.Tan(bhDeg * Mathf.Deg2Rad);
                camBack = back;
            }

            private static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

            private void Shoot()
            {
                float d = Mathf.Sin(t * 0.35f) * 0.1f;
                Vector3 fc = FoeCentre;
                if (ph == Ph.Attack && (attack == 0 || Directed))
                {
                    // the first attack: as directed, or the waiting view, unmoved - she cuts from where she stands
                    if (!DirectedCam(pt)) SetCam(V(-2.7f + d, 0.5f, -2.2f), V(6f, 1.05f, 1.0f), 40f, 0.80f, false);
                }
                else if (ph == Ph.Attack && pt >= CutWide && pt < CutClose)
                {
                    // the wide view: low over the water from the side, the one struck a little right of the middle, the hole's
                    // white rim rising behind it and off the right edge
                    float k = (pt - CutWide) / (CutClose - CutWide);
                    SetCam(V(fc.x - 7.2f + 0.6f * k, 0.36f, -15f), V(fc.x - 2.6f + 0.4f * k, 2.2f, 0f), 40f, 0.79f, false, 23f);
                }
                else if (ph == Ph.Attack && pt >= CutClose)
                {
                    // close on the one struck, left of the middle; the rim's arc behind it
                    float k = EaseOut((pt - CutClose) / 0.76f);
                    SetCam(V(fc.x - 3.0f + 0.4f * k, 0.85f, -3.5f + 0.3f * k), V(fc.x + 1.4f, 1.0f, 0f), 38f, 0.66f, false, 31f);
                }
                else if (ph == Ph.Finale && pt < 0.18f)
                {
                    // close on her, the blade over her shoulder
                    SetCam(V(herX - 1.65f, 1.2f, -1.85f), V(herX, 1.0f, 0f), 34f, 0.78f, false, 30f);
                }
                else if (ph == Ph.Finale)
                {
                    // the end: far behind her; the black hole whole in the frame with them at its heart, she small beside it
                    float k = Mathf.Clamp01((pt - 0.18f) / 2f);
                    Vector3 p = V(-8.5f + 1.2f * k, 0.7f, 2.6f), l = V(fc.x, 1.35f, -1.2f);
                    SetCam(p, l, 50f, 0.5f, true, 21f);
                    float sx = Screen01(fc + V(0f, 0.6f, 0f)).x;      // the hole stands exactly behind them
                    SetCam(p, l, 50f, sx, true, 21f);
                }
                else
                {
                    // waiting: low beside her; she fills the left of the frame, they stand small far off under the black hole
                    // (before the first attack with the clip: its first frame, so E starts it without a jump)
                    if (ClipOn && DirectedCam(0f)) return;
                    if (attack == 1 && stage && DirectedCam(d1 ?? LoadDirection(1), 0f)) return;      // the second attack waits in its own first view
                    SetCam(V(-2.7f + d, 0.5f, -2.2f), V(6f, 1.05f, 1.0f), 40f, 0.80f, false);
                }
            }

            /// <summary>A stage point on the screen (0..1, y up).</summary>
            private Vector2 Screen01(Vector3 P)
            {
                Vector3 d = P - cPos; float z = Mathf.Max(Vector3.Dot(d, cF), 0.12f);
                return new Vector2(0.5f + Vector3.Dot(d, cRs) / (z * tanH * Aspect) * 0.5f, 0.5f + Vector3.Dot(d, cUs) / (z * tanH) * 0.5f);
            }
            private Vector2 Proj(Vector3 P) { return ScreenToWorld(Screen01(P)); }
            private float Depth(Vector3 P) { return Vector3.Dot(P - cPos, cF); }
            /// <summary>Map units per stage unit at depth z.</summary>
            private float Scale(float z) { return HalfH / (Mathf.Max(z, 0.12f) * tanH); }

            // every layer of the picture is built flat (2D, in card units) and then set on the stage: the batches' new vertices
            // are moved to where the stage camera sees them
            private struct Mk { public int g, d, p, s, di, l, bl; }
            private static Mk Now() { return new Mk { g = glow.v.Count, d = dark.v.Count, p = puppetB.v.Count, s = slayB.v.Count, di = distB.v.Count, l = lilyB.v.Count, bl = blade.v.Count }; }

            /// <summary>Sets everything built since m on the stage: 2D point q -> anchor + R * q.x + U * q.y.
            /// mirror: as its reflection in the water (below it, dimmer, rippling). Off the stage (the intro on the field):
            /// the 2D point simply lands on the map where she stands.</summary>
            private void Place(Mk m, Vector3 anchor, Vector3 R, Vector3 U, bool mirror = false, float dim = 1f)
            {
                Set(glow, m.g, anchor, R, U, mirror, dim, true); Set(dark, m.d, anchor, R, U, mirror, dim, false); Set(puppetB, m.p, anchor, R, U, mirror, dim, false);
                Set(slayB, m.s, anchor, R, U, mirror, dim, false); Set(distB, m.di, anchor, R, U, mirror, dim, false); Set(lilyB, m.l, anchor, R, U, mirror, dim, false); Set(blade, m.bl, anchor, R, U, mirror, dim, false);
            }

            private void Set(Batch b, int from, Vector3 anchor, Vector3 R, Vector3 U, bool mirror, float dim, bool additive)
            {
                for (int i = from; i < b.v.Count; i++)
                {
                    Vector3 v = b.v[i];
                    float qx = v.x, qy = v.z;
                    if (!stage)
                    {
                        b.v[i] = new Vector3(basePos.x + qx, v.y, basePos.y + Feet + qy);
                        continue;
                    }
                    Vector3 P = anchor + R * qx + U * qy;
                    if (mirror)
                    {
                        float h = P.y;
                        P.y = -h * 0.92f;
                        P += cR * (0.03f * Mathf.Sin(h * 8f + t * 3f) + 0.012f * Mathf.Sin(h * 23f - t * 5f));
                        Color c = b.c[i];
                        float k = dim * Mathf.Clamp01(1f - h / 2.6f);
                        if (additive) { c.r *= k; c.g *= k; c.b *= k; }
                        c.a *= k;
                        b.c[i] = c;
                    }
                    Vector2 w = Proj(P);
                    b.v[i] = new Vector3(w.x, v.y, w.y);
                }
            }

            private Vector3 HerAnchor { get { return new Vector3(herX, 0f, herZ); } }
            /// <summary>Which way her card is turned: she faces along x, so seen from one side she looks right, from the other left.</summary>
            private float Flip { get { if (camBack) return 1f; float k = cR.x * face; return k >= 0f ? 1f : -1f; } }

            public void Build(float y)
            {
                if (Find.Camera == null) return;
                if (stage) Shoot();
                Sea(y);
                if (stage) Foes(y);
                Mk m;
                Vector3 R = cR * Flip;
                if (stage)
                {
                    m = Now(); Body(y, true); Place(m, HerAnchor, R, Vector3.up, true, 0.42f);
                    Blade3D(y, true);
                    Ghosts(y, R);
                }
                m = Now(); if (!stage) Cuts(y); Body(y, false); Place(m, HerAnchor, R, Vector3.up);
                if (stage) Blade3D(y, false);
                if (stage)
                {
                    Trails(y);
                    Dashes(y);
                    Slashes(y);
                    Bursts(y);
                    FinaleFx(y);
                }
            }

            // ------------------------------------------------ the cuts: lines across the view, dashes, the burst (drawn on the screen)
            /// <summary>A band along dir through c from 'from' to 'to' (map units), drawn to points at both ends.</summary>
            private static void Band(Batch b, Vector2 c, Vector2 dir, float from, float to, float w, Color col, float y)
            {
                if (to - from < 1e-3f || w <= 0f) return;
                const int N = 10;
                Vector2 n = new Vector2(-dir.y, dir.x);
                for (int i = 0; i < N; i++)
                {
                    float s0 = i / (float)N, s1 = (i + 1) / (float)N;
                    float w0 = w * 0.5f * Mathf.Pow(Mathf.Sin(Mathf.PI * s0), 0.45f), w1 = w * 0.5f * Mathf.Pow(Mathf.Sin(Mathf.PI * s1), 0.45f);
                    Vector2 p0 = c + dir * Mathf.Lerp(from, to, s0), p1 = c + dir * Mathf.Lerp(from, to, s1);
                    Seg(b, p0 - n * w0, p1 - n * w1, p1 + n * w1, p0 + n * w0, col, col, y);
                }
            }

            /// <summary>The cuts: each a bundle of straight red lines with pale cores through the one struck, from edge to edge
            /// of the view and beyond; thrown out in an instant, they hang, thin, and are drawn away after their heads.</summary>
            private void SlashesOld(float y)
            {
                float H = HalfH * 2f;
                for (int i = 0; i < slashes.Count; i++)
                {
                    Slash s = slashes[i]; float age = t - s.born;
                    if (age <= 0f || age >= s.life) continue;
                    if (Depth(s.w) < 0.3f) continue;
                    Vector2 c = Proj(s.w), d = Polar(s.ang, 1f), n = new Vector2(-d.y, d.x);
                    float head = EaseOut(age / 0.08f), tail = Smooth((age - s.life * 0.42f) / (s.life * 0.58f));
                    float a = 1f - Smooth((age - s.life * 0.72f) / (s.life * 0.28f)), thin = 1f - 0.65f * tail;
                    float footY = Proj(new Vector3(s.w.x, 0f, s.w.z)).y;
                    for (int j = 0; j < 6; j++)
                    {
                        float off = j == 0 ? 0f : (Hash(s.seed + j * 3) - 0.5f) * 0.1f * H * s.scale;
                        float w = (j == 0 ? 0.058f : j == 1 ? 0.034f : 0.008f + 0.016f * Hash(s.seed + j * 5)) * H * s.scale * thin;
                        float L0 = -(1.25f + 0.5f * Hash(s.seed + j * 7)) * H, L1 = (1.3f + 0.6f * Hash(s.seed + j * 11)) * H;
                        float from = Mathf.Lerp(L0, L1, tail * 0.9f), to = Mathf.Lerp(L0, L1, head);
                        Vector2 cc = c + n * off;
                        if (j == 0) Band(dark, cc, d, from, to, w * 2.8f, new Color(0f, 0f, 0f, 0.5f * a), y);
                        Band(glow, cc, d, from, to, w, new Color(0.96f, 0.05f, 0.12f, 0.92f * a), y);
                        if (j == 0 || j % 2 == 1) Band(glow, cc, d, from, to, w * 0.36f, new Color(1f, 0.9f, 0.86f, a), y);
                        if (j < 2)
                        {
                            // in the water
                            Vector2 rc = new Vector2(cc.x, 2f * footY - cc.y), rd = new Vector2(d.x, -d.y);
                            Band(glow, rc, rd, from, to, w, new Color(0.96f, 0.05f, 0.12f, 0.16f * a), y);
                        }
                    }
                }
            }

            /// <summary>Short red dashes thrown along the cut, sliding on and fading: the smear of the speed.</summary>
            private void DashesOld(float y)
            {
                float H = HalfH * 2f;
                for (int i = 0; i < dashes.Count; i++)
                {
                    Dash s = dashes[i]; float age = t - s.born;
                    if (age <= 0f || age >= s.life) continue;
                    if (Depth(s.w) < 0.3f) continue;
                    Vector2 d = Polar(s.ang, 1f);
                    Vector2 c = Proj(s.w) + s.off * H + d * (s.speed * H * (1f - Mathf.Exp(-age * 5f)) / 5f);
                    float a = Smooth(age / 0.04f) * (1f - Smooth((age - s.life * 0.4f) / (s.life * 0.6f)));
                    float half = s.len * H * 0.5f * (0.6f + 0.4f * EaseOut(age / 0.08f));
                    Color red = new Color(0.96f, 0.06f, 0.13f, 0.85f * a), fade = new Color(0.96f, 0.06f, 0.13f, 0f);
                    Spike(glow, c, c + d * half, s.wid * H, red, fade, y); Spike(glow, c, c - d * half, s.wid * H, red, fade, y);
                    if (s.core)
                    {
                        Color iv = new Color(1f, 0.9f, 0.86f, 0.9f * a), iv0 = new Color(1f, 0.9f, 0.86f, 0f);
                        Spike(glow, c, c + d * half * 0.7f, s.wid * H * 0.4f, iv, iv0, y); Spike(glow, c, c - d * half * 0.7f, s.wid * H * 0.4f, iv, iv0, y);
                    }
                }
            }

            /// <summary>The burst on the one struck: a white star of many sharp spikes, long along the cut and short across it, red
            /// behind every spike; it shoots out, holds, and is drawn back into its heart.</summary>
            private void BurstsOld(float y)
            {
                float H = HalfH * 2f;
                for (int i = 0; i < bursts.Count; i++)
                {
                    Spikes s = bursts[i]; float age = t - s.born;
                    if (age <= 0f || age >= s.life) continue;
                    if (Depth(s.w) < 0.3f) continue;
                    Vector2 c = Proj(s.w);
                    float k = age / s.life, outK = EaseOut(age / 0.07f), back = Smooth((k - 0.35f) / 0.65f), a = 1f - Smooth((k - 0.62f) / 0.38f);
                    float S = s.size * H;
                    Dot(glow, c, S * 2.8f, new Color(1f, 0.08f, 0.14f, 0.5f * a), y, 1);
                    Color red = new Color(0.98f, 0.08f, 0.14f, 0.6f * a), red0 = new Color(0.98f, 0.08f, 0.14f, 0f);
                    Color white = new Color(1f, 0.96f, 0.93f, a), tip = new Color(1f, 0.9f, 0.88f, 0.75f * a);
                    const int NS = 30;
                    for (int j = 0; j < NS; j++)
                    {
                        float ang = j < 3 ? s.axis + 90f + (Hash(s.seed + j) - 0.5f) * 40f + (j == 1 ? 180f : 0f) : Hash(s.seed + j * 13) * 360f;
                        float along = Mathf.Abs(Mathf.Cos((ang - s.axis) * Mathf.Deg2Rad));
                        float len = j < 3 ? 0.45f + 0.25f * Hash(s.seed + j * 5) : 0.16f + 0.84f * along * along * along * along * (0.55f + 0.45f * Hash(s.seed + j * 7)) + 0.2f * Hash(s.seed + j * 17);
                        len *= S * outK * (1f - 0.75f * back);
                        float w = S * (0.028f + 0.05f * Hash(s.seed + j * 19)) * (1f - 0.5f * back);
                        Vector2 dir = Polar(ang, 1f);
                        Spike(glow, c - dir * (w * 0.3f), c + dir * (len * 1.22f), w * 2.5f, red, red0, y);
                        Spike(glow, c - dir * (w * 0.3f), c + dir * len, w, white, tip, y);
                    }
                    Dot(glow, c, S * 0.46f * (1f - 0.5f * back), white, y, 3);
                    Dot(glow, c, S * 0.3f * (1f - 0.5f * back), white, y, 1);
                }
            }

            /// <summary>A quad for the Unity-made effect shaders (Acheron/DreamCut, Acheron/DreamBurst): uv 0..1 over it, the
            /// colour and uv2 carry the effect's state (see the shaders).</summary>
            private static void FxQuad(Batch b, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Color col, Vector2 u2, float y)
            {
                int k = b.v.Count;
                b.v.Add(new Vector3(p0.x, y, p0.y)); b.v.Add(new Vector3(p1.x, y, p1.y)); b.v.Add(new Vector3(p2.x, y, p2.y)); b.v.Add(new Vector3(p3.x, y, p3.y));
                b.u.Add(new Vector2(0f, 0f)); b.u.Add(new Vector2(1f, 0f)); b.u.Add(new Vector2(1f, 1f)); b.u.Add(new Vector2(0f, 1f));
                for (int j = 0; j < 4; j++) { b.c.Add(col); b.u2.Add(u2); }
                b.i.Add(k); b.i.Add(k + 2); b.i.Add(k + 1); b.i.Add(k); b.i.Add(k + 3); b.i.Add(k + 2);
            }

            /// <summary>How much larger the effects are drawn when the camera is close on the one struck.</summary>
            private float Near(Vector3 w) { return Mathf.Clamp(10f / Mathf.Max(Depth(w), 0.5f), 1f, 2.3f); }

            /// <summary>The cuts: each one quad along the cut through the one struck, from beyond one edge of the view to beyond
            /// the other; the shader (Acheron/DreamCut, made and tuned in the Unity project - Assets/Editor/DreamVfxPreview.cs)
            /// lays the bundle of red lines with white-hot cores in it. Thrown out in an instant, they hang, break into dashes
            /// and are drawn away after their heads. A faint copy lies in the water.</summary>
            private void Slashes(float y)
            {
                if (cutMat == null) { SlashesOld(y); return; }
                float H = HalfH * 2f;
                for (int i = 0; i < slashes.Count; i++)
                {
                    Slash s = slashes[i]; float age = t - s.born;
                    if (age <= 0f || age >= s.life) continue;
                    if (Depth(s.w) < 0.3f) continue;
                    Vector2 c = Proj(s.w), d = Polar(s.ang, 1f), n = new Vector2(-d.y, d.x);
                    float head = EaseOut(age / 0.08f), tail = 0.9f * Smooth((age - s.life * 0.42f) / (s.life * 0.58f));
                    float body = 1f - Smooth((age - s.life * 0.35f) / (s.life * 0.65f));
                    float a = 1f - Smooth((age - s.life * 0.78f) / (s.life * 0.22f));
                    float L1 = 1.7f * H, L0 = s.back >= 0f ? -Mathf.Min(s.back, 1.5f * H) : -1.5f * H, hw = 0.075f * H * s.scale * Mathf.Min(Near(s.w), 1.55f);
                    Vector2 u2 = new Vector2((s.seed * 0.137f) % 10f, 0f);
                    float footY = Proj(new Vector3(s.w.x, 0f, s.w.z)).y;
                    Vector2 rc = new Vector2(c.x, 2f * footY - c.y), rd = new Vector2(d.x, -d.y), rn = new Vector2(-rd.y, rd.x);
                    FxQuad(cutB, rc + rd * L0 - rn * hw, rc + rd * L1 - rn * hw, rc + rd * L1 + rn * hw, rc + rd * L0 + rn * hw, new Color(head, tail, body, 0.2f * a), u2, y);
                    FxQuad(cutB, c + d * L0 - n * hw, c + d * L1 - n * hw, c + d * L1 + n * hw, c + d * L0 + n * hw, new Color(head, tail, body, a), u2, y);
                }
            }

            /// <summary>Short red dashes thrown along the cut, sliding on and fading: the smear of the speed.</summary>
            private void Dashes(float y)
            {
                if (cutMat == null) { DashesOld(y); return; }
                float H = HalfH * 2f;
                for (int i = 0; i < dashes.Count; i++)
                {
                    Dash s = dashes[i]; float age = t - s.born;
                    if (age <= 0f || age >= s.life) continue;
                    if (Depth(s.w) < 0.3f) continue;
                    float k = Near(s.w);
                    Vector2 d = Polar(s.ang, 1f), n = new Vector2(-d.y, d.x);
                    Vector2 c = Proj(s.w) + s.off * H + d * (s.speed * H * (1f - Mathf.Exp(-age * 5f)) / 5f);
                    float a = Smooth(age / 0.04f) * (1f - Smooth((age - s.life * 0.4f) / (s.life * 0.6f)));
                    float half = s.len * H * 0.5f * (0.6f + 0.4f * EaseOut(age / 0.08f)) * k, hw = s.wid * H * 0.8f * k;
                    FxQuad(cutB, c - d * half - n * hw, c + d * half - n * hw, c + d * half + n * hw, c - d * half + n * hw, new Color(1f, 0f, 1f, a), new Vector2((i * 0.731f) % 10f, 1f), y);
                }
            }

            /// <summary>The burst on the one struck: one quad, the shader (Acheron/DreamBurst) makes the white star of needle
            /// spikes - long along the cut, short across it -, the red behind every spike, the small diamond at its heart. It
            /// shoots out, holds, and is drawn back into its heart; the water under it is lit for that moment.</summary>
            private void Bursts(float y)
            {
                if (dburstMat == null) { BurstsOld(y); return; }
                float H = HalfH * 2f;
                for (int i = 0; i < bursts.Count; i++)
                {
                    Spikes s = bursts[i]; float age = t - s.born;
                    if (age <= 0f || age >= s.life) continue;
                    if (Depth(s.w) < 0.3f) continue;
                    Vector2 c = Proj(s.w);
                    float k = age / s.life, outK = EaseOut(age / 0.07f), back = Smooth((k - 0.35f) / 0.65f), a = 1f - Smooth((k - 0.7f) / 0.3f);
                    float S = s.size * H * 0.8f;
                    // the water under it, lit pale
                    Vector2 f = Proj(new Vector3(s.w.x, 0f, s.w.z));
                    float lw = S * 1.1f, lh = S * 0.13f;
                    Quad(glow, f + new Vector2(-lw, -lh), f + new Vector2(lw, -lh), f + new Vector2(lw, lh), f + new Vector2(-lw, lh), new Color(0.74f, 0.77f, 0.8f, 0.3f * outK * (1f - back) * a), y, 1);
                    float Sy = S * s.flat;
                    FxQuad(dburstB, c + new Vector2(-S, -Sy), c + new Vector2(S, -Sy), c + new Vector2(S, Sy), c + new Vector2(-S, Sy), new Color(outK, back, s.mark ? 1f : 0.45f, a), new Vector2((s.seed * 0.137f) % 10f, s.axis * Mathf.Deg2Rad), y);
                }
            }

            // ------------------------------------------------ the first attack (its own staging; nine variants to choose from)
            /// <summary>One variant of the first attack: the sweep of the blade's trail (how low it dips before them, how high and
            /// far it ends, how wide it is, a second trail, an upward cut), the straight lines thrown after it, the cameras.</summary>
            private class A1 { public float sag = 0.10f, endUp = 0.42f, endX = 0.8f, width = 0.11f, spread = 7f, push = 1f, camZ = -4.6f, camH = 0.8f, fov = 38f, lineScale = 1f; public int lines = 3; public bool twin, under; }
            private static readonly A1[] A1s =
            {
                new A1(),                                                                           // 0 as in the reference
                new A1 { sag = 0.02f, endUp = 0.62f, width = 0.16f },                                  // 1 a high, wide sweep
                new A1 { sag = 0.15f, endUp = 0.14f, endX = 0.95f, width = 0.08f, lines = 4, spread = 4f }, // 2 skimming the water
                new A1 { width = 0.05f, lines = 5, spread = 9f, lineScale = 0.8f },                 // 3 a razor line, a fan of five
                new A1 { twin = true, width = 0.10f },                                              // 4 two trails
                new A1 { under = true, sag = 0.03f, endUp = 0.6f, width = 0.13f },                                // 5 cut upward from below
                new A1 { push = 2.4f, camZ = -3.4f },                                               // 6 the camera pushes in, ends closer
                new A1 { camH = 0.3f, fov = 46f, camZ = -5f },                                      // 7 ends low over the water, wide
                new A1 { width = 0.2f, endUp = 0.52f, lines = 2, spread = 10f, lineScale = 1.5f },    // 8 one great crescent, two heavy lines
            };
            private A1 Va { get { return A1s[Mathf.Clamp(FirstVar, 0, A1s.Length - 1)]; } }

            /// <summary>The first attack. She does not go to them and the view does not move: she stands where she stood, coils
            /// (the blade drawn back, 0 - 0.12), cuts in one sweep (0.12 - 0.185: the crescent is the blade's own path), follows
            /// through and holds. The cut itself travels: a thin arc runs out over the water to them (0.165), lands low and
            /// white on them (0.20), straight lines follow through them, and the wound opens - the white star with the
            /// diamond in its heart (0.36).</summary>
            private const float SwT0 = 0.12f, SwT1 = 0.185f;
            private Act MakeFirst()
            {
                d1 = LoadDirection();
                if (d1 != null) return MakeDirected(d1);
                btOn = true; bt0 = SwT0; bt1 = SwT1; btInner = 0.5f; btBulge = 0.18f; btLife = 0.41f;
                bool under = Va.under;
                float a0 = under ? -135f : 104f, a1 = under ? 62f : -38f, a2 = under ? 80f : -52f, a3 = under ? 72f : -46f;
                Act a = new Act { len = 1.1f };
                a.oy.K(0f, 0f); a.out_.K(0f, 1f); a.back.K(0f, 0f); a.dash.K(0f, 0f); a.sx.K(0f, 1f);
                a.ox.K(0f, 0f).K(SwT0, -0.10f).K(SwT1, 0.22f).K(0.30f, 0.26f, 1).K(0.75f, 0.26f).K(1.1f, 0f);
                a.lift.K(0f, 0f).K(SwT0, under ? -0.03f : 0.06f).K(SwT1, under ? 0.07f : -0.02f).K(0.34f, under ? 0.04f : 0f, 1).K(0.8f, 0f);
                a.ang.K(0f, WAng[0]).K(SwT0, a0).K(SwT1, a1).K(0.27f, a2, 1).K(0.50f, a3).K(0.72f, a3).K(1.1f, WAng[1]);
                a.lean.K(0f, WLean[0]).K(SwT0, under ? 16f : -10f).K(SwT1, under ? -4f : 28f).K(0.30f, under ? -8f : 24f, 1).K(0.72f, under ? -6f : 20f).K(1.1f, WLean[1]);
                a.crouch.K(0f, WCrouch[0]).K(SwT0, under ? 0.82f : 1.0f).K(SwT1, under ? 1.0f : 0.8f).K(0.30f, under ? 1.02f : 0.82f, 1).K(0.72f, 0.98f).K(1.1f, WCrouch[1]);
                a.hits.Add(new DHit { t = 0.20f, kind = 5, index = 0 });
                a.hits.Add(new DHit { t = 0.36f, kind = 6, index = 1 });
                return a;
            }

            private float trailAt = -10f, starAt = -10f; private Vector2 tP0, tP1, tP2; private Vector3 starW; private int trailSeed;
            private bool btOn; private float bt0 = SwT0, bt1 = SwT1, btInner = 0.5f, btBulge = 0.18f, btLife = 0.41f;     // the blade's own trail
            private float arcW = 0.13f, arcLife = 0.44f; private bool arcFlip, arcTwin;                                     // the cut that travels
            private void StartTrail()
            {
                A1 v = Va;
                if (v.under) StartArc(0.55f, 0.10f, 0.10f * Aspect, -0.02f, false, v.width, true, v.twin, 0.44f);
                else StartArc(0.72f, -v.sag, v.endX, v.endUp, true, v.width, false, v.twin, 0.44f);
            }

            /// <summary>The cut that travels: laid out on the screen (in screen heights, so it sweeps the view however far they
            /// stand) from the blade's tip as it is now to them and on. mid = where its bend lies between the two (0..1), bend = how
            /// far up it bows (down if negative; measured from them when fromFoe), endX/endY = where it ends, beyond them.</summary>
            private void StartArc(float mid, float bend, float endX, float endY, bool fromFoe, float width, bool flip, bool twin, float life, float tipK = 0.9f)
            {
                Vector3 h = HerAnchor, fc = FoeCentre;
                Vector2 s0 = Screen01(BladeW(pt, tipK * DSword / DBlade)), sf = Screen01(fc + V(0f, 0.8f, 0f));
                tP0 = s0;
                tP1 = new Vector2(Mathf.Lerp(s0.x, sf.x, mid), (fromFoe ? sf.y : Mathf.Lerp(s0.y, sf.y, mid)) + bend);
                tP2 = new Vector2(sf.x + endX / Aspect, sf.y + endY);
                arcW = width; arcFlip = flip; arcTwin = twin; arcLife = Mathf.Max(0.05f, life);
                trailAt = t; trailSeed = rng.Next(1, 9999);
            }

            /// <summary>Straight lines thrown through the one struck, from the side she cut from, with dashes along them.</summary>
            private void FxLines(int count, float spread, float tilt, float scale, float life, float back, int nd)
            {
                Vector3 c = FoeCentre + V(0f, 0.8f, 0f);
                Vector2 cs = Proj(c), hs = Proj(HerAnchor + V(0.6f, 1.0f, 0f));
                float baseAng = Mathf.Atan2(cs.y - hs.y, cs.x - hs.x) * Mathf.Rad2Deg, dist = (cs - hs).magnitude;
                for (int j = 0; j < count; j++)
                {
                    float ang = baseAng + tilt + spread * (j - (count - 1) * 0.5f);
                    slashes.Add(new Slash { w = c, ang = ang, born = t + 0.025f * j, life = life, scale = scale * (j == 0 ? 1.1f : 0.8f), seed = rng.Next(1, 9999), back = dist * back });
                    for (int i = 0; i < nd; i++)
                        dashes.Add(new Dash { w = c, off = new Vector2(F(-0.9f, 1.25f), F(-0.3f, 0.34f)), ang = ang * F(0.3f, 1f) + F(-4f, 4f), len = F(0.07f, 0.3f), wid = F(0.007f, 0.02f),
                                              born = t + F(0f, 0.09f), life = F(0.22f, 0.5f), speed = F(0.5f, 2.2f), core = i % 3 == 0 });
                }
            }

            /// <summary>Where the cut lands: a low, flat white flare at their feet and a star over it.</summary>
            private void FxFlare(float size, float life, float flat)
            {
                Vector3 c = FoeCentre + V(0f, 0.8f, 0f);
                bursts.Add(new Spikes { w = FoeCentre + V(0f, 0.25f, 0f), axis = 0f, born = t, life = Mathf.Max(0.1f, life), size = size, seed = rng.Next(1, 9999), flat = flat, mark = false });
                starAt = t; starW = c + V(0f, 0.45f, 0f);
            }

            private void FirstHit(DHit h, bool here)
            {
                A1 v = Va;
                Vector3 c = FoeCentre + V(0f, 0.8f, 0f);
                if (h.kind == 5)
                {
                    FxLines(v.lines, v.spread, 5f, v.lineScale, 0.36f, 0.55f, 7);
                    FxFlare(0.46f, 0.42f, 0.4f);
                    StrikeAll(0, false, here);
                    flashRed = Mathf.Max(flashRed, 0.1f);
                }
                else
                {
                    bursts.Add(new Spikes { w = c, axis = 6f, born = t, life = 0.7f, size = 0.56f, seed = rng.Next(1, 9999) });
                    StrikeAll(1, true, here);
                    flashRed = Mathf.Max(flashRed, 0.45f);
                }
            }

            /// <summary>The blade's trail: a strip along the sweep (a curve on the stage from over her head, down before them and
            /// up beyond them), the crescent in it made by Acheron/DreamTrail; and the star that flares where it lands.</summary>
            private void Trails(float y)
            {
                float H = HalfH * 2f;
                float sa = t - starAt;
                if (sa >= 0f && sa < 0.24f && Depth(starW) > 0.3f)
                {
                    float k = sa / 0.24f, sz = H * 0.2f * EaseOut(sa / 0.05f) * (1f - 0.6f * Smooth(k));
                    Dot(glow, Proj(starW), sz, new Color(1f, 0.95f, 0.93f, 1f - Smooth((k - 0.5f) / 0.5f)), y, 3);
                    Dot(glow, Proj(starW), sz * 1.5f, new Color(1f, 0.1f, 0.18f, 0.6f * (1f - Smooth(k))), y, 1);
                }
                if (trailMat == null) return;
                A1 v = Va;
                // the blade's own path: a strip from the blade's root to its tip at every moment of the sweep
                if (ph == Ph.Attack && attack == 0 && btOn && pt > bt0 && pt < bt0 + btLife)
                {
                    float ag = pt - bt0, lk = btLife / 0.41f;
                    float head = Mathf.Clamp01(ag / (bt1 - bt0)), fat = 1f - Smooth((ag - 0.075f * lk) / (0.15f * lk)), ero = Smooth((ag - 0.08f * lk) / (0.22f * lk)), a = 1f - Smooth((ag - 0.30f * lk) / (0.1f * lk));
                    Color col = new Color(head, 0f, fat, a);
                    Vector2 u2 = new Vector2((trailSeed * 0.071f + 1.7f) % 10f, ero);
                    Vector3 Rr = cR * Flip, anchor = HerAnchor;
                    const int N = 40;
                    Vector2 pI = Vector2.zero, pO = Vector2.zero;
                    for (int i = 0; i <= N; i++)
                    {
                        float s = i / (float)N, tau = Mathf.Lerp(bt0, bt1, s);
                        float hx0 = herX, hz0 = herZ; herX = d1x.At(tau); herZ = d1z.At(tau);
                        Vector2 wi = Proj(BladeW(tau, btInner * DSword / DBlade)), wo = Proj(BladeW(tau, (1.0f + btBulge * Mathf.Sin(Mathf.PI * s)) * DSword / DBlade));
                        herX = hx0; herZ = hz0;
                        if (i > 0) TrailSeg(pI, wi, wo, pO, (i - 1) / (float)N, s, col, u2, y, dslashMat != null ? dslashB : trailB);
                        pI = wi; pO = wo;
                    }
                }
                // the cut that travels: a thin arc from the blade out to them
                float age = t - trailAt;
                if (age <= 0f || age >= arcLife) return;
                int n = arcTwin ? 2 : 1; float ak = arcLife / 0.44f;
                for (int q = 0; q < n; q++)
                {
                    float ag = age - 0.03f * q;
                    if (ag <= 0f) continue;
                    float head = EaseOut(ag / (0.07f * ak)), fat = 0.6f * (1f - Smooth((ag - 0.04f * ak) / (0.16f * ak))), ero = Smooth((ag - 0.08f * ak) / (0.26f * ak)), tail = 0.6f * Smooth((ag - 0.12f * ak) / (0.24f * ak)), a = 1f - Smooth((ag - 0.3f * ak) / (0.12f * ak));
                    float Wd = arcW * H * (q == 0 ? 1f : 0.6f);
                    Vector2 lift = q == 0 ? Vector2.zero : new Vector2(0f, 0.09f);
                    Color col = new Color(head, tail, fat, a);
                    Vector2 u2 = new Vector2(((trailSeed + q * 37) * 0.137f) % 10f, ero);
                    const int N = 48;
                    Vector2 prevI = Vector2.zero, prevO = Vector2.zero;
                    for (int i = 0; i <= N; i++)
                    {
                        float s = i / (float)N, s2 = Mathf.Min(1f, s + 0.01f), s1 = Mathf.Max(0f, s2 - 0.02f);
                        Vector2 w = ScreenToWorld(Bez(s) + lift), tg = (ScreenToWorld(Bez(s2)) - ScreenToWorld(Bez(s1))).normalized;
                        Vector2 nr = new Vector2(tg.y, -tg.x) * (arcFlip ? -1f : 1f);
                        Vector2 pi = w - nr * (Wd * 0.93f), po = w + nr * (Wd * 0.07f);
                        if (i > 0) TrailSeg(prevI, pi, po, prevO, (i - 1) / (float)N, s, col, u2, y, dslashMat != null ? dslashB : trailB);
                        prevI = pi; prevO = po;
                    }
                }
            }
            private static void TrailSeg(Vector2 i0, Vector2 i1, Vector2 o1, Vector2 o0, float u0, float u1, Color col, Vector2 u2, float y, Batch trailB = null)
            {
                if (trailB == null) trailB = AcheronSlashFx.trailB;
                int k0 = trailB.v.Count;
                trailB.v.Add(new Vector3(i0.x, y, i0.y)); trailB.v.Add(new Vector3(i1.x, y, i1.y)); trailB.v.Add(new Vector3(o1.x, y, o1.y)); trailB.v.Add(new Vector3(o0.x, y, o0.y));
                trailB.u.Add(new Vector2(u0, 0f)); trailB.u.Add(new Vector2(u1, 0f)); trailB.u.Add(new Vector2(u1, 1f)); trailB.u.Add(new Vector2(u0, 1f));
                for (int j = 0; j < 4; j++) { trailB.c.Add(col); trailB.u2.Add(u2); }
                trailB.i.Add(k0); trailB.i.Add(k0 + 2); trailB.i.Add(k0 + 1); trailB.i.Add(k0); trailB.i.Add(k0 + 3); trailB.i.Add(k0 + 2);
            }
            private Vector2 Bez(float s) { float q = 1f - s; return tP0 * (q * q) + tP1 * (2f * q * s) + tP2 * (s * s); }

            private void Sea(float y)
            {
                ClipFrame();
                float hh = HalfH * 1.04f, hw = hh * Aspect;
                Vector2 c = CamCentre;
                float fade = ph == Ph.Finale ? 1f - Smooth((pt - 3.3f) / 0.4f) : 1f;
                float open = ph == Ph.Intro ? Smooth((pt - 0.95f) / 0.65f) : 1f;
                if (seaMat == null)
                {
                    Quad(dark, c + new Vector2(-hw, -hh), c + new Vector2(hw, -hh), c + new Vector2(hw, hh), c + new Vector2(-hw, hh), new Color(0f, 0f, 0f, 0.85f * open * fade), y, 1);
                    return;
                }
                Vector2 her = WorldToScreen(basePos);
                if (stage) her = HoleScreen;
                seaMat.SetFloat("_Open", open);
                seaMat.SetFloat("_Cx", her.x); seaMat.SetFloat("_Cy", her.y);
                seaMat.SetFloat("_Aspect", Aspect);
                seaMat.SetFloat("_Hz", 0.8f); seaMat.SetFloat("_Bx", 0.62f); seaMat.SetFloat("_Br", 0.27f);
                seaMat.SetFloat("_Stage", stage ? 1f : 0f);
                seaMat.SetFloat("_TanH", tanH); seaMat.SetFloat("_BhTan", bhTan);
                seaMat.SetVector("_CamPos", cPos); seaMat.SetVector("_CamR", cRs); seaMat.SetVector("_CamU", cUs); seaMat.SetVector("_CamF", cF);
                seaMat.SetVector("_BhDir", bhDir); seaMat.SetVector("_BhRight", bhRight);
                bool co = ClipOn && clip.Back != null;
                seaMat.SetFloat("_UseClip", co ? 1f : 0f);
                if (co) seaMat.SetTexture("_ClipTex", clip.Back);
                if (co && clip.Fx != null && clipFxMat != null && !clipNoFx)
                {
                    // the clip's effects: a quad over exactly the view (uv 0..1 = the screen)
                    clipFxMat.mainTexture = clip.Fx;
                    float qh = HalfH, qw = qh * Aspect;
                    int q = clipB.v.Count;
                    clipB.v.Add(new Vector3(c.x - qw, y, c.y - qh)); clipB.v.Add(new Vector3(c.x + qw, y, c.y - qh)); clipB.v.Add(new Vector3(c.x + qw, y, c.y + qh)); clipB.v.Add(new Vector3(c.x - qw, y, c.y + qh));
                    clipB.u.Add(new Vector2(0f, 0f)); clipB.u.Add(new Vector2(1f, 0f)); clipB.u.Add(new Vector2(1f, 1f)); clipB.u.Add(new Vector2(0f, 1f));
                    for (int j = 0; j < 4; j++) clipB.c.Add(Color.white);
                    clipB.i.Add(q); clipB.i.Add(q + 2); clipB.i.Add(q + 1); clipB.i.Add(q); clipB.i.Add(q + 3); clipB.i.Add(q + 2);
                }
                Vector3 gr = GradeNow();
                if (gradeMat != null && (gr.x > 0f || gr.y > 0f || gr.z > 0.002f))
                {
                    // the grade: a quad over exactly the view, a little larger than it (no seam at the edges)
                    gradeMat.SetFloat("_Neg", gr.x); gradeMat.SetFloat("_Bin", gr.y); gradeMat.SetFloat("_Gray", gr.z);
                    float qh = HalfH * 1.02f, qw = qh * Aspect;
                    int q = gradeB.v.Count;
                    gradeB.v.Add(new Vector3(c.x - qw, y, c.y - qh)); gradeB.v.Add(new Vector3(c.x + qw, y, c.y - qh)); gradeB.v.Add(new Vector3(c.x + qw, y, c.y + qh)); gradeB.v.Add(new Vector3(c.x - qw, y, c.y + qh));
                    gradeB.u.Add(new Vector2(0f, 0f)); gradeB.u.Add(new Vector2(1f, 0f)); gradeB.u.Add(new Vector2(1f, 1f)); gradeB.u.Add(new Vector2(0f, 1f));
                    for (int j = 0; j < 4; j++) gradeB.c.Add(Color.white);
                    gradeB.i.Add(q); gradeB.i.Add(q + 2); gradeB.i.Add(q + 1); gradeB.i.Add(q); gradeB.i.Add(q + 3); gradeB.i.Add(q + 2);
                }
                float wipe = ph == Ph.Intro && pt > 1.38f ? Mathf.Lerp(0f, 1.1f, (pt - 1.38f) / (IntroLen - 1.38f)) : -1f;
                seaMat.SetFloat("_Wipe", wipe);
                float fill = 0f, crack = 0f, red = flashRed * 0.75f, white = flashWhite, pulse = 0f;
                if (ph == Ph.Finale)
                {
                    fill = Smooth((pt - 0.75f) / 0.7f);
                    crack = Smooth((pt - 0.8f) / 0.9f) * 1.1f;
                    white = Mathf.Max(white, Smooth((pt - 1.72f) / 0.12f) * (1f - Smooth((pt - 2.05f) / 0.25f)));
                    red = Mathf.Max(red, Smooth((pt - 2.02f) / 0.1f) * (1f - Smooth((pt - 3.0f) / 0.3f)));
                    white = Mathf.Max(white, Smooth((pt - 2.95f) / 0.3f) * fade);
                    pulse = Mathf.Sin(pt * 30f) * Smooth((pt - 0.8f) / 0.3f);
                }
                List<DHit> hs = Cur.hits;
                for (int i = 0; i < hs.Count; i++) if (hs[i].done) pulse = Mathf.Max(pulse, 1f - Smooth((pt - hs[i].t) / 0.3f));
                seaMat.SetFloat("_Fill", fill); seaMat.SetFloat("_Crack", crack); seaMat.SetFloat("_Red", red); seaMat.SetFloat("_White", white); seaMat.SetFloat("_Pulse", pulse);
                int k = seaB.v.Count;
                Vector2 p0 = c + new Vector2(-hw, -hh), p1 = c + new Vector2(hw, -hh), p2 = c + new Vector2(hw, hh), p3 = c + new Vector2(-hw, hh);
                seaB.v.Add(new Vector3(p0.x, y, p0.y)); seaB.v.Add(new Vector3(p1.x, y, p1.y)); seaB.v.Add(new Vector3(p2.x, y, p2.y)); seaB.v.Add(new Vector3(p3.x, y, p3.y));
                float e = 0.02f;
                seaB.u.Add(new Vector2(-e, -e)); seaB.u.Add(new Vector2(1f + e, -e)); seaB.u.Add(new Vector2(1f + e, 1f + e)); seaB.u.Add(new Vector2(-e, 1f + e));
                Color col = new Color(1f, 1f, 1f, fade);
                for (int j = 0; j < 4; j++) seaB.c.Add(col);
                seaB.i.Add(k); seaB.i.Add(k + 2); seaB.i.Add(k + 1); seaB.i.Add(k); seaB.i.Add(k + 3); seaB.i.Add(k + 2);
            }

            private float EndA { get { return ph == Ph.Finale ? 1f - Smooth((pt - 1.72f) / 0.15f) : 1f; } }

            /// <summary>The pulled-in creatures: each on its own card, turned to face her, its reflection under it. While she
            /// waits they glow red (marked); struck, they flash and reel.</summary>
            private void Foes(float y)
            {
                foeEmit.Clear();
                float endA = EndA;
                if (endA <= 0.01f) return;
                Vector2 herS = Screen01(HerAnchor + V(0f, 0.8f, 0f));
                float mark = ph == Ph.Wait ? Mathf.Clamp01(pt / 0.3f) * (0.6f + 0.4f * Mathf.Sin(t * 5f)) : 0f;
                for (int i = 0; i < foes.Count; i++)
                {
                    Foe f = foes[i];
                    Begin(f.b);
                    if (i > 0 && ph == Ph.Attack && attack != 0 && !Directed && pt >= CutClose) continue;
                    float since = t - f.hitAt;
                    float hit = since >= 0f && since < 0.5f ? 1f - Smooth(since / 0.5f) : 0f;
                    Vector3 pos = f.pos + cR * (0.09f * hit * Mathf.Sin(t * 90f + f.seed));
                    float half = f.size * 0.5f;
                    float towardHer = Screen01(pos).x > herS.x ? -1f : 1f;      // the picture faces east: mirror it when she is to its left
                    Vector3 R = cR * towardHer;
                    float reel = -10f * hit;
                    Color col = Color.Lerp(new Color(0.5f, 0.5f, 0.55f, endA), new Color(1f, 0.4f, 0.44f, endA), Mathf.Max(mark * 0.75f, hit * 0.8f));
                    if (since >= 0f && since < 0.07f) col = Color.Lerp(new Color(1f, 0.93f, 0.86f, endA), col, since / 0.07f);
                    Color refl = new Color(0.5f, 0.5f, 0.56f, 0.34f * endA);
                    for (int pass = 0; pass < 2; pass++)
                    {
                        int k0 = f.b.v.Count;
                        for (int j = 0; j < 4; j++)
                        {
                            float u = j == 1 || j == 2 ? 1f : 0f, v = j >= 2 ? 1f : 0f;
                            Vector2 q = new Vector2((u * 2f - 1f) * half, (v * 2f - 1f) * half - f.feet);     // feet at 0
                            q = Rot(q, Vector2.zero, reel * Mathf.Clamp01(q.y / 1.2f));
                            Vector3 P = pos + R * q.x + Vector3.up * q.y;
                            Color c = col;
                            if (pass == 0) { float h = P.y; P.y = -h * 0.92f; P += cR * (0.03f * Mathf.Sin(h * 8f + t * 3f + i)); c = refl; c.a *= Mathf.Clamp01(1f - h / 2.4f); }
                            Vector2 w = Proj(P);
                            f.b.v.Add(new Vector3(w.x, y, w.y)); f.b.u.Add(new Vector2(u, v)); f.b.c.Add(c);
                        }
                        f.b.i.Add(k0); f.b.i.Add(k0 + 2); f.b.i.Add(k0 + 1); f.b.i.Add(k0); f.b.i.Add(k0 + 3); f.b.i.Add(k0 + 2);
                    }
                    foeEmit.Add(f);
                    // the mark: a red glow round it and a thin rim of light at its feet
                    float gl = Mathf.Max(mark * 0.55f, hit);
                    if (gl > 0.01f)
                    {
                        Mk m = Now();
                        Dot(glow, new Vector2(0f, 0.75f), f.size * 1.1f, new Color(1f, 0.1f, 0.2f, 0.32f * gl * endA), y, 1);
                        Dot(glow, new Vector2(0f, 0.05f), f.size * 0.7f, new Color(1f, 0.5f, 0.5f, 0.25f * gl * endA), y, 1);
                        Place(m, pos, cR, Vector3.up);
                    }
                }
            }


            // ------------------------------------------------ her blade's trails
            private void Cuts(float y)
            {
                if (ph == Ph.Wait) return;
                Act a = act;
                for (int i = 0; i < a.cuts.Count; i++) Trail(a.cuts[i], y);
            }

            private void Trail(DCut cu, float y)
            {
                float tau = pt;
                if (tau <= cu.t0) return;
                float head = Mathf.Min(tau, cu.t1);
                float after = tau - cu.t1;
                float D = Smooth((after - 0.06f) / 0.45f) * 1.1f;
                if (D >= 1.05f) return;
                float tail = cu.t0 + Mathf.Max(0f, head - cu.t0) * (tau < cu.t1 ? 0f : 0.25f * Smooth(after / 0.4f));
                if (head - tail < 0.004f) return;
                const int N = 28;
                float sd = (cu.seed % 97) * 0.0103f;
                List<Vector2> inn = new List<Vector2>(N + 1), outr = new List<Vector2>(N + 1);
                for (int i = 0; i <= N; i++)
                {
                    float s = tail + (head - tail) * i / N;
                    Vector2 g = Grip(s); float an = BladeAng(s);
                    Vector2 d = Polar(an, 1f);
                    inn.Add(g + d * (DSword * 1.02f * cu.reach * 0.6f));
                    outr.Add(g + d * (DSword * 1.02f * cu.reach));
                }
                if (distMat != null && cu.big)
                {
                    float S = Smooth(after / 0.03f + 1f) * (1f - Smooth((after - 0.05f) / 0.5f));
                    Ribbon(distB, inn, outr, 1.1f, new Vector2(S, sd), 1f);
                }
                Ribbon(slayB, inn, outr, 0.9f, new Vector2(Smooth((after - 0.02f) / 0.28f) * 1.1f, 1f + sd), 0.9f);
                Ribbon(slayB, inn, outr, 0.7f, new Vector2(Smooth((after - 0.2f) / 0.75f) * 1.1f, 2f + sd), 0.85f);
                Ribbon(slayB, inn, outr, 0.85f * cu.width, new Vector2(D, sd), 0.9f);
                float hl = 1f - Smooth((after - 0.05f) / 0.32f);
                if (hl > 0.01f)
                    for (int i = 0; i < N; i++)
                    {
                        float s0 = Mathf.Sin(Mathf.PI * i / N), s1 = Mathf.Sin(Mathf.PI * (i + 1) / N);
                        Seg(dark, Vector2.LerpUnclamped(inn[i], outr[i], -0.3f), Vector2.LerpUnclamped(inn[i + 1], outr[i + 1], -0.3f), Vector2.Lerp(inn[i + 1], outr[i + 1], 0.45f), Vector2.Lerp(inn[i], outr[i], 0.45f),
                            new Color(0f, 0f, 0f, 0.5f * hl * s0), new Color(0f, 0f, 0f, 0.5f * hl * s1), y);
                        Seg(glow, Vector2.Lerp(outr[i], inn[i], 0.09f), Vector2.Lerp(outr[i + 1], inn[i + 1], 0.09f), outr[i + 1], outr[i],
                            new Color(1f, 0.93f, 0.86f, hl * s0), new Color(1f, 0.93f, 0.86f, hl * s1), y);
                    }
                if (tau < cu.t1)
                {
                    Vector2 hp = outr[N] * 0.7f + inn[N] * 0.3f;
                    Dot(glow, hp, 1.0f, new Color(1f, 0.3f, 0.3f, 0.6f), y, 1);
                    Dot(glow, hp, 0.6f, new Color(1f, 0.93f, 0.86f, 1f), y, 3);
                    Dot(glow, hp, 0.22f, new Color(0.72f, 0.88f, 1f, 0.9f), y, 3);
                }
            }

            /// <summary>A band between two lines of points (uv.x tail -> head, uv.y inner -> outer), widened about its middle.</summary>
            private static void Ribbon(Batch b, List<Vector2> inn, List<Vector2> outr, float widen, Vector2 prm, float alpha)
            {
                int n = inn.Count, k0 = b.v.Count;
                Color col = new Color(1f, 1f, 1f, alpha);
                float y = AltitudeLayer.MetaOverlays.AltitudeFor();
                for (int i = 0; i < n; i++)
                {
                    Vector2 m = (inn[i] + outr[i]) * 0.5f, hlf = (outr[i] - inn[i]) * 0.5f * widen;
                    Vector2 a = m - hlf, e = m + hlf;
                    float u = n > 1 ? (float)i / (n - 1) : 0f;
                    b.v.Add(new Vector3(a.x, y, a.y)); b.u.Add(new Vector2(u, 0f)); b.c.Add(col); b.u2.Add(prm);
                    b.v.Add(new Vector3(e.x, y, e.y)); b.u.Add(new Vector2(u, 1f)); b.c.Add(col); b.u2.Add(prm);
                    if (i == 0) continue;
                    int k = k0 + (i - 1) * 2;
                    b.i.Add(k); b.i.Add(k + 2); b.i.Add(k + 1); b.i.Add(k + 1); b.i.Add(k + 2); b.i.Add(k + 3);
                }
            }

            /// <summary>While she rushes across the stage (the directed first attack): crimson after-images where she just was,
            /// each at its own place on the stage, fading the further back.</summary>
            /// <summary>How much of her is drawn: 1 whole, 0 gone (she moves faster than the eye; only after-images show).</summary>
            private float Vis(float tau) { Act a = Cur; return a == null || a.vis.Empty ? 1f : Mathf.Clamp01(a.vis.At(tau)); }

            /// <summary>Her after-images. She is not shown crossing the stage: where she leaves, crimson images of her run
            /// ahead, stretch and thin out; where she arrives, images close on her from the way she came.</summary>
            private void Ghosts(float y, Vector3 R)
            {
                if (!(ph == Ph.Attack && Directed) || act.after.Empty) return;
                float af = act.after.At(pt);
                if (Mathf.Abs(af) < 0.004f || Mathf.Abs(af) > 0.996f) return;
                Texture tex = act.back.At(pt) > 0.5f ? (portraitN ?? portraitE) : portraitE;
                if (tex == null) return;
                puppetMat.mainTexture = tex;
                bool leaving = af > 0f;
                float p = leaving ? af : 1f + af;                                   // 0 .. 1 through the effect
                float env = leaving ? Smooth(p / 0.12f) * (1f - Smooth((p - 0.3f) / 0.7f)) : Smooth(p / 0.2f) * (1f - Smooth((p - 0.55f) / 0.45f));
                float span = leaving ? 4.2f * (0.15f + 0.85f * p) : -3.6f * (1f - p) * (1f - p);
                Vector3 now = HerAnchor;
                Vector2 root = new Vector2(act.ox.At(pt), -Feet + act.oy.At(pt) + act.lift.At(pt));
                float lean = -act.lean.At(pt), crouch = act.crouch.At(pt), sx = act.sx.At(pt);
                const int N = 7;
                for (int g = N; g >= 0; g--)
                {
                    float u = g / (float)N;
                    float al = env * (g == 0 ? 0.55f * (1f - p) : 0.62f * (1f - 0.8f * u));
                    if (al < 0.01f) continue;
                    Mk m = Now();
                    Grid(root, lean, crouch, sx * (1f + (leaving ? 0.7f * p : 0.5f * (1f - p)) * u), new Color(1f, 0.24f + 0.2f * (1f - u), 0.3f + 0.16f * (1f - u), al), y, false);
                    float way = act.run.Empty ? 0f : act.run.At(pt);
                    Place(m, now + new Vector3((Mathf.Abs(way) > 0.5f ? Mathf.Sign(way) : face) * span * Mathf.Pow(u, 1.3f), 0f, 0f), R, Vector3.up);
                }
            }

            // ------------------------------------------------ her body and blade (2D, on her card)
            private void Body(float y, bool reflection)
            {
                Act a = Cur;
                float tau = Tau;
                bool back = a.back.At(tau) > 0.5f;
                Texture tex = back ? (portraitN ?? portraitE) : portraitE;
                if (tex == null) return;
                puppetMat.mainTexture = tex;
                Vector2 root = Root(tau);
                float lift = Lift(tau), lean = -a.lean.At(tau), crouch = a.crouch.At(tau), sx = a.sx.At(tau);
                float endA = ph == Ph.Finale ? 1f - Smooth((pt - 3.2f) / 0.3f) : 1f;
                if (stage) { endA *= Vis(tau); if (endA < 0.004f) return; }
                if (!reflection)
                {
                    // the rush: after-images behind her while she crosses the stage
                    float dv = a.dash.At(tau), dv0 = a.dash.At(tau - 0.03f);
                    if (Mathf.Abs(dv - dv0) > 0.02f)
                        for (int g = 1; g <= 3; g++) Grid(root + new Vector2(-0.55f * g, lift), lean, crouch, sx, new Color(1f, 0.3f, 0.36f, 0.4f / g), y, false);
                }
                Grid(root + new Vector2(0f, lift), lean, crouch, sx, reflection ? new Color(0.6f, 0.6f, 0.66f, endA) : new Color(1f, 1f, 1f, endA), y, false);
                float outA = a.out_.At(tau) * endA;
                if (outA > 0.01f && !(stage && Blade3Ready))
                {
                    float ang = BladeAng(tau), reach = BladeReach(tau), face = BladeFace(tau);
                    float bSize = DSword * reach, bThin = DThin / reach * Mathf.Max(Mathf.Abs(face), 0.14f);
                    bool edgeUp = face < 0f;
                    Vector2 grip = Grip(tau);
                    float spd = Mathf.Abs(Mathf.DeltaAngle(BladeAng(tau - 0.016f), ang));
                    if (spd > 4f && !reflection && !(stage && ph == Ph.Attack && (attack == 0 || Directed)))
                        for (int k = 3; k >= 1; k--)
                        {
                            float tk = tau - 0.012f * k;
                            Sword(Grip(tk), BladeAng(tk), new Color(1f, 0.4f, 0.42f, outA * 0.4f / k), y, DSword, DThin);
                        }
                    Sword(grip, ang, reflection ? new Color(0.6f, 0.6f, 0.66f, outA) : new Color(1f, 1f, 1f, outA), y, bSize, bThin, edgeUp);
                    if (!reflection && stage && ph != Ph.Intro)
                    {
                        // a keen blade: a narrow crimson breath round it and a hair-thin ivory line on its edge, to the very tip
                        Vector2 tip = grip + Polar(ang, DBlade * reach);
                        float sheen = 1f - Mathf.Abs(face);                     // edge-on to us: the edge catches the light
                        Strip(glow, grip + Polar(ang, 0.25f * reach), tip, 0.075f + 0.05f * sheen, new Color(1f, 0.08f, 0.18f, (0.32f + 0.25f * sheen) * outA), y, 0, true);
                        Spike(glow, grip + Polar(ang, 0.28f * reach), tip, 0.028f + 0.03f * sheen, new Color(1f, 0.95f, 0.9f, 0.85f * outA), new Color(1f, 0.97f, 0.94f, 0.95f * outA), y);
                        if (sheen > 0.05f) Dot(glow, grip + Polar(ang, DBlade * reach * 0.62f), 0.55f * sheen, new Color(1f, 0.93f, 0.88f, 0.8f * sheen * outA), y, 3);
                        if (spd < 1.5f && ph != Ph.Wait) Dot(glow, tip, 0.5f, new Color(0.75f, 0.85f, 1f, 0.5f * outA), y, 3);
                        if (ph == Ph.Wait)
                        {
                            float gk = Mathf.Repeat(t * 0.55f, 1f), ga = Mathf.Sin(Mathf.PI * Mathf.Clamp01(gk * 1.6f));
                            Dot(glow, grip + Polar(ang, DBlade * reach * (0.2f + 0.8f * Mathf.Clamp01(gk * 1.6f))), 0.3f * ga, new Color(0.72f, 0.88f, 1f, 0.85f * ga * outA), y, 3);
                        }
                    }
                }
            }

            /// <summary>Her portrait on a bendable grid: sx scales it sideways (negative mirrors it - turning, spinning,
            /// stretching on a dash), crouch squashes it toward her feet, lean bends it from the hips up, the coat trails.
            /// mirror: drawn upside down below her feet as her reflection on the sea.</summary>
            private void Grid(Vector2 root, float lean, float crouch, float sx, Color col, float y, bool mirror, float lift = 0f)
            {
                float half = PuppetSize * 0.5f;
                float lag = Mathf.Clamp(lean, -25f, 25f) * 0.012f;
                int k0 = puppetB.v.Count;
                for (int gy = 0; gy <= GY; gy++)
                    for (int gx = 0; gx <= GX; gx++)
                    {
                        float u = gx / (float)GX, v = gy / (float)GY;
                        Vector2 q = new Vector2((u * 2f - 1f) * half * sx, (v * 2f - 1f) * half);
                        float hem = Mathf.Clamp01((-0.05f - q.y) / 0.6f);
                        q.x += lag * hem * hem;
                        q.y = Feet + (q.y - Feet) * crouch;
                        float lw = Mathf.Clamp01((q.y - Feet) / 1.2f);
                        q = Rot(q, new Vector2(0f, Feet), lean * (0.35f + 0.65f * lw));
                        if (mirror)
                        {
                            q.y = Feet - (q.y - Feet) * 0.9f - lift;
                            q.x += 0.035f * Mathf.Sin(q.y * 9f + t * 3f);
                        }
                        Vector2 w = root + q;
                        Color c = col;
                        if (mirror) c.a *= Mathf.Clamp01(1f - (Feet - q.y) / 1.8f);
                        puppetB.v.Add(new Vector3(w.x, y, w.y)); puppetB.u.Add(new Vector2(u, v)); puppetB.c.Add(c);
                    }
                for (int gy = 0; gy < GY; gy++)
                    for (int gx = 0; gx < GX; gx++)
                    {
                        int a = k0 + gy * (GX + 1) + gx, b = a + 1, cc = a + GX + 1, d = cc + 1;
                        puppetB.i.Add(a); puppetB.i.Add(cc); puppetB.i.Add(b); puppetB.i.Add(b); puppetB.i.Add(cc); puppetB.i.Add(d);
                    }
            }

            // ------------------------------------------------ the flowers






            // ------------------------------------------------ lightning, bursts, beams




            /// <summary>One piece of a band: p0-p1 along one side, p3-p2 along the other; c0 at its start, c1 at its end.</summary>
            private static void Seg(Batch b, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Color c0, Color c1, float y)
            {
                int k = b.v.Count;
                b.v.Add(new Vector3(p0.x, y, p0.y)); b.v.Add(new Vector3(p1.x, y, p1.y)); b.v.Add(new Vector3(p2.x, y, p2.y)); b.v.Add(new Vector3(p3.x, y, p3.y));
                b.u.Add(new Vector2(0.25f, 0.02f)); b.u.Add(new Vector2(0.25f, 0.02f)); b.u.Add(new Vector2(0.25f, 0.48f)); b.u.Add(new Vector2(0.25f, 0.48f));
                b.c.Add(c0); b.c.Add(c1); b.c.Add(c1); b.c.Add(c0);
                b.i.Add(k); b.i.Add(k + 2); b.i.Add(k + 1); b.i.Add(k); b.i.Add(k + 3); b.i.Add(k + 2);
            }

            /// <summary>A spike of light (or ink) from a, w wide there, to a point at e.</summary>
            private static void Spike(Batch b, Vector2 a, Vector2 e, float w, Color ca, Color ce, float y)
            {
                Vector2 d = e - a; if (d.sqrMagnitude < 1e-8f) return;
                Vector2 n = new Vector2(-d.y, d.x).normalized * (w * 0.5f);
                Seg(b, a - n, e - n * 0.06f, e + n * 0.06f, a + n, ca, ce, y);
            }





            // ------------------------------------------------ the finale's beams and shards (on the screen)
            private void FinaleFx(float y)
            {
                float hh = HalfH;
                // shards: red crystal out of the hole (0), black on white (1), red with ivory edges in red space (2), glass off a blow (3)
                bool inverted = ph == Ph.Finale && pt > 1.87f && pt < 2.2f;
                for (int i = 0; i < shards.Count; i++)
                {
                    Shard s = shards[i]; float age = t - s.born;
                    if (age <= 0f || age >= s.life) continue;
                    float kk = 1f - Mathf.Exp(-age * 1.6f);
                    Vector2 cen = s.c + new Vector2(s.v.x / Aspect, s.v.y) * (kk / 1.6f) * 1.4f;
                    float rot = s.spin + s.rate * age, a = (1f - Smooth((age - s.life * 0.6f) / (s.life * 0.4f))) * Smooth(age / 0.05f);
                    Vector2[] w = new Vector2[s.pts.Length];
                    for (int j = 0; j < w.Length; j++)
                    {
                        Vector2 o = Rot(s.pts[j], Vector2.zero, rot) * (1f + kk * 2.5f);
                        w[j] = ScreenToWorld(new Vector2(cen.x + o.x / Aspect, cen.y + o.y));
                    }
                    if (s.kind == 0) { Poly(glow, w, new Color(1f, 0.15f, 0.24f, 0.7f * a), y); Edge(w, new Color(1f, 0.8f, 0.78f, a), y); }
                    else if (s.kind == 3) { Poly(glow, w, new Color(0.9f, 0.9f, 0.95f, 0.35f * a), y); Edge(w, new Color(1f, 1f, 1f, 0.8f * a), y); }
                    else if (s.kind == 1 || inverted) Poly(dark, w, new Color(0.02f, 0f, 0.01f, 0.95f * a), y);
                    else { Poly(dark, w, new Color(0.25f, 0f, 0.03f, 0.9f * a), y); Edge(w, new Color(1f, 0.75f, 0.72f, 0.8f * a), y); }
                }
                if (ph != Ph.Finale) return;
                // three thick beams through the black hole, slanting up to the right, fading as it fills
                float bt = pt - 0.2f;
                if (bt > 0f && bt < 1.3f)
                {
                    float ex = EaseOut(bt / 0.1f), a = 1f - Smooth((bt - 0.5f) / 0.8f);
                    Vector2 hs = HoleScreen;
                    Vector2 dir = Polar(11f, 1f);
                    float[] off = { 0.13f, 0.02f, -0.12f };
                    for (int i = 0; i < off.Length; i++)
                    {
                        Vector2 mid = ScreenToWorld(hs + new Vector2(0f, off[i]));
                        float L = hh * Aspect * 2.4f * ex, w = hh * (i == 1 ? 0.2f : 0.09f) * (1f - 0.5f * Smooth((bt - 0.45f) / 0.6f));
                        Strip(dark, mid - dir * L, mid + dir * L, w * 2.4f, new Color(0f, 0f, 0f, 0.5f * a), y, 0, true);
                        Strip(glow, mid - dir * L, mid + dir * L, w, new Color(0.95f, 0.05f, 0.14f, 0.75f * a), y, 0, true);
                        Strip(glow, mid - dir * L, mid + dir * L, w * 0.3f, new Color(1f, 0.94f, 0.92f, 0.95f * a), y, 0, true);
                    }
                    // the white glint at the heart of the hole
                    Dot(glow, ScreenToWorld(hs), hh * (0.25f + 0.1f * Mathf.Sin(t * 40f)), new Color(1f, 0.96f, 0.95f, a), y, 3);
                }
            }

            private static void Poly(Batch b, Vector2[] w, Color col, float y)
            {
                int k = b.v.Count;
                for (int j = 0; j < w.Length; j++) { b.v.Add(new Vector3(w[j].x, y, w[j].y)); b.u.Add(new Vector2(0.75f, 0.25f)); b.c.Add(col); }
                for (int j = 1; j < w.Length - 1; j++) { b.i.Add(k); b.i.Add(k + j + 1); b.i.Add(k + j); }
            }

            private static void Edge(Vector2[] w, Color col, float y)
            {
                for (int j = 0; j < w.Length; j++) Strip(glow, w[j], w[(j + 1) % w.Length], 0.04f, col, y, 0, true);
            }

            // ------------------------------------------------ test shots (-acherontestdream -acherontestshots)
            private int shot;
            private static readonly float[] IntroShots = { 0.1f, 0.3f, 0.6f, 1.1f, 1.5f, 1.66f, 1.8f, 2.0f };
            private static readonly float[] WaitShots = { 0.6f };
            private static readonly float[] AttackShots = { 0.05f, 0.12f, 0.17f, 0.2f, 0.24f, 0.28f, 0.32f, 0.36f, 0.4f, 0.46f, 0.6f, 0.9f };
            private static readonly float[] FinaleShots = { 0.1f, 0.16f, 0.3f, 0.6f, 0.9f, 1.2f, 1.6f, 1.8f, 1.95f, 2.2f, 2.6f, 3.1f, 3.4f };
            private int shotPh = -1, shotAttack = -1;
            private static readonly float[] A1Shots = { 0.06f, 0.11f, 0.14f, 0.16f, 0.185f, 0.21f, 0.24f, 0.29f, 0.37f, 0.42f, 0.50f, 0.65f, 0.9f };
            /// <summary>Directed test shots: every 0.05 s over the whole attack.</summary>
            private static readonly bool a1All = GenCommandLine.CommandLineArgPassed("acherona1all"), a1Dense = GenCommandLine.CommandLineArgPassed("acherona1dense"), clipNoFx = GenCommandLine.CommandLineArgPassed("acherona1nofx");
            private static float[] DirShots(float len) { if (a1All) { int m = Mathf.FloorToInt(len * 60f); float[] q = new float[m]; for (int i = 0; i < m; i++) q[i] = i / 60f + 0.001f; return q; } if (a1Dense) { float[] q = new float[28]; for (int i = 0; i < q.Length; i++) q[i] = 0.15f + i / 60f; return q; } int n = Mathf.Clamp(Mathf.FloorToInt(len / 0.05f) + 1, 2, 48); float[] r = new float[n]; for (int i = 0; i < n; i++) r[i] = Mathf.Min(len - 0.01f, 0.02f + i * 0.05f); return r; }
            private void TestShot()
            {
                if (!dreamShots || map != Find.CurrentMap) return;
                int key = (int)ph;
                if (key != shotPh || attack != shotAttack) { shotPh = key; shotAttack = attack; shot = 0; }
                float[] times = ph == Ph.Intro ? IntroShots : ph == Ph.Attack ? AttackShots : ph == Ph.Finale ? FinaleShots : ph == Ph.Wait ? WaitShots : null;
                if (a1Vars && ph == Ph.Attack && (attack == 0 || Directed)) times = d1 != null ? DirShots(d1.len) : A1Shots;
                if (times == null || shot >= times.Length || pt < times[shot]) return;
                                string name = a1Vars && ph == Ph.Attack && attack == 1 && Directed ? "a2v_" + shot : a1Vars && ph == Ph.Attack && attack == 0 ? "a1v" + FirstVar + "_" + shot : ph == Ph.Intro ? "dream_intro_" + shot : ph == Ph.Attack ? "dream_a" + attack + "_" + shot : ph == Ph.Wait ? "dream_w" + attack + "_" + shot : "dream_fin_" + shot;
                string dir = System.IO.Path.Combine(GenFilePaths.SaveDataFolderPath, "AcheronShots");
                System.IO.Directory.CreateDirectory(dir);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, name + ".png"));
                Log.Message("[Acheron] dream shot " + name + " at " + pt.ToString("0.00"));
                shot++;
            }
        }
    }
}
