// Acheron's Blade and Coat - the special follow-up attack, drawn in the world (shares the technique's meshes and materials).
// Real seconds, the world slowed meanwhile:
//   - the draw: she stands where she is (as the puppet), pulls the blade up out of the scabbard, swings it over and holds
//     it up, red petals drifting, sparks crackling along it
//   - the cut: she sweeps it across, level with the ground (any angle). The stroke is one band of light (Acheron/VfxSlash:
//     razor white core, coral heat, crimson glow, light swelling along it) racing as far as the skill reaches; rock
//     bursts up out of the ground along its path behind the head (lit stone meshes, Acheron/VfxRock, glowing cracks, dust,
//     chips), the cut stays burnt into the ground
//   - where it hits, the space tears open ALONG the stroke (flat to the viewer, the rim drawn with the same light as the
//     stroke); it throbs while the pressure builds, light leaking out; at the click of the sheath it rips wide open
//   - through the tear: the black hole made the way the ultimate's cut-in made it, live - a Schwarzschild ray tracer per
//     pixel (Acheron/BlackHoleRT: shadow, photon ring, lensed disc arch, Doppler-bright side, nebula and stars) and the
//     cut-in's glow layer (orbiting disc particles, a churning ring round the shadow, sparks spiralling in, red arcs
//     crackling, rays, pulses on every hit)
//   - it hangs there for a while (enemies are cut again), then the tear closes, the rocks sink back and everything fades
using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    public partial class AcheronSlashFx
    {
        private static readonly List<Special> specials = new List<Special>();
        private static int specialsStarted;

        /// <summary>Starts the special attack's picture. onBreak: the moment the glass shatters (the big hit);
        /// onExtra(i): extra cut i on a random enemy, returns where it landed (Vector3.zero: nobody left).</summary>
        public static void StartSpecial(Map map, Pawn caster, Vector3 target, float range, Action onBreak, Func<int, Vector3> onExtra, int extraHits)
        {
            specials.Add(new Special(map, caster, target, range, onBreak, onExtra, extraHits) { number = specialsStarted++ });
        }

        public static bool SpecialActive { get { return specials.Count > 0; } }

        private static float SpecialFactor
        {
            get { float f = 1f; for (int i = 0; i < specials.Count; i++) f = Mathf.Min(f, specials[i].Factor); return f; }
        }

        private static bool SpecialHides(Pawn p)
        {
            for (int i = 0; i < specials.Count; i++) if (specials[i].caster == p && specials[i].t < specials[i].handOff) return true;
            return false;
        }

        private static void UpdateSpecials(float dt)
        {
            // the special runs on its own clock (real seconds, stopped while paused) so it stays on its sound at any game speed
            bool paused = Find.TickManager == null || Find.TickManager.Paused;
            dt = paused ? 0f : Mathf.Min(Time.deltaTime, 0.1f);
            SpecialSfx.PauseAll(paused);
            if (specialShots) dt = Mathf.Min(dt, 0.034f);      // test shots: no jumps over the short beats after a capture
            for (int i = specials.Count - 1; i >= 0; i--)
            {
                Special s = specials[i];
                try { s.Advance(dt); }
                catch (Exception e) { Log.Error("[Acheron] special attack failed: " + e); s.t = s.life + 1f; }
                if (s.t > s.life || s.map == null || s.map.Disposed) { s.StopSound(); specials.RemoveAt(i); }
            }
        }

        /// <summary>The skill's own sound (Sounds/Acheron/SpecialSfx, the user's personal copy, if installed): a flat 2D
        /// one-shot that starts with the special, pauses with the game and is cleaned up with it.</summary>
        private static class SpecialSfx
        {
            private static readonly List<AudioSource> live = new List<AudioSource>();
            private static int has = -1;
            private static AudioClip clip;

            public static AudioSource Play()
            {
                if (has < 0) { clip = ContentFinder<AudioClip>.Get("Acheron/SpecialSfx", false); has = clip != null ? 1 : 0; }
                if (has == 0) return null;
                GameObject go = new GameObject("AcheronSpecialSfx");
                UnityEngine.Object.DontDestroyOnLoad(go);
                AudioSource src = go.AddComponent<AudioSource>();
                src.clip = clip; src.spatialBlend = 0f; src.loop = false;
                src.volume = Mathf.Clamp01(Prefs.VolumeGame * 1.05f);
                src.Play();
                live.Add(src);
                return src;
            }

            /// <summary>Keeps the picture on the sound: if a hitch let the sound run ahead, the picture catches up.</summary>
            public static float Sync(AudioSource src, float t)
            {
                if (src == null || src.clip == null || !src.isPlaying) return t;
                float at = src.time;
                return at > t + 0.04f && at < src.clip.length - 0.05f ? at : t;
            }

            public static void PauseAll(bool paused)
            {
                for (int i = live.Count - 1; i >= 0; i--)
                {
                    AudioSource src = live[i];
                    if (src == null) { live.RemoveAt(i); continue; }
                    if (paused && src.isPlaying) src.Pause();
                    else if (!paused && !src.isPlaying && src.time > 0f && src.time < src.clip.length - 0.05f) src.UnPause();
                    src.volume = Mathf.Clamp01(Prefs.VolumeGame * 1.05f);
                }
            }

            public static void Stop(AudioSource src)
            {
                if (src == null) return;
                live.Remove(src);
                UnityEngine.Object.Destroy(src.gameObject);
            }
        }

        /// <summary>Which way she faces for a stroke along d: sideways unless it goes steeply up or down the screen.</summary>
        public static Rot4 SpecialFacing(Vector2 d)
        {
            if (Mathf.Abs(d.y) > Mathf.Abs(d.x) * 1.6f) return d.y > 0f ? Rot4.North : Rot4.South;
            return d.x >= -0.05f ? Rot4.East : Rot4.West;
        }

        private static Vector2 Flat(Vector3 v) { return new Vector2(v.x, v.z); }
        private static IntVec3 Cell(Vector2 v) { return new Vector3(v.x, 0f, v.y).ToIntVec3(); }
        private static readonly bool specialShots = GenCommandLine.CommandLineArgPassed("acherontestspecial") && GenCommandLine.CommandLineArgPassed("acherontestshots");
        private static readonly Vector2 FlatUV = new Vector2(0.75f, 0.25f);     // a full-alpha point of the atlas (the soft dot's centre)

        private class Special
        {
            public readonly Map map;
            public readonly Pawn caster;
            public float t, life, handOff;
            public int number;
            private int shot;

            private readonly Vector2 o, tg, d, n;       // her, the target, the stroke's direction and its normal
            private readonly Vector2 c0, ax, nx;        // the tear: its middle (standing up from the target), its axis (up the screen), sideways
            private readonly float L, f, dAng, tilt;    // the stroke's reach; +1 east, -1 west; the stroke's angle; how far the tear leans to the right (degrees)
            private readonly Rot4 face;
            private readonly System.Random rng;
            private readonly int seed;
            private readonly Action onBreak;
            private readonly Func<int, Vector3> onExtra;
            private readonly int extraHits;
            private int extrasDone;
            private AudioSource sfx;
            private bool sfxTried;
            private bool rockShake, drawSound, swingSound, hitSound, clickSound, burstSound, broke;
            private float nextShake;

            // timing: the draw (pull it out, swing it over, hold), the cut, the crack, the pressure, the burst, the hole
            // (all of it fits inside the skill's sound, Sounds/Acheron/SpecialSfx, 2.87 s: rumble from 0, the draw's hiss 0.5-0.9 s,
            //  a low swell to the cut at 1.32 s, crackle 1.36-2.0 s (the stroke, rocks, the tear rips into the hole at RipAt), a swell
            //  2.1-2.4 s (the hole pulls harder), dead silence at 2.43 s (CutAt: the hole collapses, a ring runs out, the tear shuts))
            private const float DrawStart = 0.4f, DrawFree = 0.78f, DrawEnd = 1.0f, SwingAt = 1.27f, SwingTime = 0.1f, SlashAt = 1.32f, SlashFly = 0.14f, RipAt = 1.7f, BuildAt = 2.08f, CutAt = 2.43f;
            private const float BurstLen = 0.85f;
            private readonly float tHit, tCrack, tSwell, tBurst, tShatter, tFade, holdEnd;
            // the glass round the hit (an ellipse), the tear (a lens along the stroke), the hole's arcs
            private const float A = 4.7f, B = 3.7f, Ls = 4.5f, Hmax = 3.1f, HoleSize = 12.5f;
            private const int TK = 64;                 // samples along the tear

            private readonly Arc fly, swing;
            private readonly List<Piece> pieces = new List<Piece>();
            private readonly List<Spike> spikes = new List<Spike>();
            private readonly List<P> hsparks = new List<P>();
            private readonly List<P> speed = new List<P>(), rays = new List<P>(), debris = new List<P>(), embers = new List<P>(), bolts = new List<P>(), sparks = new List<P>(), marks = new List<P>(), petals = new List<P>(), leaks = new List<P>(), flows = new List<P>(), fog = new List<P>(), flecks = new List<P>(), bubbles = new List<P>(), glints = new List<P>();
            private readonly List<Feather> feathers = new List<Feather>();
            /// <summary>A crescent mesh of the cut (Acheron/Crescent): sweeps in from its tail in headT, hangs, then cools to ink
            /// and is eaten away (from 'hang' after it was born, or at the silence at the latest). ink: a black brush stroke.</summary>
            private class Cr { public Arc arc; public float born, headT, hang, w, off, split, seed, inten; public bool ink, keepToEnd; }
            private readonly List<Cr> crs = new List<Cr>();
            private class Feather { public Vector2[] pts; public float born, s0, side, len; public Vector2 vel; public float spin; }
            private readonly List<Cut> cuts = new List<Cut>();
            private class Cut { public Vector2 a, b; public float born; }
            private static bool grabFlip = GenCommandLine.CommandLineArgPassed("acherongrabflip");

            private class Piece { public Vector2 cen, vel, axis, slide; public Vector2[] v; public float act, burst, spin, flipRate, flipPhase, endFade, tint, side; public bool dark, frame; }
            private class Spike { public Vector2[] pts; public float born, w, s0, side; }

            public Special(Map map, Pawn caster, Vector3 target, float range, Action onBreak, Func<int, Vector3> onExtra, int extraHits)
            {
                this.map = map; this.caster = caster; this.onBreak = onBreak; this.onExtra = onExtra; this.extraHits = extraHits;
                rng = new System.Random(Rand.Int);
                seed = rng.Next(1, 9999);
                o = Flat(caster.DrawPos); tg = Flat(target);
                Vector2 dd = tg - o;
                if (dd.sqrMagnitude < 0.01f) dd = new Vector2(1f, 0f);
                float D = dd.magnitude;
                d = dd / D; n = new Vector2(-d.y, d.x);
                L = Mathf.Max(range, D + 2f);
                f = d.x >= -0.05f ? 1f : -1f;
                dAng = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                // the tear stands up from the aimed spot and leans with the stroke: nearly upright for a stroke across the
                // screen, well aside for one going up or down it (so it never stands over her)
                // the tear opens along the stroke itself, at the target, flat to the viewer
                tilt = 0f;
                ax = d; nx = new Vector2(-ax.y, ax.x);
                c0 = tg;
                face = SpecialFacing(d);
                PreparePortrait(caster, face);

                float frac = Mathf.Clamp01((D - 0.7f) / (L - 0.7f));
                tHit = SlashAt + SlashFly * (1f - Mathf.Pow(1f - frac, 0.25f));
                tCrack = tHit + 0.03f;
                tSwell = tCrack + 0.06f;
                tBurst = Mathf.Max(tCrack + 0.22f, RipAt);
                tShatter = tBurst;
                tFade = CutAt;
                life = tFade + 1.0f;
                handOff = tBurst;
                holdEnd = SwingAt + 0.22f;     // back to rest before the hand-off at the rip

                // the flying stroke: a very wide circle, almost a straight line, bowing a little toward the top of the screen
                {
                    const float R = 38f;
                    Vector2 s0 = o + d * 0.7f, e = o + d * L, mid = (s0 + e) * 0.5f;
                    Vector2 nb = n.y >= 0f ? n : -n;
                    float half = Mathf.Asin(Mathf.Clamp((L - 0.7f) * 0.5f / R, 0f, 0.99f)) * Mathf.Rad2Deg;
                    float s = nb == n ? -1f : 1f;
                    fly = NewArc(mid, Mathf.Atan2(nb.y, nb.x) * Mathf.Rad2Deg, s, half, R, 1.3f);
                }
                // the sweep: the blade turns level with the ground round her hands (a flat ellipse on the screen), from
                // behind her, round one side, to past the way the stroke flies - so it looks different at every angle
                {
                    float phi = dAng - f * 67.5f, pr = phi * Mathf.Deg2Rad;
                    swing = NewArc(Hands + new Vector2(SweepRx * Mathf.Cos(pr), SweepRy * Mathf.Sin(pr)), phi, f, 97.5f, SweepRx, 0.5f);
                    swing.ry = SweepRy;
                }

                MakeRocks();
                MakeHoleBits();
                MakeCrescents();

                // red speed lines along the ground
                for (int i = 0; i < 22; i++)
                {
                    float q = F(-1f, 1f); q = q * Mathf.Abs(q) * 1.7f;
                    speed.Add(new P { p = new Vector2(F(0.05f, 0.8f) * L, q), born = SlashAt + F(-0.01f, 0.06f), life = F(0.16f, 0.3f), size = F(1.5f, 4.2f), stretch = F(0f, 1f) });
                }
                // ink and red flecks thrown off the stroke as its head goes by
                for (int i = 0; i < 46; i++)
                {
                    float u = F(0.05f, 1f), sd = i % 2 == 0 ? 1f : -1f;
                    flecks.Add(new P { p = new Vector2(u, sd * F(0f, 0.25f)), v = n * sd * F(1.5f, 4.5f) + d * F(0.5f, 3f), born = SlashAt + SlashFly * Mathf.Pow(u, 1.6f) * 0.7f + F(0f, 0.03f), life = F(0.3f, 0.75f), size = F(0.06f, 0.16f), stretch = F(2f, 5f), dark = i % 3 != 0 });
                }
                // sparks sprayed off the head as it flies (ivory/coral, a few cold)
                for (int i = 0; i < 80; i++)
                {
                    float x = Mathf.Lerp(0.9f, L, Mathf.Pow(F(0f, 1f), 0.8f)), sd = i % 2 == 0 ? 1f : -1f;
                    hsparks.Add(new P { p = new Vector2(x, sd * F(0f, 0.15f)), v = d * F(2f, 8f) + n * sd * F(0.6f, 4.5f) + new Vector2(0f, F(0.3f, 3f)), born = HeadAt(x) + F(0f, 0.02f), life = F(0.25f, 0.6f), size = F(0.05f, 0.11f), col = i % 7 == 0 ? new Color(0.65f, 0.82f, 1f) : i % 3 == 0 ? new Color(1f, 0.95f, 0.9f) : new Color(1f, 0.42f, 0.38f) });
                }
                // the hit at the target
                for (int i = 0; i < 16; i++)
                {
                    float a = i * 22.5f + F(-8f, 8f);
                    rays.Add(new P { p = tg, v = Polar(a, 1f), born = tHit + F(0f, 0.02f), life = F(0.16f, 0.3f), size = F(1.2f, 3f), stretch = F(0.1f, 0.26f), col = i % 3 == 0 ? new Color(1f, 0.92f, 0.9f) : new Color(1f, 0.3f, 0.32f) });
                }
                // small glass bits bursting out as the tear opens
                for (int i = 0; i < 52; i++)
                {
                    Vector2 at = c0 + ax * F(-A, A) * 0.8f + nx * F(-B, B) * 0.5f;
                    Vector2 dir = (at - c0).sqrMagnitude > 0.01f ? (at - c0).normalized : Polar(F(0f, 360f), 1f);
                    float pick = F(0f, 1f);
                    Color col = pick < 0.55f ? new Color(1f, 0.3f, 0.32f) : pick < 0.9f ? new Color(1f, 0.82f, 0.78f) : new Color(0.66f, 0.62f, 1f);
                    debris.Add(new P { p = at, v = dir * F(5f, 14f) + new Vector2(F(-1f, 1f), F(-1f, 2f)), born = tShatter + F(-0.02f, 0.06f), life = F(0.45f, 1.1f), size = F(0.1f, 0.3f), stretch = F(1.5f, 3f), col = col });
                }
                // embers and black motes rising out of the tear
                for (int i = 0; i < 40; i++)
                {
                    bool dark = i % 4 == 0;
                    float s = F(-0.8f, 0.8f) * Ls, sd = i % 2 == 0 ? 1f : -1f;
                    embers.Add(new P { p = new Vector2(s, sd), v = nx * sd * F(0.2f, 0.8f) + ax * F(-0.3f, 0.3f) + new Vector2(0f, F(0.1f, 0.6f)), born = tShatter + F(0.03f, CutAt - tShatter), life = F(0.4f, 0.8f), size = dark ? F(0.2f, 0.5f) : F(0.08f, 0.22f), dark = dark, col = dark ? new Color(0.03f, 0f, 0.02f) : i % 9 == 1 ? new Color(0.65f, 0.45f, 1f) : new Color(1f, 0.22f, 0.26f) });
                }
                // lightning off the tear's rim
                for (int i = 0; i < 16; i++)
                    bolts.Add(new P { p = new Vector2(F(-0.75f, 0.75f) * Ls, F(0f, 1000f)), stretch = i % 2 == 0 ? 1f : -1f, born = tShatter + 0.08f + F(0f, CutAt - tShatter - 0.12f), life = F(0.1f, 0.18f), size = F(0.7f, 1.6f) });
                // sparks crackling on the blade while she holds it up
                for (int i = 0; i < 10; i++)
                    sparks.Add(new P { p = new Vector2(F(0.2f, 0.95f), F(0f, 1000f)), born = DrawEnd - 0.1f + F(0f, 0.4f), life = F(0.1f, 0.18f), size = F(0.4f, 0.8f), stretch = i % 2 == 0 ? 1f : -1f });
                // light leaking out of the slit while the pressure builds
                for (int i = 0; i < 26; i++)
                    leaks.Add(new P { p = new Vector2(F(-0.8f, 0.8f) * Ls, i % 2 == 0 ? 1f : -1f), size = F(0.6f, 2.2f), stretch = F(-35f, 35f), born = F(0f, 6.28f), life = F(9f, 19f), v = new Vector2(F(0f, 1f), 0f) });
                // energy pouring out of the gaps: ribbons curling off the rim, and a red haze
                for (int i = 0; i < 30; i++)
                    flows.Add(new P { p = new Vector2(F(-0.85f, 0.85f) * Ls, i % 2 == 0 ? 1f : -1f), size = F(1.3f, 3.6f), stretch = F(0f, 1f), born = F(0.45f, 1.1f), life = F(0.12f, 0.4f), v = new Vector2(F(-0.7f, 0.7f), F(0.1f, 0.9f)), bend = F(3f, 7f) });
                for (int i = 0; i < 16; i++)
                    fog.Add(new P { p = new Vector2(F(-0.8f, 0.8f) * Ls, i % 2 == 0 ? 1f : -1f), size = F(1.4f, 3f), stretch = F(0f, 1f), born = F(0.18f, 0.4f), v = new Vector2(F(-0.5f, 0.5f), F(0.2f, 0.8f)), dark = i % 4 == 3 });
            }

            private Arc NewArc(Vector2 target, float phi, float s, float sweep, float r, float w)
            {
                Arc a = new Arc { phi = phi, s = s, sweep = sweep, rx = r, ry = r, w = w, tilt = 0f, turn = 0f, flip = false, axis = d, target = target, seed = rng.Next(1, 9999) };
                a.spurAt = new float[4]; a.spurH = new float[4];
                for (int i = 0; i < 4; i++) { a.spurAt[i] = F(0.4f, 0.95f); a.spurH[i] = F(0.2f, 0.45f) * (i % 2 == 0 ? 1f : -0.6f); }
                return a;
            }

            private float F(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
            private Vector2 W(float s, float q) { return c0 + ax * s + nx * q; }
            /// <summary>The fissure's sideways wander at s along the stroke.</summary>
            private float Jag(float s) { return (Noise(s * 0.6f + 7f, seed) - 0.5f) * 0.3f + (Noise(s * 2.1f + 1f, seed + 5) - 0.5f) * 0.05f; }

            // ------------------------------------------------ the tear
            private static float Taper(float s) { float x = s / Ls; return Mathf.Abs(x) >= 1f ? 0f : Mathf.Pow(1f - x * x, 0.7f); }
            /// <summary>How far the tear opens at s once it stands wide (its outline wanders).</summary>
            private float Hfull(float s) { float x = s / Ls; float k = Mathf.Abs(x) >= 1f ? 0f : Mathf.Pow(1f - x * x, 0.5f); return Hmax * k * (0.92f + 0.14f * Noise(s * 0.8f + 3f, seed + 11)); }
            /// <summary>The pressure building in the slit, 0..1, and its throb (faster and faster).</summary>
            private float Swell { get { return Smooth((t - tSwell) / (tBurst - tSwell)); } }
            private float Throb { get { float u = Mathf.Max(0f, t - tSwell); return 0.5f + 0.5f * Mathf.Sin(6.2832f * (2.2f * u + 3.2f * u * u)); } }
            /// <summary>0..1: how far the tear stands open after the burst (and closes at the end).</summary>
            private float Opened { get { return EaseOut((t - tShatter) / 0.25f) * (1f - Smooth((t - tFade - 0.1f) / 0.45f)); } }

            /// <summary>Half the tear's height at sample i (side +1 above the fissure, -1 below), jagged.</summary>
            private float HW(int i, float side)
            {
                float s = Mathf.Lerp(-Ls, Ls, i / (float)TK), tp = Taper(s);
                if (tp <= 0f || t < tCrack) return 0f;
                float sw = Swell;
                // the slit is torn, not cut: it gapes in places and nearly closes in others
                float gape = 0.65f + 0.7f * Mathf.Pow(Noise(i * 0.42f + 3f, seed + 31), 1.6f);
                float slit = (0.04f + 0.06f * Smooth((t - tCrack) / 0.3f) + sw * (0.12f + 0.16f * Throb)) * tp * gape;
                float hj = Hash(i * 7 + seed + (side > 0f ? 101 : 0));
                // the open rim: a slow wander, torn teeth on it, here and there a flap hanging in or a bite out
                float jag = (Noise(i * 0.22f, seed + (side > 0f ? 7 : 3)) - 0.5f) * 0.45f + (Noise(i * 0.9f, seed + (side > 0f ? 17 : 13)) - 0.5f) * 0.08f + (hj - 0.5f) * 0.0f;
                float open = Opened;
                float wide = Hfull(s) + jag * tp;
                return Mathf.Max(0f, Mathf.Lerp(slit, wide, open)) * (1f - Smooth((t - tFade - 0.35f) / 0.25f));
            }
            private Vector2 Edge(int i, float side)
            {
                float s = Mathf.Lerp(-Ls, Ls, i / (float)TK);
                return W(s, Jag(s) + side * HW(i, side));
            }
            /// <summary>0..1: how far inside the open tear a point is (soft at the rim).</summary>
            private float Inside(Vector2 p)
            {
                Vector2 r = p - c0;
                float s = Vector2.Dot(r, ax), q = Vector2.Dot(r, nx) - Jag(s);
                float fi = (s + Ls) / (2f * Ls) * TK;
                if (fi <= 0f || fi >= TK) return 0f;
                int i = Mathf.FloorToInt(fi); float u = fi - i;
                float side = q >= 0f ? 1f : -1f;
                float hw = Mathf.Lerp(HW(i, side), HW(Mathf.Min(i + 1, TK), side), u);
                return Smooth((hw - Mathf.Abs(q)) / 0.3f);
            }

            /// <summary>How fast the world runs: nearly stopped through the draw, the crack and the burst, slowed while the hole hangs there.</summary>
            public float Factor
            {
                get
                {
                    float k1 = Smooth(t / 0.08f) * (1f - Smooth((t - tShatter - 0.2f) / 0.3f));
                    float k2 = Smooth((t - tShatter) / 0.3f) * (1f - Smooth((t - tFade) / 0.6f));
                    return Mathf.Min(Mathf.Lerp(1f, 0.12f, k1), Mathf.Lerp(1f, 0.3f, k2));
                }
            }

            public void Advance(float dt)
            {
                t += dt;
                IntVec3 cell = caster.Spawned ? caster.Position : Cell(tg);
                bool here = map == Find.CurrentMap;
                if (!sfxTried) { sfxTried = true; if (here) sfx = SpecialSfx.Play(); }
                if (sfx != null && !specialShots) t = SpecialSfx.Sync(sfx, t);
                if (!drawSound && t >= DrawStart - 0.02f) { drawSound = true; }
                if (!swingSound && t >= SwingAt) { swingSound = true; }
                if (!rockShake && t >= SlashAt + 0.06f) { rockShake = true; if (here) Find.CameraDriver.shaker.DoShake(0.9f); }
                if (!hitSound && t >= tHit)
                {
                    hitSound = true;
                   
                    if (here) Find.CameraDriver.shaker.DoShake(1.2f);
                }
                // the pressure: small shakes, closer and harder
                if (t > tSwell + 0.1f && t < tBurst && t >= nextShake)
                {
                    float sw = Swell;
                    if (here) Find.CameraDriver.shaker.DoShake(0.15f + 0.5f * sw);
                    nextShake = t + Mathf.Lerp(0.2f, 0.07f, sw);
                }
                if (!clickSound && t >= CutAt) { clickSound = true; if (here) Find.CameraDriver.shaker.DoShake(1.4f); }
                if (t > BuildAt && t < CutAt && t >= nextShake) { if (here) Find.CameraDriver.shaker.DoShake(0.12f + 0.4f * Suck); nextShake = t + 0.07f; }
                if (!broke && t >= tShatter)
                {
                    broke = true;
                    if (here) Find.CameraDriver.shaker.DoShake(2.2f);
                    if (onBreak != null) { try { onBreak(); } catch (Exception e) { Log.Error("[Acheron] special hit failed: " + e); } }
                }
                while (extrasDone < extraHits && t >= ExtraAt(extrasDone))
                {
                    Vector3 at = Vector3.zero;
                    if (onExtra != null) { try { at = onExtra(extrasDone); } catch (Exception e) { Log.Error("[Acheron] special extra hit failed: " + e); } }
                    if (at != Vector3.zero)
                    {
                        marks.Add(new P { p = Flat(at), born = t, life = 0.45f, size = F(0f, 180f) });
                    }
                    extrasDone++;
                }
                // the world stays grey while it plays
                if (t < tFade + 0.7f && Find.TickManager != null) AcheronScreen.grayUntil = Mathf.Max(AcheronScreen.grayUntil, Find.TickManager.TicksGame + 6);
            }

            // ------------------------------------------------ screen-wide pieces
            /// <summary>Whether the screen should be dimmed for it, and where its middle is.</summary>
            /// <summary>When extra cut i lands: spread over the time the hole hangs there.</summary>
            private float ExtraAt(int i) { return tShatter + 0.12f + i * (CutAt - tShatter - 0.24f) / Mathf.Max(1, extraHits - 1); }

            public void StopSound() { SpecialSfx.Stop(sfx); sfx = null; }

            public bool Dims { get { return t < tFade + 0.2f; } }
            public Vector2 Centre { get { return t < SlashAt ? Vector2.Lerp(o, tg, 0.3f) : t < tCrack ? tg : c0; } }

            /// <summary>The moments everything brightens: the stroke and the hit (the burst brings its own light).</summary>
            public float Flash
            {
                get { return Mathf.Max(0.45f * Pulse(t - SlashAt), 0.75f * Pulse(t - tHit)); }
            }
            /// <summary>Kept for the shared vignette; the burst's white is drawn by the burst itself.</summary>
            public float White { get { return 0f; } }
            private static float Pulse(float h) { return h < -0.02f || h > 0.3f ? 0f : Smooth((h + 0.02f) / 0.025f) * (1f - Smooth(h / 0.2f)); }

            // ------------------------------------------------ test shots (-acherontestspecial with -acherontestshots)
            private float[] shotTimes;
            private void TestShot()
            {
                if (!specialShots || number > 3 || map != Find.CurrentMap) return;
                if (shotTimes == null)
                    shotTimes = new[] { DrawStart + 0.3f, DrawEnd - 0.05f, SwingAt + 0.05f, SlashAt + 0.05f, SlashAt + 0.1f, tHit + 0.06f, tHit + 0.16f, tBurst - 0.08f, tBurst + 0.03f, tBurst + 0.12f,
                                        tBurst + 0.3f, BuildAt, CutAt - 0.06f, CutAt + 0.07f, CutAt + 0.2f, CutAt + 0.4f };
                if (shot >= shotTimes.Length) return;
                if (shot == 0) { Vector2 cam = (o + tg) * 0.5f + new Vector2(0f, 1.2f); Find.CameraDriver.SetRootPosAndSize(new Vector3(cam.x, 0f, cam.y), 10f); }
                if (t < shotTimes[shot]) return;
                string dir = System.IO.Path.Combine(GenFilePaths.SaveDataFolderPath, "AcheronShots");
                System.IO.Directory.CreateDirectory(dir);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "spec_" + number + "_" + shot + ".png"));
                Log.Message("[Acheron] special shot " + shot + " at " + t.ToString("0.00") + " s");
                shot++;
            }

            // ------------------------------------------------ per frame
            public void Build(float y)
            {
                TestShot();
                Veil(y);
                Petals(y);
                Scabbard(y);
                Hole(y); Tear(y); Flow(y); HoleFx(y);
                if (cresMat != null) Crescents(y);
                Swing(y);
                Fly(y);
                Impact(y);
                Bits(y);
                Blade(y);
            }

            /// <summary>The camera's view as a rectangle on the map (with a margin), and its half height.</summary>
            private static bool View(out Vector2 cc, out float hh, out float hw)
            {
                Camera cam = Find.Camera;
                cc = Vector2.zero; hh = hw = 0f;
                if (cam == null) return false;
                hh = cam.orthographicSize * 1.3f; hw = hh * cam.aspect;
                cc = Flat(cam.transform.position);
                return true;
            }

            /// <summary>A colour over the whole screen (dark batch: it covers what the game drew).</summary>
            private static void Cover(Color col, float y)
            {
                Vector2 cc; float hh, hw;
                if (!View(out cc, out hh, out hw)) return;
                Fill(dark, new[] { cc + new Vector2(-hw, -hh), cc + new Vector2(hw, -hh), cc + new Vector2(hw, hh), cc + new Vector2(-hw, hh) }, cc, col, col, y);
            }

            /// <summary>The screen darkens a little as the pressure builds and more while the hole hangs open.</summary>
            private void Veil(float y)
            {
                float k = Mathf.Max(0.55f * Swell * (t < tBurst ? 1f : 0f), Smooth((t - tShatter) / 0.3f) * (1f - Smooth((t - tFade) / 0.8f)));
                if (k <= 0f) return;
                Cover(new Color(0.03f, 0f, 0.012f, 0.48f * k), y);
            }


            // ------------------------------------------------ her and the blade
            private struct Pz { public float lean, crouch, lift, shift; public Pz(float l, float c, float li, float s) { lean = l; crouch = c; lift = li; shift = s; } }
            private static Pz Mx(Pz a, Pz b, float k) { return new Pz(Mathf.Lerp(a.lean, b.lean, k), Mathf.Lerp(a.crouch, b.crouch, k), Mathf.Lerp(a.lift, b.lift, k), Mathf.Lerp(a.shift, b.shift, k)); }
            private static readonly Pz Rest = new Pz(0f, 1f, 0f, 0f), Ready = new Pz(-3f, 0.95f, 0f, -0.03f), Pull = new Pz(-5f, 1.03f, 0.03f, -0.05f), Up = new Pz(-10f, 0.92f, -0.01f, -0.1f), Strike = new Pz(13f, 0.88f, -0.02f, 0.16f);

            private Pz PoseNow()
            {
                if (t < DrawStart) return Mx(Rest, Ready, Smooth(t / DrawStart));
                if (t < DrawFree) return Mx(Ready, Pull, Smooth((t - DrawStart) / (DrawFree - DrawStart)));
                if (t < DrawEnd) return Mx(Pull, Up, EaseOut((t - DrawFree) / (DrawEnd - DrawFree)));
                if (t < SwingAt) { Pz u = Up; u.lean += Mathf.Sin(t * 37f) * 0.5f * Smooth((t - DrawEnd) / 0.1f); return u; }
                if (t < SwingAt + SwingTime) return Mx(Up, Strike, EaseOut((t - SwingAt) / SwingTime));
                Pz held = Mx(Strike, Rest, 0.15f);
                if (t < holdEnd) return Mx(Strike, held, Smooth((t - SwingAt - SwingTime) / (holdEnd - SwingAt - SwingTime)));
                return Mx(held, Rest, Smooth((t - holdEnd) / (handOff - 0.03f - holdEnd)));
            }

            public bool ShowsPuppet { get { return t < handOff; } }

            public void Puppet(float y)
            {
                bool upDown = face == Rot4.North || face == Rot4.South;
                Texture tex = face == Rot4.West ? portraitW : face == Rot4.North ? portraitN : face == Rot4.South ? portraitS : portraitE;
                if (tex == null) return;
                puppetMat.mainTexture = tex;
                Pz p = PoseNow();
                float lean = -f * p.lean * (upDown ? 0.4f : 1f);
                float alpha = Smooth(t / 0.03f);
                Vector2 root = o + new Vector2(d.x * p.shift, p.lift + d.y * p.shift * 0.6f);
                float half = PuppetSize * 0.5f;
                float lag = Mathf.Clamp(p.lean, -25f, 25f) * 0.012f;
                int k0 = puppetB.v.Count;
                for (int gy = 0; gy <= GY; gy++)
                    for (int gx = 0; gx <= GX; gx++)
                    {
                        float u = gx / (float)GX, v = gy / (float)GY;
                        Vector2 q = new Vector2((u * 2f - 1f) * half, (v * 2f - 1f) * half);
                        float hem = Mathf.Clamp01((-0.05f - q.y) / 0.6f);
                        q.x -= f * lag * hem * hem;
                        q.y = Feet + (q.y - Feet) * p.crouch;
                        float lw = Mathf.Clamp01((q.y - Feet) / 1.2f);
                        q = Rot(q, new Vector2(0f, Feet), lean * (0.35f + 0.65f * lw));
                        Vector2 w = root + q;
                        puppetB.v.Add(new Vector3(w.x, y, w.y)); puppetB.u.Add(new Vector2(u, v)); puppetB.c.Add(new Color(1f, 1f, 1f, alpha));
                    }
                for (int gy = 0; gy < GY; gy++)
                    for (int gx = 0; gx < GX; gx++)
                    {
                        int a = k0 + gy * (GX + 1) + gx, b = a + 1, cc = a + GX + 1, dd = cc + 1;
                        puppetB.i.Add(a); puppetB.i.Add(cc); puppetB.i.Add(b); puppetB.i.Add(b); puppetB.i.Add(cc); puppetB.i.Add(dd);
                    }
            }

            /// <summary>The sheath's angle at her hip: upright, its end leaning back behind her.</summary>
            private float SheathAng { get { return -90f - f * 50f; } }
            private const float BladeLen = SwordSize * 1.05f;
            private const float SweepRx = 2.4f, SweepRy = 1.25f, GripOut = 0.3f;
            private Vector2 Hands { get { return o + new Vector2(0f, 0.28f); } }
            /// <summary>0..1: how much of the blade is out of the scabbard.</summary>
            private float Out(float time) { return Smooth((time - DrawStart) / (DrawFree - DrawStart)); }
            private Vector2 Mouth0 { get { return o + new Vector2(f * 0.12f, 0.12f); } }

            /// <summary>Where the blade points round her: held back at her side, then swept across (the sweep's angle).</summary>
            private float SweepAng(float time) { return Mathf.Lerp(swing.Th0, swing.Th1, EaseOut((time - SwingAt) / SwingTime)); }
            /// <summary>A direction level with the ground as it looks on the screen (flattened).</summary>
            private static Vector2 Level(float deg) { float a = deg * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(a), Mathf.Sin(a) * SweepRy / SweepRx); }
            /// <summary>How long the blade looks: full length from the side, shorter as it points toward or away from the viewer.</summary>
            private float Fore(float time)
            {
                if (time < DrawFree) return 1f;
                float k = Level(SweepAng(time)).magnitude;
                return time < DrawEnd ? Mathf.Lerp(1f, k, EaseOut((time - DrawFree) / (DrawEnd - DrawFree))) : k;
            }

            /// <summary>The blade's angle: point down in the scabbard as she pulls it out, brought back to her side, then swept across.</summary>
            private float BladeAng(float time)
            {
                if (time < DrawFree) return SheathAng;
                Vector2 v = Level(SweepAng(time));
                float side = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
                if (time < DrawEnd) return Mathf.LerpAngle(SheathAng, side, EaseOut((time - DrawFree) / (DrawEnd - DrawFree)));
                return side;
            }

            private Vector2 GripAt(float time)
            {
                Vector2 sa = Polar(SheathAng, 1f);
                if (time < DrawFree) return Mouth0 - sa * (1.0f * Out(time));
                Vector2 hand = Hands + Level(SweepAng(time)) * GripOut;
                if (time < DrawEnd) return Vector2.Lerp(Mouth0 - sa * 1.0f, hand, EaseOut((time - DrawFree) / (DrawEnd - DrawFree)));
                return hand;
            }

            /// <summary>The scabbard at her hip: it slides back as she pulls, then fades out.</summary>
            private void Scabbard(float y)
            {
                float a = Smooth(t / 0.05f) * (1f - Smooth((t - DrawFree) / 0.35f));
                if (a <= 0f) return;
                Vector2 ax = Polar(SheathAng, 1f);
                Vector2 mouth = Mouth0 + ax * (1.1f * Out(t));
                Vector2 end = mouth + ax * BladeLen * 0.95f;
                const int K = 6;
                for (int i = 0; i < K; i++)
                {
                    float u0 = i / (float)K, u1 = (i + 1) / (float)K, fade = 1f - 0.6f * u0;
                    Vector2 p0 = Vector2.Lerp(mouth, end, u0), p1 = Vector2.Lerp(mouth, end, u1);
                    Strip(dark, p0, p1, 0.17f, new Color(0.05f, 0.02f, 0.04f, 0.92f * a * fade), y, 0, true);
                    Strip(glow, p0, p1, 0.035f, new Color(0.9f, 0.1f, 0.16f, 0.45f * a * fade), y, 0, true);
                }
                // the glint where the blade leaves the mouth
                float pulling = Env(t - DrawStart, DrawFree - DrawStart + 0.15f);
                if (pulling > 0f)
                {
                    Dot(glow, mouth, 0.9f, new Color(1f, 0.3f, 0.32f, 0.55f * pulling), y, 1);
                    Dot(glow, mouth, 0.7f, new Color(1f, 0.88f, 0.84f, 0.9f * pulling), y, 3);
                }
            }

            private void Blade(float y)
            {
                float a = Smooth((t - DrawStart) / 0.04f) * (1f - Smooth((t - holdEnd - 0.1f) / 0.18f));
                if (a <= 0f) return;
                float ang = BladeAng(t);
                Vector2 grip = GripAt(t);
                float fore = Fore(t);
                // it comes out of the scabbard: only the part that is out shows
                float reveal = t < DrawFree ? Mathf.Max(0.04f, Out(t)) : 1f;
                // the trail of the tip as she swings it over, and as she cuts
                bool over = t > DrawFree && t < DrawEnd + 0.12f, cut = t > SwingAt && t < SwingAt + SwingTime * 1.8f;
                if (over || cut)
                {
                    for (int k = 4; k >= 1; k--)
                    {
                        float tk = t - 0.014f * k;
                        SwordPart(GripAt(tk), BladeAng(tk), new Color(1f, 0.45f, 0.45f, a * 0.36f / k), y, 1f, Fore(tk));
                    }
                    Vector2 prev = grip + Polar(ang, BladeLen * fore);
                    for (int j = 1; j <= 10; j++)
                    {
                        float tj = t - 0.012f * j;
                        if (tj < DrawFree) break;
                        Vector2 tip = GripAt(tj) + Polar(BladeAng(tj), BladeLen * 0.97f * Fore(tj));
                        float e = 1f - j / 11f;
                        Strip(glow, prev, tip, 0.42f * e, new Color(0.95f, 0.1f, 0.18f, 0.5f * e * a), y, 0, true);
                        Strip(glow, prev, tip, 0.08f * e + 0.02f, new Color(1f, 0.85f, 0.8f, 0.85f * e * a), y, 0, true);
                        prev = tip;
                    }
                }
                SwordPart(grip, ang, new Color(1f, 1f, 1f, a), y, reveal, fore);
                Vector2 tipNow = grip + Polar(ang, BladeLen * reveal * fore);
                // a light running up the blade once it is up, a red glow on it while she holds it
                float shine = Env(t - DrawFree, SwingAt - DrawFree + 0.3f);
                if (shine > 0f)
                {
                    Strip(glow, grip, tipNow, 0.45f, new Color(0.95f, 0.1f, 0.18f, 0.32f * shine), y, 0);
                    Strip(glow, grip + Polar(ang, 0.25f), tipNow, 0.07f, new Color(1f, 0.45f, 0.42f, 0.75f * shine), y, 0);
                }
                float run = Smooth((t - DrawEnd + 0.04f) / 0.32f);
                if (run > 0f && run < 1f) Dot(glow, Vector2.Lerp(grip, tipNow, run), 0.8f, new Color(1f, 0.62f, 0.56f, 0.9f * Mathf.Sin(Mathf.PI * run)), y, 3);
                // a star at the tip once it is held overhead
                float star = Env(t - (DrawEnd + 0.1f), 0.35f);
                if (star > 0f) Dot(glow, grip + Polar(ang, BladeLen * fore), 1.6f * (0.7f + 0.3f * star), new Color(1f, 0.85f, 0.8f, star), y, 3);
                // red sparks crackling along it
                for (int i = 0; i < sparks.Count; i++)
                {
                    P s = sparks[i]; float age = t - s.born;
                    if (age <= 0f || age >= s.life || t > SwingAt) continue;
                    float e = 1f - Smooth(age / s.life);
                    Vector2 q = grip + Polar(ang, BladeLen * s.p.x * fore);
                    Vector2 dir = Polar(ang + s.stretch * 70f, 1f), nrm = new Vector2(-dir.y, dir.x);
                    int sd = (int)s.p.y;
                    for (int k = 0; k < 3; k++)
                    {
                        Vector2 nq = q + dir * (s.size * 0.3f) + nrm * ((Hash(sd + k * 7) - 0.5f) * 0.3f);
                        Strip(glow, q, nq, 0.07f, new Color(1f, 0.15f, 0.25f, 0.6f * e), y, 0, true);
                        Strip(glow, q, nq, 0.025f, new Color(1f, 0.6f, 0.55f, e), y, 0, true);
                        q = nq;
                    }
                }
            }

            /// <summary>Her katana texture, only the part from the hilt up to 'reveal' (0..1) of the picture.</summary>
            private static void SwordPart(Vector2 grip, float ang, Color col, float y, float reveal, float fore = 1f)
            {
                float rot = (ang - 45f) * Mathf.Deg2Rad;
                Vector2 ex = new Vector2(Mathf.Cos(rot), Mathf.Sin(rot)) * SwordSize, ey = new Vector2(-Mathf.Sin(rot), Mathf.Cos(rot)) * SwordSize;
                Vector2 o = grip - ex * 0.17f - ey * 0.17f;
                int k = blade.v.Count;
                Vector2[] q = { o, o + ex * reveal, o + (ex + ey) * reveal, o + ey * reveal };
                Vector2[] uv = { new Vector2(0f, 0f), new Vector2(reveal, 0f), new Vector2(reveal, reveal), new Vector2(0f, reveal) };
                Vector2 bd = Polar(ang, 1f);
                for (int i = 0; i < 4; i++)
                {
                    Vector2 w = q[i];
                    if (fore < 0.999f) w += bd * (Vector2.Dot(w - grip, bd) * (fore - 1f));      // shortened along the blade
                    blade.v.Add(new Vector3(w.x, y, w.y)); blade.u.Add(uv[i]); blade.c.Add(col);
                }
                blade.i.Add(k); blade.i.Add(k + 2); blade.i.Add(k + 1); blade.i.Add(k); blade.i.Add(k + 3); blade.i.Add(k + 2);
                blade.i.Add(k); blade.i.Add(k + 1); blade.i.Add(k + 2); blade.i.Add(k); blade.i.Add(k + 2); blade.i.Add(k + 3);
            }

            /// <summary>Red petals drifting round her while she draws, turning as they fall.</summary>
            private void Petals(float y)
            {
                for (int i = 0; i < petals.Count; i++)
                {
                    P m = petals[i]; float age = t - m.born;
                    if (age <= 0f || age >= m.life) continue;
                    float a = Env(age, m.life);
                    Vector2 c = m.p + m.v * age + new Vector2(Mathf.Sin(age * 3f + m.stretch) * 0.12f, 0f);
                    float rot = m.stretch + age * 140f, squash = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(age * 4f + m.stretch));
                    Vector2 ax = Polar(rot, m.size), ay = Polar(rot + 90f, m.size * 0.5f * squash);
                    if (VfxReady) { Spr(sprInk, c, ax, ay * 1.9f, new Color(m.col.r, m.col.g, m.col.b, 0.95f * a), y, 6f, 0f); continue; }
                    Fill(dark, new[] { c + ax, c + ay, c - ax * 0.7f, c - ay }, c, new Color(m.col.r, m.col.g, m.col.b, 0.95f * a), new Color(m.col.r * 0.7f, m.col.g, m.col.b, 0.85f * a), y);
                }
            }

            // ------------------------------------------------ the strokes
            /// <summary>The hit as the stroke goes through the target.</summary>
            private void Impact(float y)
            {
                float h = t - tHit;
                if (h < 0f || h > 0.5f) return;
                float e = Smooth(h / 0.02f) * (1f - Smooth(h / 0.24f));
                if (e > 0f)
                {
                    Dot(glow, tg, 2.6f, new Color(1f, 0.3f, 0.3f, 0.6f * e), y, 1);
                    Dot(glow, tg, 1.2f, new Color(1f, 0.93f, 0.9f, 0.9f * e), y, 1);
                    Dot(glow, tg, 2.4f * (0.8f + 0.4f * EaseOut(h / 0.15f)), new Color(1f, 0.85f, 0.82f, 0.8f * e), y, 3);
                }
                for (int i = 0; i < rays.Count; i++)
                {
                    P r = rays[i]; float ra = t - r.born;
                    if (ra <= 0f || ra >= r.life) continue;
                    float out_ = EaseOut(ra / r.life), a = 1f - Smooth(ra / r.life);
                    Strip(glow, r.p + r.v * (0.3f + r.size * 0.45f * out_), r.p + r.v * (0.5f + r.size * out_), r.stretch * (1f - 0.5f * out_), new Color(r.col.r, r.col.g, r.col.b, a), y, 2);
                }
            }

            // ------------------------------------------------ the tear
            /// <summary>Energy pouring out of the gaps: ribbons curling off the rim (light running out along them) and a red
            /// haze - a little from the first crack, more as the pressure builds, and on while the tear stands open.</summary>
            private void Flow(float y)
            {
                if (t < tCrack + 0.1f) return;
                float pre = t < tBurst ? Mathf.Max(0.5f * Smooth((t - tCrack - 0.1f) / 0.3f), Swell) : 0f;
                float e = Mathf.Max(pre, 0.85f * Opened);
                if (e <= 0.01f) return;
                for (int i = 0; i < flows.Count; i++)
                {
                    P fl = flows[i];
                    float s = fl.p.x, side = fl.p.y, tp = Taper(s);
                    if (tp <= 0.05f) continue;
                    int si = Mathf.Clamp(Mathf.RoundToInt((s + Ls) / (2f * Ls) * TK), 0, TK);
                    Vector2 at = Edge(si, side);
                    Vector2 dir = (nx * side + ax * fl.v.x).normalized, prp = new Vector2(-dir.y, dir.x);
                    float len = fl.size * (0.45f + 0.75f * e) * (0.4f + 0.6f * tp);
                    float ph = Mathf.Repeat(t * fl.born + fl.stretch, 1f);
                    const int K = 9;
                    Vector2 prev = at;
                    for (int k = 1; k <= K; k++)
                    {
                        float u = k / (float)K, um = u - 0.5f / K;
                        float wob = Mathf.Sin(u * fl.bend - t * 4f * fl.born + fl.stretch * 6.28f) * fl.life * u;
                        Vector2 p = at + dir * (len * u) + prp * wob + new Vector2(0f, fl.v.y * u * u * len * 0.35f);
                        float band = 0.3f + 0.7f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Repeat(um - ph, 1f)), 2f);
                        float al = e * Mathf.Pow(1f - um, 1.3f) * band;
                        Strip(glow, prev, p, 0.36f * (1f - 0.7f * um), new Color(1f, 0.08f, 0.18f, 0.42f * al), y, 0, true);
                        Strip(glow, prev, p, 0.07f * (1f - 0.6f * um) + 0.015f, new Color(1f, 0.88f, 0.82f, 0.9f * al), y, 0, true);
                        prev = p;
                    }
                }
                for (int i = 0; i < fog.Count; i++)
                {
                    P g = fog[i];
                    float s = g.p.x, side = g.p.y, u = Mathf.Repeat(t * g.born + g.stretch, 1f);
                    int si = Mathf.Clamp(Mathf.RoundToInt((s + Ls) / (2f * Ls) * TK), 0, TK);
                    Vector2 at = Edge(si, side) + (nx * side + ax * g.v.x) * (u * 2.2f) + new Vector2(0f, g.v.y * u * 1.2f);
                    float al = e * Mathf.Sin(Mathf.PI * u) * Taper(s);
                    if (g.dark) Dot(dark, at, g.size * (0.6f + 0.6f * u), new Color(0.05f, 0f, 0.02f, 0.3f * al), y, 1);
                    else Dot(glow, at, g.size * (0.7f + 0.8f * u), new Color(1f, 0.1f, 0.16f, 0.16f * al), y, 1);
                }
            }


            private static void Fill(Batch b, Vector2[] w, Vector2 cen, Color cMid, Color cEdge, float y) { Fill(b, w, w.Length, cen, cMid, cEdge, y); }
            private static void Fill(Batch b, Vector2[] w, int nv, Vector2 cen, Color cMid, Color cEdge, float y)
            {
                int k0 = b.v.Count;
                b.v.Add(new Vector3(cen.x, y, cen.y)); b.u.Add(FlatUV); b.c.Add(cMid);
                for (int k = 0; k < nv; k++) { b.v.Add(new Vector3(w[k].x, y, w[k].y)); b.u.Add(FlatUV); b.c.Add(cEdge); }
                Fan(b, k0, nv);
            }
            /// <summary>Triangles from the centre (k0) to each edge, both windings (the panes turn over as they tumble).</summary>
            private static void Fan(Batch b, int k0, int nv)
            {
                for (int k = 0; k < nv; k++)
                {
                    int a = k0 + 1 + k, c = k0 + 1 + (k + 1) % nv;
                    b.i.Add(k0); b.i.Add(c); b.i.Add(a);
                    b.i.Add(k0); b.i.Add(a); b.i.Add(c);
                }
            }

            /// <summary>A soft ring (or disc when r0 is 0): alpha a0 at r0, a1 at r1, squashed to an ellipse (sy).</summary>
            private static void Ring(Batch b, Vector2 at, float r0, float r1, float sy, Color c0, Color c1, float y)
            {
                const int N = 48;
                int k0 = b.v.Count;
                for (int i = 0; i <= N; i++)
                {
                    float a = i * Mathf.PI * 2f / N, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    b.v.Add(new Vector3(at.x + ca * r0, y, at.y + sa * r0 * sy)); b.u.Add(FlatUV); b.c.Add(c0);
                    b.v.Add(new Vector3(at.x + ca * r1, y, at.y + sa * r1 * sy)); b.u.Add(FlatUV); b.c.Add(c1);
                    if (i == 0) continue;
                    int k = k0 + (i - 1) * 2;
                    b.i.Add(k); b.i.Add(k + 1); b.i.Add(k + 2); b.i.Add(k + 1); b.i.Add(k + 3); b.i.Add(k + 2);
                    b.i.Add(k); b.i.Add(k + 2); b.i.Add(k + 1); b.i.Add(k + 1); b.i.Add(k + 2); b.i.Add(k + 3);
                }
            }

            // ------------------------------------------------ the black hole, seen only through the tear
            // ------------------------------------------------ small things

            // ------------------------------------------------ bands of light (Acheron/VfxSlash)
            private static readonly Vector2[] bandP = new Vector2[160];
            private static readonly float[] bandW = new float[160], bandU = new float[160];

            /// <summary>A band of the slash's light through bandP[0..count) with half widths bandW and uv.x bandU.</summary>
            private static void Band(int count, Color glowC, float inten, float seedV, float y)
            {
                if (count < 2 || inten <= 0.001f) return;
                if (slashMat == null)
                {
                    for (int i = 1; i < count; i++)
                    {
                        float w = bandW[i] + bandW[i - 1];
                        Strip(glow, bandP[i - 1], bandP[i], w, new Color(glowC.r, glowC.g, glowC.b, 0.5f * inten), y, 0, true);
                        Strip(glow, bandP[i - 1], bandP[i], w * 0.15f, new Color(1f, 0.95f, 0.92f, inten), y, 0, true);
                    }
                    return;
                }
                int k0 = slashB.v.Count;
                Vector2 prm = new Vector2(inten, seedV);
                for (int i = 0; i < count; i++)
                {
                    Vector2 tgt = bandP[Mathf.Min(i + 1, count - 1)] - bandP[Mathf.Max(i - 1, 0)];
                    if (tgt.sqrMagnitude < 1e-8f) tgt = Vector2.right;
                    Vector2 nn = new Vector2(-tgt.y, tgt.x).normalized * bandW[i];
                    Vector2 a = bandP[i] - nn, b = bandP[i] + nn;
                    slashB.v.Add(new Vector3(a.x, y, a.y)); slashB.u.Add(new Vector2(bandU[i], 0f)); slashB.c.Add(glowC); slashB.u2.Add(prm);
                    slashB.v.Add(new Vector3(b.x, y, b.y)); slashB.u.Add(new Vector2(bandU[i], 1f)); slashB.c.Add(glowC); slashB.u2.Add(prm);
                    if (i == 0) continue;
                    int k = k0 + (i - 1) * 2;
                    slashB.i.Add(k); slashB.i.Add(k + 2); slashB.i.Add(k + 1); slashB.i.Add(k + 1); slashB.i.Add(k + 2); slashB.i.Add(k + 3);
                }
            }

            /// <summary>The slash's band along an arc from angle a0 (tail) to a1 (head): thin at the tail, fullest just behind
            /// the head, drawn to a point at the head.</summary>
            private static void ArcBand(Arc arc, float a0, float a1, float width, float off, Color glowC, float inten, float seedV, float y)
            {
                if (Mathf.Abs(a1 - a0) < 0.05f) return;
                const int N = 56;
                for (int i = 0; i <= N; i++)
                {
                    float u = i / (float)N;
                    bandP[i] = arc.Pt(Mathf.Lerp(a0, a1, u), off);
                    bandW[i] = width * 0.5f * (0.12f + 0.88f * Mathf.Pow(u, 0.75f)) * Smooth((1f - u) / 0.07f + 0.02f);
                    bandU[i] = u;
                }
                Band(N + 1, glowC, inten, seedV, y);
            }

            private static readonly Color SlashRed = new Color(0.95f, 0.05f, 0.15f, 1f);
            private static readonly Color ColdEdge = new Color(0.35f, 0.55f, 1f, 1f);
            private static readonly Vector2 ScreenUp = new Vector2(0f, 1f);

            // ------------------------------------------------ the crescents (the cut seen as thick meshes standing in space)
            private static readonly Color CresBody = new Color(0.92f, 0.07f, 0.15f, 1f);

            /// <summary>A crescent on an ellipse round c (radii rx, ry, turned roll degrees on the screen), centred on angle phi,
            /// sweeping 2*sweep degrees in direction s; it hangs 'hang' seconds before it goes to ink (keepToEnd: till the silence).</summary>
            private void AddCres(Vector2 c, float rx, float ry, float roll, float phi, float s, float sweep, float w, float born, float headT, float hang, bool ink, bool keepToEnd)
            {
                float pr = phi * Mathf.Deg2Rad;
                Arc a = NewArc(c + Rot(new Vector2(rx * Mathf.Cos(pr), ry * Mathf.Sin(pr)), Vector2.zero, roll), phi, s, sweep, rx, w);
                a.rx = rx; a.ry = ry; a.tilt = roll;
                crs.Add(new Cr { arc = a, born = born, headT = headT, hang = hang, w = w, off = 0f, split = 0.55f, seed = F(0.5f, 9.5f), inten = ink ? 0.95f : 1f, ink = ink, keepToEnd = keepToEnd });
            }

            /// <summary>The cut's crescents round the target: a standing C as the stroke goes through, a ring across and a tilted
            /// one when it rips open, a leaning one and a ring behind as it builds, black brush strokes at the silence;
            /// everything cools to ink and smokes away after the silence.</summary>
            private void MakeCrescents()
            {
                Vector2 T = tg + new Vector2(0f, 0.5f);
                float east = f > 0f ? 0f : 180f;
                AddCres(T, 1.5f, 2.9f, -8f * f, east, -f, 80f, 1.25f, tHit - 0.015f, 0.08f, tShatter - tHit - 0.1f, false, false);
                AddCres(tg, 6.0f, 1.9f, -8f * f, 270f, -f, 120f, 0.8f, CutAt - 0.03f, 0.09f, 0.22f, true, false);
                AddCres(tg, 5.6f, 1.7f, 10f * f, 90f, f, 110f, 0.65f, CutAt + 0.02f, 0.08f, 0.28f, true, false);
            }

            private void Crescents(float y)
            {
                float gEnd = Smooth((t - CutAt) / 0.5f);
                for (int i = 0; i < crs.Count; i++)
                {
                    Cr cr = crs[i];
                    float age = t - cr.born;
                    if (age <= 0f) continue;
                    float head = EaseOut(age / cr.headT), tail = 0.32f * Smooth((age - 0.05f) / 0.5f);
                    float dis = cr.keepToEnd ? Mathf.Max(0.1f * Smooth(age / 0.6f), gEnd * 1.06f) : Smooth((age - cr.hang) / 0.5f) * 1.06f;
                    if (dis >= 1.05f) continue;
                    float al = cr.inten * Smooth(age / 0.03f);
                    Arc a = cr.arc;
                    Crescent(a, Mathf.Lerp(a.Th0, a.Th1, Mathf.Min(tail, head)), Mathf.Lerp(a.Th0, a.Th1, head), cr.w, cr.off, cr.split, CresBody, al, dis, cr.ink ? -cr.seed : cr.seed, y);
                    // the hot head while it sweeps in
                    if (!cr.ink && head < 1f)
                    {
                        Vector2 hp = a.Pt(Mathf.Lerp(a.Th0, a.Th1, head), 0.3f * cr.w);
                        Spr(sprAdd, hp, new Vector2(0.7f, 0f), new Vector2(0f, 0.7f), new Color(1f, 0.75f, 0.7f, 0.9f * (1f - head)), y, 1f, 0f);
                    }
                }
                HitLight(y);
            }

            /// <summary>The hit's light: a white four-point star, a red glow low on the ground (it flares with each extra cut),
            /// a thin red line across the target as it rips, short red lightning round the crescents.</summary>
            private void HitLight(float y)
            {
                float h = t - tHit;
                if (h <= 0f) return;
                Vector2 T = tg + new Vector2(0f, 0.5f);
                float st = Smooth(h / 0.015f) * (1f - Smooth((h - 0.03f) / 0.22f));
                if (st > 0f)
                {
                    float grow = 0.7f + 0.3f * EaseOut(h / 0.1f);
                    Vector2 sx = new Vector2(4.2f * grow, 0f), sy = new Vector2(0f, 2.3f * grow);
                    Strip(glow, T - sx, T + sx, 0.45f, new Color(0.95f, 0.12f, 0.2f, 0.5f * st), y, 0, true);
                    Strip(glow, T - sx * 0.9f, T + sx * 0.9f, 0.08f, new Color(1f, 0.95f, 0.92f, st), y, 0, true);
                    Strip(glow, T - sy, T + sy, 0.38f, new Color(0.95f, 0.12f, 0.2f, 0.45f * st), y, 0, true);
                    Strip(glow, T - sy * 0.9f, T + sy * 0.9f, 0.07f, new Color(1f, 0.95f, 0.92f, st), y, 0, true);
                    Spr(sprAdd, T, new Vector2(1.4f, 0f), new Vector2(0f, 1.4f), new Color(1f, 0.9f, 0.86f, 0.8f * st), y, 0f, 0f);
                }
                // the glow on the ground
                float flare = 0f;
                for (int i = 0; i < marks.Count; i++) { float ma = t - marks[i].born; if (ma > 0f && ma < 0.35f) flare = Mathf.Max(flare, 1f - Smooth(ma / 0.35f)); }
                float ga = Smooth(h / 0.06f) * (1f - Smooth((t - tFade - 0.1f) / 0.5f));
                if (ga > 0f)
                {
                    Vector2 g = tg + new Vector2(0f, -0.4f);
                    float gw = 2.6f + 0.8f * EaseOut(h / 0.6f) + 0.4f * flare, gh = gw * 0.3f;
                    Quad(glow, g + new Vector2(-gw, -gh), g + new Vector2(gw, -gh), g + new Vector2(gw, gh), g + new Vector2(-gw, gh), new Color(0.95f, 0.08f, 0.16f, (0.4f + 0.25f * flare) * ga), y, 1);
                }
                // the thin red line across as it rips
                float lh = t - tShatter;
                if (lh > 0f && lh < 0.4f)
                {
                    Vector2 dir = Polar(f > 0f ? -32f : 212f, 1f);
                    float run = EaseOut(lh / 0.07f), la = 1f - Smooth((lh - 0.08f) / 0.3f);
                    Vector2 p0 = T - dir * 7f, p1 = p0 + dir * (14f * run);
                    Strip(glow, p0, p1, 0.2f, new Color(0.95f, 0.06f, 0.16f, 0.5f * la), y, 0, true);
                    Strip(glow, p0, p1, 0.035f, new Color(1f, 0.6f, 0.56f, 0.95f * la), y, 0, true);
                }
            }

            // ------------------------------------------------ the strokes
            /// <summary>The sweep across in front of her: ink under it, the band of light over it, a flare at its head.</summary>
            private void Swing(float y)
            {
                float age = t - SwingAt;
                if (age <= 0f) return;
                float head = EaseOut(age / SwingTime);
                float tail = Smooth((age - 0.05f) / 0.32f);
                float fade = 1f - Smooth((age - 0.2f) / 0.26f);
                if (fade <= 0f) return;
                if (cresMat != null)
                {
                    // a flat crescent turning round her at the height of her hands, hanging a moment, gone to ink
                    float hc = EaseOut(age / (SwingTime * 1.2f)), tc = 0.3f * Smooth((age - 0.05f) / 0.45f);
                    float fc = 1f - Smooth((age - 0.7f) / 0.25f);
                    if (fc > 0f)
                        Crescent(swing, Mathf.Lerp(swing.Th0, swing.Th1, Mathf.Min(tc, hc)), Mathf.Lerp(swing.Th0, swing.Th1, hc), 1.05f, 0.1f, 0.55f, CresBody, fc, Smooth((age - 0.16f) / 0.5f), 2.3f, y);
                    if (head < 1f)
                    {
                        Vector2 hp = swing.Pt(Mathf.Lerp(swing.Th0, swing.Th1, head), 0.3f);
                        Spr(sprAdd, hp, new Vector2(0.8f, 0f), new Vector2(0f, 0.8f), new Color(1f, 0.75f, 0.7f, 1f - head), y, 1f, 0f);
                    }
                    return;
                }
                float aHead = Mathf.Lerp(swing.Th0, swing.Th1, head), aTail = Mathf.Lerp(swing.Th0, swing.Th1, Mathf.Min(tail, head));
                if (Mathf.Abs(aHead - aTail) < 1.5f) return;
                Accent(swing, -0.1f, aTail, aHead, 0.3f, new Color(0.03f, 0f, 0.015f, 0.7f * fade), y, dark);
                ArcBand(swing, aTail, aHead, 1.5f, 0f, SlashRed, 0.3f * fade, 0.7f, y);
                ArcBand(swing, aTail, aHead, 0.66f, 0f, SlashRed, 1.15f * fade, 1.3f, y);
                ArcBand(swing, Mathf.Lerp(aTail, aHead, 0.35f), aHead, 0.16f, 0.2f, SlashRed, 0.7f * fade, 4.1f, y);
                ArcBand(swing, Mathf.Lerp(aTail, aHead, 0.5f), aHead, 0.07f, -0.24f, ColdEdge, 0.5f * fade, 5.7f, y);
                if (head < 1f)
                {
                    Vector2 hp = swing.Pt(aHead, 0f);
                    Spr(sprAdd, hp, new Vector2(0.85f, 0f), new Vector2(0f, 0.85f), new Color(1f, 0.7f, 0.66f, 1f - head), y, 1f, 0f);
                    Spr(sprAdd, hp, new Vector2(1.6f, 0f), new Vector2(0f, 0.07f), new Color(1f, 0.85f, 0.8f, 0.8f * (1f - head)), y, 0f, 0f);
                }
            }

            /// <summary>Angle on the flying stroke's arc where it is x along the stroke from her.</summary>
            private float FlyAng(float x) { return Mathf.Lerp(fly.Th0, fly.Th1, Mathf.Clamp01((x - 0.7f) / (L - 0.7f))); }
            /// <summary>When the stroke's head passes x along it.</summary>
            private float HeadAt(float x) { float q = Mathf.Clamp01((x - 0.7f) / (L - 0.7f)); return SlashAt + SlashFly * (1f - Mathf.Pow(1f - q, 0.25f)); }

            /// <summary>The stroke flying off: one band of light (ink under it), a burning head; the cut stays burnt into the
            /// ground behind it (not across the tear once that opens).</summary>
            private void Fly(float y)
            {
                float age = t - SlashAt;
                if (age <= 0f) return;
                float head = EaseOut(age / SlashFly);
                float tail = Smooth((age - 0.06f) / 0.5f);
                tail = tail * tail * (3f - 2f * tail);
                float fade = 1f - Smooth((age - 0.42f) / 0.4f);
                float th0 = fly.Th0, th1 = fly.Th1;
                float sHead = Mathf.Lerp(th0, th1, head);
                // the cut left on the ground: a black slit with a red rim and a fine hot line, there until the end
                float scar = Smooth((age - 0.03f) / 0.06f) * (0.55f + 0.45f * (1f - Smooth((age - 0.3f) / 0.7f))) * (1f - Smooth((t - tFade) / 0.8f));
                if (scar > 0f)
                {
                    float dt = Vector2.Dot(tg - o, d);
                    float gA = FlyAng(dt - Ls * 0.9f), gB = FlyAng(dt + Ls * 0.9f);
                    bool gap = t >= tCrack;
                    for (int part = 0; part < 2; part++)
                    {
                        float a0 = part == 0 ? th0 : gB, a1 = part == 0 ? (gap ? Mathf.Min(sHead, gA) : sHead) : sHead;
                        if (part == 1 && !gap) break;
                        if ((a1 - a0) * Mathf.Sign(th1 - th0) <= 0.05f) continue;
                        Accent(fly, 0f, a0, a1, 0.16f, new Color(0.02f, 0f, 0.01f, 0.85f * scar), y, dark);
                        Accent(fly, 0f, a0, a1, 0.5f, new Color(0.95f, 0.07f, 0.17f, 0.3f * scar), y);
                        Accent(fly, 0.03f, a0, a1, 0.04f, new Color(1f, 0.85f, 0.8f, 0.75f * scar), y);
                    }
                }
                // red speed lines along the ground
                for (int i = 0; i < speed.Count; i++)
                {
                    P sp = speed[i]; float sa = t - sp.born;
                    if (sa <= 0f || sa >= sp.life) continue;
                    float e = Env(sa, sp.life), go = EaseOut(sa / sp.life);
                    Vector2 a0 = o + d * (sp.p.x + sp.size * go * 0.35f) + n * sp.p.y, a1 = o + d * (sp.p.x + sp.size * (0.3f + go)) + n * sp.p.y;
                    Strip(glow, a0, a1, 0.05f + 0.06f * sp.stretch, new Color(1f, 0.2f, 0.28f, 0.75f * e), y);
                }
                // ink and red flecks thrown off it
                for (int i = 0; i < flecks.Count; i++)
                {
                    P fk = flecks[i]; float fa = t - fk.born;
                    if (fa <= 0f || fa >= fk.life) continue;
                    float kk = 1f - Mathf.Exp(-fa * 4f);
                    Vector2 at = fly.Pt(Mathf.Lerp(th0, th1, fk.p.x), fk.p.y) + fk.v * (kk / 4f) + new Vector2(0f, -0.8f * fa * fa);
                    Vector2 vv = fk.v * Mathf.Exp(-fa * 4f);
                    Vector2 dv = vv.sqrMagnitude > 0.01f ? vv.normalized : d;
                    float l = fk.size * Mathf.Lerp(1f, fk.stretch, Mathf.Clamp01(vv.magnitude / 3f)), e = Env(fa, fk.life);
                    if (fk.dark) Strip(dark, at - dv * l * 0.5f, at + dv * l * 0.5f, fk.size, new Color(0.03f, 0f, 0.015f, 0.85f * e), y, 2);
                    else Strip(glow, at - dv * l * 0.5f, at + dv * l * 0.5f, fk.size * 0.7f, new Color(1f, 0.3f, 0.3f, e), y, 2);
                }
                // sparks sprayed off the head
                for (int i = 0; i < hsparks.Count; i++)
                {
                    P hs = hsparks[i]; float ha2 = t - hs.born;
                    if (ha2 <= 0f || ha2 >= hs.life) continue;
                    float kk = 1f - Mathf.Exp(-ha2 * 5f);
                    Vector2 at = fly.Pt(FlyAng(hs.p.x), hs.p.y) + hs.v * (kk / 5f) + new Vector2(0f, -1.6f * ha2 * ha2);
                    Vector2 vv = hs.v * Mathf.Exp(-ha2 * 5f) + new Vector2(0f, -3.2f * ha2);
                    Vector2 dv = vv.sqrMagnitude > 0.01f ? vv.normalized : d;
                    float e = 1f - Smooth(ha2 / hs.life), l = hs.size * (1.5f + 5f * Mathf.Clamp01(vv.magnitude / 5f));
                    Spr(sprAdd, at, dv * l, new Vector2(-dv.y, dv.x) * hs.size * 0.35f, new Color(hs.col.r, hs.col.g, hs.col.b, e), y, 2f, 0f);
                }
                // glints running along the burnt cut toward the tear, until the rip
                if (t > tHit && t < tBurst)
                {
                    float dt2 = Vector2.Dot(tg - o, d);
                    float xEnd = Mathf.Max(1f, dt2 - Ls * 0.9f);
                    for (int g = 0; g < 4; g++)
                    {
                        float ph = Mathf.Repeat((t - tHit) * 1.6f + g * 0.25f, 1f);
                        float x = Mathf.Lerp(0.9f, xEnd, ph * ph);
                        float e = Mathf.Sin(Mathf.PI * ph) * (1f - Smooth((t - tBurst + 0.15f) / 0.15f));
                        Vector2 at = fly.Pt(FlyAng(x), 0.03f), tn = (fly.Pt(FlyAng(x + 0.1f), 0f) - fly.Pt(FlyAng(x), 0f)).normalized;
                        Spr(sprAdd, at, tn * 0.5f, new Vector2(-tn.y, tn.x) * 0.06f, new Color(1f, 0.9f, 0.86f, 0.9f * e), y, 2f, 0f);
                        Spr(sprAdd, at, tn * 0.35f, new Vector2(-tn.y, tn.x) * 0.35f, new Color(1f, 0.2f, 0.28f, 0.35f * e), y, 0f, 0f);
                    }
                }
                if (fade <= 0f) return;
                float aHead = sHead, aTail = Mathf.Lerp(th0, th1, Mathf.Min(tail, head));
                if (Mathf.Abs(aHead - aTail) < 0.05f) return;
                Accent(fly, -0.12f, aTail, aHead, 0.42f, new Color(0.02f, 0f, 0.01f, 0.75f * fade), y, dark);
                ArcBand(fly, aTail, aHead, 2.4f, 0f, SlashRed, 0.28f * fade, 1.1f, y);
                ArcBand(fly, aTail, aHead, 1.1f, 0f, SlashRed, 1.2f * fade, 2.7f, y);
                ArcBand(fly, Mathf.Lerp(aTail, aHead, 0.3f), aHead, 0.22f, 0.36f, SlashRed, 0.65f * fade, 6.3f, y);
                ArcBand(fly, Mathf.Lerp(aTail, aHead, 0.5f), Mathf.Lerp(aTail, aHead, 0.96f), 0.14f, -0.42f, SlashRed, 0.5f * fade, 8.9f, y);
                ArcBand(fly, Mathf.Lerp(aTail, aHead, 0.4f), Mathf.Lerp(aTail, aHead, 0.985f), 0.06f, -0.2f, ColdEdge, 0.55f * fade, 9.7f, y);
                // after-images: the same band a beat behind, fainter and thinner
                for (int k = 1; k <= 3; k++)
                {
                    float ak = age - 0.022f * k;
                    if (ak <= 0f) break;
                    float hk = EaseOut(ak / SlashFly);
                    float bh = Mathf.Lerp(th0, th1, hk), bt = Mathf.Lerp(th0, th1, Mathf.Min(tail, hk));
                    if (Mathf.Abs(bh - bt) > 0.05f) ArcBand(fly, bt, bh, 0.8f - 0.15f * k, 0.12f * k * (k % 2 == 0 ? -1f : 1f), SlashRed, 0.4f * fade / k, 3.1f + k, y);
                }
                // its head: a white-hot flare with a thin light standing up out of the ground, after-images behind it
                float ha = 1f - Smooth((head - 0.82f) / 0.18f);
                if (ha > 0f)
                    for (int k = 0; k < 4; k++)
                    {
                        float ak = age - 0.014f * k;
                        if (ak <= 0f) break;
                        Vector2 at = fly.Pt(Mathf.Lerp(th0, th1, EaseOut(ak / SlashFly)), 0f);
                        float a = ha / (1f + k * 1.4f);
                        UpLight(at, 2.9f * (1f - 0.12f * k), a, y);
                    }
            }

            /// <summary>A thin light standing up from a point on the ground: widest low, a hair at its top, a flare at its foot.</summary>
            private void UpLight(Vector2 at, float h, float a, float y)
            {
                const int K = 10;
                for (int k = 0; k <= K; k++)
                {
                    float u = k / (float)K;
                    bandP[k] = at + ScreenUp * Mathf.Lerp(-0.25f, h, u);
                    bandW[k] = 0.3f * Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Max(u, 0.02f), 0.5f)) + 0.01f;
                    bandU[k] = 1f - 0.75f * u;
                }
                Band(K + 1, SlashRed, a * 1.15f, 3.3f, y);
                Spr(sprAdd, at, new Vector2(0.62f, 0f), new Vector2(0f, 0.62f), new Color(1f, 0.7f, 0.66f, 0.6f * a), y, 1f, 0f);
                Spr(sprAdd, at, new Vector2(1.5f, 0f), new Vector2(0f, 0.05f), new Color(1f, 0.88f, 0.84f, 0.55f * a), y, 0f, 0f);
                Spr(sprAdd, at + new Vector2(0f, -0.03f), new Vector2(1.1f, 0f), new Vector2(0f, 0.025f), new Color(0.6f, 0.78f, 1f, 0.35f * a), y, 0f, 0f);
            }

            // ------------------------------------------------ the tear (along the stroke)
            /// <summary>The tear's rim drawn with the stroke's own light (it reads as the cut opening), throbbing as the pressure
            /// builds; light leaks out of it.</summary>
            private void Tear(float y)
            {
                float age = t - tCrack;
                if (age <= 0f) return;
                float grow = EaseOut(age / 0.16f);
                float sw = t < tBurst ? Swell : 0f, th = Throb;
                float open = Opened;
                float rim = Mathf.Clamp01(0.75f + 0.3f * sw * th + 0.35f * open) * (1f - Smooth((t - tFade - 0.3f) / 0.3f));
                if (rim <= 0f) return;
                for (int side = -1; side <= 1; side += 2)
                {
                    int cnt = 0;
                    for (int i = 0; i <= TK; i++)
                    {
                        float s0 = Mathf.Lerp(-Ls, Ls, i / (float)TK);
                        if (s0 + Ls > grow * 2f * Ls) break;
                        float tp = Taper(s0);
                        bandP[cnt] = Edge(i, side);
                        bandW[cnt] = (0.15f + 0.1f * sw * th + 0.07f * open) * (0.3f + 0.7f * tp) + 0.015f;
                        bandU[cnt] = 0.95f - 0.5f * Mathf.Abs(s0) / Ls;
                        cnt++;
                    }
                    Band(cnt, SlashRed, rim * (0.85f + 0.3f * sw * th), side > 0 ? 5.1f : 7.7f, y);
                }
                if (sw > 0f)
                    for (int i = 0; i < leaks.Count; i++)
                    {
                        P lk = leaks[i];
                        if (lk.v.x > 0.3f + 0.7f * sw) continue;
                        float fl = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * lk.life * 0.6f + lk.born)), 3f) * sw;
                        if (fl <= 0.02f) continue;
                        float s = lk.p.x, side = lk.p.y;
                        int si = Mathf.Clamp(Mathf.RoundToInt((s + Ls) / (2f * Ls) * TK), 0, TK);
                        Vector2 at = Edge(si, side);
                        Vector2 dir = Polar(Mathf.Atan2(nx.y * side, nx.x * side) * Mathf.Rad2Deg + lk.stretch, 1f);
                        float len = lk.size * (0.4f + 0.8f * sw) * Taper(s);
                        Strip(glow, at, at + dir * len, 0.07f, new Color(1f, 0.35f, 0.36f, 0.8f * fl), y, 2);
                    }
            }

            // ------------------------------------------------ the black hole, seen through the tear
            private const float BhD = 26f, BhTan = 0.0984f;
            private float Incl { get { return 74f + 2f * Mathf.Sin(t * 0.35f); } }
            // its life after the rip: the lens bubble, the petal shell while it hangs there, the end (shrink to a point, white ring)
            private float Bubble { get { return Smooth((t - tShatter) / 0.08f) * (1f - Smooth((t - tShatter - 0.18f) / 0.32f)); } }
            /// <summary>The swell before the silence: the hole burns and pulls harder.</summary>
            private float Suck { get { return t < CutAt ? Smooth((t - BuildAt) / (CutAt - BuildAt)) : 0f; } }
            private float EndK { get { return Mathf.Clamp01((t - CutAt) / 0.5f); } }
            private float Collapse { get { return Smooth(EndK / 0.25f); } }
            /// <summary>The shadow's radius on the map: it grows as the tear rips open.</summary>
            private float Rsh { get { return 1.05f * (0.7f + 0.3f * EaseOut((t - tShatter) / 0.4f)) * (1f + 0.06f * Suck) * Mathf.Max(0.04f, 1f - 0.93f * Collapse); } }
            /// <summary>The image's axes on the map: along the tear (folded so the disc never stands upside down) and across.</summary>
            private void BhAxes(out Vector2 ex, out Vector2 ey)
            {
                float ang = Mathf.Atan2(ax.y, ax.x) * Mathf.Rad2Deg;
                if (ang > 90f) ang -= 180f; else if (ang <= -90f) ang += 180f;
                ang = Mathf.Clamp(ang, -32f, 32f);          // follows the tear a little, but stays level like the cut-in's
                ex = Polar(ang, 1f); ey = new Vector2(-ex.y, ex.x);
            }
            /// <summary>A point near the hole (r_s units, disc plane z = 0) on the image, in shadow radii (as the shader's camera
            /// sees it, without the lensing); depth > 0 behind the hole.</summary>
            private static Vector2 BhProject(Vector3 p, float inclDeg, out float depth)
            {
                float a = inclDeg * Mathf.Deg2Rad, sn = Mathf.Sin(a), cs = Mathf.Cos(a);
                Vector3 cpos = new Vector3(0f, -sn, cs) * BhD, fwd = -cpos / BhD, up = new Vector3(0f, cs, sn), right = Vector3.Cross(fwd, up);
                Vector3 r = p - cpos;
                depth = Vector3.Dot(p, fwd);
                float z = Mathf.Max(0.5f, Vector3.Dot(r, fwd));
                return new Vector2(Vector3.Dot(r, right), Vector3.Dot(r, up)) / (z * BhTan);
            }

            private float HoleShow { get { return Smooth((t - tCrack) / 0.15f) * (1f - Smooth((t - tFade - 0.35f) / 0.25f)); } }

            /// <summary>The tear's inside: the ray-traced black hole (or a dark void without the shader).</summary>
            private void Hole(float y)
            {
                if (t < tCrack) return;
                float show = HoleShow;
                if (show <= 0f) return;
                float grow = EaseOut((t - tCrack) / 0.16f);
                bool rt = bhMat != null;
                Vector2 ex, ey; BhAxes(out ex, out ey);
                float rs = Rsh;
                if (rt) { bhMat.SetFloat("_Incl", Incl); bhMat.SetFloat("_Glow", 0.85f + 0.3f * Opened + 0.55f * Suck); }
                Color mid = new Color(0.01f, 0f, 0.006f, 0.97f), rimC = new Color(0.2f, 0f, 0.03f, 0.95f);
                Batch b = rt ? bhB : dark;
                Color life3 = new Color(Bubble, 1f, EndK, 1f);
                Vector2[] q = new Vector2[4];
                for (int i = 0; i < TK; i++)
                {
                    float s0 = Mathf.Lerp(-Ls, Ls, i / (float)TK), s1 = Mathf.Lerp(-Ls, Ls, (i + 1) / (float)TK);
                    if (s0 + Ls > grow * 2f * Ls) continue;
                    q[0] = W(s0, Jag(s0)); q[1] = W(s1, Jag(s1));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        q[2] = Edge(i + 1, side); q[3] = Edge(i, side);
                        int k = b.v.Count;
                        for (int j = 0; j < 4; j++)
                        {
                            b.v.Add(new Vector3(q[j].x, y, q[j].y));
                            if (rt)
                            {
                                Vector2 rel = q[j] - c0;
                                b.u.Add(new Vector2(Vector2.Dot(rel, ex), Vector2.Dot(rel, ey)) / rs);
                                b.c.Add(new Color(life3.r, j < 2 ? 1f : 0f, life3.b, show * (j < 2 ? 1f : 0.92f)));
                            }
                            else { b.u.Add(FlatUV); b.c.Add(j < 2 ? mid : rimC); }
                        }
                        b.i.Add(k); b.i.Add(k + 1); b.i.Add(k + 2); b.i.Add(k); b.i.Add(k + 2); b.i.Add(k + 3);
                        b.i.Add(k); b.i.Add(k + 2); b.i.Add(k + 1); b.i.Add(k); b.i.Add(k + 3); b.i.Add(k + 2);
                    }
                }
            }

            private struct Orb { public float r, phi, size, bright, speed, life, off; public bool cold; }
            private readonly List<Orb> discBits = new List<Orb>(), ringBits = new List<Orb>(), spirals = new List<Orb>();
            private readonly List<float> pulses = new List<float>();

            private void MakeHoleBits()
            {
                for (int i = 0; i < 130; i++)
                    discBits.Add(new Orb { r = 3.2f * Mathf.Pow(12f / 3.2f, Mathf.Pow(F(0f, 1f), 1.4f)), phi = F(0f, 6.283f), size = F(0.025f, 0.07f), bright = F(0.4f, 1f), cold = i % 13 == 0 });
                for (int i = 0; i < 90; i++)
                    ringBits.Add(new Orb { r = F(1.04f, 1.45f), phi = F(0f, 6.283f), size = F(0.03f, 0.09f), bright = F(0.3f, 1f), speed = F(0.5f, 1.3f), off = F(0f, 6.283f), cold = i % 11 == 0 });
                for (int i = 0; i < 44; i++)
                    spirals.Add(new Orb { r = F(2.4f, 5.5f), phi = F(0f, 6.283f), size = F(0.04f, 0.1f), life = F(0.9f, 1.9f), off = F(0f, 1f), speed = F(2f, 4.5f), cold = i % 9 == 0 });
                pulses.Add(tShatter);
                for (int i = 0; i < extraHits; i++) pulses.Add(ExtraAt(i));
            }

            /// <summary>The cut-in's glow layer round the hole, only inside the tear: disc particles orbiting in real perspective
            /// (hidden behind the shadow), a churning ring round the shadow, sparks spiralling in, red arcs crackling, rays,
            /// a pulse on every hit.</summary>
            private void HoleFx(float y)
            {
                BirthAndEnd(y);
                float show = HoleShow * Smooth((t - tCrack - 0.05f) / 0.25f);
                if (show <= 0f) return;
                Vector2 ex, ey; BhAxes(out ex, out ey);
                float rs = Rsh, inc = Incl, open = Mathf.Max(Opened, 0.3f);
                // particles in the disc, orbiting at the Keplerian rate
                for (int i = 0; i < discBits.Count; i++)
                {
                    Orb ob = discBits[i];
                    float om = 2.2f * Mathf.Pow(ob.r, -1.5f) * 2.4f;
                    float ph = ob.phi + om * t;
                    float d0, d1;
                    Vector2 p0 = BhProject(new Vector3(ob.r * Mathf.Cos(ph), ob.r * Mathf.Sin(ph), 0f), inc, out d0);
                    Vector2 p1 = BhProject(new Vector3(ob.r * Mathf.Cos(ph + 0.09f), ob.r * Mathf.Sin(ph + 0.09f), 0f), inc, out d1);
                    if (d0 > 0f && p0.magnitude < 1.2f) continue;
                    Vector2 w0 = c0 + (ex * p0.x + ey * p0.y) * rs, w1 = c0 + (ex * p1.x + ey * p1.y) * rs;
                    float cl = Inside(w0);
                    if (cl <= 0f) continue;
                    // the side coming toward the viewer is brighter (beaming)
                    float beam = 0.55f + 0.45f * Mathf.Clamp(-Mathf.Sin(ph), -1f, 1f);
                    Vector2 dv = w1 - w0; float len = Mathf.Max(dv.magnitude, 0.02f);
                    Vector2 dn = dv / len;
                    Color col = ob.cold ? new Color(0.6f, 0.75f, 1f, 0.7f) : new Color(1f, 0.62f + 0.3f * ob.bright, 0.62f + 0.28f * ob.bright, 1f);
                    col.a *= 0.55f * ob.bright * beam * cl * show * open;
                    Spr(sprAdd, (w0 + w1) * 0.5f, dn * (len * 0.6f + ob.size), new Vector2(-dn.y, dn.x) * ob.size * 0.5f, col, y, 2f, 0f);
                }
                // the churning ring round the shadow
                for (int i = 0; i < ringBits.Count; i++)
                {
                    Orb ob = ringBits[i];
                    float ph = ob.phi + ob.speed * t, rr = ob.r + 0.05f * Mathf.Sin(t * 2.3f + ob.off);
                    Vector2 w = c0 + (ex * Mathf.Cos(ph) + ey * Mathf.Sin(ph)) * rr * rs;
                    float cl = Inside(w);
                    if (cl <= 0f) continue;
                    float tw = 0.65f + 0.35f * Mathf.Sin(t * 3.1f + ob.off * 3f);
                    Color col = ob.cold ? new Color(0.62f, 0.78f, 1f, 0.6f) : i % 3 == 0 ? new Color(1f, 0.93f, 0.9f, 1f) : new Color(1f, 0.22f, 0.3f, 1f);
                    col.a *= ob.bright * tw * cl * show;
                    Vector2 tgt = (-ex * Mathf.Sin(ph) + ey * Mathf.Cos(ph)) * ob.size * 2.2f;
                    Spr(sprAdd, w, tgt, new Vector2(-tgt.y, tgt.x).normalized * ob.size * 0.6f, col, y, 2f, 0f);
                }
                // sparks spiralling in
                for (int i = 0; i < spirals.Count; i++)
                {
                    Orb ob = spirals[i];
                    float u = Mathf.Repeat((t - tCrack) / ob.life + ob.off, 1f);
                    float rr = Mathf.Lerp(ob.r, 1.02f, u * u), ph = ob.phi + ob.speed * u * u * 2f;
                    float rr2 = Mathf.Lerp(ob.r, 1.02f, Mathf.Max(0f, u - 0.05f) * Mathf.Max(0f, u - 0.05f)), ph2 = ob.phi + ob.speed * Mathf.Pow(Mathf.Max(0f, u - 0.05f), 2f) * 2f;
                    Vector2 w = c0 + (ex * Mathf.Cos(ph) + ey * Mathf.Sin(ph) * 0.45f) * rr * rs;
                    Vector2 wb = c0 + (ex * Mathf.Cos(ph2) + ey * Mathf.Sin(ph2) * 0.45f) * rr2 * rs;
                    float cl = Inside(w);
                    if (cl <= 0f) continue;
                    float a = Mathf.Sin(Mathf.PI * u) * cl * show * open;
                    Vector2 dv = w - wb; float len = Mathf.Max(dv.magnitude, 0.03f); Vector2 dn = dv / len;
                    Color sc = ob.cold ? new Color(0.7f, 0.85f, 1f, a) : i % 4 == 0 ? new Color(1f, 0.92f, 0.88f, a) : new Color(1f, 0.5f, 0.48f, a);
                    Spr(sprAdd, (w + wb) * 0.5f, dn * (len * 0.5f + ob.size), new Vector2(-dn.y, dn.x) * ob.size * 0.45f, sc, y, 2f, 0f);
                }
                // red arcs crackling round the hole
                for (int i = 0; i < bolts.Count; i++)
                {
                    P bt = bolts[i]; float bta = t - bt.born;
                    if (bta <= 0f || bta >= bt.life) continue;
                    float e = (1f - Smooth(bta / bt.life)) * show;
                    int sd = (int)bt.p.y;
                    float rr = (1.25f + 1.1f * Hash(sd)) * rs, a0 = Hash(sd + 3) * 360f, span = 35f + 45f * Hash(sd + 5);
                    Vector2 prev = Vector2.zero;
                    for (int k = 0; k <= 7; k++)
                    {
                        float ang = (a0 + span * k / 7f) * Mathf.Deg2Rad, jr = rr * (1f + (Hash(sd + k * 7) - 0.5f) * 0.22f);
                        Vector2 p = c0 + (ex * Mathf.Cos(ang) + ey * Mathf.Sin(ang) * 0.6f) * jr;
                        if (k > 0)
                        {
                            float cl = Inside((p + prev) * 0.5f);
                            if (cl > 0f)
                            {
                                Strip(glow, prev, p, 0.12f, new Color(1f, 0.1f, 0.2f, 0.55f * e * cl), y, 0, true);
                                Strip(glow, prev, p, 0.035f, new Color(1f, 0.88f, 0.84f, e * cl), y, 0, true);
                            }
                        }
                        prev = p;
                    }
                }
                // rays from the photon ring, turning slowly
                for (int i = 0; i < 16; i++)
                {
                    float ang = (i * 22.5f + Hash(i + seed) * 14f + t * 4f) * Mathf.Deg2Rad;
                    Vector2 dir = ex * Mathf.Cos(ang) + ey * Mathf.Sin(ang);
                    float len = (1.2f + 1.6f * Hash(i * 3 + seed)) * rs * (0.8f + 0.2f * Mathf.Sin(t * 1.7f + i));
                    Vector2 p0 = c0 + dir * rs * 1.05f, p1 = p0 + dir * len * 0.5f, p2 = p0 + dir * len;
                    float a = 0.1f * show * open * (1f + 1.5f * Suck);
                    float c1 = Inside(p1), c2 = Inside(p2);
                    if (c1 > 0f) Strip(glow, p0, p1, 0.05f, new Color(1f, 0.6f, 0.6f, a * c1), y, 0, true);
                    if (c2 > 0f) Strip(glow, p1, p2, 0.035f, new Color(1f, 0.3f, 0.36f, 0.6f * a * c2), y, 0, true);
                }
                // a pulse on every hit: a ring of light running out from the shadow
                for (int i = 0; i < pulses.Count; i++)
                {
                    float pa = t - pulses[i];
                    if (pa <= 0f || pa > 0.5f) continue;
                    float rr = rs * (1.05f + 2.6f * EaseOut(pa / 0.5f)), e = (1f - Smooth(pa / 0.5f)) * show;
                    Vector2 prev = c0 + ex * rr;
                    for (int k = 1; k <= 40; k++)
                    {
                        float ang = k / 40f * Mathf.PI * 2f;
                        Vector2 p = c0 + (ex * Mathf.Cos(ang) + ey * Mathf.Sin(ang) * 0.75f) * rr;
                        float cl = Inside((p + prev) * 0.5f);
                        if (cl > 0f)
                        {
                            Strip(glow, prev, p, 0.45f * (1f - 0.5f * pa), new Color(1f, 0.12f, 0.22f, 0.28f * e * cl), y, 0, true);
                            Strip(glow, prev, p, 0.04f, new Color(1f, 0.9f, 0.86f, 0.45f * e * cl), y, 0, true);
                        }
                        prev = p;
                    }
                }
            }

            /// <summary>Outside the tear: the flash the hole is born in (a hot core, needle rays with cold tips) and, at the end,
            /// the thick white ring that runs out of the point it shrinks to.</summary>
            private void BirthAndEnd(float y)
            {
                Vector2 ex, ey; BhAxes(out ex, out ey);
                float ba = t - tShatter;
                if (ba > 0f && ba < 0.6f)
                {
                    float k = Mathf.Pow(1f - ba / 0.6f, 2f);
                    float core = (1.2f + 2.4f * EaseOut(ba / 0.12f)) * (0.5f + 0.5f * k);
                    Spr(sprAdd, c0, ex * core * 1.5f, ey * core * 0.7f, new Color(1f, 0.3f, 0.32f, 0.55f * k), y, 0f, 0f);
                    Spr(sprAdd, c0, ex * core * 0.55f, ey * core * 0.4f, new Color(1f, 0.95f, 0.92f, 0.9f * k), y, 1f, 0f);
                    for (int i = 0; i < 22; i++)
                    {
                        float ang = Hash(seed + i * 17) * 360f, hl = Hash(seed + i * 31);
                        float len = (2.2f + 4.5f * hl) * EaseOut(ba / (0.1f + 0.08f * hl));
                        Vector2 dir = Polar(ang, 1f);
                        Vector2 a0 = c0 + dir * 0.5f, a1 = c0 + dir * len;
                        float e = k * (0.6f + 0.4f * hl);
                        Strip(glow, a0, a1, 0.1f * (0.6f + hl), new Color(1f, 0.16f, 0.24f, 0.45f * e), y, 0, true);
                        Strip(glow, a0, Vector2.Lerp(a0, a1, 0.8f), 0.025f, new Color(1f, 0.94f, 0.9f, 0.95f * e), y, 0, true);
                        if (i % 3 == 0) Strip(glow, Vector2.Lerp(a0, a1, 0.7f), a1, 0.02f, new Color(0.62f, 0.82f, 1f, 0.8f * e), y, 0, true);
                    }
                }
                float ek = EndK, rk = Mathf.Clamp01((ek - 0.2f) / 0.8f);
                if (rk > 0f && rk < 1f)
                {
                    float rr = 1.05f * (0.2f + 4.4f * (1f - Mathf.Pow(1f - rk, 2.2f)));
                    float e = Mathf.Sin(Mathf.PI * rk), wdt = 0.3f + 0.5f * rk;
                    // a solid soft ring (no dashes): crimson spread, an ivory core, a cold hairline just outside
                    Color z = new Color(0f, 0f, 0f, 0f);
                    Ring(glow, c0, Mathf.Max(0f, rr - wdt), rr, 0.82f, z, new Color(1f, 0.16f, 0.24f, 0.4f * e), y);
                    Ring(glow, c0, rr, rr + wdt, 0.82f, new Color(1f, 0.16f, 0.24f, 0.4f * e), z, y);
                    Ring(glow, c0, Mathf.Max(0f, rr - wdt * 0.25f), rr, 0.82f, z, new Color(1f, 0.93f, 0.88f, 0.85f * e), y);
                    Ring(glow, c0, rr, rr + wdt * 0.25f, 0.82f, new Color(1f, 0.93f, 0.88f, 0.85f * e), z, y);
                    float ro = rr + wdt * 0.5f;
                    Ring(glow, c0, ro - 0.03f, ro, 0.82f, z, new Color(0.62f, 0.8f, 1f, 0.6f * e), y);
                    Ring(glow, c0, ro, ro + 0.03f, 0.82f, new Color(0.62f, 0.8f, 1f, 0.6f * e), z, y);
                }
            }

            // ------------------------------------------------ rock bursting up along the stroke
            private class Rock
            {
                public Vector2 g, outward; public float born, H, end; public int sd;
                public Vector3[] v;       // local (x, z on the map, height)
                public int[] tri;
                public Vector2[] chipV; public float[] chipS;
            }
            private readonly List<Rock> rocks = new List<Rock>();
            private static readonly Vector3 RockLight = new Vector3(-0.45f, -0.35f, 0.82f).normalized;
            private static readonly Vector3 RockView = new Vector3(0f, -0.7071f, 0.7071f);

            private void MakeRocks()
            {
                float dt = Vector2.Dot(tg - o, d);
                for (float x = 1.2f; x < L - 0.2f; x += F(0.55f, 0.85f))
                {
                    if (Mathf.Abs(x - dt) < Ls * 0.8f) continue;            // the tear's span stays clear
                    int cnt = F(0f, 1f) < 0.5f ? 1 : 2;
                    for (int j = 0; j < cnt; j++)
                    {
                        float side = F(0f, 1f) < 0.5f ? -1f : 1f, off = F(0.12f, 1.25f);
                        float near = 1f - off / 1.25f;
                        float H = F(0.75f, 1.25f) + 1.25f * near * F(0.6f, 1f);
                        float r = H * F(0.3f, 0.42f);
                        Vector2 gp = fly.Pt(FlyAng(x + F(-0.15f, 0.15f)), 0f) + n * side * off;
                        Vector2 outward = n * side;
                        Vector3 lean = new Vector3(outward.x * F(0.12f, 0.35f) + d.x * F(0.05f, 0.18f), outward.y * F(0.12f, 0.35f) + d.y * F(0.05f, 0.18f), 0f);
                        bool blunt = F(0f, 1f) < 0.55f;
                        int K = 5 + rng.Next(0, 3);
                        Vector3[] v = new Vector3[K * 2 + 1];
                        float m = blunt ? F(0.6f, 0.75f) : F(0.45f, 0.6f), mk = blunt ? F(0.62f, 0.82f) : F(0.5f, 0.68f);
                        for (int k = 0; k < K; k++)
                        {
                            float a = (k + F(-0.25f, 0.25f)) / K * Mathf.PI * 2f, rad = r * F(0.75f, 1.2f);
                            v[k] = new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad * 0.85f, 0f);
                            v[K + k] = new Vector3(v[k].x * mk * F(0.85f, 1.15f), v[k].y * mk * F(0.85f, 1.15f), H * m * F(0.85f, 1.15f)) + lean * (H * m);
                        }
                        v[2 * K] = lean * H + new Vector3(F(-0.12f, 0.12f) * r, F(-0.12f, 0.12f) * r, H * (blunt ? F(0.8f, 0.9f) : 1f));
                        List<int> tri = new List<int>();
                        for (int k = 0; k < K; k++)
                        {
                            int k1 = (k + 1) % K;
                            tri.Add(k); tri.Add(k1); tri.Add(K + k1);
                            tri.Add(k); tri.Add(K + k1); tri.Add(K + k);
                            tri.Add(K + k); tri.Add(K + k1); tri.Add(2 * K);
                        }
                        float q = Mathf.Clamp01((x - 0.7f) / (L - 0.7f));
                        Rock rk = new Rock { g = gp, outward = outward, H = H, v = v, tri = tri.ToArray(), sd = rng.Next(1, 99999) };
                        rk.born = HeadAt(x) + 0.08f * q + F(0.005f, 0.04f);
                        // gone before the hole opens: they crack apart and the pieces are pulled into the tear just before the rip
                        rk.end = Mathf.Max(rk.born + 0.2f, tBurst - 0.3f + F(0f, 0.08f));
                        rk.chipV = new Vector2[6]; rk.chipS = new float[6];
                        for (int c = 0; c < 6; c++) { rk.chipV[c] = outward * F(0.5f, 2.2f) + d * F(-0.6f, 0.9f) + new Vector2(0f, F(1.2f, 3.4f)); rk.chipS[c] = F(0.05f, 0.12f) * (0.6f + H * 0.5f); }
                        rocks.Add(rk);
                    }
                }
                rocks.Sort((r1, r2) => r2.g.y.CompareTo(r1.g.y));               // the far ones first
            }

            private static float EaseOutBack(float x) { x = Mathf.Clamp01(x); const float c = 1.9f; float k = x - 1f; return 1f + (c + 1f) * k * k * k + c * k * k; }

            private void Rocks(float y)
            {
                if (rocks.Count == 0) return;
                bool lit = rockMat != null;
                Vector2[] sp = new Vector2[16];
                for (int ri = 0; ri < rocks.Count; ri++)
                {
                    Rock rk = rocks[ri];
                    float age = t - rk.born;
                    if (age <= 0f) continue;
                    float ce = t - rk.end;
                    if (ce > 0f && ce < 0.5f) Crumble(rk, ce, y);
                    float sink = 1f - Smooth(ce / 0.3f);
                    if (sink <= 0f) continue;
                    float rise = EaseOutBack(age / 0.17f);
                    float hk = rise * sink;
                    float alpha = Smooth(age / 0.03f) * Mathf.Clamp01(sink / 0.15f);
                    float heat = 0.25f + 0.75f * Mathf.Exp(-age * 2.4f) + 0.4f * Pulse(t - tShatter);
                    Vector2 shake = age < 0.25f ? new Vector2(Hash(rk.sd + Mathf.FloorToInt(t * 60f)) - 0.5f, 0f) * 0.05f * (1f - age / 0.25f) : Vector2.zero;
                    Vector2 g = rk.g + shake;
                    int K = (rk.v.Length - 1) / 2;
                    for (int k = 0; k < rk.v.Length; k++)
                    {
                        Vector3 lv = rk.v[k];
                        float hx = lv.z * hk;
                        // the sideways lean grows with the height
                        Vector2 baseXZ = k < K ? new Vector2(lv.x, lv.y) : new Vector2(lv.x, lv.y) * (0.5f + 0.5f * hk);
                        sp[k] = g + baseXZ + new Vector2(0f, hx);
                    }
                    for (int f3 = 0; f3 < rk.tri.Length; f3 += 3)
                    {
                        int ia = rk.tri[f3], ib = rk.tri[f3 + 1], ic = rk.tri[f3 + 2];
                        Vector3 A = rk.v[ia], Bv = rk.v[ib], C = rk.v[ic];
                        Vector3 nrm = Vector3.Cross(Bv - A, C - A).normalized;
                        Vector3 cen = (A + Bv + C) / 3f;
                        if (Vector3.Dot(nrm, cen - new Vector3(0f, 0f, rk.H * 0.35f)) < 0f) nrm = -nrm;
                        if (Vector3.Dot(nrm, RockView) <= 0.02f) continue;
                        float diff = Mathf.Max(0f, Vector3.Dot(nrm, RockLight));
                        float toCut = Mathf.Max(0f, -(nrm.x * rk.outward.x + nrm.y * rk.outward.y));
                        float tone = 0.9f + 0.2f * Hash(rk.sd + f3);
                        Color baseC = new Color(0.25f * tone, 0.225f * tone, 0.215f * tone);
                        float lv = 0.28f + 0.95f * diff;
                        if (!lit) { Fill(dark, new[] { sp[ia], sp[ib], sp[ic] }, (sp[ia] + sp[ib] + sp[ic]) / 3f, new Color(baseC.r * lv, baseC.g * lv, baseC.b * lv, alpha), new Color(baseC.r * lv, baseC.g * lv, baseC.b * lv, alpha), y); continue; }
                        int k0 = rockB.v.Count;
                        int[] ids = { ia, ib, ic };
                        for (int q = 0; q < 3; q++)
                        {
                            Vector3 lv3 = rk.v[ids[q]];
                            float hv = rk.H > 0f ? lv3.z / rk.H : 0f;
                            float red = heat * (0.06f * toCut + 0.16f * (1f - hv) * (1f - hv) * (1f - hv));
                            Color c = new Color(baseC.r * lv + 0.95f * red, baseC.g * lv + 0.05f * red, baseC.b * lv + 0.12f * red, alpha);
                            rockB.v.Add(new Vector3(sp[ids[q]].x, y, sp[ids[q]].y)); rockB.c.Add(c);
                            rockB.u.Add(new Vector2(lv3.x + lv3.y * 0.6f + (rk.sd % 97) * 0.13f, lv3.z + lv3.y * 0.3f) * 1.6f);
                            rockB.u2.Add(new Vector2(heat, hv));
                        }
                        rockB.i.Add(k0); rockB.i.Add(k0 + 1); rockB.i.Add(k0 + 2);
                        rockB.i.Add(k0); rockB.i.Add(k0 + 2); rockB.i.Add(k0 + 1);
                        // a fine light on the lit ridges up to the tip
                        if (diff > 0.55f && (ic == 2 * K))
                            Strip(glow, sp[ia], sp[ic], 0.03f, new Color(1f, 0.82f, 0.76f, 0.35f * alpha * (0.4f + 0.6f * heat)), y, 0, true);
                    }
                    // as it bursts up: cracks of red light in the ground round its foot, dust, chips, a glint at the tip
                    float burst = 1f - Smooth(age / 0.7f);
                    if (burst > 0f)
                    {
                        for (int c = 0; c < 2; c++)
                        {
                            float ang = Hash(rk.sd + c * 5) * 360f;
                            Vector2 a0 = rk.g + Polar(ang, rk.H * 0.25f), a1 = a0 + Polar(ang + (Hash(rk.sd + c) - 0.5f) * 40f, rk.H * (0.35f + 0.4f * Hash(rk.sd + c * 3)) * EaseOut(age / 0.12f));
                            Strip(glow, a0, a1, 0.12f, new Color(1f, 0.1f, 0.2f, 0.4f * burst), y, 0, true);
                            Strip(glow, a0, a1, 0.03f, new Color(1f, 0.85f, 0.8f, 0.6f * burst), y, 0, true);
                        }
                    }
                    if (age < 1.1f)
                    {
                        float dA = Env(age, 1.1f);
                        for (int c = 0; c < 2; c++)
                        {
                            Vector2 at = rk.g + new Vector2((Hash(rk.sd + c * 11) - 0.5f) * rk.H * 0.6f, age * (0.35f + 0.2f * c) + 0.1f);
                            float sz = rk.H * (0.45f + 0.9f * EaseOut(age / 1.1f)) * (0.8f + 0.3f * c);
                            Spr(sprInk, at, new Vector2(sz, 0f), new Vector2(0f, sz * 0.7f), new Color(0.2f, 0.16f, 0.16f, 0.42f * dA), y, 3f, (rk.sd % 37) * 0.3f + c);
                        }
                    }
                    if (age < 0.8f)
                        for (int c = 0; c < rk.chipV.Length; c++)
                        {
                            float ca = age - 0.02f * c;
                            if (ca <= 0f) continue;
                            Vector2 at = rk.g + new Vector2(0f, rk.H * 0.5f) + rk.chipV[c] * ca + new Vector2(0f, -6f * ca * ca);
                            float e = 1f - Smooth(ca / 0.75f);
                            if (c % 3 == 0)
                            {
                                Vector2 vv = rk.chipV[c] + new Vector2(0f, -12f * ca);
                                Vector2 dn = vv.sqrMagnitude > 0.01f ? vv.normalized : ScreenUp;
                                Spr(sprAdd, at, dn * rk.chipS[c] * 1.8f, new Vector2(-dn.y, dn.x) * rk.chipS[c] * 0.35f, new Color(1f, 0.4f, 0.36f, e), y, 2f, 0f);
                            }
                            else Spr(sprInk, at, new Vector2(rk.chipS[c], 0f), new Vector2(0f, rk.chipS[c] * 0.8f), new Color(0.13f, 0.11f, 0.11f, 0.95f * e), y, 3f, c * 1.7f);
                        }
                    float tipA = Env(age - 0.06f, 0.3f);
                    if (tipA > 0f && rk.H > 1.6f)
                        Spr(sprAdd, sp[2 * K], new Vector2(0.4f, 0f), new Vector2(0f, 0.4f), new Color(1f, 0.75f, 0.7f, 0.5f * tipA), y, 1f, 0f);
                }
            }

            /// <summary>A rock breaking up: stone chips and hot sparks pulled off it, curving into the tear's middle.</summary>
            private void Crumble(Rock rk, float ce, float y)
            {
                Vector2 top = rk.g + new Vector2(0f, rk.H * 0.45f);
                for (int c = 0; c < 9; c++)
                {
                    float h1 = Hash(rk.sd + c * 13), h2 = Hash(rk.sd + c * 29 + 7);
                    float ca = ce - 0.025f * c;
                    if (ca <= 0f) continue;
                    float u = Mathf.Clamp01(ca / 0.42f), pull = u * u * u;
                    Vector2 start = top + new Vector2((h1 - 0.5f) * rk.H * 0.7f, (h2 - 0.5f) * rk.H * 0.8f);
                    Vector2 burst = start + (rk.outward * (0.3f + 0.6f * h2) + new Vector2(0f, 0.5f + 0.9f * h1)) * EaseOut(u * 2.2f) * 0.8f;
                    Vector2 at = Vector2.Lerp(burst, c0 + nx * (h1 - 0.5f) * 0.4f, pull);
                    float e = (1f - Smooth((u - 0.75f) / 0.25f)) * Smooth(ca / 0.04f);
                    float sz = rk.H * (0.07f + 0.08f * h2) * (1f - 0.6f * pull);
                    if (c % 3 == 0)
                    {
                        Vector2 dn = (c0 - at).sqrMagnitude > 0.01f ? (c0 - at).normalized : ScreenUp;
                        Spr(sprAdd, at, dn * sz * (1.5f + 4f * pull), new Vector2(-dn.y, dn.x) * sz * 0.4f, new Color(1f, 0.42f, 0.36f, e), y, 2f, 0f);
                    }
                    else Spr(sprInk, at, new Vector2(sz, 0f), new Vector2(0f, sz * 0.85f), new Color(0.16f, 0.13f, 0.13f, 0.95f * e), y, 3f, c * 1.3f + rk.sd % 11);
                }
                // the crack of light it splits along
                float k = Env(ce, 0.3f);
                if (k > 0f)
                {
                    Vector2 a0 = rk.g + new Vector2(0f, rk.H * 0.05f), a1 = rk.g + new Vector2((Hash(rk.sd + 3) - 0.5f) * rk.H * 0.4f, rk.H * 0.85f);
                    Strip(glow, a0, a1, 0.14f, new Color(1f, 0.12f, 0.22f, 0.5f * k), y, 0, true);
                    Strip(glow, a0, a1, 0.035f, new Color(1f, 0.9f, 0.84f, 0.9f * k), y, 0, true);
                }
            }

            // ------------------------------------------------ small things
            private void Bits(float y)
            {
                for (int i = 0; i < embers.Count; i++)
                {
                    P m = embers[i]; float age = t - m.born;
                    if (age <= 0f || age >= m.life) continue;
                    float a = Env(age, m.life) * (1f - Smooth((t - tFade) / 0.8f));
                    int si = Mathf.Clamp(Mathf.RoundToInt((m.p.x + Ls) / (2f * Ls) * TK), 0, TK);
                    Vector2 p = Edge(si, m.p.y) + m.v * age;
                    if (m.dark) Dot(dark, p, m.size, new Color(m.col.r, m.col.g, m.col.b, 0.8f * a), y, 1);
                    else Dot(glow, p, m.size * 0.8f, new Color(m.col.r, m.col.g, m.col.b, a), y, i % 4 == 1 ? 3 : 1);
                }
                // the extra cuts: a quick cross of light on whoever was hit
                for (int i = 0; i < marks.Count; i++)
                {
                    P m = marks[i]; float age = t - m.born;
                    if (age <= 0f || age >= m.life) continue;
                    float g = EaseOut(age / 0.06f), e = 1f - Smooth((age - 0.06f) / (m.life - 0.06f));
                    for (int k = 0; k < 2; k++)
                    {
                        Vector2 dir = Polar(m.size + k * 70f, 1.1f);
                        bandP[0] = m.p - dir * g; bandP[1] = m.p; bandP[2] = m.p + dir * g;
                        bandW[0] = 0.02f; bandW[1] = 0.22f; bandW[2] = 0.02f;
                        bandU[0] = 0.4f; bandU[1] = 0.92f; bandU[2] = 0.4f;
                        Band(3, SlashRed, e, 2f + k, y);
                    }
                    Spr(sprAdd, m.p, new Vector2(0.8f, 0f), new Vector2(0f, 0.8f), new Color(1f, 0.6f, 0.58f, 0.8f * e * (1f - g * 0.5f)), y, 1f, 0f);
                }
            }
        }
    }
}
