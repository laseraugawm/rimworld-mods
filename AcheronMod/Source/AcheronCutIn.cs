// Acheron's Blade and Coat - full-screen anime cut-in for the special follow-up attack.
// Layers are drawn in screen space (OnGUI) over the map, timed in game ticks.
//   0-16    crimson speed lines rushing into a vanishing point
//   14-44   giant lightning pillar splitting a wall of crystal shards
//   42-62   pink-white flash with bold dark red ink spikes
//   60-130  crimson tunnel: neon arcs over a void, lightning cracks, shards flying at the camera, violet sparks
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    [StaticConstructorOnStartup]
    public static class AcheronCutInTex
    {
        public static readonly Texture2D Rush = Get("Rush");
        public static readonly Texture2D Pillar = Get("Pillar");
        public static readonly Texture2D ShardWall = Get("ShardWall");
        public static readonly Texture2D Ink = Get("Ink");
        public static readonly Texture2D Tunnel = Get("Tunnel");
        public static readonly Texture2D Arcs = Get("Arcs");
        public static readonly Texture2D Cracks = Get("Cracks");
        public static readonly Texture2D Sparks = Get("Sparks");
        public static readonly Texture2D ShardSprite = Get("ShardSprite");
        public static readonly Texture2D Bubble = Get("Bubble");
        public static readonly Material Additive;

        /// <summary>Your own frames: every image in Textures/UI/Acheron/CustomCutIn, played in name order.</summary>
        public static readonly List<Texture2D> Custom = ContentFinder<Texture2D>.GetAllInFolder("UI/Acheron/CustomCutIn")
            .OrderBy(t => t.name).ToList();

        static AcheronCutInTex()
        {
            Shader s = ShaderDatabase.MoteGlow;
            if (s != null) Additive = new Material(s);
        }

        private static Texture2D Get(string name)
        {
            return ContentFinder<Texture2D>.Get("UI/Acheron/CutIn/" + name, true);
        }
    }

    public class AcheronCutIn
    {
        public const int Length = 132;

        private struct Particle
        {
            public float angle, speed, spin, size, delay, rot;
            public bool bubble;
        }

        private float elapsed;          // game-time seconds, advanced every frame (smooth, pause-aware)
        private float lastFrameTime = -1f;
        private readonly float createdRealtime = Time.realtimeSinceStartup;
        private readonly List<Particle> particles = new List<Particle>();

        private readonly float customFps;

        private bool UseCustom
        {
            get { return AcheronCutInTex.Custom.Count > 0; }
        }

        public AcheronCutIn() : this(24f)
        {
        }

        public AcheronCutIn(float customFps)
        {
            this.customFps = Mathf.Max(1f, customFps);
            for (int i = 0; i < 46; i++)
            {
                Particle p = new Particle();
                p.angle = Rand.Range(0f, 360f);
                p.speed = Rand.Range(0.5f, 1.3f);
                p.spin = Rand.Range(-240f, 240f);
                p.size = Rand.Range(0.04f, 0.13f);
                p.delay = Rand.Range(60f, 105f);
                p.rot = Rand.Range(0f, 360f);
                p.bubble = i % 5 == 0;
                particles.Add(p);
            }
        }

        public bool Finished
        {
            get
            {
                if (Time.realtimeSinceStartup - createdRealtime > 30f) return true;
                if (UseCustom) return elapsed > AcheronCutInTex.Custom.Count / customFps + 0.15f;
                return elapsed * 60f > Length;
            }
        }

        // ------------------------------------------------------------ helpers

        private static float Fade(float t, float start, float end, float fadeIn, float fadeOut)
        {
            if (t < start || t > end) return 0f;
            float a = 1f;
            if (fadeIn > 0f) a = Mathf.Min(a, (t - start) / fadeIn);
            if (fadeOut > 0f) a = Mathf.Min(a, (end - t) / fadeOut);
            return Mathf.Clamp01(a);
        }

        private static float Phase(float t, float start, float end)
        {
            return Mathf.Clamp01((t - start) / Mathf.Max(1f, end - start));
        }

        /// <summary>Rect that covers the screen with the texture's aspect, scaled around (cx, cy).</summary>
        private static Rect Cover(Texture tex, float scale, float cx, float cy, Vector2 shake)
        {
            float sw = UI.screenWidth, sh = UI.screenHeight;
            float aspect = (float)tex.width / tex.height;
            float w = sw, h = sw / aspect;
            if (h < sh) { h = sh; w = sh * aspect; }
            w *= scale; h *= scale;
            return new Rect(sw * cx - w / 2f + shake.x, sh * cy - h / 2f + shake.y, w, h);
        }

        private static void DrawAlpha(Rect r, Texture tex, float alpha)
        {
            if (alpha <= 0.001f || tex == null) return;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(r, tex, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
        }

        private static void DrawAdd(Rect r, Texture tex, float alpha)
        {
            if (alpha <= 0.001f || tex == null) return;
            Material m = AcheronCutInTex.Additive;
            if (m == null)
            {
                DrawAlpha(r, tex, alpha);
                return;
            }
            Color c = new Color(alpha, alpha, alpha, alpha);
            m.color = c;
            Graphics.DrawTexture(r, tex, new Rect(0f, 0f, 1f, 1f), 0, 0, 0, 0, c, m);
        }

        private static void Fill(Color c)
        {
            if (c.a <= 0.001f) return;
            GUI.color = c;
            GUI.DrawTexture(new Rect(0f, 0f, UI.screenWidth, UI.screenHeight), BaseContent.WhiteTex);
            GUI.color = Color.white;
        }

        private Vector2 Shake(float t)
        {
            float amp = 0f;
            amp = Mathf.Max(amp, 26f * (1f - Phase(t, 14f, 26f)) * (t >= 14f ? 1f : 0f));
            amp = Mathf.Max(amp, 34f * (1f - Phase(t, 42f, 54f)) * (t >= 42f ? 1f : 0f));
            amp = Mathf.Max(amp, 22f * (1f - Phase(t, 60f, 80f)) * (t >= 60f ? 1f : 0f));
            amp = Mathf.Max(amp, 4f * Fade(t, 60f, 128f, 2f, 10f));
            return new Vector2(UnityEngine.Random.Range(-amp, amp), UnityEngine.Random.Range(-amp, amp));
        }

        // ------------------------------------------------------------ draw

        public void Draw()
        {
            if (Event.current.type != EventType.Repaint) return;
            float now = Time.realtimeSinceStartup;
            if (lastFrameTime >= 0f && !Find.TickManager.Paused)
            {
                elapsed += Mathf.Min(now - lastFrameTime, 0.1f) * Mathf.Max(1f, Find.TickManager.TickRateMultiplier);
            }
            lastFrameTime = now;
            float t = elapsed * 60f;
            if (UseCustom)
            {
                DrawCustom();
                return;
            }
            if (t < 0f || t > Length) return;
            float sw = UI.screenWidth, sh = UI.screenHeight;
            Vector2 shake = Shake(t);
            Color oldColor = GUI.color;

            // base: crimson darkness behind every phase
            Fill(new Color(0.12f, 0f, 0.02f, 0.92f * Fade(t, 0f, Length, 3f, 8f)));

            // 1. rush
            float rushA = Fade(t, 0f, 17f, 2f, 4f);
            DrawAdd(Cover(AcheronCutInTex.Rush, 1.05f + 0.25f * Phase(t, 0f, 17f), 0.5f - 0.06f * Phase(t, 0f, 17f), 0.5f, shake), AcheronCutInTex.Rush, rushA);

            // 2. crystal wall + lightning pillar
            float wallA = Fade(t, 14f, 45f, 2f, 6f);
            DrawAlpha(Cover(AcheronCutInTex.ShardWall, 0.85f + 0.45f * Phase(t, 14f, 45f), 0.5f, 0.5f, shake), AcheronCutInTex.ShardWall, wallA);
            float pillarA = Fade(t, 14f, 45f, 1f, 8f) * UnityEngine.Random.Range(0.75f, 1f);
            float ph = sh * 1.15f, pw = ph * 0.5f * (1f + 0.4f * Phase(t, 14f, 20f));
            DrawAdd(new Rect(sw * 0.52f - pw / 2f + shake.x, -sh * 0.07f + shake.y, pw, ph), AcheronCutInTex.Pillar, pillarA);
            DrawAdd(new Rect(sw * 0.52f - pw / 2f + shake.x, -sh * 0.07f + shake.y, pw, ph), AcheronCutInTex.Pillar, pillarA * 0.6f);

            // 3. ink burst
            float inkA = Fade(t, 42f, 62f, 1f, 3f);
            DrawAlpha(Cover(AcheronCutInTex.Ink, 1.02f + 0.14f * Phase(t, 42f, 62f), 0.5f, 0.5f, shake), AcheronCutInTex.Ink, inkA);

            // 4. tunnel
            float tunA = Fade(t, 60f, 130f, 3f, 12f);
            if (tunA > 0f)
            {
                DrawAlpha(Cover(AcheronCutInTex.Tunnel, 1.02f + 0.1f * Phase(t, 60f, 130f), 0.5f, 0.5f, shake), AcheronCutInTex.Tunnel, tunA);

                // the black hole in the heart of the tunnel
                float bhSize = sh * (0.95f + 0.25f * Phase(t, 60f, 130f)) * Mathf.SmoothStep(0.3f, 1f, Phase(t, 60f, 72f));
                Rect bhr = new Rect(sw * 0.5f - bhSize / 2f + shake.x, sh * 0.46f - bhSize / 2f + shake.y, bhSize, bhSize);
                AcheronBlackHole.DrawGUI(bhr, elapsed, tunA);

                float pulse = 1f + 0.04f * Mathf.Sin(t * 0.5f);
                float asz = sh * 1.05f * pulse * (0.85f + 0.15f * Phase(t, 60f, 75f));
                Rect ar = new Rect(sw * 0.5f - asz / 2f + shake.x, sh * 0.44f - asz / 2f + shake.y, asz, asz);
                DrawAdd(ar, AcheronCutInTex.Arcs, tunA);
                DrawAdd(ar, AcheronCutInTex.Arcs, tunA * 0.5f * (0.6f + 0.4f * Mathf.Sin(t * 0.9f)));

                bool crackOn = ((int)t / 3) % 2 == 0 || UnityEngine.Random.value < 0.3f;
                DrawAdd(Cover(AcheronCutInTex.Cracks, 1.02f, 0.5f, 0.5f, shake), AcheronCutInTex.Cracks, tunA * (crackOn ? 1f : 0.35f));

                float spA = Fade(t, 68f, 112f, 2f, 14f);
                float spw = sw * 0.42f * (0.8f + 0.4f * Phase(t, 68f, 80f));
                DrawAdd(new Rect(sw * 0.5f - spw / 2f + shake.x, sh * 0.62f + shake.y, spw, spw * 0.5f), AcheronCutInTex.Sparks, spA);

                DrawParticles(t, tunA, shake);
            }

            // flashes
            float flash = Mathf.Max(Fade(t, 13f, 21f, 1f, 6f) * 0.9f, Fade(t, 58f, 66f, 1f, 6f) * 0.8f);
            flash = Mathf.Max(flash, Fade(t, 124f, Length, 2f, 6f) * 0.7f);
            Fill(new Color(1f, 0.85f, 0.88f, flash));

            GUI.color = oldColor;
        }

        /// <summary>Plays the frames from the CustomCutIn folder full-screen, blending between frames.</summary>
        private void DrawCustom()
        {
            List<Texture2D> frames = AcheronCutInTex.Custom;
            float total = frames.Count / customFps;
            float f = Mathf.Clamp(elapsed * customFps, 0f, frames.Count - 1);
            int a = (int)f;
            int b = Mathf.Min(a + 1, frames.Count - 1);
            float blend = f - a;
            float alpha = Mathf.Clamp01(elapsed / 0.06f) * Mathf.Clamp01((total + 0.15f - elapsed) / 0.15f);
            Fill(new Color(0f, 0f, 0f, alpha));
            Rect ra = Cover(frames[a], 1f, 0.5f, 0.5f, Vector2.zero);
            DrawAlpha(ra, frames[a], alpha);
            if (b != a) DrawAlpha(Cover(frames[b], 1f, 0.5f, 0.5f, Vector2.zero), frames[b], alpha * blend);
            GUI.color = Color.white;
        }

        private void DrawParticles(float t, float alpha, Vector2 shake)
        {
            float sw = UI.screenWidth, sh = UI.screenHeight;
            Vector2 center = new Vector2(sw * 0.5f, sh * 0.44f) + shake;
            Matrix4x4 saved = GUI.matrix;
            foreach (Particle p in particles)
            {
                float u = (t - p.delay) / 40f;
                if (u < 0f || u > 1.3f) continue;
                float dist = sh * p.speed * Mathf.Pow(u, 1.7f) * 1.2f;
                float rad = p.angle * Mathf.Deg2Rad;
                Vector2 pos = center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad) * 0.7f) * dist;
                float size = sh * p.size * (0.3f + u * 2.2f);
                Rect r = new Rect(pos.x - size / 2f, pos.y - size / 2f, size, size);
                float a = alpha * Mathf.Clamp01((1.3f - u) / 0.3f);
                if (p.bubble)
                {
                    DrawAdd(r, AcheronCutInTex.Bubble, a * 0.7f);
                    continue;
                }
                GUIUtility.RotateAroundPivot(p.rot + p.spin * (t - p.delay) / 60f, pos);
                DrawAlpha(r, AcheronCutInTex.ShardSprite, a);
                GUI.matrix = saved;
            }
        }
    }
}
