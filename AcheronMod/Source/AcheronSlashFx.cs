// Acheron's Blade and Coat - the technique's cut, drawn in the world.
// Drawn after the camera's grayscale, so it stays in colour while the world around it is grey. In order:
//   - the world slows almost to a stop, the screen dims at its edges (a vignette fitted to the screen)
//   - she vanishes in a smear of sideways red speed lines and appears the same way beside the target, on the side the
//     cut needs, already swinging. While the cut plays she is drawn as a puppet (her own sprite on a bendable grid,
//     like a Spine animation): she lands into the swing, holds the follow-through and straightens up; then her normal
//     sprite takes over again
//   - the swing: a blade trail through the target, its own shape for each cut - a wide flat sweep (across), a long
//     almost straight slash (diagonal), tall arcs (down, rising). It is thick only right off the blade and runs out
//     very thin toward where the swing began; it is erased from its tail. Its edge is irregular, it breaks in places,
//     fibres and holes run through it, broken pieces fly beside it and it crumbles away as it fades. A deep wine body,
//     crimson, a soft red glow and a crisp hot highlight on its outer edge. Red slash lines ride along it, jagged sparks
//     crackle off it, her katana follows the arc with after-images
//   - an ink-black after-image of the stroke stays behind the red, with thin black lines beside it, and is wiped away
//   - the hit bursts: a white-hot flash with star glints, rays and a ring, the screen brightens for a moment
//   - crystal shards burst off the arc, star glints come and go, thin red lines fly outward, motes linger and fade
// Everything eases in and out. The cut's own clock runs in real time (the world is slowed meanwhile); the hit itself
// is called from that clock, so it always lands with the picture.
using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    public partial class AcheronSlashFx
    {
        // ---------------------------------------------------------------- the four cuts
        /// <summary>Direction (degrees, 0 = east, 90 = north) from her to the target for each cut, and whether it sweeps counter-clockwise.</summary>
        public static void StyleOf(int combo, out float phi, out bool ccw)
        {
            switch (combo % 4)
            {
                case 0: phi = 90f; ccw = false; break;      // across: she stands below the target, the arc sweeps left to right
                case 1: phi = 180f; ccw = true; break;      // straight down: she stands to its right, top to bottom into the ground
                case 2: phi = 45f; ccw = false; break;      // diagonal: from her lower left, falling from upper left to lower right
                default: phi = 0f; ccw = true; break;       // rising: she stands to its left, up from the ground to the sky
            }
        }

        /// <summary>The arc of each cut, as if she stood on the cut's own side of the target: the ellipse's radii, its tilt,
        /// where on it the target lies (degrees along the ellipse), which way it turns and how far it reaches.</summary>
        private static void ShapeOf(int combo, out float rx, out float ry, out float tilt, out float at, out float s, out float sweep)
        {
            switch (combo % 4)
            {
                case 0: rx = 4.6f; ry = 1.9f; tilt = 0f; at = 90f; s = -1f; sweep = 78f; break;      // across: a wide flat sweep over it, left to right
                case 1: rx = 1.9f; ry = 4.3f; tilt = 8f; at = 180f; s = 1f; sweep = 86f; break;      // down: a tall arc, top to bottom
                case 2: rx = 6.4f; ry = 1.25f; tilt = -45f; at = 90f; s = -1f; sweep = 54f; break;   // diagonal: a long, almost straight slash
                default: rx = 2.1f; ry = 4.1f; tilt = -14f; at = 0f; s = 1f; sweep = 88f; break;     // rising: a tall arc leaning back, bottom to top
            }
        }

        /// <summary>Which way she faces while she cuts (east or west; the target straight above or below: the way the swing goes).</summary>
        public static Rot4 FaceFor(Vector3 at, Vector3 target, bool ccw)
        {
            float dx = target.x - at.x;
            if (Mathf.Abs(dx) < 0.3f) return ccw ? Rot4.West : Rot4.East;
            return dx > 0f ? Rot4.East : Rot4.West;
        }

        // ---------------------------------------------------------------- all cuts in progress
        private static readonly List<AcheronSlashFx> all = new List<AcheronSlashFx>();

        /// <summary>phi: direction from where she stands to the target (degrees); ccw: the swing turns counter-clockwise;
        /// onHit: called the moment the blade goes through the target.</summary>
        public static void Start(Map map, Pawn caster, Vector3 from, Vector3 to, Vector3 target, int combo, float phi, bool ccw, Action onHit)
        {
            all.Add(new AcheronSlashFx(map, caster, from, to, target, combo, phi, ccw, onHit) { number = started++ });
        }

        public static bool Active { get { return all.Count > 0 || specials.Count > 0 || dreams.Count > 0; } }

        /// <summary>How fast the world runs while a cut plays: it slows almost to a stop at once and comes back after the follow-through.</summary>
        public static float TimeFactor
        {
            get
            {
                float k = 0f;
                for (int i = 0; i < all.Count; i++)
                {
                    float t = all[i].t;
                    k = Mathf.Max(k, Smooth(t / 0.06f) * (1f - Smooth((t - 0.55f) / 0.2f)));
                }
                return Mathf.Min(Mathf.Min(Mathf.Lerp(1f, SlowTo, k), SpecialFactor), DreamFactor);
            }
        }
        private const float SlowTo = 0.22f;

        // test runs (-acherontesttech with -acherontestshots): close-ups of the first four cuts at these moments
        private static readonly bool testShots = GenCommandLine.CommandLineArgPassed("acherontesttech") && GenCommandLine.CommandLineArgPassed("acherontestshots");
        private static readonly float[] ShotTimes = { 0.105f, 0.125f, 0.14f, 0.16f, 0.2f, 0.28f, 0.4f, 0.6f };
        private static int started;
        private int number, shot;

        private void TestShot()
        {
            if (!testShots || number > 3 || shot >= ShotTimes.Length || map != Find.CurrentMap) return;
            if (shot == 0) Find.CameraDriver.SetRootPosAndSize(new Vector3(c.x, 0f, c.y), 11f);
            if (t < ShotTimes[shot]) return;
            string dir = System.IO.Path.Combine(GenFilePaths.SaveDataFolderPath, "AcheronShots");
            System.IO.Directory.CreateDirectory(dir);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "tech_" + number + "_" + shot + ".png"));
            shot++;
        }

        /// <summary>True while the cut draws her (vanished, or as the puppet): her own sprite is not drawn.</summary>
        public static bool Hides(Pawn p)
        {
            for (int i = 0; i < all.Count; i++) if (all[i].caster == p && all[i].t < HandOff) return true;
            if (SpecialHides(p)) return true;
            if (DreamHides(p)) return true;
            return false;
        }

        // timing (real seconds): vanish, appear already swinging, the hit, hold the follow-through, straighten, hand back
        private const float Appear = 0.10f, CutAt = 0.14f, HoldEnd = 0.52f, HandOff = 0.7f, Life = 2.4f;
        /// <summary>The swing starts this long before CutAt; its head is across in HeadTime, the tail follows in TailTime.</summary>
        private const float Lead = 0.025f, HeadTime = 0.09f, TailTime = 0.5f;

        private class Arc
        {
            public Vector2 centre, target, axis; public float phi, s, sweep, rx, ry, w, delay, tilt, turn; public bool flip; public int seed;
            public float[] spurAt, spurH;
            public float Th0 { get { return phi - s * sweep; } }
            public float Th1 { get { return phi + s * sweep; } }
            private Vector2 Lin(Vector2 v)
            {
                v = Rot(v, Vector2.zero, tilt + turn);
                if (flip) v = 2f * Vector2.Dot(v, axis) * axis - v;
                return v;
            }
            /// <summary>Point on the ellipse at angle deg, pushed off it along its outward normal.</summary>
            public Vector2 Pt(float deg, float off)
            {
                float a = deg * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                Vector2 local = new Vector2(rx * ca, ry * sa) - new Vector2(rx * Mathf.Cos(phi * Mathf.Deg2Rad), ry * Mathf.Sin(phi * Mathf.Deg2Rad));
                return target + Lin(local) + Normal(deg) * off;
            }
            public Vector2 Normal(float deg) { float a = deg * Mathf.Deg2Rad; return Lin(new Vector2(ry * Mathf.Cos(a), rx * Mathf.Sin(a)).normalized); }
            /// <summary>Where angle deg is along the whole swing, 0 -> 1.</summary>
            public float G(float deg) { return (deg - Th0) / (Th1 - Th0); }
        }

        private readonly Map map;
        private readonly Pawn caster;
        private readonly Vector2 from, to, c;     // start, landing, target
        private readonly List<Arc> arcs = new List<Arc>();
        private readonly System.Random rng;
        private readonly int style;
        private readonly Action onHit;
        private bool hit;
        private float t;
        private readonly List<P> edgeSparks = new List<P>(), shards = new List<P>(), motes = new List<P>(), lines = new List<P>(), glints = new List<P>(), bolts = new List<P>(), frags = new List<P>(), rays = new List<P>(), debris = new List<P>();
        private readonly float side;             // which way she smears sideways when she vanishes
        private readonly Rot4 face;

        private class P { public Vector2 p, v; public float born, life, size, stretch, bend; public Color col; public bool dark; }

        private AcheronSlashFx(Map map, Pawn caster, Vector3 from3, Vector3 to3, Vector3 target3, int combo, float phi, bool ccw, Action onHit)
        {
            this.map = map; this.caster = caster; this.onHit = onHit;
            from = new Vector2(from3.x, from3.z); to = new Vector2(to3.x, to3.z); c = new Vector2(target3.x, target3.z);
            rng = new System.Random(Rand.Int);
            style = combo % 4;
            face = FaceFor(to3, target3, ccw);
            side = Mathf.Abs(to.x - from.x) > 0.1f ? Mathf.Sign(to.x - from.x) : (combo % 2 == 0 ? 1f : -1f);
            // the cut's arc as drawn for its own side, turned (and mirrored) to the side she really stands on
            float basePhi; bool baseCcw; StyleOf(combo, out basePhi, out baseCcw);
            float rx, ry, tilt, at, s, sweep; ShapeOf(combo, out rx, out ry, out tilt, out at, out s, out sweep);
            AddArc(at, s, sweep, rx, ry, 1.35f, 0f, tilt, phi - basePhi, ccw != baseCcw, phi);
            Arc main = arcs[0];
            PreparePortrait(caster, face);

            // the hit: rays bursting out of the target
            for (int i = 0; i < 20; i++)
            {
                float a = i * 18f + F(-7f, 7f);
                rays.Add(new P { p = c, v = Polar(a, 1f), born = CutAt + F(0f, 0.025f), life = F(0.16f, 0.3f), size = F(1.4f, 3.6f), stretch = F(0.12f, 0.3f), col = i % 3 == 0 ? new Color(1f, 0.92f, 0.9f) : new Color(1f, 0.3f, 0.32f) });
            }
            // small jagged sparks crackling off the arc as the head passes
            for (int i = 0; i < 14; i++)
            {
                float u = F(0.15f, 0.9f), ang = Mathf.Lerp(main.Th0, main.Th1, u);
                Vector2 rad = (main.Normal(ang) + new Vector2(F(-0.35f, 0.35f), F(-0.35f, 0.35f))).normalized;
                bolts.Add(new P { p = main.Pt(ang, F(-0.3f, 0.4f) * main.w), v = rad, born = CutAt - Lead + HeadTime * 0.35f * u + F(0f, 0.06f), life = F(0.12f, 0.24f), size = F(0.6f, 1.4f), stretch = F(0f, 1000f) });
            }
            // sparks thrown forward off the slash's outer edge as its head goes by
            for (int i = 0; i < 22; i++)
            {
                float u = Mathf.Pow(F(0.15f, 1f), 0.7f), ang = Mathf.Lerp(main.Th0, main.Th1, u);
                Vector2 rad = main.Normal(ang), tan = new Vector2(-rad.y, rad.x) * main.s;
                float hu = Mathf.Clamp01(1f - Mathf.Pow(1f - u, 1f / 3f) * 0f);
                edgeSparks.Add(new P { p = new Vector2(u, F(0.35f, 0.6f)), v = tan * F(4f, 11f) + rad * F(0.5f, 3f), born = CutAt - Lead + HeadTime * (1f - Mathf.Pow(1f - u, 0.5f)) * 0.9f + F(0f, 0.02f), life = F(0.16f, 0.36f), size = F(0.05f, 0.1f), col = i % 5 == 0 ? new Color(0.7f, 0.82f, 1f) : i % 2 == 0 ? new Color(1f, 0.95f, 0.9f) : new Color(1f, 0.45f, 0.4f) });
            }
            // debris chipped out of the ground along the stroke (spawned over distance as the head passes), thrown up and
            // falling back; most are stone, every fourth a hot ember
            for (int i = 0; i < 26; i++)
            {
                float u = 0.08f + 0.9f * (i + F(0f, 0.8f)) / 26f, ang = Mathf.Lerp(main.Th0, main.Th1, u);
                Vector2 rad = main.Normal(ang), tan = new Vector2(-rad.y, rad.x) * main.s;
                debris.Add(new P { p = main.Pt(ang, F(-0.25f, 0.3f) * main.w), v = rad * F(0.4f, 2.2f) + tan * F(0.4f, 2.6f), born = CutAt - Lead + HeadTime * (1f - Mathf.Pow(1f - u, 0.5f)) * 0.9f + F(0f, 0.02f), life = F(0.5f, 0.85f), size = F(0.1f, 0.24f), stretch = F(1.8f, 4.2f), bend = F(0f, 6.28f), dark = i % 3 != 0 });
            }
            // broken pieces of the blade mesh flying beside the arc
            for (int i = 0; i < 5; i++)
            {
                float u = F(0.2f, 0.85f);
                frags.Add(new P { p = new Vector2(u, F(8f, 18f)), v = new Vector2(i % 2 == 0 ? F(0.75f, 1.15f) : -F(0.9f, 1.3f), F(0.25f, 0.6f)), born = CutAt - Lead + HeadTime * 0.4f * u + F(0.01f, 0.05f), life = F(0.18f, 0.32f) });
            }

            // crystal shards thrown off the arc: outward and along the swing
            for (int i = 0; i < 34; i++)
            {
                float u = F(0.15f, 0.95f), ang = Mathf.Lerp(main.Th0, main.Th1, u);
                Vector2 rad = main.Normal(ang), tan = new Vector2(-rad.y, rad.x) * main.s;
                Vector2 v = rad * F(-2f, 9f) + tan * F(1f, 7f);
                float pick = F(0f, 1f);
                Color col = pick < 0.6f ? new Color(0.92f, 0.14f, 0.2f) : pick < 0.88f ? new Color(1f, 0.42f, 0.4f) : pick < 0.96f ? new Color(1f, 0.85f, 0.8f) : new Color(0.62f, 0.66f, 1f);
                shards.Add(new P { p = main.Pt(ang, F(-0.5f, 0.35f) * main.w), v = v, born = CutAt - Lead + HeadTime * 0.4f * u + F(0f, 0.05f), life = F(0.35f, 0.85f), size = F(0.12f, 0.36f), stretch = F(1.6f, 3.4f), col = col });
            }
            // star glints: one where the blade starts, a few along the arc afterwards
            glints.Add(new P { p = main.Pt(main.Th0, 0f), born = Appear - 0.01f, life = 0.22f, size = 1.5f, col = new Color(1f, 0.6f, 0.58f) });
            for (int i = 0; i < 4; i++)
                glints.Add(new P { p = c + new Vector2(F(-1.1f, 1.1f), F(-0.9f, 1.1f)), born = CutAt + F(0f, 0.05f), life = F(0.18f, 0.3f), size = F(1.2f, 2.2f), col = new Color(1f, 0.95f, 0.93f) });
            for (int i = 0; i < 6; i++)
                glints.Add(new P { p = main.Pt(Mathf.Lerp(main.Th0, main.Th1, F(0.2f, 0.9f)), F(-0.6f, 0.5f)), born = CutAt + F(0.03f, 0.4f), life = F(0.25f, 0.4f), size = F(0.6f, 1.2f), col = i == 0 ? new Color(0.72f, 0.78f, 1f) : new Color(1f, 0.55f, 0.52f) });
            // thin red lines flying outward from the target
            for (int i = 0; i < 16; i++)
            {
                float a = F(0f, Mathf.PI * 2f);
                Vector2 v = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                lines.Add(new P { p = c + v * F(0.3f, 1.0f), v = v * F(7f, 15f), born = CutAt + 0.06f + F(0f, 0.25f), life = F(0.35f, 0.6f), size = F(0.8f, 2.0f), col = new Color(1f, 0.2f, 0.28f) });
            }
            // motes: black puffs where she vanished, red and black motes lingering round the target, a few violet
            for (int i = 0; i < 7; i++)
                motes.Add(new P { p = from + new Vector2(F(-0.4f, 0.4f), F(-0.3f, 0.5f)), v = new Vector2(F(-0.4f, 0.4f), F(0.1f, 0.6f)), born = F(0f, 0.05f), life = F(0.5f, 0.9f), size = F(0.15f, 0.35f), dark = true, col = new Color(0.03f, 0.01f, 0.02f) });
            for (int i = 0; i < 16; i++)
            {
                bool dark = i % 3 == 0;
                Color col = dark ? new Color(0.04f, 0.01f, 0.02f) : i % 7 == 1 ? new Color(0.62f, 0.4f, 1f) : new Color(1f, 0.16f, 0.24f);
                motes.Add(new P { p = c + new Vector2(F(-2.4f, 2.4f), F(-1.7f, 2.1f)), v = new Vector2(F(-0.45f, 0.45f), F(0.05f, 0.65f)), born = CutAt + F(0.15f, 0.55f), life = F(0.8f, 1.4f), size = dark ? F(0.25f, 0.65f) : F(0.1f, 0.3f), dark = dark, col = col });
            }
        }

        private void AddArc(float at, float s, float sweep, float rx, float ry, float w, float delay, float tilt, float turn, bool flip, float phiWorld)
        {
            Arc arc = new Arc { phi = at, s = s, sweep = sweep, rx = rx, ry = ry, w = w, delay = delay, tilt = tilt, turn = turn, flip = flip, axis = Polar(phiWorld, 1f), target = c, seed = rng.Next(1, 9999) };
            // where the edge juts out: a few spurs along the swing
            arc.spurAt = new float[4]; arc.spurH = new float[4];
            for (int i = 0; i < 4; i++) { arc.spurAt[i] = F(0.4f, 0.95f); arc.spurH[i] = F(0.2f, 0.5f) * (i % 2 == 0 ? 1f : -0.6f); }
            arcs.Add(arc);
        }

        private float F(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
        private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        private static float EaseOut(float x) { x = Mathf.Clamp01(x); float k = 1f - x; return 1f - k * k * k * k; }
        /// <summary>0 -> 1 -> 0 over a life, quick in, slow out.</summary>
        private static float Env(float age, float life) { if (age <= 0f || age >= life) return 0f; float x = age / life; return Smooth(x / 0.18f) * (1f - Smooth((x - 0.25f) / 0.75f)); }

        // ---------------------------------------------------------------- per frame
        private static float vig;               // 0..1, how far the dimming has come in
        private static Vector2 vigAt;
        private static float flash;
        private static float white;
        private static Special NewestSpecial()
        {
            Special s = null;
            for (int i = 0; i < specials.Count; i++) if (specials[i].map == Find.CurrentMap && specials[i].Dims) s = specials[i];
            return s;
        }

        public static void UpdateAll()
        {
            if (all.Count == 0 && specials.Count == 0 && dreams.Count == 0) { vig = 0f; StopCommands(); return; }
            float dt = MapComponent_AcheronFX.GameDelta;
            UpdateSpecials(dt);
            UpdateDreams();
            for (int i = all.Count - 1; i >= 0; i--)
            {
                AcheronSlashFx f = all[i];
                f.t += dt;
                if (!f.hit && f.t >= CutAt)
                {
                    f.hit = true;
                    if (f.onHit != null) { try { f.onHit(); } catch (Exception e) { Log.Error("[Acheron] technique hit failed: " + e); } }
                }
                if (f.t > Life || f.map == null || f.map.Disposed) all.RemoveAt(i);
            }
            if ((all.Count == 0 && specials.Count == 0 && dreams.Count == 0) || !EnsureMats()) { vig = 0f; StopCommands(); return; }

            // the dimming: in quickly while a cut is fresh, out slowly after the last one; it follows the newest cut
            AcheronSlashFx newest = null;
            for (int i = 0; i < all.Count; i++) if (all[i].map == Find.CurrentMap && all[i].t < 0.95f) newest = all[i];
            if (newest != null)
            {
                vigAt = vig <= 0.001f ? newest.c : Vector2.Lerp(vigAt, newest.c, 1f - Mathf.Exp(-dt * 10f));
                vig = Mathf.Min(1f, vig + dt / 0.08f);
            }
            else if (NewestSpecial() != null)
            {
                Special sp = NewestSpecial();
                vigAt = vig <= 0.001f ? sp.Centre : Vector2.Lerp(vigAt, sp.Centre, 1f - Mathf.Exp(-dt * 4f));
                vig = Mathf.Min(1f, vig + dt / 0.12f);
            }
            else vig = Mathf.Max(0f, vig - dt / 0.38f);
            // the moment of the hit: everything brightens for an instant
            flash = 0f;
            for (int i = 0; i < all.Count; i++)
            {
                float h = all[i].t - CutAt;
                if (all[i].map == Find.CurrentMap && h > -0.02f && h < 0.3f) flash = Mathf.Max(flash, Smooth((h + 0.02f) / 0.025f) * (1f - Smooth(h / 0.18f)));
            }
            white = 0f;
            for (int i = 0; i < specials.Count; i++)
                if (specials[i].map == Find.CurrentMap) { flash = Mathf.Max(flash, specials[i].Flash); white = Mathf.Max(white, specials[i].White); }

            Begin(vigB); Begin(glow); Begin(dark); Begin(blade); Begin(blade3B); Begin(blade3BackB); Begin(trailGlow); Begin(trailDark); Begin(puppetB); Begin(ink); Begin(burstB); Begin(holeB); Begin(shardB); Begin(crystalB); Begin(ringB); Begin(lineAdd); Begin(lineInk); Begin(sprAdd); Begin(sprInk); Begin(burstFxB); Begin(slashB); Begin(rockB); Begin(bhB); Begin(cresB); Begin(slayB); Begin(distB); Begin(bookB); Begin(bookLitB); Begin(seaB); Begin(lilyB); Begin(cutB); Begin(dburstB); Begin(trailB); Begin(dslashB); Begin(clipB); Begin(gradeB);
            float y = AltitudeLayer.MetaOverlays.AltitudeFor();
            if (vig > 0f) Vignette(y);
            Special spPuppet = null;
            for (int i = 0; i < specials.Count; i++)
                if (specials[i].map == Find.CurrentMap) { vfxOn = VfxReady; specials[i].Build(y); vfxOn = false; if (specials[i].ShowsPuppet) spPuppet = specials[i]; }
            AcheronSlashFx puppetOf = null;
            for (int i = 0; i < all.Count; i++)
                if (all[i].map == Find.CurrentMap)
                {
                    all[i].TestShot(); all[i].Build(y);
                    if (all[i].t >= Appear && all[i].t < HandOff) puppetOf = all[i];
                }
            BuildDreams(y);
            if (puppetOf != null) puppetOf.Puppet(y);
            else if (spPuppet != null) spPuppet.Puppet(y);
            BeginCommands();
            GrabScreen();
            EmitSea();
            Emit(vigB, ref vigMesh, vigMat);
            Emit(ink, ref inkMesh, inkMat);
            Emit(dark, ref darkMesh, darkMat);
            Emit(lineInk, ref lineInkMesh, lineInkMat);
            Emit(sprInk, ref sprInkMesh, sprInkMat);
            Emit(bhB, ref bhMesh, bhMat);
            Emit(holeB, ref holeMesh, holeMat);
            Emit(ringB, ref ringMesh, ringMat);
            Emit(shardB, ref shardMesh, shardMat);
            Emit(crystalB, ref crystalMesh, crystalMat);
            Emit(rockB, ref rockMesh, rockMat);
            Emit(trailDark, ref trailDarkMesh, trailDarkMat);
            EmitBlade3Back();
            Emit(puppetB, ref puppetMesh, puppetMat);
            Emit(distB, ref distMesh, distMat);
            Emit(bookB, ref bookMesh, bookMat);
            Emit(cresB, ref cresMesh, cresMat);
            Emit(slayB, ref slayMesh, slayMat);
            Emit(bookLitB, ref bookLitMesh, bookMat);
            EmitLilies();
            Emit(trailGlow, ref trailGlowMesh, trailGlowMat);
            Emit(blade, ref bladeMesh, bladeMat);
            EmitBlade3();
            Emit(glow, ref glowMesh, glowMat);
            Emit(trailB, ref trailMesh, trailMat);
            Emit(dslashB, ref dslashMesh, dslashMat);
            Emit(cutB, ref cutMesh, cutMat);
            Emit(dburstB, ref dburstMesh, dburstMat);
            Emit(lineAdd, ref lineAddMesh, lineAddMat);
            Emit(sprAdd, ref sprAddMesh, sprAddMat);
            Emit(slashB, ref slashMesh, slashMat);
            Emit(burstFxB, ref burstFxMesh, burstFxMat);
            Emit(burstB, ref burstMesh, burstMat);
            EmitClipFx();
            EmitGrade();
        }

        /// <summary>The vignette, fitted to the screen and leaning a little toward the cut; it lifts at the moment of the hit.</summary>
        private static void Vignette(float y)
        {
            Camera cam = Find.Camera;
            if (cam == null) return;
            float hh = cam.orthographicSize * 1.6f, hw = hh * cam.aspect;
            Vector2 cc = new Vector2(cam.transform.position.x, cam.transform.position.z);
            Vector2 p = Vector2.Lerp(cc, vigAt, 0.22f);
            float a = Smooth(vig) * (1f - 0.65f * flash);
            Vector2 p0 = p + new Vector2(-hw, -hh), p1 = p + new Vector2(hw, -hh), p2 = p + new Vector2(hw, hh), p3 = p + new Vector2(-hw, hh);
            int k = vigB.v.Count;
            vigB.v.Add(new Vector3(p0.x, y, p0.y)); vigB.v.Add(new Vector3(p1.x, y, p1.y)); vigB.v.Add(new Vector3(p2.x, y, p2.y)); vigB.v.Add(new Vector3(p3.x, y, p3.y));
            vigB.u.Add(new Vector2(0f, 0f)); vigB.u.Add(new Vector2(1f, 0f)); vigB.u.Add(new Vector2(1f, 1f)); vigB.u.Add(new Vector2(0f, 1f));
            Color col = new Color(1f, 1f, 1f, a);
            vigB.c.Add(col); vigB.c.Add(col); vigB.c.Add(col); vigB.c.Add(col);
            vigB.i.Add(k); vigB.i.Add(k + 2); vigB.i.Add(k + 1); vigB.i.Add(k); vigB.i.Add(k + 3); vigB.i.Add(k + 2);
            // the brightening: a wide red-white glow over the screen around the cut
            if (flash > 0f) Dot(glow, vigAt, hh * 2.2f, new Color(1f, 0.45f, 0.42f, 0.14f * flash), y, 1);
            if (white > 0f) Dot(glow, vigAt, hh * 2.2f, new Color(1f, 0.82f, 0.78f, 0.16f * white), y, 1);
        }

        private void Build(float y)
        {
            // --- the step: she thins into a streak where she stood, one clean line runs to where she lands, she is there
            Blink(y);

            // --- anticipation: a few needles of light drawn in to her grip and a small cold glint on the tip just before
            // the swing (wind-up -> climax -> fall-off)
            {
                float w0 = Appear - 0.03f, w1 = CutAt - Lead + 0.012f;
                float pre = (t - w0) / (w1 - w0);
                if (pre > 0f && pre < 1f && arcs.Count > 0)
                {
                    float ga = BladeAngle(t);
                    Vector2 grip = Grip(ga);
                    float a = Smooth(pre / 0.3f) * (1f - Smooth((pre - 0.75f) / 0.25f));
                    float r = 1.5f * (1f - EaseOut(pre));
                    for (int k = 0; k < 6; k++)
                    {
                        float ang = k * 60f + 25f + 8f * Hash(arcs[0].seed + k);
                        Strip(glow, grip + Polar(ang, r + 0.12f), grip + Polar(ang, r + 0.12f + 0.55f * (1f - pre)), 0.035f, new Color(1f, 0.55f, 0.5f, 0.75f * a), y, 2);
                    }
                    Vector2 tip = grip + Polar(ga, SwordSize * 1.0f);
                    float gl = Mathf.Sin(Mathf.PI * Mathf.Clamp01((pre - 0.35f) / 0.65f));
                    if (gl > 0f) Dot(glow, tip, 0.9f, new Color(0.78f, 0.86f, 1f, 0.85f * gl), y, 3);
                }
            }

            // --- the swing: thick crescent meshes (the old ragged band when the shader is missing)
            for (int i = 0; i < arcs.Count; i++)
            {
                if (slayMat != null) Slash(arcs[i], y);
                else if (cresMat != null) Cut(arcs[i], y);
                else { Ink(arcs[i], y); Swing(arcs[i], y); }
            }
            Impact(y);

            // --- her katana: drawn back in the stance, swung along the arc with fading after-images, held, put away
            float bladeA = Smooth((t - Appear + 0.005f) / 0.02f) * (1f - Smooth((t - HoldEnd - 0.04f) / 0.1f));
            if (bladeA > 0f)
            {
                float sw = t - (CutAt - Lead);
                if (sw > 0f && sw < HeadTime * 1.6f)
                    for (int k = 4; k >= 1; k--)
                    {
                        float ga = BladeAngle(t - 0.011f * k);
                        Sword(Grip(ga), ga, new Color(1f, 0.45f, 0.45f, bladeA * 0.42f / k), y);
                    }
                float ang = BladeAngle(t);
                Vector2 grip = Grip(ang);
                Sword(grip, ang, new Color(1f, 1f, 1f, bladeA), y);
                // a red sheen along the blade and a light running down its edge while it moves
                Vector2 tip = grip + Polar(ang, SwordSize * 1.05f);
                float shine = Env(sw + 0.05f, 0.45f);
                if (shine > 0f)
                {
                    Strip(glow, grip, tip, 0.42f, new Color(0.95f, 0.1f, 0.18f, 0.35f * shine), y, 0);
                    Strip(glow, grip + Polar(ang, 0.25f), tip, 0.07f, new Color(1f, 0.45f, 0.42f, 0.8f * shine), y, 0);
                    Dot(glow, Vector2.Lerp(grip, tip, 0.35f + 0.6f * Smooth(sw / 0.12f)), 0.7f, new Color(1f, 0.6f, 0.55f, 0.8f * shine), y, 3);
                }
            }

            // --- a soft red bloom where it lands
            float bloom = Env(t - CutAt, 0.6f);
            if (bloom > 0f) Dot(glow, c, 5.6f, new Color(0.95f, 0.1f, 0.16f, 0.22f * bloom), y, 1);

            // --- a few star glints (the blade's start, round the target)
            for (int i = 0; i < Mathf.Min(glints.Count, 5); i++)
            {
                P g = glints[i]; float age = t - g.born;
                if (age <= 0f || age >= g.life) continue;
                float e = Mathf.Sin(Mathf.PI * age / g.life);
                Dot(glow, g.p, g.size * (0.6f + 0.4f * e), new Color(g.col.r, g.col.g, g.col.b, e), y, 3);
            }

            // --- smoke: black puffs drifting up round the target as the ink goes
            for (int i = 0; i < motes.Count; i++)
            {
                P m = motes[i]; float age = t - m.born;
                if (!m.dark || age <= 0f || age >= m.life) continue;
                float a = Env(age, m.life);
                Vector2 p = m.p + m.v * age;
                float size = m.size * 0.7f * (1f + 0.8f * age / m.life);
                Dot(dark, p, size, new Color(0.2f, 0.18f, 0.19f, 0.22f * a), y, 1);
            }
        }

        /// <summary>Her blink from where she stood to where she cuts: a ghost of her stretches thin along the way she goes
        /// and fades, one clean line of light runs across with two fading after-images on it, a small flare and dust where she lands.</summary>
        private void Blink(float y)
        {
            if (t > 0.6f) return;
            Vector2 dv = to - from;
            float dash = dv.magnitude;
            Vector2 dd = dash > 0.05f ? dv / dash : new Vector2(side, 0f);
            Vector2 lift = new Vector2(0f, 0.15f);
            // where she stood: her ghost leans into the step, stretches and thins out
            float g0 = t / 0.14f;
            if (g0 < 1f)
            {
                float k = EaseOut(g0);
                Ghost(from + dd * (0.45f * k), 1f + 0.9f * k, 1f - 0.3f * k, dd.x, new Color(1f, 0.42f, 0.46f, 0.85f * (1f - Smooth(g0))), y);
                float sl = 1f - Smooth(t / 0.1f);
                Vector2 up = new Vector2(0f, 1.1f);
                Strip(glow, from + lift - up, from + lift + up, 0.55f * sl, new Color(0.95f, 0.1f, 0.18f, 0.5f * sl), y, 0);
                Strip(glow, from + lift - up * 0.8f, from + lift + up * 0.8f, 0.07f * sl + 0.01f, new Color(1f, 0.92f, 0.88f, 0.9f * sl), y, 0);
            }
            if (dash > 0.3f)
            {
                // one line runs across fast, its tail follows and it is gone
                float head = EaseOut((t - 0.015f) / 0.075f), tail = Smooth((t - 0.06f) / 0.22f);
                float la = 1f - Smooth((t - 0.18f) / 0.16f);
                if (head > 0f && tail < head && la > 0f)
                {
                    Vector2 p0 = from + lift + dv * tail, p1 = from + lift + dv * head;
                    Strip(glow, p0, p1, 0.42f, new Color(0.95f, 0.08f, 0.17f, 0.42f * la), y, 0, true);
                    Strip(glow, p0, p1, 0.075f, new Color(1f, 0.9f, 0.86f, 0.95f * la), y, 0, true);
                    Strip(dark, p0 + new Vector2(0f, 0.2f), Vector2.Lerp(p0, p1, 0.8f) + new Vector2(0f, 0.2f), 0.035f, new Color(0.02f, 0f, 0.01f, 0.7f * la), y, 0, true);
                    if (head < 1f) Dot(glow, p1, 0.9f, new Color(1f, 0.75f, 0.7f, 0.9f * (1f - head)), y, 3);
                }
                // two after-images of her on the way, each lit as the line passes and fading at once
                for (int k = 0; k < 2; k++)
                {
                    float at = k == 0 ? 0.38f : 0.72f, born = 0.015f + 0.075f * (1f - Mathf.Pow(1f - at, 2f)) * 0.9f;
                    float ga = (t - born) / 0.16f;
                    if (ga <= 0f || ga >= 1f) continue;
                    Ghost(from + dv * at + dd * (0.15f * ga), 1.25f, 0.95f, dd.x, new Color(1f, 0.3f, 0.36f, (0.32f + 0.18f * k) * (1f - Smooth(ga))), y);
                }
            }
            // dust kicked up where she pushed off
            float du = t / 0.45f;
            if (du < 1f)
                for (int i = 0; i < 5; i++)
                {
                    float sx = -dd.x * (0.3f + 0.25f * i) + (i % 2 == 0 ? 0.15f : -0.15f);
                    Vector2 p = from + new Vector2(sx * (0.5f + EaseOut(du)), Feet + 0.1f + 0.3f * EaseOut(du) * (0.6f + 0.15f * i));
                    Dot(dark, p, 0.4f + 0.7f * du, new Color(0.32f, 0.3f, 0.3f, 0.3f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, du * 1.4f))), y, 1);
                }
            // where she lands: a low flare on the ground and a little dust thrown out
            float ar = (t - Appear + 0.02f) / 0.32f;
            if (ar > 0f && ar < 1f)
            {
                float e = Smooth(ar / 0.08f) * (1f - Smooth(ar));
                Vector2 feet = to + new Vector2(0f, Feet + 0.05f);
                Quad(glow, feet + new Vector2(-1.5f, -0.45f), feet + new Vector2(1.5f, -0.45f), feet + new Vector2(1.5f, 0.45f), feet + new Vector2(-1.5f, 0.45f), new Color(0.95f, 0.12f, 0.2f, 0.45f * e), y, 1);
                Strip(glow, feet - new Vector2(1.3f * (0.5f + 0.5f * EaseOut(ar)), 0f), feet + new Vector2(1.3f * (0.5f + 0.5f * EaseOut(ar)), 0f), 0.05f, new Color(1f, 0.88f, 0.84f, 0.8f * e), y, 0);
                for (int i = 0; i < 6; i++)
                {
                    float sx = (i % 2 == 0 ? 1f : -1f) * (0.4f + 0.25f * (i / 2));
                    Vector2 p = feet + new Vector2(sx * (0.6f + 1.4f * EaseOut(ar)), 0.1f + 0.35f * EaseOut(ar) * (0.5f + 0.2f * (i % 3)));
                    Dot(dark, p, 0.35f + 0.5f * ar, new Color(0.3f, 0.28f, 0.28f, 0.3f * (1f - Smooth(ar))), y, 1);
                }
            }
        }

        /// <summary>A flat after-image of her (her portrait), stretched sx sideways toward dirX and sy up from her feet.</summary>
        private void Ghost(Vector2 root, float sx, float sy, float dirX, Color col, float y)
        {
            Texture tex = face == Rot4.West ? portraitW : portraitE;
            if (tex == null || col.a <= 0.005f) return;
            puppetMat.mainTexture = tex;
            float half = PuppetSize * 0.5f;
            float l = -half * (dirX >= 0f ? sx * 1.15f : sx * 0.85f), r = half * (dirX >= 0f ? sx * 0.85f : sx * 1.15f);
            float bot = Feet + (-half - Feet) * sy, top = Feet + (half - Feet) * sy;
            Vector2 p0 = root + new Vector2(l, bot), p1 = root + new Vector2(r, bot), p2 = root + new Vector2(r, top), p3 = root + new Vector2(l, top);
            int k = puppetB.v.Count;
            puppetB.v.Add(new Vector3(p0.x, y, p0.y)); puppetB.v.Add(new Vector3(p1.x, y, p1.y)); puppetB.v.Add(new Vector3(p2.x, y, p2.y)); puppetB.v.Add(new Vector3(p3.x, y, p3.y));
            puppetB.u.Add(new Vector2(0f, 0f)); puppetB.u.Add(new Vector2(1f, 0f)); puppetB.u.Add(new Vector2(1f, 1f)); puppetB.u.Add(new Vector2(0f, 1f));
            for (int j = 0; j < 4; j++) puppetB.c.Add(col);
            puppetB.i.Add(k); puppetB.i.Add(k + 2); puppetB.i.Add(k + 1); puppetB.i.Add(k); puppetB.i.Add(k + 3); puppetB.i.Add(k + 2);
        }

        /// <summary>The cut the way Unity slash effects are layered: a black base (slowest, gone first), the glow (noise through a
        /// colour ramp, keeps turning a little after the swing, then erodes from the tail with a burning edge) and a residue of
        /// wisps that lingers longest; sparks fly forward off the edge, a smoke trail drifts up.</summary>
        private void Slash(Arc arc, float y)
        {
            float age = t - (CutAt - Lead) - arc.delay;
            if (age <= 0f || age > 2.25f) return;
            float th0 = arc.Th0, th1 = arc.Th1, span = th1 - th0;
            float head = EaseOut(age / HeadTime);
            float sd = (arc.seed % 97) * 0.0103f;
            Color white = Color.white;
            // the scar it leaves on the ground: laid down under the head, embers cooling in its crack, eaten from the tail
            // long after the rest is gone (the slow fall-off after a sharp climax)
            {
                float D = Smooth((age - 0.55f) / 1.55f) * 1.1f;
                float sa = Smooth(age / 0.05f);
                if (D < 1.05f) Crescent(arc, th0 + span * 0.04f, th0 + span * Mathf.Min(head, 0.98f), arc.w * 0.72f, -0.05f * arc.w, 0.5f, white, sa, D, 3f + sd, y, 0.6f, slayB);
            }
            if (age > 1.4f) { Debris(arc, y); return; }
            // the air it cuts through, bent: a wide band behind the glow's edge (RimWorld 1.7, GrabPass), quick in, eases out
            if (distMat != null)
            {
                float rot = 11f * EaseOut(age / 0.5f) * Mathf.Sign(span), tl = Smooth((age - 0.03f) / 0.45f) * 0.8f;
                float S = Smooth(age / 0.035f) * (1f - Smooth((age - 0.06f) / 0.5f));
                if (S > 0.01f) Crescent(arc, th0 + span * Mathf.Min(tl, head) + rot, th0 + span * head + rot, arc.w * 1.7f, 0.15f * arc.w, 0.55f, Color.white, 1f, S, sd, y, 0.6f, distB);
            }
            // the dark base: under everything, a little inside the arc, short
            {
                float tl = Smooth((age - 0.01f) / 0.22f) * 0.9f, rot = 5f * EaseOut(age / 0.4f) * Mathf.Sign(span);
                float D = Smooth((age - 0.05f) / 0.28f) * 1.1f;
                if (D < 1.05f) Crescent(arc, th0 + span * Mathf.Min(tl, head) + rot, th0 + span * head + rot, arc.w * 1.25f, -0.1f * arc.w, 0.55f, white, 0.9f, D, 1f + sd, y, 0.6f, slayB);
            }
            // the residue: wisps along the stroke, no turning, lingering
            {
                float tl = Smooth((age - 0.08f) / 0.75f) * 0.85f;
                float D = Smooth((age - 0.25f) / 0.75f) * 1.1f;
                if (D < 1.05f) Crescent(arc, th0 + span * Mathf.Min(tl, head), th0 + span * head, arc.w * 0.95f, 0f, 0.55f, white, 0.85f, D, 2f + sd, y, 0.6f, slayB);
            }
            // the glow: sweeps, keeps turning a few degrees as it eases out, erodes from the tail
            {
                float tl = Smooth((age - 0.03f) / 0.32f) * 0.75f, rot = 11f * EaseOut(age / 0.5f) * Mathf.Sign(span);
                float D = Smooth((age - 0.1f) / 0.42f) * 1.1f;
                if (D < 1.05f) Crescent(arc, th0 + span * Mathf.Min(tl, head) + rot, th0 + span * head + rot, arc.w * 1.05f, 0.05f * arc.w, 0.6f, white, 1f, D, 0f + sd, y, 0.6f, slayB);
            }
            // sparks off the edge
            for (int i = 0; i < edgeSparks.Count; i++)
            {
                P sp = edgeSparks[i]; float sa = t - sp.born - arc.delay;
                if (sa <= 0f || sa >= sp.life) continue;
                float kk = 1f - Mathf.Exp(-sa * 6f);
                Vector2 at = arc.Pt(Mathf.Lerp(th0, th1, sp.p.x), sp.p.y * arc.w) + sp.v * (kk / 6f);
                Vector2 vv = sp.v * Mathf.Exp(-sa * 6f);
                Vector2 dv = vv.sqrMagnitude > 0.01f ? vv.normalized : Vector2.right;
                float e = 1f - Smooth(sa / sp.life), l = sp.size * (2f + 7f * Mathf.Clamp01(vv.magnitude / 6f));
                Strip(glow, at - dv * l, at + dv * l, sp.size, new Color(sp.col.r, sp.col.g, sp.col.b, e), y, 2);
            }
            Debris(arc, y);
            // smoke it leaves: flipbook puffs (an 8x8 sheet billowing out and eroding) born as the head passes, drifting up;
            // near the head a few lit from inside by the cut, the rest dark
            if (bookMat != null)
            {
                for (int k = 0; k < 16; k++)
                {
                    float u = k / 15f, born = 0.04f + HeadTime * 0.9f * (1f - Mathf.Pow(1f - u, 0.5f)) + 0.03f * Hash(arc.seed + k * 13);
                    float life = 0.85f + 0.35f * Hash(arc.seed + k * 17), pa = age - born;
                    if (pa <= 0f || pa >= life) continue;
                    float q = pa / life, grow = 1f - (1f - q) * (1f - q);
                    Vector2 p = arc.Pt(Mathf.Lerp(th0, th1, Mathf.Lerp(0.1f, 0.97f, u)), (0.1f + 0.5f * Hash(arc.seed + k * 5)) * arc.w)
                        + arc.Normal(Mathf.Lerp(th0, th1, u)) * (0.25f * grow) + new Vector2(0.12f * Mathf.Sin(k * 2.1f), 0.55f * grow);
                    float size = 1.25f * (0.9f + 1.1f * grow) * (0.7f + 0.5f * u) * (0.8f + 0.4f * Hash(arc.seed + k * 7));
                    float fade = Smooth(pa / 0.06f) * (1f - Smooth((q - 0.7f) / 0.3f));
                    Book(bookB, p, size, k * 1.7f + 0.4f * q, 63f * q, 0f, new Color(0.17f, 0.15f, 0.16f, 0.42f * fade), y);
                }
                for (int k = 0; k < 5; k++)
                {
                    float u = 0.62f + 0.09f * k, born = HeadTime * 0.9f * (1f - Mathf.Pow(1f - u, 0.5f)), life = 0.4f + 0.12f * Hash(arc.seed + k * 23), pa = age - born;
                    if (pa <= 0f || pa >= life) continue;
                    float q = pa / life;
                    Vector2 p = arc.Pt(Mathf.Lerp(th0, th1, u), 0.45f * arc.w) + new Vector2(0f, 0.25f * q);
                    float fade = Smooth(pa / 0.03f) * (1f - Smooth(q));
                    Book(bookLitB, p, 0.7f + 1.2f * q, k * 2.3f, 20f + 40f * q, 1f, new Color(1f, 1f, 1f, 0.5f * fade), y);
                }
            }
            else
            {
                for (int k = 0; k < 10; k++)
                {
                    float u = k / 9f, sm = (age - 0.22f - 0.12f * (1f - u)) / 0.7f;
                    if (sm <= 0f || sm >= 1f) continue;
                    Vector2 p = arc.Pt(Mathf.Lerp(th0, th1, Mathf.Lerp(0.12f, 0.95f, u)), -0.15f * arc.w) + new Vector2(0.15f * Mathf.Sin(k * 2.1f), 0.5f * sm);
                    Dot(dark, p, (0.7f + 0.9f * sm) * (0.6f + 0.5f * u), new Color(0.2f, 0.18f, 0.19f, 0.18f * Mathf.Sin(Mathf.PI * sm)), y, 1);
                }
            }
            // short red lightning off it
            for (int i = 0; i < bolts.Count; i++)
            {
                P bo = bolts[i]; float ba = t - bo.born;
                if (ba <= 0f || ba >= bo.life) continue;
                float e = 1f - Smooth(ba / bo.life);
                Vector2 dir = bo.v, nrm = new Vector2(-dir.y, dir.x), q = bo.p;
                int seedB = (int)bo.stretch;
                for (int k = 0; k < 4; k++)
                {
                    Vector2 nq = q + dir * (bo.size * 0.25f) + nrm * ((Hash(seedB + k * 7) - 0.5f) * 0.35f);
                    Strip(glow, q, nq, 0.06f, new Color(1f, 0.15f, 0.25f, 0.5f * e), y, 0, true);
                    Strip(glow, q, nq, 0.02f, new Color(1f, 0.6f, 0.55f, e), y, 0, true);
                    q = nq;
                }
            }
            // the head: a small hot flare while it moves
            if (head < 1f)
            {
                Vector2 hp = arc.Pt(th0 + span * head, 0.35f * arc.w);
                Dot(glow, hp, 1.1f, new Color(1f, 0.4f, 0.38f, 0.7f * (1f - head)), y, 1);
                Dot(glow, hp, 0.8f, new Color(1f, 0.92f, 0.88f, 1f - head), y, 3);
            }
        }

        /// <summary>Chips of ground thrown up off the stroke: each flies out, rises and falls back under gravity with its shadow
        /// on the ground, spinning; stone chips lie a moment where they land and fade, embers cool from coral to dark.</summary>
        private void Debris(Arc arc, float y)
        {
            for (int i = 0; i < debris.Count; i++)
            {
                P d = debris[i]; float sa = t - d.born - arc.delay;
                if (sa <= 0f || sa >= d.life) continue;
                float fly = d.life * 0.62f, ft = Mathf.Min(sa, fly);
                float kk = 1f - Mathf.Exp(-ft * 3.5f);
                Vector2 ground = d.p + d.v * (kk / 3.5f);
                float g = 2f * d.stretch / fly;
                float h = Mathf.Max(0f, d.stretch * ft - 0.5f * g * ft * ft) * 0.55f;
                float e = Smooth(sa / 0.03f) * (1f - Smooth((sa - fly) / (d.life - fly)));
                float spin = d.bend + (sa < fly ? sa * 14f : fly * 14f);
                Vector2 at = ground + new Vector2(0f, h);
                // shadow: smaller and fainter the higher it is
                float hn = Mathf.Clamp01(h / 0.6f);
                Dot(dark, ground, d.size * (3f - 1.2f * hn), new Color(0f, 0f, 0f, 0.28f * e * (1f - 0.6f * hn)), y, 1);
                Vector2 ax = new Vector2(Mathf.Cos(spin), Mathf.Sin(spin)) * d.size, ay = new Vector2(-ax.y, ax.x) * 0.6f;
                if (d.dark)
                    {
                    // stone: a warm grey chip with a faint red rim from the cut so it reads on dark ground
                    Quad(dark, at - ax - ay, at + ax - ay, at + ax + ay, at - ax + ay, new Color(0.36f, 0.31f, 0.29f, 0.95f * e), y, 2);
                    Quad(glow, at - ax * 1.15f - ay * 1.15f, at + ax * 1.15f - ay * 1.15f, at + ax * 1.15f + ay * 1.15f, at - ax * 1.15f + ay * 1.15f, new Color(0.9f, 0.12f, 0.18f, 0.35f * e * (1f - Smooth(sa / fly))), y, 2);
                }
                else
                {
                    float cool = Smooth(sa / d.life);
                    Color hot = Color.Lerp(new Color(1f, 0.72f, 0.62f), new Color(0.75f, 0.06f, 0.12f), cool);
                    Quad(glow, at - ax - ay, at + ax - ay, at + ax + ay, at - ax + ay, new Color(hot.r, hot.g, hot.b, e), y, 2);
                    Dot(glow, at, d.size * 4f, new Color(0.95f, 0.15f, 0.2f, 0.25f * e * (1f - cool)), y, 1);
                }
            }
        }

        /// <summary>The cut as crescent meshes: the main crescent sweeps across and hangs a moment (white-hot rim outside, black
        /// ink inside), a thinner echo rides outside it; then both cool to ink, are eaten away from the tail and leave smoke.</summary>
        private void Cut(Arc arc, float y)
        {
            float age = t - (CutAt - Lead) - arc.delay;
            if (age <= 0f) return;
            float head = EaseOut(age / HeadTime);
            float tail = 0.3f * Smooth((age - 0.06f) / 0.5f);
            float fade = 1f - Smooth((age - 0.78f) / 0.25f);
            if (fade <= 0f) return;
            float dis = Smooth((age - 0.14f) / 0.62f);
            float th0 = arc.Th0, th1 = arc.Th1;
            float aHead = Mathf.Lerp(th0, th1, head), aTail = Mathf.Lerp(th0, th1, Mathf.Min(tail, head));
            Color body = new Color(0.92f, 0.07f, 0.15f);
            float sd = (arc.seed % 97) * 0.13f;
            Crescent(arc, aTail, aHead, arc.w * 1.0f, 0.1f * arc.w, 0.6f, body, fade, dis, sd, y, 1f);
            // the smoky trail it leaves as it goes to ink, drifting up
            for (int k = 0; k < 10; k++)
            {
                float u = k / 9f, sm = (age - 0.2f - 0.12f * (1f - u)) / 0.65f;
                if (sm <= 0f || sm >= 1f) continue;
                Vector2 p = arc.Pt(Mathf.Lerp(th0, th1, Mathf.Lerp(0.12f, 0.95f, u)), -0.15f * arc.w) + new Vector2(0.15f * Mathf.Sin(k * 2.1f), 0.5f * sm);
                Dot(dark, p, (0.7f + 0.9f * sm) * (0.6f + 0.5f * u), new Color(0.2f, 0.18f, 0.19f, 0.2f * Mathf.Sin(Mathf.PI * sm)), y, 1);
            }
            // a keen white hairline along its outer edge while it is fresh, a touch ahead of the head
            float lineA = fade * (1f - Smooth((age - 0.04f) / 0.16f));
            if (lineA > 0f)
            {
                float edge = 0.1f * arc.w + arc.w * 1.0f * 0.4f * 0.9f;
                Accent(arc, edge, Mathf.Lerp(th0, th1, Mathf.Min(tail + 0.35f, head)), Mathf.Lerp(th0, th1, Mathf.Min(1f, head * 1.02f)), 0.035f, new Color(1f, 0.95f, 0.92f, 0.85f * lineA), y);
            }
            // short red lightning off it
            for (int i = 0; i < bolts.Count; i++)
            {
                P bo = bolts[i]; float ba = t - bo.born;
                if (ba <= 0f || ba >= bo.life) continue;
                float e = 1f - Smooth(ba / bo.life);
                Vector2 dir = bo.v, nrm = new Vector2(-dir.y, dir.x), q = bo.p;
                int seedB = (int)bo.stretch;
                for (int k = 0; k < 4; k++)
                {
                    Vector2 nq = q + dir * (bo.size * 0.25f) + nrm * ((Hash(seedB + k * 7) - 0.5f) * 0.35f);
                    Strip(glow, q, nq, 0.07f, new Color(1f, 0.15f, 0.25f, 0.55f * e), y, 0, true);
                    Strip(glow, q, nq, 0.022f, new Color(1f, 0.6f, 0.55f, e), y, 0, true);
                    q = nq;
                }
            }
            // the hot point at the moving head
            if (head < 1f)
            {
                Vector2 hp = arc.Pt(aHead, 0.3f * arc.w);
                float hot = 1f - head;
                Dot(glow, hp, 1.5f, new Color(1f, 0.3f, 0.3f, 0.8f * hot), y, 1);
                Dot(glow, hp, 1.0f, new Color(1f, 0.85f, 0.8f, hot), y, 3);
            }
        }

        // ---------------------------------------------------------------- her puppet
        private struct Pose { public float lean, crouch, lift, shift; public Pose(float l, float c, float li, float s) { lean = l; crouch = c; lift = li; shift = s; } }
        // the stance and the follow-through of each cut; lean in degrees toward where she faces, crouch = height, lift and shift in cells
        private static readonly Pose[] Stance = { new Pose(-9f, 0.92f, 0f, -0.05f), new Pose(-11f, 1.05f, 0.1f, -0.08f), new Pose(-13f, 0.94f, 0f, -0.06f), new Pose(15f, 0.8f, -0.02f, 0.05f) };
        private static readonly Pose[] Follow = { new Pose(14f, 0.9f, 0f, 0.18f), new Pose(21f, 0.8f, -0.04f, 0.22f), new Pose(17f, 0.86f, 0f, 0.18f), new Pose(-11f, 1.07f, 0.32f, 0.08f) };
        private static readonly Pose Arrive = new Pose(10f, 0.9f, 0f, 0f), Rest = new Pose(0f, 1f, 0f, 0f);

        private static Pose Mix(Pose a, Pose b, float k) { return new Pose(Mathf.Lerp(a.lean, b.lean, k), Mathf.Lerp(a.crouch, b.crouch, k), Mathf.Lerp(a.lift, b.lift, k), Mathf.Lerp(a.shift, b.shift, k)); }

        private Pose PoseNow()
        {
            Pose st = Stance[style], fo = Follow[style];
            float sw0 = CutAt - Lead;
            // she lands straight into the swing: arriving -> the stance in a blink -> the follow-through
            if (t < sw0) return Mix(Arrive, st, EaseOut((t - Appear) / Mathf.Max(0.005f, sw0 - Appear)));
            if (t < sw0 + HeadTime) return Mix(st, fo, EaseOut((t - sw0) / HeadTime));
            Pose held = Mix(fo, Rest, 0.12f);
            if (t < HoldEnd) return Mix(fo, held, Smooth((t - sw0 - HeadTime) / (HoldEnd - sw0 - HeadTime)));
            return Mix(held, Rest, Smooth((t - HoldEnd) / (HandOff - 0.03f - HoldEnd)));
        }

        private const int GX = 8, GY = 12;
        private const float PuppetSize = 2f, Feet = -0.62f;

        /// <summary>Her sprite on a bendable grid: crouch toward the feet, lean from the hips up, the coat lags behind.</summary>
        private void Puppet(float y)
        {
            Texture tex = face == Rot4.West ? portraitW : portraitE;
            if (tex == null) return;
            puppetMat.mainTexture = tex;
            Pose p = PoseNow();
            float f = face == Rot4.West ? -1f : 1f;
            float lean = -f * p.lean;                       // degrees counter-clockwise on the screen
            float alpha = Smooth((t - Appear) / 0.025f);
            // she slides in from the side she came from
            float slide = -side * 0.3f * (1f - EaseOut((t - Appear) / 0.05f));
            Vector2 root = to + new Vector2(f * p.shift + slide, p.lift);
            float half = PuppetSize * 0.5f;
            float lag = Mathf.Clamp(p.lean, -25f, 25f) * 0.012f;          // the coat hem trails the lean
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
                    int a = k0 + gy * (GX + 1) + gx, b = a + 1, cc = a + GX + 1, d = cc + 1;
                    puppetB.i.Add(a); puppetB.i.Add(cc); puppetB.i.Add(b); puppetB.i.Add(b); puppetB.i.Add(cc); puppetB.i.Add(d);
                }
        }

        private static RenderTexture portraitE, portraitW, portraitN, portraitS;
        private static void PreparePortrait(Pawn pawn, Rot4 rot)
        {
            try
            {
                RenderTexture src = PortraitsCache.Get(pawn, new Vector2(512f, 512f), rot, Vector3.zero, 1f, true, false, true, true, null, null, false, null);
                if (src == null) return;
                RenderTexture prev = RenderTexture.active;
                if (rot == Rot4.North) { if (portraitN == null) portraitN = new RenderTexture(512, 512, 0, RenderTextureFormat.ARGB32); Graphics.Blit(src, portraitN); }
                else if (rot == Rot4.South) { if (portraitS == null) portraitS = new RenderTexture(512, 512, 0, RenderTextureFormat.ARGB32); Graphics.Blit(src, portraitS); }
                else if (rot == Rot4.West) { if (portraitW == null) portraitW = new RenderTexture(512, 512, 0, RenderTextureFormat.ARGB32); Graphics.Blit(src, portraitW); }
                else { if (portraitE == null) portraitE = new RenderTexture(512, 512, 0, RenderTextureFormat.ARGB32); Graphics.Blit(src, portraitE); }
                RenderTexture.active = prev;
            }
            catch (Exception e) { Log.WarningOnce("[Acheron] technique puppet: no portrait (" + e.Message + ")", 7718201); }
        }

        private static Vector2 Rot(Vector2 q, Vector2 pivot, float deg)
        {
            float r = deg * Mathf.Deg2Rad, cs = Mathf.Cos(r), sn = Mathf.Sin(r);
            Vector2 d = q - pivot;
            return pivot + new Vector2(d.x * cs - d.y * sn, d.x * sn + d.y * cs);
        }

        /// <summary>Where her hands hold the blade: a little toward it, at chest height, lower when she crouches.</summary>
        private Vector2 Grip(float ang)
        {
            Pose p = PoseNow();
            float f = face == Rot4.West ? -1f : 1f;
            return to + new Vector2(f * p.shift, p.lift + 0.1f + (p.crouch - 1f) * 0.6f) + Polar(ang, 0.32f);
        }

        /// <summary>The blade's angle at a moment: drawn back into the stance, then swung along the arc.</summary>
        private float BladeAngle(float time)
        {
            Arc a = arcs[0];
            float back = a.Th0 - a.s * 18f;
            float sw = time - (CutAt - Lead);
            if (sw <= 0f) return Mathf.Lerp(a.Th0 + a.s * 10f, back, EaseOut((time - Appear + 0.01f) / (CutAt - Lead - Appear + 0.01f)));
            return Mathf.Lerp(back, a.Th1, EaseOut(sw / HeadTime));
        }

        // ---------------------------------------------------------------- the trail
        /// <summary>One blade trail: its head sweeps across fast and eases out, the tail follows; it thins and crumbles away.</summary>
        private void Swing(Arc arc, float y)
        {
            float age = t - (CutAt - Lead) - arc.delay;
            if (age <= 0f) return;
            float head = EaseOut(age / HeadTime);
            float tail = Smooth((age - 0.05f) / TailTime);
            tail = tail * tail * (3f - 2f * tail);
            float fade = 1f - Smooth((age - 0.34f) / 0.22f);
            if (fade <= 0f) return;
            float dissolve = Smooth((age - 0.12f) / 0.42f) * 1.15f;      // it breaks apart from its weakest places first
            float th0 = arc.Th0, th1 = arc.Th1;
            float aHead = Mathf.Lerp(th0, th1, head), aTail = Mathf.Lerp(th0, th1, Mathf.Min(tail, head));
            float span = Mathf.Abs(aHead - aTail);
            if (span < 0.6f) return;
            // thick while fresh, thinning as it fades (never to a thread)
            float thin = (1f - 0.4f * Smooth((age - 0.05f) / 0.42f)) * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(span / 40f));
            float w = arc.w * thin;
            BandMesh(trailDark, arc, aTail, aHead, w, 0.95f, 0.2f, 0f, fade * 0.88f, dissolve, y, true);
            BandMesh(trailGlow, arc, aTail, aHead, w, 0.75f, 0.25f, 0f, fade, dissolve, y, true);
            BandMesh(trailGlow, arc, aTail, aHead, w * 1.22f, 1.0f, 0.4f, 0f, fade * 0.16f, dissolve * 0.8f, y, false);

            // broken pieces flying out beside it
            for (int i = 0; i < frags.Count; i++)
            {
                P fr = frags[i]; float fa = t - fr.born - arc.delay;
                if (fa <= 0f || fa >= fr.life) continue;
                float e = Env(fa, fr.life);
                float ac = Mathf.Lerp(th0, th1, fr.p.x), half = fr.p.y * 0.5f * arc.s;
                float off = fr.v.x * arc.w * (1f + 0.6f * EaseOut(fa / fr.life));
                BandMesh(trailGlow, arc, ac - half, ac + half, arc.w * fr.v.y, 0.5f, 0.5f, off, e, 0f, y, false);
            }

            // crisp red slash lines riding along it
            float lineA = fade * (1f - Smooth((age - 0.1f) / 0.3f));
            if (lineA > 0f)
            {
                SlashLine(arc, 0.62f * arc.w, Mathf.Lerp(th0, th1, Mathf.Min(tail + 0.12f, head)), Mathf.Lerp(th0, th1, head * 0.94f), 0.05f, 0.9f * lineA, y);
                SlashLine(arc, 0.16f * arc.w, Mathf.Lerp(th0, th1, Mathf.Min(tail + 0.04f, head)), aHead, 0.065f, lineA, y);
                SlashLine(arc, -0.55f * arc.w, Mathf.Lerp(th0, th1, Mathf.Min(tail + 0.22f, head)), Mathf.Lerp(th0, th1, head * 0.85f), 0.04f, 0.7f * lineA, y);
                SlashLine(arc, 1.0f * arc.w, Mathf.Lerp(th0, th1, Mathf.Min(tail + 0.3f, head)), Mathf.Lerp(th0, th1, head * 0.7f), 0.03f, 0.55f * lineA, y);
            }
            // jagged sparks
            for (int i = 0; i < bolts.Count; i++)
            {
                P b = bolts[i]; float ba = t - b.born;
                if (ba <= 0f || ba >= b.life) continue;
                float e = 1f - Smooth(ba / b.life);
                Vector2 dir = b.v, nrm = new Vector2(-dir.y, dir.x), q = b.p;
                int seed = (int)b.stretch;
                for (int k = 0; k < 4; k++)
                {
                    Vector2 nq = q + dir * (b.size * 0.25f) + nrm * ((Hash(seed + k * 7) - 0.5f) * 0.35f);
                    Strip(glow, q, nq, 0.07f, new Color(1f, 0.15f, 0.25f, 0.6f * e), y, 0, true);
                    Strip(glow, q, nq, 0.025f, new Color(1f, 0.55f, 0.5f, e), y, 0, true);
                    q = nq;
                }
            }
            // the hot point at the moving head
            if (head < 1f)
            {
                Vector2 hp = arc.Pt(aHead, 0.1f * arc.w);
                float hot = 1f - head;
                Dot(glow, hp, 1.7f, new Color(1f, 0.3f, 0.3f, 0.85f * hot), y, 1);
                Dot(glow, hp, 1.1f, new Color(1f, 0.6f, 0.55f, hot), y, 3);
            }
        }

        /// <summary>The ink-black after-image of the stroke: it follows the red, stays a little longer and is wiped from its tail,
        /// with two thin black lines beside it.</summary>
        private void Ink(Arc arc, float y)
        {
            float age = t - (CutAt - Lead) - arc.delay - 0.02f;
            if (age <= 0f) return;
            float head = EaseOut(age / (HeadTime * 1.1f));
            float tail = Smooth((age - 0.12f) / 0.55f);
            float fade = 1f - Smooth((age - 0.5f) / 0.25f);
            if (fade <= 0f) return;
            float th0 = arc.Th0, th1 = arc.Th1;
            float aHead = Mathf.Lerp(th0, th1, head), aTail = Mathf.Lerp(th0, th1, Mathf.Min(tail, head));
            if (Mathf.Abs(aHead - aTail) < 0.6f) return;
            float w = arc.w * 0.95f;
            BandMesh(ink, arc, aTail, aHead, w, 0.25f, 0.55f, 0.45f * arc.w, 0.85f * fade, Smooth((age - 0.25f) / 0.4f) * 1.1f, y, true);
            float la = fade * (1f - Smooth((age - 0.2f) / 0.35f));
            if (la > 0f)
            {
                Accent(arc, 1.2f * arc.w, Mathf.Lerp(th0, th1, Mathf.Min(tail + 0.15f, head)), Mathf.Lerp(th0, th1, head * 0.9f), 0.06f, new Color(0.02f, 0f, 0.01f, 0.85f * la), y, dark);
                Accent(arc, -0.75f * arc.w, Mathf.Lerp(th0, th1, Mathf.Min(tail + 0.25f, head)), Mathf.Lerp(th0, th1, head * 0.8f), 0.045f, new Color(0.02f, 0f, 0.01f, 0.75f * la), y, dark);
            }
        }

        /// <summary>The hit: a white-hot four-point star, a long speed streak through the target with black lines beside it,
        /// a red glow spreading low on the ground, a few rays.</summary>
        private void Impact(float y)
        {
            float h = t - CutAt;
            if (h < 0f || h > 0.8f) return;
            float e = Smooth(h / 0.02f) * (1f - Smooth(h / 0.22f));
            if (e > 0f)
            {
                Dot(glow, c, 3.4f, new Color(1f, 0.3f, 0.3f, 0.6f * e), y, 1);
                Dot(glow, c, 1.6f, new Color(1f, 0.93f, 0.9f, 0.9f * e), y, 1);
            }
            // the star: long sideways, shorter up and down, thin and white with a red glow
            float st = Smooth(h / 0.015f) * (1f - Smooth((h - 0.03f) / 0.2f));
            if (st > 0f)
            {
                float grow = 0.7f + 0.3f * EaseOut(h / 0.1f);
                Vector2 sx = new Vector2(3.2f * grow, 0f), sy = new Vector2(0f, 1.7f * grow);
                Strip(glow, c - sx, c + sx, 0.5f, new Color(0.95f, 0.12f, 0.2f, 0.5f * st), y, 0);
                Strip(glow, c - sx * 0.9f, c + sx * 0.9f, 0.09f, new Color(1f, 0.95f, 0.92f, st), y, 0);
                Strip(glow, c - sy, c + sy, 0.4f, new Color(0.95f, 0.12f, 0.2f, 0.45f * st), y, 0);
                Strip(glow, c - sy * 0.9f, c + sy * 0.9f, 0.07f, new Color(1f, 0.95f, 0.92f, st), y, 0);
            }
            // the speed streak: runs out both ways along the screen, black lines riding above and below it
            float sk = h / 0.38f;
            if (sk < 1f)
            {
                float ex = EaseOut(sk / 0.25f), a = 1f - Smooth(sk);
                Vector2 dx = new Vector2(1f, 0f);
                Vector2 p0 = c - dx * (1.2f + 4.8f * ex), p1 = c + dx * (1.2f + 5.4f * ex);
                Strip(glow, p0, p1, 0.36f * (1f - 0.5f * sk), new Color(0.95f, 0.08f, 0.18f, 0.45f * a), y, 0);
                Strip(glow, p0 + dx * 0.6f, p1 - dx * 0.6f, 0.05f, new Color(1f, 0.92f, 0.88f, 0.9f * a), y, 0);
                Strip(dark, p0 + new Vector2(1.4f, 0.32f), p1 + new Vector2(-0.8f, 0.32f), 0.05f, new Color(0.02f, 0f, 0.01f, 0.8f * a), y, 0);
                Strip(dark, p0 + new Vector2(0.6f, -0.3f), p1 + new Vector2(-2f, -0.3f), 0.035f, new Color(0.02f, 0f, 0.01f, 0.7f * a), y, 0);
            }
            // the glow low on the ground, spreading and fading slowly
            float gg = h / 0.8f;
            float ga = Smooth(gg / 0.05f) * (1f - Smooth(gg));
            if (ga > 0f)
            {
                Vector2 g = c + new Vector2(0f, -0.45f);
                float gw = 2.2f + 1.6f * EaseOut(gg), gh = gw * 0.32f;
                Quad(glow, g + new Vector2(-gw, -gh), g + new Vector2(gw, -gh), g + new Vector2(gw, gh), g + new Vector2(-gw, gh), new Color(0.95f, 0.08f, 0.16f, 0.5f * ga), y, 1);
            }
            for (int i = 0; i < Mathf.Min(rays.Count, 10); i++)
            {
                P r = rays[i]; float ra = t - r.born;
                if (ra <= 0f || ra >= r.life) continue;
                float out_ = EaseOut(ra / r.life), a = 1f - Smooth(ra / r.life);
                Vector2 p0 = r.p + r.v * (0.3f + r.size * 0.45f * out_), p1 = r.p + r.v * (0.5f + r.size * out_);
                Strip(glow, p0, p1, r.stretch * 0.8f * (1f - 0.5f * out_), new Color(r.col.r, r.col.g, r.col.b, a), y, 2);
            }
        }

        private static void SlashLine(Arc arc, float off, float a0, float a1, float width, float alpha, float y)
        {
            Accent(arc, off, a0, a1, width * 4f, new Color(0.95f, 0.08f, 0.2f, 0.5f * alpha), y);
            Accent(arc, off, a0, a1, width, new Color(1f, 0.5f, 0.46f, alpha), y);
        }

        private static void Accent(Arc arc, float off, float a0, float a1, float width, Color col, float y, Batch into = null)
        {
            if (into == null) into = glow;
            if (Mathf.Abs(a1 - a0) < 1f) return;
            const int N = 16;
            for (int i = 0; i < N; i++)
            {
                float u0 = (float)i / N, u1 = (float)(i + 1) / N;
                float k = Mathf.Sin(Mathf.PI * (u0 + u1) * 0.5f);
                Strip(into, arc.Pt(Mathf.Lerp(a0, a1, u0), off), arc.Pt(Mathf.Lerp(a0, a1, u1), off), width * (0.3f + 0.7f * k), new Color(col.r, col.g, col.b, col.a * k), y, 0, true);
            }
        }

        /// <summary>Sideways speed lines over her body as she vanishes (arrive false: they streak away) or appears.</summary>
        private void Smear(Vector2 at, float t0, float life, float dir, bool arrive, float y)
        {
            float age = t - t0;
            if (age <= 0f || age >= life) return;
            float ga = Env(age, life);
            Vector2 sx = new Vector2(1f, 0f);
            Vector2 mid = at + new Vector2(0f, 0.25f) + sx * dir * (arrive ? -0.5f * (1f - EaseOut(age / life)) : 0.7f * EaseOut(age / life));
            Strip(dark, mid - sx * 1.0f, mid + sx * 1.0f, 1.3f, new Color(0.06f, 0f, 0.02f, 0.3f * ga), y, 1);
            Strip(glow, mid - sx * 1.1f, mid + sx * 1.1f, 1.2f, new Color(1f, 0.3f, 0.36f, 0.22f * ga), y, 1);
            for (int i = 0; i < 14; i++)
            {
                float h = Mathf.Repeat(i * 0.618f + 0.1f, 1f), k = Mathf.Repeat(i * 0.377f + 0.3f, 1f);
                float st = k * 0.045f, a = Env(age - st, life - 0.045f);
                if (a <= 0f) continue;
                float move = EaseOut((age - st) / (life * 0.8f));
                float len = (0.9f + 2f * Mathf.Repeat(i * 0.53f, 1f)) * (arrive ? 0.45f + 0.55f * (1f - move) : 0.5f + 0.8f * move);
                float x = arrive ? -dir * 1.5f * (1f - move) : dir * 1.8f * move;
                Vector2 c0 = at + new Vector2(x + (h - 0.5f) * 0.4f, Mathf.Lerp(-0.5f, 1.05f, h));
                Vector2 half = sx * len * 0.5f;
                bool red = i % 3 != 0;
                if (red)
                {
                    Strip(glow, c0 - half, c0 + half, 0.1f + 0.07f * k, new Color(1f, 0.16f, 0.26f, 0.75f * a), y);
                    Strip(glow, c0 - half * 0.75f, c0 + half * 0.75f, 0.028f, new Color(1f, 0.7f, 0.66f, 0.75f * a), y);
                }
                else Strip(glow, c0 - half, c0 + half, 0.05f + 0.03f * k, new Color(1f, 0.85f, 0.84f, 0.75f * a), y);
            }
        }

        private static Vector2 Polar(float deg, float r) { float a = deg * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; }

        // ---------------------------------------------------------------- meshes
        private class Batch { public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector2> u = new List<Vector2>(); public readonly List<Color> c = new List<Color>(); public readonly List<int> i = new List<int>(); public readonly List<Vector2> u2 = new List<Vector2>(); }
        private static readonly Batch glow = new Batch(), dark = new Batch(), blade = new Batch(), trailGlow = new Batch(), trailDark = new Batch(), vigB = new Batch(), puppetB = new Batch(), ink = new Batch(), burstB = new Batch(), holeB = new Batch(), shardB = new Batch(), crystalB = new Batch(), ringB = new Batch(),
            lineAdd = new Batch(), lineInk = new Batch(), sprAdd = new Batch(), sprInk = new Batch(), burstFxB = new Batch(), slashB = new Batch(), rockB = new Batch(), bhB = new Batch(), cresB = new Batch(), slayB = new Batch(), distB = new Batch(), bookB = new Batch(), bookLitB = new Batch();
        private static Mesh glowMesh, darkMesh, bladeMesh, trailGlowMesh, trailDarkMesh, vigMesh, puppetMesh, inkMesh, burstMesh, holeMesh, shardMesh, crystalMesh, ringMesh, lineAddMesh, lineInkMesh, sprAddMesh, sprInkMesh, burstFxMesh, slashMesh, rockMesh, bhMesh, cresMesh, slayMesh, distMesh, bookMesh, bookLitMesh;
        private static Material glowMat, darkMat, bladeMat, trailGlowMat, trailDarkMat, vigMat, puppetMat, inkMat, burstMat, holeMat, shardMat, crystalMat, ringMat, lineAddMat, lineInkMat, sprAddMat, sprInkMat, burstFxMat, slashMat, rockMat, bhMat, cresMat, slayMat, distMat, bookMat;
        /// <summary>While the special attack builds its frame: lines and dots go to the Unity VFX shaders instead of the atlas.</summary>
        private static bool vfxOn;
        private static bool VfxReady { get { return lineAddMat != null && lineInkMat != null && sprAddMat != null && sprInkMat != null; } }
        private static RenderTexture grabRT;
        private static bool triedMats;
        private const float SwordSize = 2.0f;

        private static void Begin(Batch b) { b.v.Clear(); b.u.Clear(); b.c.Clear(); b.i.Clear(); b.u2.Clear(); }

        /// <summary>A ragged band along the arc from angle a0 to a1 (u runs tail 0 -> head 1, v inner 0 -> outer 1).
        /// Tapered at both ends, thickest toward the head; its edge juts out and pulls in, it breaks in a few places
        /// (ragged), and as dissolve goes 0 -> 1 it crumbles away from its weakest places first. off moves it off the arc.</summary>
        private static void BandMesh(Batch b, Arc arc, float a0, float a1, float wMax, float inner, float outer, float off, float alpha, float dissolve, float y, bool ragged)
        {
            const int N = 48;
            int k0 = b.v.Count;
            bool up = a1 > a0;
            int sd = arc.seed;
            for (int i = 0; i <= N; i++)
            {
                float u = (float)i / N;
                float a = Mathf.Lerp(a0, a1, u);
                float g = arc.G(a);                                      // fixed place along the swing (the raggedness stays put)
                float w = wMax * Mathf.Pow(u, 1.7f) * Smooth((1f - u) / 0.09f);
                float wo = w, wi = w;
                if (ragged)
                {
                    wo *= 0.72f + 0.56f * Noise(g * 11f, sd);
                    wi *= 0.78f + 0.44f * Noise(g * 15f, sd + 5);
                    for (int s = 0; s < arc.spurAt.Length; s++)
                    {
                        float d = (g - arc.spurAt[s]) / 0.022f;
                        float bump = arc.spurH[s] * wMax * Mathf.Exp(-d * d);
                        if (bump > 0f) wo += bump; else wi -= bump;
                    }
                }
                float r = Noise(g * 17f, sd + 9) * 0.7f + Noise(g * 43f, sd + 11) * 0.3f;
                float va = alpha * Smooth((r - dissolve + 0.12f) / 0.12f);
                Vector2 n = arc.Normal(a);
                Vector2 basePt = arc.Pt(a, off);
                Vector2 pi = basePt - n * (inner * wi), po = basePt + n * (outer * wo);
                Color col = new Color(1f, 1f, 1f, va);
                b.v.Add(new Vector3(pi.x, y, pi.y)); b.u.Add(new Vector2(u, 0f)); b.c.Add(col);
                b.v.Add(new Vector3(po.x, y, po.y)); b.u.Add(new Vector2(u, 1f)); b.c.Add(col);
                if (i == 0) continue;
                // a few breaks (not near the head)
                if (ragged && u < 0.8f && Noise(arc.G(Mathf.Lerp(a0, a1, u - 0.5f / N)) * 7f, sd + 3) > 0.83f) continue;
                int k = k0 + (i - 1) * 2;
                if (up) { b.i.Add(k); b.i.Add(k + 2); b.i.Add(k + 1); b.i.Add(k + 1); b.i.Add(k + 2); b.i.Add(k + 3); }
                else { b.i.Add(k); b.i.Add(k + 1); b.i.Add(k + 2); b.i.Add(k + 1); b.i.Add(k + 3); b.i.Add(k + 2); }
            }
        }

        /// <summary>A thick crescent mesh along the arc from angle a0 (tail) to a1 (head), drawn with Acheron/Crescent: sharp at
        /// both ends, fullest two thirds of the way to the head; its outer side burns white, its inner side is black ink.
        /// split = how much of the width lies inside the arc line; dissolve 0 -> 1 cools it to ink and eats it away.
        /// The arc's ellipse is the crescent seen tilted in space, so the band thins where it turns away.</summary>
        private static void Crescent(Arc arc, float a0, float a1, float wMax, float off, float split, Color body, float alpha, float dissolve, float seedV, float y, float rag = 0f, Batch into = null)
        {
            if (into == null && cresMat == null) return;
            if (into != null && (into == distB ? distMat == null : slayMat == null)) return;
            if ( Mathf.Abs(a1 - a0) < 0.3f || alpha <= 0.003f || dissolve >= 1.05f) return;
            int N = rag > 0f ? 120 : 60;
            Batch b = into ?? cresB;
            int k0 = b.v.Count;
            Vector2 prm = new Vector2(dissolve, seedV);
            Color col = new Color(body.r, body.g, body.b, alpha);
            for (int i = 0; i <= N; i++)
            {
                float u = (float)i / N;
                float a = Mathf.Lerp(a0, a1, u);
                float w = wMax * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(u, 1.5f)), rag > 0f ? 1.15f : 0.7f) + 0.004f;
                float wi = w * split, wo = w * (1f - split), o2 = off;
                if (rag > 0f)
                {
                    // irregular: the path wanders a little off the ellipse, the width swells and pinches, the outer edge stays
                    // keen (a slight waver), the inner edge breaks into sharp teeth raking back toward the tail;
                    // fixed along the swing so the shape does not crawl as it grows
                    int sd = arc.seed;
                    float g = arc.G(a);
                    o2 += wMax * rag * (0.3f * (Noise(g * 2.3f, sd + 21) - 0.5f) + 0.12f * (Noise(g * 7f, sd + 23) - 0.5f));
                    // the width swells and pinches slowly; no teeth across - the grain and the split tail come from the shader
                    float swell = 0.85f + 0.3f * Noise(g * 3.3f, sd + 25);
                    wo *= swell * (0.96f + 0.08f * Noise(g * 11f, sd + 27));
                    wi *= swell * (0.8f + 0.4f * Noise(g * 5.3f, sd + 29));
                    w = wi + wo;
                }
                Vector2 nrm = arc.Normal(a), p = arc.Pt(a, o2);
                Vector2 pi = p - nrm * wi, po = p + nrm * wo;
                b.v.Add(new Vector3(pi.x, y, pi.y)); b.u.Add(new Vector2(u, 0f)); b.c.Add(col); b.u2.Add(prm);
                b.v.Add(new Vector3(po.x, y, po.y)); b.u.Add(new Vector2(u, 1f)); b.c.Add(col); b.u2.Add(prm);
                if (i == 0) continue;
                int k = k0 + (i - 1) * 2;
                b.i.Add(k); b.i.Add(k + 2); b.i.Add(k + 1); b.i.Add(k + 1); b.i.Add(k + 2); b.i.Add(k + 3);
            }
        }

        /// <summary>One flipbook particle: a quad of the given size turned by rot, showing frame (0..63, blended) of the sheet.</summary>
        private static void Book(Batch b, Vector2 c, float size, float rot, float frame, float mode, Color col, float y)
        {
            Vector2 ax = new Vector2(Mathf.Cos(rot), Mathf.Sin(rot)) * (size * 0.5f), ay = new Vector2(-ax.y, ax.x);
            int k = b.v.Count;
            Vector2 p0 = c - ax - ay, p1 = c + ax - ay, p2 = c + ax + ay, p3 = c - ax + ay;
            b.v.Add(new Vector3(p0.x, y, p0.y)); b.v.Add(new Vector3(p1.x, y, p1.y)); b.v.Add(new Vector3(p2.x, y, p2.y)); b.v.Add(new Vector3(p3.x, y, p3.y));
            b.u.Add(new Vector2(0f, 0f)); b.u.Add(new Vector2(1f, 0f)); b.u.Add(new Vector2(1f, 1f)); b.u.Add(new Vector2(0f, 1f));
            Vector2 prm = new Vector2(frame, mode);
            for (int j = 0; j < 4; j++) { b.c.Add(col); b.u2.Add(prm); }
            b.i.Add(k); b.i.Add(k + 2); b.i.Add(k + 1); b.i.Add(k); b.i.Add(k + 3); b.i.Add(k + 2);
        }

        private static void Quad(Batch b, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Color col, float y, int cell)
        {
            // the atlas has 4 cells (0 line, 1 soft dot, 2 shard, 3 star); uv (0..1) inside the cell
            float ox = (cell & 1) * 0.5f, oy = (cell >> 1) * 0.5f;
            int k = b.v.Count;
            b.v.Add(new Vector3(p0.x, y, p0.y)); b.v.Add(new Vector3(p1.x, y, p1.y)); b.v.Add(new Vector3(p2.x, y, p2.y)); b.v.Add(new Vector3(p3.x, y, p3.y));
            b.u.Add(new Vector2(ox, oy)); b.u.Add(new Vector2(ox + 0.5f, oy)); b.u.Add(new Vector2(ox + 0.5f, oy + 0.5f)); b.u.Add(new Vector2(ox, oy + 0.5f));
            b.c.Add(col); b.c.Add(col); b.c.Add(col); b.c.Add(col);
            b.i.Add(k); b.i.Add(k + 2); b.i.Add(k + 1); b.i.Add(k); b.i.Add(k + 3); b.i.Add(k + 2);
        }

        /// <summary>A strip from a to b (u runs along it). joined: no tapering at the ends (for pieces of an arc).</summary>
        private static void Strip(Batch b, Vector2 a, Vector2 e, float width, Color col, float y, int cell = 0, bool joined = false)
        {
            Vector2 dd = e - a; if (dd.sqrMagnitude < 1e-6f) return;
            Vector2 nn = new Vector2(-dd.y, dd.x).normalized * width * 0.5f;
            if (vfxOn && (b == glow || b == dark))
            {
                if (joined) { VfxLine(b == glow ? lineAdd : lineInk, a, e, nn, dd.normalized, col, y); return; }
                // loose strokes: sparks (light) or a smear of ink
                Spr(b == glow ? sprAdd : sprInk, (a + e) * 0.5f, dd * 0.5f, nn, col, y, b == glow ? 2f : 3f, Seed(width));
                return;
            }
            if (joined)
            {
                // the soft dot's middle column (atlas cell 1: u 0.5..1, v 0..0.5): edge -> centre -> edge across, constant along
                int k = b.v.Count;
                b.v.Add(new Vector3(a.x - nn.x, y, a.y - nn.y)); b.v.Add(new Vector3(e.x - nn.x, y, e.y - nn.y)); b.v.Add(new Vector3(e.x + nn.x, y, e.y + nn.y)); b.v.Add(new Vector3(a.x + nn.x, y, a.y + nn.y));
                b.u.Add(new Vector2(0.75f, 0.02f)); b.u.Add(new Vector2(0.75f, 0.02f)); b.u.Add(new Vector2(0.75f, 0.48f)); b.u.Add(new Vector2(0.75f, 0.48f));
                b.c.Add(col); b.c.Add(col); b.c.Add(col); b.c.Add(col);
                b.i.Add(k); b.i.Add(k + 2); b.i.Add(k + 1); b.i.Add(k); b.i.Add(k + 3); b.i.Add(k + 2);
                return;
            }
            Quad(b, a - nn, e - nn, e + nn, a + nn, col, y, cell);
        }

        private static float Seed(float x) { float v = x * 37.13f; return (v - Mathf.Floor(v)) * 10f; }

        /// <summary>A segment of a VFX line (Acheron/VfxLine): uv.y across, uv1 = its direction on the map.</summary>
        private static void VfxLine(Batch b, Vector2 a, Vector2 e, Vector2 nn, Vector2 dir, Color col, float y)
        {
            int k = b.v.Count;
            b.v.Add(new Vector3(a.x - nn.x, y, a.y - nn.y)); b.v.Add(new Vector3(e.x - nn.x, y, e.y - nn.y)); b.v.Add(new Vector3(e.x + nn.x, y, e.y + nn.y)); b.v.Add(new Vector3(a.x + nn.x, y, a.y + nn.y));
            b.u.Add(new Vector2(0f, 0f)); b.u.Add(new Vector2(1f, 0f)); b.u.Add(new Vector2(1f, 1f)); b.u.Add(new Vector2(0f, 1f));
            for (int j = 0; j < 4; j++) { b.c.Add(col); b.u2.Add(dir); }
            b.i.Add(k); b.i.Add(k + 2); b.i.Add(k + 1); b.i.Add(k); b.i.Add(k + 3); b.i.Add(k + 2);
        }

        /// <summary>A VFX particle (Acheron/VfxSprite) centred at c with half axes ax (uv.x) and ay (uv.y).</summary>
        private static void Spr(Batch b, Vector2 c, Vector2 ax, Vector2 ay, Color col, float y, float shape, float seed)
        {
            int k = b.v.Count;
            Vector2 p0 = c - ax - ay, p1 = c + ax - ay, p2 = c + ax + ay, p3 = c - ax + ay;
            b.v.Add(new Vector3(p0.x, y, p0.y)); b.v.Add(new Vector3(p1.x, y, p1.y)); b.v.Add(new Vector3(p2.x, y, p2.y)); b.v.Add(new Vector3(p3.x, y, p3.y));
            b.u.Add(new Vector2(0f, 0f)); b.u.Add(new Vector2(1f, 0f)); b.u.Add(new Vector2(1f, 1f)); b.u.Add(new Vector2(0f, 1f));
            Vector2 prm = new Vector2(shape, seed);
            for (int j = 0; j < 4; j++) { b.c.Add(col); b.u2.Add(prm); }
            b.i.Add(k); b.i.Add(k + 2); b.i.Add(k + 1); b.i.Add(k); b.i.Add(k + 3); b.i.Add(k + 2);
        }

        private static void Dot(Batch b, Vector2 at, float size, Color col, float y, int cell)
        {
            float h = size * 0.5f;
            if (vfxOn && (b == glow || b == dark))
            {
                float shape = b == dark ? 3f : cell == 3 ? 1f : cell == 2 ? 2f : 0f;
                Spr(b == glow ? sprAdd : sprInk, at, new Vector2(h, 0f), new Vector2(0f, h), col, y, shape, Seed(size));
                return;
            }
            Quad(b, at + new Vector2(-h, -h), at + new Vector2(h, -h), at + new Vector2(h, h), at + new Vector2(-h, h), col, y, cell);
        }

        /// <summary>Her katana texture with its grip at 'grip', pointing along 'ang' (the texture's blade runs at 45 degrees).</summary>
        private static void Sword(Vector2 grip, float ang, Color col, float y, float size = SwordSize, float thin = 1f, bool edgeUp = false)
        {
            float rot = (ang - 45f) * Mathf.Deg2Rad;
            Vector2 ex = new Vector2(Mathf.Cos(rot), Mathf.Sin(rot)) * size, ey = new Vector2(-Mathf.Sin(rot), Mathf.Cos(rot)) * size;
            if (edgeUp) { Vector2 sw = ex; ex = ey; ey = sw; }       // mirrored about the blade's axis: the curve and the edge on the other side
            if (thin != 1f) { Vector2 al = (ex + ey) * 0.5f, ac = (ex - ey) * (0.5f * thin); ex = al + ac; ey = al - ac; }   // slimmer across the blade
            Vector2 o = grip - ex * 0.17f - ey * 0.17f;
            int k = blade.v.Count;
            Vector2[] q = { o, o + ex, o + ex + ey, o + ey };
            Vector2[] uv = { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            for (int i = 0; i < 4; i++) { blade.v.Add(new Vector3(q[i].x, y, q[i].y)); blade.u.Add(uv[i]); blade.c.Add(col); }
            blade.i.Add(k); blade.i.Add(k + 2); blade.i.Add(k + 1); blade.i.Add(k); blade.i.Add(k + 3); blade.i.Add(k + 2);
        }

        // ---------------------------------------------------------------- textures, made once at runtime
        private static float Hash(int n) { n = (n << 13) ^ n; return 1f - ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 1073741824f * 0.5f; }
        /// <summary>Smooth 1D value noise, 0..1.</summary>
        private static float Noise(float x, int seed)
        {
            int i = Mathf.FloorToInt(x); float f = x - i; f = f * f * (3f - 2f * f);
            return Mathf.Lerp(Hash(i + seed * 131), Hash(i + 1 + seed * 131), f);
        }
        /// <summary>Smooth 2D value noise, 0..1.</summary>
        private static float Noise2(float x, float y, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy; fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int b = seed * 1013;
            float a00 = Hash(ix + iy * 57 + b), a10 = Hash(ix + 1 + iy * 57 + b), a01 = Hash(ix + (iy + 1) * 57 + b), a11 = Hash(ix + 1 + (iy + 1) * 57 + b);
            return Mathf.Lerp(Mathf.Lerp(a00, a10, fx), Mathf.Lerp(a01, a11, fx), fy);
        }

        private static bool EnsureMats()
        {
            if (glowMat != null) return true;
            if (triedMats) return false;
            triedMats = true;
            if (AcheronShaders.SpriteShader == null) { Log.Warning("[Acheron] sprite shader missing; the technique's cut is not drawn."); return false; }
            glowMat = Sprite(MakeAtlas(), true);
            darkMat = Sprite(glowMat.mainTexture, false);
            bladeMat = Sprite(ContentFinder<Texture2D>.Get("Things/Acheron/Katana", false), false);
            Texture2D tg, td;
            MakeTrail(out tg, out td);
            trailGlowMat = Sprite(tg, true);
            trailDarkMat = Sprite(td, false);
            vigMat = Sprite(MakeVignette(), false);
            inkMat = Sprite(MakeInk(), false);
            puppetMat = Sprite(null, false);
            burstMat = Sprite(null, false);
            holeMat = Sprite(null, false);
            shardMat = Sprite(null, false);
            if (AcheronShaders.CrystalShader != null) crystalMat = new Material(AcheronShaders.CrystalShader);
            if (AcheronShaders.RingsShader != null) ringMat = new Material(AcheronShaders.RingsShader);
            lineAddMat = Vfx(AcheronShaders.VfxLineShader, false); lineInkMat = Vfx(AcheronShaders.VfxLineShader, true);
            sprAddMat = Vfx(AcheronShaders.VfxSpriteShader, false); sprInkMat = Vfx(AcheronShaders.VfxSpriteShader, true);
            if (AcheronShaders.VfxBurstShader != null) burstFxMat = new Material(AcheronShaders.VfxBurstShader);
            if (AcheronShaders.VfxSlashShader != null) slashMat = new Material(AcheronShaders.VfxSlashShader);
            if (AcheronShaders.VfxRockShader != null) rockMat = new Material(AcheronShaders.VfxRockShader);
            if (AcheronShaders.BlackHoleRTShader != null) bhMat = new Material(AcheronShaders.BlackHoleRTShader);
            if (AcheronShaders.CrescentShader != null) cresMat = new Material(AcheronShaders.CrescentShader);
            if (AcheronShaders.SlashLayerShader != null) slayMat = new Material(AcheronShaders.SlashLayerShader);
            if (AcheronShaders.SlashDistortShader != null) distMat = new Material(AcheronShaders.SlashDistortShader);
            if (AcheronShaders.FlipbookShader != null)
            {
                Texture2D sheet = ContentFinder<Texture2D>.Get("Things/Acheron/Fx/SmokeSheet", false);
                if (sheet != null) { bookMat = new Material(AcheronShaders.FlipbookShader); bookMat.mainTexture = sheet; }
            }
            return true;
        }

        private static Texture2D MakeAtlas()
        {
            const int N = 128;
            Texture2D atlas = new Texture2D(N * 2, N * 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            Color[] px = new Color[N * N * 4];
            for (int cy = 0; cy < 2; cy++)
                for (int cx = 0; cx < 2; cx++)
                    for (int y = 0; y < N; y++)
                        for (int x = 0; x < N; x++)
                        {
                            float u = (x + 0.5f) / N, v = (y + 0.5f) / N, sx = u * 2f - 1f, sy = v * 2f - 1f, a;
                            int cell = cy * 2 + cx;
                            if (cell == 0) a = Mathf.Exp(-sy * sy * 9f) * Mathf.Pow(Mathf.Sin(Mathf.PI * u), 0.6f);                       // line, tapered ends
                            else if (cell == 1) a = Mathf.Clamp01(Mathf.Exp(-(sx * sx + sy * sy) * 4.5f) * 1.08f - 0.02f);           // soft dot
                            else if (cell == 2) { float s = Mathf.Abs(sx) + Mathf.Abs(sy); a = Mathf.Clamp01((1f - s) * 6f) * (0.55f + 0.45f * (1f - s)); }   // shard
                            else
                            {
                                float ax = Mathf.Abs(sx), ay = Mathf.Abs(sy);
                                a = Mathf.Exp(-ay * 26f) * (1f - ax) * (1f - ax) + Mathf.Exp(-ax * 26f) * (1f - ay) * (1f - ay) + Mathf.Exp(-(sx * sx + sy * sy) * 28f) * 0.8f;
                                a = Mathf.Clamp01(a);                                                                                  // 4-point star
                            }
                            float edge = Mathf.Clamp01(Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) * 20f);
                            px[(cy * N + y) * N * 2 + cx * N + x] = new Color(1f, 1f, 1f, a * edge);
                        }
            atlas.SetPixels(px); atlas.Apply(true, true);
            return atlas;
        }

        /// <summary>The blade trail (u: tail 0 -> head 1, v: inner 0 -> outer 1). glow (added): deep crimson inside, crimson,
        /// a soft red glow and a bright red highlight near the outer edge; broken fibres of different lengths, irregular
        /// holes inside, the tail fraying. dark (blended): the wine body under the inner half, holed the same way.</summary>
        private static void MakeTrail(out Texture2D glowTex, out Texture2D darkTex)
        {
            const int W = 256, H = 96;
            glowTex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            darkTex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            Color[] g = new Color[W * H], d = new Color[W * H];
            Color deep = new Color(0.5f, 0.02f, 0.08f), crimson = new Color(0.92f, 0.06f, 0.13f), red = new Color(1f, 0.2f, 0.22f), hot = new Color(1f, 0.7f, 0.64f);
            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H;
                // fibres: thin strokes across v, each starting and stopping at its own place along the trail
                int sid = (int)(v * 40f);
                float su = Hash(sid * 3 + 1) * 0.55f, eu = 0.7f + Hash(sid * 3 + 2) * 0.32f, sb = 0.5f + 0.5f * Hash(sid * 3 + 3);
                float streak = 0.62f + 0.38f * Noise(v * 34f, 1) * (0.7f + 0.3f * Noise(v * 90f, 2));
                float fray = Noise(v * 26f, 3);
                Color col = v < 0.45f ? Color.Lerp(deep, crimson, Smooth(v / 0.45f))
                          : v < 0.78f ? Color.Lerp(crimson, red, Smooth((v - 0.45f) / 0.33f))
                          : Color.Lerp(red, hot, Smooth((v - 0.85f) / 0.035f));
                float hl = Mathf.Exp(-Mathf.Pow((v - 0.885f) / 0.028f, 2f));
                float soft = Mathf.Exp(-Mathf.Pow((v - 0.84f) / 0.14f, 2f)) * 0.32f + Mathf.Exp(-Mathf.Pow((v - 0.3f) / 0.1f, 2f)) * 0.1f;
                float body = Smooth(v / 0.4f) * (1f - Smooth((v - 0.93f) / 0.07f));
                float gap = 1f - 0.55f * Mathf.Exp(-Mathf.Pow((v - 0.825f) / 0.022f, 2f));          // a darker line just inside the highlight sets it apart
                float glowA = ((0.38f + 0.5f * Smooth((v - 0.3f) / 0.55f)) * streak + soft) * gap + 1.1f * hl;
                float darkA = 0.9f * Smooth(v / 0.22f) * (1f - Smooth((v - 0.5f) / 0.35f)) * (0.75f + 0.25f * streak);
                float inside = Smooth((v - 0.08f) / 0.1f) * (1f - Smooth((v - 0.62f) / 0.12f));      // holes only in the body, not the bright edge
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W;
                    float fibre = 0.45f + 0.55f * sb * Smooth((u - su) / 0.07f) * (1f - Smooth((u - eu) / 0.05f));
                    float hole = Smooth((Noise2(u * 10f, v * 6f, 7) * 0.75f + Noise2(u * 23f, v * 13f, 8) * 0.25f - 0.6f) / 0.08f) * inside;
                    float tailK = Smooth((u - fray * 0.42f) / 0.22f);
                    float along = 0.85f + 0.15f * Noise(u * 7f + v * 13f, 4);
                    float headK = 1f - Smooth((u - 0.965f) / 0.035f);
                    float keep = 1f - 0.92f * hole;
                    g[y * W + x] = new Color(col.r, col.g, col.b, Mathf.Clamp01(glowA * body * fibre * tailK * along * headK * keep));
                    d[y * W + x] = new Color(0.1f, 0f, 0.03f, Mathf.Clamp01(darkA * Smooth((u - fray * 0.3f) / 0.3f) * headK * keep * (0.7f + 0.3f * fibre)));
                }
            }
            glowTex.SetPixels(g); glowTex.Apply(true, true);
            darkTex.SetPixels(d); darkTex.Apply(true, true);
        }

        /// <summary>The vignette over the screen (the picture is 1.6 screens wide): clear in the middle, darker toward the edges and corners.</summary>
        private static Texture2D MakeVignette()
        {
            const int N = 128;
            Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color[] px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float sx = ((x + 0.5f) / N * 2f - 1f) * 1.6f, sy = ((y + 0.5f) / N * 2f - 1f) * 1.6f;     // 1 = the screen's edge
                    float r = Mathf.Sqrt(sx * sx * 0.8f + sy * sy);
                    float a = 0.1f + 0.62f * Smooth((r - 0.45f) / 0.7f);
                    px[y * N + x] = new Color(0.02f, 0f, 0.01f, a);
                }
            tex.SetPixels(px); tex.Apply(false, true);
            return tex;
        }

        /// <summary>The ink after-image (u: tail 0 -> head 1, v across): black, a brush stroke of uneven bristles, dry and broken at the tail.</summary>
        private static Texture2D MakeInk()
        {
            const int W = 256, H = 64;
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            Color[] px = new Color[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H;
                int sid = (int)(v * 30f);
                float su = Hash(sid * 5 + 11) * 0.6f, eu = 0.75f + Hash(sid * 5 + 12) * 0.25f, sb = 0.4f + 0.6f * Hash(sid * 5 + 13);
                float across = Smooth(v / 0.18f) * (1f - Smooth((v - 0.8f) / 0.2f));
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W;
                    float bristle = 0.3f + 0.7f * sb * Smooth((u - su) / 0.08f) * (1f - Smooth((u - eu) / 0.06f));
                    float dry = Smooth((Noise2(u * 14f, v * 9f, 21) - 0.25f) / 0.3f);
                    px[y * W + x] = new Color(0.015f, 0f, 0.008f, Mathf.Clamp01(0.95f * across * bristle * (0.5f + 0.5f * dry)));
                }
            }
            tex.SetPixels(px); tex.Apply(true, true);
            return tex;
        }

        private static Material Vfx(Shader sh, bool ink)
        {
            if (sh == null) return null;
#if WAYLITH
            if (ink && sh == AcheronShaders.VfxLineShader && AcheronShaders.VfxLineInkShader != null) sh = AcheronShaders.VfxLineInkShader;
            else if (ink && sh == AcheronShaders.VfxSpriteShader && AcheronShaders.VfxSpriteInkShader != null) sh = AcheronShaders.VfxSpriteInkShader;
#endif
            Material m = new Material(sh);
            m.SetFloat("_Mode", ink ? 1f : 0f);
            m.SetFloat("_SrcBlend", ink ? 5f : 1f);     // BlendMode SrcAlpha / One
            m.SetFloat("_DstBlend", ink ? 10f : 1f);    // BlendMode OneMinusSrcAlpha / One
            return m;
        }

        private static Material Sprite(Texture tex, bool additive)
        {
            Shader sh = AcheronShaders.SpriteShader;
#if WAYLITH
            if (additive && AcheronShaders.SpriteAddShader != null) sh = AcheronShaders.SpriteAddShader;
#endif
            Material m = new Material(sh);
            if (tex != null) m.mainTexture = tex;
            m.SetFloat("_Sat", 1f);
            m.SetFloat("_SrcBlend", 5f);                       // BlendMode SrcAlpha
            m.SetFloat("_DstBlend", additive ? 1f : 10f);      // BlendMode One / OneMinusSrcAlpha
            return m;
        }

        private static void Emit(Batch b, ref Mesh m, Material mat)
        {
            if (b.v.Count == 0 || mat == null) return;
            if (m == null) { m = new Mesh(); m.MarkDynamic(); }
            m.Clear();
            m.indexFormat = b.v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            m.SetVertices(b.v); m.SetUVs(0, b.u); if (b.u2.Count == b.v.Count) m.SetUVs(1, b.u2); m.SetColors(b.c); m.SetTriangles(b.i, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
#if WAYLITH
            // RimWorld 1.7 has no command buffers: queue the batch with the map, in call order, over everything else
            Graphics.DrawMesh(m, Matrix4x4.identity, mat, 0, null, 0, null, UnityEngine.Rendering.ShadowCastingMode.Off, false, 4600 + Mathf.Min(emitOrder++, 199));
#else
            cmd.DrawMesh(m, Matrix4x4.identity, mat, 0, 0);
#endif
        }
        private static int emitOrder;

        // drawn by a command buffer after the camera's image effects (the grayscale), like the ultimate's stance
        private static UnityEngine.Rendering.CommandBuffer cmd;
        private static Camera cmdCam;
        private static void BeginCommands()
        {
            emitOrder = 0;
#if WAYLITH
            return;
#endif
            Camera cam = Find.Camera;
            if (cmd == null) { cmd = new UnityEngine.Rendering.CommandBuffer(); cmd.name = "AcheronSlash"; }
            if (cmdCam != cam)
            {
                if (cmdCam != null) cmdCam.RemoveCommandBuffer(UnityEngine.Rendering.CameraEvent.AfterImageEffects, cmd);
                cmdCam = cam;
                if (cam != null) cam.AddCommandBuffer(UnityEngine.Rendering.CameraEvent.AfterImageEffects, cmd);
            }
            cmd.Clear();
        }

        /// <summary>When panes of broken space are drawn this frame: a copy of the picture so far (the map, before any of
        /// this), which the panes show displaced - the world itself looks cut and slid apart.</summary>
        private static void GrabScreen()
        {
            if (crystalMat != null) crystalMat.SetFloat("_Now", Time.realtimeSinceStartup % 1000f);
            if (ringMat != null) ringMat.SetFloat("_Now", Time.realtimeSinceStartup % 1000f);
            float now = Time.realtimeSinceStartup % 1000f;
            if (lineAddMat != null) { lineAddMat.SetFloat("_Now", now); lineInkMat.SetFloat("_Now", now); }
            if (sprAddMat != null) { sprAddMat.SetFloat("_Now", now); sprInkMat.SetFloat("_Now", now); }
            if (slashMat != null) slashMat.SetFloat("_Now", now);
            if (cresMat != null) cresMat.SetFloat("_Now", now);
            if (slayMat != null) slayMat.SetFloat("_Now", now);
            if (distMat != null) distMat.SetFloat("_Now", now);
            if (bhMat != null) bhMat.SetFloat("_Now", now);
            if ((shardB.v.Count == 0 && crystalB.v.Count == 0) || shardMat == null) return;
            int w = Mathf.Max(64, Screen.width / 2), h = Mathf.Max(64, Screen.height / 2);
            if (grabRT == null || grabRT.width != w || grabRT.height != h)
            {
                if (grabRT != null) grabRT.Release();
                grabRT = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
                grabRT.wrapMode = TextureWrapMode.Clamp;
            }
            shardMat.mainTexture = grabRT;
            if (crystalMat != null) crystalMat.mainTexture = grabRT;
#if !WAYLITH
            cmd.Blit(UnityEngine.Rendering.BuiltinRenderTextureType.CurrentActive, grabRT);
            cmd.SetRenderTarget(UnityEngine.Rendering.BuiltinRenderTextureType.CameraTarget);
#endif
        }

        private static void StopCommands()
        {
            if (cmd != null) cmd.Clear();
        }
    }
}
