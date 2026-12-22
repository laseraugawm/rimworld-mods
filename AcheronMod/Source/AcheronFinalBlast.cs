// Acheron's Blade and Coat - the final explosion, played in the world right after the dome burst's X ring.
// Follows the reference: radial white flash -> a white-hot fireball swells over the map with a crimson burning
// rim, dark shock rings and a storm of embers -> red lightning tears outward from the rim -> the fireball fills
// the view with smoke racing across it -> a dark blast wind sweeps over everything -> blackout -> white-out
// laced with grey wind -> the map fades back in.
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    [StaticConstructorOnStartup]
    public class AcheronFinalBlast
    {
        public const float Duration = 5.9f;
        private const float BoltsFrom = 0.7f, BoltsTo = 2.4f, WindAt = 2.55f, BlackAt = 3.55f, WhiteAt = 3.8f,
            WhiteHold = 4.9f;

        private readonly Map map;
        private readonly MapComponent_AcheronFX fx;
        private readonly Vector3 pos;
        private readonly float rMax;
        private float t;
        private int fired;
        private float nextBolt, emberAcc, smokeAcc, lastPunch = -10f, punchSign = 1f;
        private int filterFired;

        // camera cut-outs while the fireball swells: at a steady beat the picture drops to black for a few frames
        // and comes back with a soft surge of light and a small camera jolt
        // (they start once the filter sequence has finished, so they never break its rhythm)
        private const int Cuts = 3;
        private const float CutFirst = 1.8f, CutEvery = 0.3f, CutLen = 0.05f;

        // the rapid-cut sequence right after the detonation, cut for cut after the shooting-star reference (60 fps
        // frame counts), recoloured red / black / pale. Each cut is its own "shot": look, framing, melt, pixels.
        // mode: 0 red duotone, 1 posterise, 2 glitch, 3 relief, 4 highlights on black, 5 radial zoom, 6 b/w halftone
        private class Cut
        {
            public int frame, mode; public bool line; public float wash, zoom, rot, ox, oy, melt, pix, lift, thr;
            public Cut(int frame, int mode, bool line, float wash, float zoom, float rot, float ox, float oy, float melt, float pix, float lift, float thr)
            { this.frame = frame; this.mode = mode; this.line = line; this.wash = wash; this.zoom = zoom; this.rot = rot; this.ox = ox; this.oy = oy; this.melt = melt; this.pix = pix; this.lift = lift; this.thr = thr; }
        }
        private static readonly Cut[] FilterCuts =
        {
            //       frame mode line  wash  zoom   rot    ox     oy     melt  pix  lift    thr
            new Cut(  0, 2, false, 1.0f, 1.1f,  0.0f,  0f,    0f,    0f,   0f,  0.25f,  0.78f),  // white glitch smear
            new Cut(  3, 0, false, 0f,   1.6f,  0.25f, 0.05f, 0.02f, 0f,   10f, -0.08f, 0.78f),  // dark duotone, chunky pixels
            new Cut(  8, 1, true,  0f,   1.3f, -0.35f,-0.06f, 0f,    0f,   8f,  0f,     0.78f),  // posterise + zigzag light
            new Cut( 13, 0, false, 0f,   2.0f,  0.5f,  0.1f, -0.05f, 0f,   0f,  0.05f,  0.78f),  // tight duotone, dots
            new Cut( 19, 2, false, 0.6f, 1.2f, -0.15f, 0f,    0f,    0f,   0f,  0f,     0.78f),  // glitch, black / pale
            new Cut( 24, 0, false, 0f,   1.5f, -0.6f,  0f,    0.06f, 0.4f, 0f,  0.08f,  0.78f),  // light duotone, melting
            new Cut( 31, 3, false, 0f,   1.8f,  0.9f,  0.04f, 0f,    0f,   0f,  0f,     0.78f),  // b/w relief
            new Cut( 34, 1, true,  0f,   1.4f,  0.3f,  0f,   -0.04f, 0.3f, 0f,  0f,     0.78f),  // posterise + light line
            new Cut( 42, 4, false, 0f,   1.7f, -0.4f,  0f,    0f,    0f,   0f,  0f,     0.55f),  // black, highlights only
            new Cut( 47, 2, false, 0.3f, 1.3f,  0.15f, 0f,    0f,    0f,   6f,  0f,     0.78f),  // glitch, black / red
            new Cut( 52, 0, false, 0f,   1.25f, 0.0f,  0f,    0f,    0.6f, 0f, -0.05f,  0.78f),  // muted duotone, liquid melt
            new Cut( 63, 2, false, 0.8f, 1.1f,  0.0f,  0f,    0f,    0f,   0f,  0f,     0.78f),  // glitch, washed rows
            new Cut( 70, 5, false, 0f,   1.2f,  0.0f,  0f,    0f,    0f,   0f,  0f,     0.78f),  // radial zoom
            new Cut( 80, 4, false, 0f,   1.0f,  0.0f,  0f,    0f,    0f,   0f,  0f,     0.82f),  // black, sparks
            new Cut( 85, 2, false, 0.8f, 1.15f,-0.1f,  0f,    0f,    0f,   0f,  0f,     0.78f),  // glitch
            new Cut( 90, 3, false, 0f,   1.4f,  0.0f,  0f,    0f,    0f,   0f,  0f,     0.78f),  // grey relief
            new Cut( 95, 5, false, 0f,   1.5f,  0.0f,  0f,    0f,    0f,   0f,  0.05f,  0.78f),  // radial zoom + light line
            new Cut(100, 0, false, 0f,   1.1f,  0.0f,  0f,    0f,    0.3f, 0f,  0f,     0.78f),  // last duotone, eases out
        };
        private const int FilterEndFrame = 104;
        private const float FilterEnd = FilterEndFrame / 60f;
        // after it, the liquid-melted explosion look with burst light eases out while the fireball swells
        private const float WarpEnd = 2.5f;

        private static float CutAt(int i) { return (i < FilterCuts.Length ? FilterCuts[i].frame : FilterEndFrame) / 60f; }

        private int FilterNow(out int seg)
        {
            seg = -1;
            for (int i = 0; i < FilterCuts.Length; i++)
                if (t >= CutAt(i) && t < CutAt(i + 1)) { seg = i; return FilterCuts[i].mode; }
            return -1;
        }

        /// <summary>Smooth ease with zero slope at both ends -- the "auto bezier" used for the fades.</summary>
        public static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * x * (x * (x * 6f - 15f) + 10f); }
        public static float EaseRange(float a, float b, float x) { return Ease((x - a) / (b - a)); }

        private void Strobe(out float white, out float black)
        {
            white = 0f; black = 0f;
            for (int i = 0; i < Cuts; i++)
            {
                float e = t - (CutFirst + i * CutEvery);
                if (e < 0f) continue;
                if (e < CutLen) black = 1f;
                else white = Mathf.Max(white, 0.32f * Mathf.Exp(-(e - CutLen) / 0.07f));
            }
            if (black > 0f) white = 0f;
        }
        private readonly System.Random rng = new System.Random();

        private class P { public Vector3 p, v; public float age, life, size, stretch, drag, spin, rot, grow; public Color c; }
        private class Bolt { public List<Vector3> pts = new List<Vector3>(); public float age, life, width; public Color c; }
        private readonly List<P> glow = new List<P>();     // additive embers and sparks
        private readonly List<P> dark = new List<P>();     // debris chunks and smoke puffs
        private readonly List<Bolt> bolts = new List<Bolt>();

        private static readonly List<Vector3> verts = new List<Vector3>();
        private static readonly List<Color> cols = new List<Color>();
        private static readonly List<Vector2> uvs = new List<Vector2>();
        private static readonly List<int> tris = new List<int>();
        private static readonly MaterialPropertyBlock props = new MaterialPropertyBlock();
        private Mesh glowMesh, darkMesh;

        public bool Finished { get { return t >= Duration; } }
        public float Time_ { get { return t; } }

        private float Rf(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
        private static float S(float a, float b, float x) { return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((x - a) / (b - a))); }
        private static Vector3 Dir(float deg) { return Quaternion.AngleAxis(deg, Vector3.up) * Vector3.forward; }

        public AcheronFinalBlast(Map map, MapComponent_AcheronFX fx, Vector3 pos)
        {
            this.map = map; this.fx = fx; this.pos = pos;
            float view = Find.Camera != null ? Find.Camera.orthographicSize : 20f;
            rMax = MaxRadius(map, view);
        }

        /// <summary>half the map: the fireball's area is about half the map's (radius ~0.4 of its side)</summary>
        public static float MaxRadius(Map map, float view)
        {
            return Mathf.Clamp(Mathf.Max(map.Size.x, map.Size.z) * 0.4f, Mathf.Max(30f, view * 0.95f), 120f);
        }

        /// <summary>Seconds after the blast starts at which the fireball reaches its full size.</summary>
        public const float FullAt = WindAt + 0.6f;
        /// <summary>When the picture comes back after the white-out (the melting starts here).</summary>
        public const float ClearAt = WhiteHold;
        /// <summary>From here until then nothing of the map can be seen.</summary>
        public const float CoverFrom = BlackAt + 0.05f;
        /// <summary>The fireball's final radius in cells (what is drawn at its biggest).</summary>
        public float FinalRadius { get { return Radius(FullAt); } }
        public static float FinalRadiusFor(Map map, float view)
        {
            float r = MaxRadius(map, view);
            return r * (0.2f + 0.48f * (1f - Mathf.Exp(-FullAt / 1.4f)) + 0.32f * S(0.9f, WindAt + 0.4f, FullAt));
        }

        /// <summary>Fireball radius over time: bursts out, then keeps swelling.</summary>
        private float Radius(float x)
        {
            return rMax * (0.2f + 0.48f * (1f - Mathf.Exp(-x / 1.4f)) + 0.32f * S(0.9f, WindAt + 0.4f, x));   // starts already filling the ring   // swells slowly
        }

        // ------------------------------------------------------------------ events
        private bool Once(int bit, float at)
        {
            if (t < at || (fired & (1 << bit)) != 0) return false;
            fired |= 1 << bit;
            return true;
        }

        private void Sound(SoundDef d) { if (d != null) AcheronUtility.UltSound(d, pos.ToIntVec3(), map); }
        private void Shake(float m) { if (Find.CurrentMap == map) Find.CameraDriver.shaker.DoShake(m); }

        private void Events()
        {
            if (Once(0, 0f))
            {
                Sound(AcheronDefOf.Acheron_UltExplode);
                Sound(AcheronDefOf.Acheron_UltBurst);
                Shake(6f);
                fx.Darken(Mathf.RoundToInt(WhiteAt * 60f), new Color(0.02f, 0.005f, 0.01f, 0.72f));
                fx.AddShock(pos, rMax * 3.2f, 0.08f, 1.4f);
                // the instant of detonation: white-red lightning tears straight out of the core in every direction
                for (int i = 0; i < 12; i++)
                {
                    Vector3 d = Dir(i * 30f + Rf(-12f, 12f));
                    AddBolt(pos, pos + d * rMax * Rf(0.45f, 0.9f), rMax * Rf(0.025f, 0.045f), Rf(0.28f, 0.45f), 3);
                }
            }
            if (Once(7, 0.18f))
            {
                for (int i = 0; i < 8; i++)                    // a second, smaller crack of lightning as it swells
                {
                    Vector3 d = Dir(i * 45f + 20f + Rf(-15f, 15f));
                    Vector3 a = pos + d * Radius(0.18f) * 0.9f;
                    AddBolt(a, a + d * rMax * Rf(0.3f, 0.6f), rMax * Rf(0.02f, 0.035f), Rf(0.2f, 0.32f), 2);
                }
            }
            // each cut of the filter burst lands with a hard little jolt: shake plus a zoom kick in or out
            for (int i = 0; i < FilterCuts.Length; i++)
            {
                if (t < CutAt(i) || (filterFired & (1 << i)) != 0) continue;
                filterFired |= 1 << i;
                if (i == 0 || AcheronShaders.Filter == null) continue;
                Shake(Rf(1.2f, 2.8f));
                lastPunch = t;
                punchSign = rng.NextDouble() < 0.5 ? 1.6f : -1.2f;
            }
            // each cut-out: as the picture comes back the camera jolts and lightning cracks off the rim
            for (int i = 0; i < Cuts; i++)
            {
                if (!Once(8 + i, CutFirst + i * CutEvery + CutLen)) continue;
                Shake(2f);
                lastPunch = t; punchSign = 1f;
                Spray(70, rMax * 0.6f, rMax * 1.6f, 0.3f, 0.7f, 0.5f);
                float r = Radius(t);
                for (int k = 0; k < 3; k++)
                {
                    Vector3 d = Dir(Rf(0f, 360f));
                    Vector3 a = pos + d * r * 0.95f;
                    AddBolt(a, a + (Quaternion.AngleAxis(Rf(-20f, 20f), Vector3.up) * d) * rMax * Rf(0.25f, 0.5f), rMax * Rf(0.02f, 0.035f), Rf(0.12f, 0.2f), 2);
                }
            }
            if (Once(1, 0.3f)) { fx.AddShock(pos, rMax * 4.4f, 0.06f, 1.6f); Shake(4f); }
            if (Once(2, 0.75f)) { Sound(AcheronDefOf.Acheron_UltBurst); fx.AddShock(pos, rMax * 5.5f, 0.05f, 1.8f); Shake(4.5f); }
            if (Once(3, 1.3f)) { Sound(AcheronDefOf.Acheron_UltShatter); Shake(3.5f); }
            if (Once(4, WindAt)) { Sound(AcheronDefOf.Acheron_UltCondense); Shake(5f); }
            if (Once(5, WhiteAt)) { Sound(AcheronDefOf.Acheron_UltExplode); Shake(3f); }
            if (Once(6, WhiteHold)) fx.AddShock(pos, rMax * 3f, 0.05f, 1.2f);
        }

        // ------------------------------------------------------------------ particles
        private void Spray(int n, float vMin, float vMax, float lMin, float lMax, float whiteChance)
        {
            for (int i = 0; i < n; i++)
            {
                P s = new P();
                Vector3 d = Dir(Rf(0f, 360f));
                s.p = pos + d * Rf(0f, Radius(t) * 0.5f);
                s.v = d * Rf(vMin, vMax);
                s.life = Rf(lMin, lMax);
                s.size = Rf(0.12f, 0.45f) * (rng.NextDouble() < 0.1 ? 2.2f : 1f) * rMax / 16f;
                s.stretch = Rf(0.03f, 0.07f);
                s.drag = Rf(1.2f, 3f);
                s.c = rng.NextDouble() < whiteChance ? new Color(1f, 0.9f, 0.88f, 1f) : new Color(1f, Rf(0.05f, 0.3f), Rf(0.08f, 0.22f), 1f);
                glow.Add(s);
            }
        }

        private void Debris(int n, float vMin, float vMax)
        {
            for (int i = 0; i < n; i++)
            {
                P s = new P();
                Vector3 d = Dir(Rf(0f, 360f));
                s.p = pos + d * Rf(0f, 2f);
                s.v = d * Rf(vMin, vMax);
                s.life = Rf(0.8f, 2.2f);
                s.size = Rf(0.15f, 0.6f) * rMax / 16f;
                s.stretch = 0.004f;
                s.drag = Rf(0.8f, 1.8f);
                s.spin = Rf(-12f, 12f);
                s.c = new Color(0.03f, 0.02f, 0.025f, 0.95f);
                dark.Add(s);
            }
        }

        private void Emit(float dt, float R)
        {
            if (t < WindAt + 0.3f)
            {
                emberAcc += (t < 2.2f ? 1100f : 400f) * dt;
                while (emberAcc >= 1f)
                {
                    emberAcc -= 1f;
                    P s = new P();
                    Vector3 d = Dir(Rf(0f, 360f));
                    s.p = pos + d * R * Rf(0.85f, 1.05f);
                    s.v = (d * Rf(4f, 22f) + Vector3.Cross(Vector3.up, d) * Rf(-4f, 4f)) * rMax / 18f;
                    s.life = Rf(0.35f, 1.1f);
                    s.size = Rf(0.08f, 0.32f) * rMax / 14f;
                    s.stretch = 0.05f;
                    s.drag = 1.1f;
                    s.c = rng.NextDouble() < 0.2 ? new Color(1f, 0.85f, 0.8f, 1f) : new Color(1f, Rf(0.04f, 0.25f), 0.12f, 1f);
                    glow.Add(s);
                }
            }
            if (t > 0.9f && t < WindAt + 0.4f)
            {
                smokeAcc += 120f * dt;
                while (smokeAcc >= 1f)
                {
                    smokeAcc -= 1f;
                    P s = new P();
                    Vector3 d = Dir(Rf(0f, 360f));
                    s.p = pos + d * R * Rf(0.9f, 1.15f);
                    s.v = d * Rf(2f, 7f) + new Vector3(Rf(4f, 10f), 0f, Rf(-1.5f, 1.5f));
                    s.life = Rf(0.9f, 1.8f);
                    s.size = Rf(2.5f, 6f) * rMax / 18f;
                    s.grow = Rf(1.5f, 3.5f) * rMax / 18f;
                    s.stretch = 0f;
                    s.drag = 0.6f;
                    // energy clouds, not grey smoke: deep crimson puffs that glow (premultiplied rgb > alpha)
                    s.c = rng.NextDouble() < 0.2 ? new Color(1f, Rf(0.45f, 0.6f), Rf(0.5f, 0.62f), 0.4f)
                                                 : new Color(Rf(0.7f, 1f), Rf(0.03f, 0.12f), Rf(0.08f, 0.18f), 0.42f);
                    dark.Add(s);

                    // and condensed energy wisps whipping round the fireball's edge inside them
                    for (int k = 0; k < 2; k++)
                    {
                        P w = new P();
                        Vector3 dw = Dir(Rf(0f, 360f));
                        Vector3 tang = Vector3.Cross(Vector3.up, dw) * (rng.NextDouble() < 0.5 ? -1f : 1f);
                        w.p = pos + dw * R * Rf(0.92f, 1.2f);
                        w.v = (tang * Rf(10f, 22f) + dw * Rf(1f, 5f)) * rMax / 18f;
                        w.life = Rf(0.25f, 0.55f);
                        w.size = Rf(0.12f, 0.3f) * rMax / 14f;
                        w.stretch = 0.09f;
                        w.drag = 0.8f;
                        w.c = rng.NextDouble() < 0.35 ? new Color(1f, 0.92f, 0.92f, 1f) : new Color(1f, Rf(0.25f, 0.45f), Rf(0.35f, 0.5f), 1f);
                        glow.Add(w);
                    }
                }
            }
            if (t > BoltsFrom && t < BoltsTo && t >= nextBolt)
            {
                nextBolt = t + Rf(0.02f, 0.055f);
                Vector3 d = Dir(Rf(0f, 360f));
                Vector3 a = pos + d * R * Rf(0.8f, 1.0f);
                float len = R * Rf(0.4f, 1.15f);
                Vector3 b = a + (Quaternion.AngleAxis(Rf(-25f, 25f), Vector3.up) * d) * len;
                AddBolt(a, b, rMax * Rf(0.018f, 0.04f), Rf(0.1f, 0.24f), 3);
            }
        }

        private void AddBolt(Vector3 a, Vector3 b, float width, float life, int branches)
        {
            Bolt bo = new Bolt();
            bo.width = width; bo.life = life;
            bo.c = new Color(1f, Rf(0.08f, 0.2f), Rf(0.12f, 0.25f), 1f);
            List<Vector3> p = bo.pts;
            p.Add(a); p.Add(b);
            float jitter = (b - a).magnitude * 0.2f;
            for (int depth = 0; depth < 5; depth++)
            {
                for (int i = p.Count - 1; i > 0; i--)
                {
                    Vector3 d = p[i] - p[i - 1];
                    Vector3 n = new Vector3(-d.z, 0f, d.x).normalized;
                    p.Insert(i, (p[i] + p[i - 1]) * 0.5f + n * Rf(-jitter, jitter));
                }
                jitter *= 0.5f;
            }
            bolts.Add(bo);
            for (int k = 0; k < branches; k++)
            {
                int at = rng.Next(4, p.Count - 4);
                Vector3 dir = Quaternion.AngleAxis(Rf(-55f, 55f), Vector3.up) * (p[at + 1] - p[at - 1]).normalized;
                AddBolt(p[at], p[at] + dir * (b - a).magnitude * Rf(0.25f, 0.5f), width * 0.55f, life * 0.8f, 0);
            }
        }

        // ------------------------------------------------------------------ meshes
        private static void Quad(Vector3 c, Vector3 along, Vector3 across, float u0, float u1, Color col)
        {
            int b = verts.Count;
            verts.Add(c - along - across); uvs.Add(new Vector2(u0, 0f));
            verts.Add(c + along - across); uvs.Add(new Vector2(u1, 0f));
            verts.Add(c + along + across); uvs.Add(new Vector2(u1, 1f));
            verts.Add(c - along + across); uvs.Add(new Vector2(u0, 1f));
            for (int i = 0; i < 4; i++) cols.Add(col);
            tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
            tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
        }

        private static void Flush(ref Mesh mesh)
        {
            if (mesh == null) { mesh = new Mesh(); mesh.MarkDynamic(); mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            verts.Clear(); cols.Clear(); uvs.Clear(); tris.Clear();
        }

        private void Step(List<P> list, float dt, float y, bool fadeQuad)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                P s = list[i];
                s.age += dt;
                if (s.age >= s.life) { list.RemoveAt(i); continue; }
                s.v *= Mathf.Exp(-s.drag * dt);
                s.p += s.v * dt;
                s.rot += s.spin * dt;
                s.size += s.grow * dt;
                float k = 1f - s.age / s.life;
                Color col = s.c;
                float sp = s.v.magnitude;
                Vector3 c = new Vector3(s.p.x, y, s.p.z);
                if (fadeQuad)
                {
                    col.a *= Mathf.Min(1f, s.age / 0.15f) * k;
                    Vector3 d = Dir(s.rot * Mathf.Rad2Deg);
                    Vector3 n = new Vector3(-d.z, 0f, d.x);
                    float len = s.size * 0.5f + sp * s.stretch;
                    Quad(c, d * len, n * s.size * 0.35f, 0f, 1f, col);
                }
                else
                {
                    col.a = k * k * (0.7f + 0.3f * (float)rng.NextDouble());
                    Vector3 dir = sp > 1e-3f ? s.v / sp : Vector3.right;
                    Vector3 n = new Vector3(-dir.z, 0f, dir.x);
                    Quad(c, dir * (s.size + sp * s.stretch) * 0.5f, n * s.size * 0.5f, 0f, 1f, col);
                }
            }
        }

        private void BuildGlow(float dt, float y)
        {
            Step(glow, dt, y, false);
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                Bolt b = bolts[i];
                b.age += dt;
                if (b.age >= b.life) { bolts.RemoveAt(i); continue; }
                Color col = b.c; col.a = (1f - b.age / b.life) * (rng.NextDouble() < 0.25 ? 0.35f : 1f);
                for (int j = 1; j < b.pts.Count; j++)
                {
                    Vector3 d = b.pts[j] - b.pts[j - 1];
                    float L = d.magnitude;
                    if (L < 1e-4f) continue;
                    Vector3 dir = d / L, n = new Vector3(-dir.z, 0f, dir.x);
                    Vector3 c = (b.pts[j] + b.pts[j - 1]) * 0.5f; c.y = y;
                    Quad(c, dir * (L * 0.5f + b.width * 0.3f), n * b.width, 0.5f, 0.5f, col);
                }
            }
            Flush(ref glowMesh);
        }

        // ------------------------------------------------------------------ drawing
        private static void DrawQuad(Material m, Vector3 p, float size, float y)
        {
            if (m == null || size <= 0.01f) return;
            p.y = y;
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(p, Quaternion.identity, new Vector3(size, 1f, size)), m, 0, null, 0, props);
        }

        public void Draw(float dt)
        {
            if (!AcheronShaders.BlastAvailable) { t = Duration; return; }
            t += dt;
            TestShot();
            Events();
            float y = AltitudeLayer.MoteOverhead.AltitudeFor() + 0.03f;
            float R = Radius(Mathf.Min(t, WindAt + 0.6f));
            float bodyA = 1f - S(WindAt + 0.6f, BlackAt, t);

            if (bodyA > 0.01f)
            {
                // the fireball (quad is 2.6x its radius so the halo and shock rings fit)
                float q = R * 2.6f;
                props.Clear();
                props.SetFloat("_T", t);
                props.SetFloat("_A", bodyA);
                props.SetFloat("_R", 1f / 1.3f);
                props.SetFloat("_Streak", S(0.8f, 2.2f, t));
                props.SetFloat("_Shock", Mathf.Lerp(0.78f, 1.05f, S(0.15f, 1.4f, t)));
                props.SetFloat("_ShockA", S(0.1f, 0.3f, t) * (1f - S(1.2f, 1.8f, t)));
                DrawQuad(AcheronShaders.Blast, pos, q * 1.0f, y);

                // crimson ring of fire at the rim (the reference's red skirt)
                props.Clear();
                props.SetFloat("_T", t * 1.3f);
                props.SetFloat("_Alpha", S(0.12f, 0.45f, t) * bodyA);
                props.SetFloat("_R0", 0.99f / 1.6f);              // starts at the rim, not inside the sphere
                props.SetFloat("_H", 0.65f / 1.6f);
                DrawQuad(AcheronShaders.FireTop, pos, R * 2f * 1.6f, y + 0.002f);

                // the fireball's own rim: a hot white edge inside the crimson band ...
                props.Clear();
                props.SetFloat("_T", t);
                props.SetFloat("_Core", 0f);
                props.SetFloat("_Ring", 0.45f * bodyA);
                props.SetFloat("_RingR", 0.985f / 1.15f);
                props.SetFloat("_RingW", 0.012f);
                DrawQuad(AcheronShaders.FlareTop, pos, R * 2f * 1.15f, y + 0.0032f);
                // ... and energy flowing round over it: fast filaments and smoke circling along the edge
                props.Clear();
                props.SetFloat("_T", t);
                props.SetFloat("_Alpha", S(0.2f, 0.7f, t) * bodyA * 0.22f);   // light, so the rim reads as white as the middle
                props.SetFloat("_Ribbon", 1.2f); props.SetFloat("_Smoke", 0f);
                props.SetFloat("_Twist", 0.35f); props.SetFloat("_Spin", 1.6f);
                props.SetFloat("_R0", 0.8f); props.SetFloat("_R1", 0.99f); props.SetFloat("_Bands", 9f);
                DrawQuad(AcheronShaders.FluidTop, pos, R * 2f * 1.12f, y + 0.0034f);

                // a crimson wall of fire racing out across the ground ahead of the fireball (ref: the red skirt spreading)
                float wave = S(0.25f, 2.6f, t);
                float rw = R * (1.04f + 0.55f * wave);
                props.Clear();
                props.SetFloat("_T", t * 1.6f + 3f);
                props.SetFloat("_Alpha", S(0.25f, 0.6f, t) * bodyA * (1f - 0.5f * wave));
                props.SetFloat("_R0", 1f / 1.4f);
                props.SetFloat("_H", 0.32f / 1.4f);
                DrawQuad(AcheronShaders.FireTop, pos, rw * 2f * 1.4f, y + 0.0015f);

                // red halo ring
                props.Clear();
                props.SetFloat("_T", t);
                props.SetFloat("_Core", 0f);
                props.SetFloat("_Ring", 0.5f * bodyA);
                props.SetFloat("_RingR", 1f / 1.5f);
                props.SetFloat("_RingW", 0.07f);
                props.SetFloat("_Streaks", 0f);
                DrawQuad(AcheronShaders.FlareTop, pos, R * 3f, y + 0.003f);
            }

            // the opening flash: radial starburst over everything
            float flash = Mathf.Exp(-t / 0.16f);
            if (flash > 0.01f)
            {
                props.Clear();
                props.SetFloat("_T", t);
                props.SetFloat("_Core", 3f * flash);
                props.SetFloat("_Spikes", 0f);
                props.SetFloat("_Rot", 0.2f);
                props.SetFloat("_Streaks", 0f);
                DrawQuad(AcheronShaders.FlareTop, pos, rMax * 5f, y + 0.004f);
            }

            if (t < WhiteAt) Emit(dt, R);
            Step(dark, dt, y + 0.005f, true);
            Flush(ref darkMesh);
            Graphics.DrawMesh(darkMesh, Matrix4x4.identity, AcheronShaders.Particle, 0);
            BuildGlow(dt, y + 0.006f);
            props.Clear(); props.SetFloat("_T", t);
            Graphics.DrawMesh(glowMesh, Matrix4x4.identity, AcheronShaders.LineTop, 0, null, 0, props);

            // camera: pull back while the fireball swells (only when the ultimate focused it), and give the
            // player's own view back once the white-out fully covers the screen
            if (fx.CameraFocused)
            {
                // pull all the way back as it swells, so the fireball still fills the whole view at its largest
                // each strobe flash punches the camera in a little and lets it spring back
                float punch = 1f - 0.04f * punchSign * Mathf.Exp(-Mathf.Max(0f, t - lastPunch) / 0.1f);
                if (t < WhiteAt + 0.6f) fx.ZoomFocusedTo(punch * Mathf.Lerp(fx.FocusSize * 1.08f, Mathf.Min(60f, rMax * 0.72f), 1f - Mathf.Exp(-t / 1.0f)));
                else fx.RestoreCamera();
            }

            // screen cover: dark smoke streaks thicken until they swallow the screen, white wind sweeps in over
            // the dark and widens to a white-out, then thins back out to reveal the map
            float darkW = S(WindAt, BlackAt, t) * (1f - S(WhiteAt + 0.55f, WhiteAt + 0.65f, t));
            float white = S(WhiteAt, WhiteAt + 0.6f, t) * (1f - S(WhiteHold, Duration, t));
            int fseg = -1;
            int fmode = AcheronShaders.Filter != null ? FilterNow(out fseg) : -1;
            float flashW = AcheronShaders.Filter != null && t < FilterEnd ? 0f : 0.9f * flash * flash;   // the filter shows the blast's structure, not a white sheet
            float sW, sB;
            Strobe(out sW, out sB);
            flashW = Mathf.Max(flashW, sW);
            if (darkW + white + flashW + sB > 0.005f && Find.Camera != null)
            {
                Vector3 cp = Find.Camera.transform.position;
                float sz = Find.Camera.orthographicSize * 2f * Mathf.Max(1f, Find.Camera.aspect) * 1.25f;
                props.Clear();
                props.SetFloat("_T", t);
                props.SetFloat("_Dark", darkW);
                props.SetFloat("_Black", sB);
                props.SetFloat("_Light", white);
                props.SetFloat("_Flash", flashW);
                props.SetFloat("_LightStreak", t < WhiteHold ? 1f - S(WhiteAt + 0.3f, WhiteHold - 0.1f, t) : 1f);
                props.SetFloat("_Speed", t < WhiteAt ? 3.5f : 1.6f);
                props.SetFloat("_Glow", 1f);
                DrawQuad(AcheronShaders.Wind, cp, sz, CoverY(0.5f));
            }
            if (fmode < 0 && AcheronShaders.Filter != null && t >= FilterEnd && t < WarpEnd && Find.Camera != null)
            {
                Vector3 cp = Find.Camera.transform.position;
                float sz = Find.Camera.orthographicSize * 2f * Mathf.Max(1f, Find.Camera.aspect) * 1.25f;
                props.Clear();
                props.SetFloat("_Mode", 8f);
                props.SetFloat("_T", t);
                props.SetFloat("_Strength", Mathf.Lerp(0.9f, 0.25f, EaseRange(FilterEnd, WarpEnd, t)));
                props.SetFloat("_Amount", EaseRange(FilterEnd, FilterEnd + 0.1f, t) * (1f - EaseRange(WarpEnd - 0.5f, WarpEnd, t)));
                props.SetVector("_CenterW", new Vector4(pos.x, pos.y, pos.z, 1f));
                DrawQuad(AcheronShaders.Filter, cp, sz, CoverY(0.6f));
            }
            if (fmode >= 0 && Find.Camera != null)
            {
                Vector3 cp = Find.Camera.transform.position;
                float sz = Find.Camera.orthographicSize * 2f * Mathf.Max(1f, Find.Camera.aspect) * 1.25f;
                props.Clear();
                Cut cut = FilterCuts[fseg];
                props.SetFloat("_Mode", cut.mode);
                props.SetFloat("_Line", cut.line ? 1f : 0f);
                props.SetFloat("_Wash", cut.wash);
                props.SetFloat("_Zoom", cut.zoom);
                props.SetFloat("_Rot", cut.rot);
                props.SetVector("_Off", new Vector4(cut.ox, cut.oy, 0f, 0f));
                props.SetFloat("_Melt", cut.melt);
                props.SetFloat("_Pix", cut.pix * Screen.height / 1080f);
                props.SetFloat("_Lift", cut.lift);
                props.SetFloat("_Thr", cut.thr);
                props.SetFloat("_T", t);
                // a held look keeps its tearing for the whole cut (like a held frame); the glitch re-tears every frame
                props.SetFloat("_Seed", cut.mode == 2 ? (Time.frameCount % 997) * 0.731f : fseg * 7.31f + 1.3f);
                // the last cut eases back out to the picture (the reference ends on the plain shot)
                props.SetFloat("_Amount", fseg == FilterCuts.Length - 1 ? 1f - EaseRange(CutAt(fseg), FilterEnd, t) : 1f);
                props.SetFloat("_Cell", Mathf.Max(6f, Screen.height / 110f));
                DrawQuad(AcheronShaders.Filter, cp, sz, CoverY(0.6f));
            }
        }

        // test runs (-acherontestult with -acherontestshots): the blast at a few moments
        private static readonly bool blastShots = GenCommandLine.CommandLineArgPassed("acherontestshots");
        private static readonly float[] BlastShotTimes = { 0.05f, 0.4f, 1.0f, 1.8f, 2.6f, 3.3f, 3.7f, 4.1f, 4.6f, 5.4f };
        private int blastShot;
        private void TestShot()
        {
            if (!blastShots || blastShot >= BlastShotTimes.Length || t < BlastShotTimes[blastShot]) return;
            string dir = System.IO.Path.Combine(GenFilePaths.SaveDataFolderPath, "AcheronShots");
            System.IO.Directory.CreateDirectory(dir);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "blast_" + blastShot.ToString("00") + ".png"));
            Log.Message("[Acheron] blast shot " + blastShot + " at " + t.ToString("0.00") + " s, camera height " + (Find.Camera != null ? Find.Camera.transform.position.y.ToString("0.00") : "-") + ", cover height " + CoverY(0.5f).ToString("0.00"));
            blastShot++;
        }

        /// <summary>Height of the full-screen layers.</summary>
        private static float CoverY(float above)
        {
            float y = AltitudeLayer.MetaOverlays.AltitudeFor() + above;
            return y;
        }

        public void Dispose()
        {
            if (glowMesh != null) Object.Destroy(glowMesh);
            if (darkMesh != null) Object.Destroy(darkMesh);
        }
    }
}
