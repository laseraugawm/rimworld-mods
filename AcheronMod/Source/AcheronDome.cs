// Acheron's Blade and Coat - the dome burst, played in the world (not a cut-in) after the ultimate.
// Follows the reference's last scene: white flash -> a red plasma dome with a crown of fire and lightning
// -> white fluid streams whipping around it -> it collapses to a point -> a ring with an X cross ->
// a white blast -> darkness and a single star. Built from the custom shaders (Acheron/Dome, Fluid, Fire,
// Flare, Ribbon) plus CPU sparks, lightning and ribbon meshes.
using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    [StaticConstructorOnStartup]
    public class AcheronDomeBurst
    {
        public const float Duration = 4.6f;
        private const float GrowEnd = 0.6f, StreamsAt = 1.05f, BeamAt = 1.85f, CollapseAt = 2.6f, CrossAt = 2.92f,
            BlastAt = 3.12f, StarAt = 3.55f;

        public Vector3 pos;
        public float R;
        public Map map;
        public MapComponent_AcheronFX fx;
        private float t;
        private int fired;
        private float nextBolt, emberAcc, implodeAcc, nextPreBolt;
        private readonly System.Random rng = new System.Random();

        private class Spark { public Vector3 p, v; public float age, life, size, stretch, drag; public Color c; }
        private class Bolt { public List<Vector3> pts = new List<Vector3>(); public float age, life, width; public Color c; }
        private class Stream { public float rad, phase, speed, squash, tilt, len, width, start, seed; }

        private readonly List<Spark> sparks = new List<Spark>();
        private readonly List<Bolt> bolts = new List<Bolt>();
        private readonly List<Stream> streams = new List<Stream>();

        private static readonly List<Vector3> verts = new List<Vector3>();
        private static readonly List<Color> cols = new List<Color>();
        private static readonly List<Vector2> uvs = new List<Vector2>();
        private static readonly List<int> tris = new List<int>();
        private Mesh lineMesh, streamMesh;
        private static readonly MaterialPropertyBlock props = new MaterialPropertyBlock();

        /// <summary>Dome burst plus the final explosion it hands over to (when those shaders are loaded).</summary>
        public static float TotalLength { get { return AcheronShaders.BlastAvailable ? BlastAt + AcheronFinalBlast.Duration : Duration; } }
        private bool chained;
        public bool Finished { get { return chained ? t >= BlastAt + 0.8f : t >= Duration; } }

        private float Rf(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
        private static float S(float a, float b, float x) { return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((x - a) / (b - a))); }
        private static float Alt(float o) { return AltitudeLayer.MoteOverhead.AltitudeFor() + o; }

        public AcheronDomeBurst(Map map, MapComponent_AcheronFX fx, Vector3 pos, float radius)
        {
            this.map = map; this.fx = fx; this.pos = pos; R = radius;
            for (int i = 0; i < 7; i++)
            {
                Stream s = new Stream();
                s.rad = R * Rf(1.05f, 1.75f);
                s.phase = Rf(0f, 6.283f);
                s.speed = Rf(6.5f, 10f) * (i % 3 == 2 ? -1f : 1f);
                s.squash = Rf(0.35f, 0.8f);
                s.tilt = Rf(-0.6f, 0.6f);
                s.len = Rf(2.2f, 3.6f);
                s.width = R * Rf(0.16f, 0.32f);
                s.start = StreamsAt + i * 0.09f;
                s.seed = Rf(0f, 10f);
                streams.Add(s);
            }
        }

        // ------------------------------------------------------------------ timeline events
        private bool Once(int bit, float at)
        {
            if (t < at || (fired & (1 << bit)) != 0) return false;
            fired |= 1 << bit;
            return true;
        }

        private void Sound(SoundDef def)
        {
            if (def != null && map != null) AcheronUtility.UltSound(def, pos.ToIntVec3(), map);
        }

        private void Shake(float m)
        {
            if (Find.CurrentMap == map) Find.CameraDriver.shaker.DoShake(m);
        }

        private void Events()
        {
            if (Once(0, 0f))
            {
                Sound(AcheronDefOf.Acheron_UltBurst);
                Shake(3f);
                fx.Darken(Mathf.RoundToInt(Duration * 60f), new Color(0.03f, 0f, 0.012f, 0.8f));
                fx.AddShock(pos, R * 7f, 0.05f, 1.1f);
                Burst(110, R * 2.2f, R * 9f, 0.35f, 0.9f, true);
            }
            if (Once(1, 0.35f)) Sound(AcheronDefOf.Acheron_UltBlackHole);
            if (Once(2, StreamsAt)) { Sound(AcheronDefOf.Acheron_UltCondense); Shake(1.2f); }
            if (Once(3, BeamAt)) { Sound(AcheronDefOf.Acheron_Slash); Shake(2f); }
            if (Once(4, CollapseAt)) { Sound(AcheronDefOf.Acheron_UltCondense); Shake(1.5f); Implode(90); }
            if (Once(5, CrossAt)) { Sound(AcheronDefOf.Acheron_UltShatter); Shake(2.5f); fx.AddShock(pos, R * 5f, 0.04f, 0.8f); }
            if (Once(8, CrossAt + 0.1f)) Shake(1.5f);
            if (Once(9, BlastAt - 0.07f)) { Sound(AcheronDefOf.Acheron_UltCondense); Shake(2.5f); }
            if (Once(6, BlastAt) && AcheronShaders.BlastAvailable)
            {
                chained = true;                              // the final explosion takes over from here
                fx.AddFinalBlast(pos);
            }
            else if (!chained && Once(7, BlastAt))
            {
                Sound(AcheronDefOf.Acheron_UltExplode);
                Sound(AcheronDefOf.Acheron_UltBurst);
                Shake(4.5f);
                fx.AddShock(pos, R * 10f, 0.07f, 1.6f);
                fx.AddShock(pos, R * 6f, 0.045f, 1.1f);
                Burst(260, R * 4f, R * 16f, 0.4f, 1.3f, true);
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 30f + Rf(-10f, 10f);
                    Vector3 d = Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward;
                    AddBolt(pos, pos + d * R * Rf(2.2f, 3.6f), R * 0.16f, 0.32f, 2);
                }
            }
        }

        // ------------------------------------------------------------------ particles
        private void Burst(int n, float vMin, float vMax, float lifeMin, float lifeMax, bool white)
        {
            for (int i = 0; i < n; i++)
            {
                Spark s = new Spark();
                float a = Rf(0f, 360f);
                Vector3 d = Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward;
                s.p = pos + d * Rf(0f, R * 0.3f);
                s.v = d * Rf(vMin, vMax);
                s.life = Rf(lifeMin, lifeMax);
                s.size = R * Rf(0.05f, 0.13f);
                s.stretch = Rf(0.05f, 0.1f);
                s.drag = Rf(1.5f, 3.5f);
                s.c = white && rng.NextDouble() < 0.45 ? new Color(1f, 0.85f, 0.85f, 1f) : new Color(1f, Rf(0.08f, 0.3f), Rf(0.1f, 0.25f), 1f);
                sparks.Add(s);
            }
        }

        private void Implode(int n) { Implode(n, 0f, 1f); }

        private void Implode(int n, float whiteFrac, float speed)
        {
            for (int i = 0; i < n; i++)
            {
                Spark s = new Spark();
                float a = Rf(0f, 360f);
                Vector3 d = Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward;
                Vector3 tang = Vector3.Cross(Vector3.up, d);
                float r0 = Rf(1.6f, 3.4f);
                s.p = pos + d * R * r0;
                s.life = Rf(0.16f, 0.26f);
                s.v = (-d * r0 / s.life * Rf(0.85f, 1.0f) + tang * Rf(-1.2f, 1.2f)) * R * speed;   // arrives at the core as it dies
                s.size = R * Rf(0.035f, 0.08f);
                s.stretch = 0.08f;
                s.drag = 0.3f;
                s.c = rng.NextDouble() < whiteFrac ? new Color(1f, 0.92f, 0.9f, 1f) : new Color(1f, Rf(0.2f, 0.35f), 0.32f, 1f);
                sparks.Add(s);
            }
        }

        private void Embers(float dt, float rate, float domeR)
        {
            emberAcc += rate * dt;
            while (emberAcc >= 1f)
            {
                emberAcc -= 1f;
                Spark s = new Spark();
                float a = Rf(0f, 360f);
                Vector3 d = Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward;
                Vector3 tang = Vector3.Cross(Vector3.up, d);
                s.p = pos + d * domeR * Rf(0.9f, 1.1f);
                s.v = d * R * Rf(0.8f, 3.2f) + tang * R * Rf(-1.5f, 1.5f) + Vector3.forward * R * Rf(0f, 1.2f);
                s.life = Rf(0.4f, 1.0f);
                s.size = R * Rf(0.025f, 0.07f);
                s.stretch = 0.06f;
                s.drag = 1.2f;
                s.c = rng.NextDouble() < 0.25 ? new Color(1f, 0.8f, 0.7f, 1f) : new Color(1f, Rf(0.1f, 0.35f), 0.15f, 1f);
                sparks.Add(s);
            }
        }

        private void AddBolt(Vector3 a, Vector3 b, float width, float life, int branches)
        {
            AddBolt(a, b, width, life, branches, new Color(1f, 0.22f, 0.28f, 1f));
        }

        private void AddBolt(Vector3 a, Vector3 b, float width, float life, int branches, Color color)
        {
            Bolt bo = new Bolt();
            bo.width = width; bo.life = life;
            bo.c = color;
            List<Vector3> p = bo.pts;
            p.Add(a); p.Add(b);
            float jitter = (b - a).magnitude * 0.22f;
            for (int depth = 0; depth < 5; depth++)
            {
                for (int i = p.Count - 1; i > 0; i--)
                {
                    Vector3 m = (p[i] + p[i - 1]) * 0.5f;
                    Vector3 d = p[i] - p[i - 1];
                    Vector3 n = new Vector3(-d.z, 0f, d.x).normalized;
                    p.Insert(i, m + n * Rf(-jitter, jitter));
                }
                jitter *= 0.5f;
            }
            bolts.Add(bo);
            for (int k = 0; k < branches; k++)
            {
                int at = rng.Next(4, p.Count - 4);
                Vector3 dir = (p[at + 1] - p[at - 1]).normalized;
                dir = Quaternion.AngleAxis(Rf(-50f, 50f), Vector3.up) * dir;
                AddBolt(p[at], p[at] + dir * (b - a).magnitude * Rf(0.25f, 0.45f), width * 0.6f, life * 0.8f, 0, color);
            }
        }

        // ------------------------------------------------------------------ mesh building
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
            if (mesh == null) { mesh = new Mesh(); mesh.MarkDynamic(); }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            verts.Clear(); cols.Clear(); uvs.Clear(); tris.Clear();
        }

        private void BuildLines(float dt, float y)
        {
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                Spark s = sparks[i];
                s.age += dt;
                if (s.age >= s.life) { sparks.RemoveAt(i); continue; }
                s.v *= Mathf.Exp(-s.drag * dt);
                s.p += s.v * dt;
                float k = 1f - s.age / s.life;
                float sp = s.v.magnitude;
                Vector3 dir = sp > 1e-3f ? s.v / sp : Vector3.right;
                Vector3 n = new Vector3(-dir.z, 0f, dir.x);
                float len = s.size + sp * s.stretch;
                Vector3 c = new Vector3(s.p.x, y, s.p.z);
                Color col = s.c; col.a = k * k * (0.75f + 0.25f * (float)rng.NextDouble());
                Quad(c, dir * len * 0.5f, n * s.size * 0.5f, 0f, 1f, col);
            }
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                Bolt b = bolts[i];
                b.age += dt;
                if (b.age >= b.life) { bolts.RemoveAt(i); continue; }
                float k = 1f - b.age / b.life;
                float flick = rng.NextDouble() < 0.25 ? 0.35f : 1f;
                Color col = b.c; col.a = k * flick;
                for (int j = 1; j < b.pts.Count; j++)
                {
                    Vector3 a = b.pts[j - 1], e = b.pts[j];
                    Vector3 d = e - a; float L = d.magnitude;
                    if (L < 1e-4f) continue;
                    Vector3 dir = d / L, n = new Vector3(-dir.z, 0f, dir.x);
                    Vector3 c = (a + e) * 0.5f; c.y = y;
                    Quad(c, dir * (L * 0.5f + b.width * 0.3f), n * b.width, 0.5f, 0.5f, col);
                }
            }
            Flush(ref lineMesh);
        }

        private Vector3 StreamPoint(Stream s, float back, float shrink)
        {
            float th = s.phase + s.speed * (t - s.start) - Mathf.Sign(s.speed) * back * s.len;
            float rr = s.rad * (1f + 0.14f * Mathf.Sin(3f * th + s.seed)) * shrink;
            float x = Mathf.Cos(th) * rr, z = Mathf.Sin(th) * rr * s.squash;
            float c = Mathf.Cos(s.tilt), sn = Mathf.Sin(s.tilt);
            return new Vector3(pos.x + c * x - sn * z, 0f, pos.z + sn * x + c * z);
        }

        private void Strip(List<Vector3> pts, List<float> alpha, float width, Color tint, float y)
        {
            int n = pts.Count;
            if (n < 2) return;
            int b0 = verts.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 d = pts[Mathf.Min(i + 1, n - 1)] - pts[Mathf.Max(i - 1, 0)];
                d.y = 0f;
                Vector3 nn = new Vector3(-d.z, 0f, d.x).normalized;
                float u = i / (float)(n - 1);
                float w = width * (0.2f + 0.8f * u);
                Vector3 c = new Vector3(pts[i].x, y, pts[i].z);
                verts.Add(c - nn * w); uvs.Add(new Vector2(u, 0f));
                verts.Add(c + nn * w); uvs.Add(new Vector2(u, 1f));
                Color col = tint; col.a = tint.a * alpha[i];
                cols.Add(col); cols.Add(col);
            }
            for (int i = 0; i < n - 1; i++)
            {
                int a = b0 + i * 2;
                tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
            }
        }

        private static readonly List<Vector3> sp = new List<Vector3>();
        private static readonly List<float> sa = new List<float>();

        private void BuildStreams(float y, float shrink)
        {
            const int N = 44;
            foreach (Stream s in streams)
            {
                if (t < s.start || t > CollapseAt + 0.35f) continue;
                float fade = S(s.start, s.start + 0.2f, t) * (1f - S(CollapseAt + 0.1f, CollapseAt + 0.35f, t));
                if (fade <= 0.01f) continue;
                float grow = S(s.start, s.start + 0.35f, t);
                sp.Clear(); sa.Clear();
                for (int i = 0; i < N; i++)
                {
                    float u = i / (float)(N - 1);
                    float back = (1f - u) * grow;
                    sp.Add(StreamPoint(s, back, shrink));
                    float th = s.phase + s.speed * (t - s.start) - Mathf.Sign(s.speed) * back * s.len;
                    float behind = Mathf.Sin(th) > 0f ? 0.4f : 1f;       // the far side of the orbit passes behind the dome
                    sa.Add(behind);
                }
                Strip(sp, sa, s.width, new Color(1f, 0.18f, 0.24f, fade), y);
            }
            // the big sweeping slash through the dome: it comes in from the left at the dome's centre height and
            // cuts straight across through the core (the reference's beam), tilting slightly down as it passes
            float bt = (t - BeamAt) / 0.6f;
            if (bt > 0f && bt < 1f)
            {
                float ang = Mathf.Lerp(172f, 188f, bt) * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)).normalized;      // points from the core to the left
                Vector3 side = new Vector3(-d.z, 0f, d.x);
                Vector3 mid = pos + new Vector3(0f, 0f, R * 0.04f);
                float head = Mathf.Lerp(3.2f, -1.8f, 1f - (1f - bt) * (1f - bt));             // the tip runs left -> right
                sp.Clear(); sa.Clear();
                for (int i = 0; i < 30; i++)
                {
                    float u = i / 29f;
                    float k = Mathf.Lerp(4.2f, head, u);
                    sp.Add(mid + d * R * k + side * R * 0.12f * Mathf.Sin(u * 3.1f));
                    sa.Add(1f);
                }
                float f = Mathf.Sin(bt * Mathf.PI);
                Strip(sp, sa, R * 0.55f * f, new Color(1f, 0.3f, 0.32f, 1f), y + 0.002f);
            }
            // glowing energy pulled in to the core along tightening spirals, faster and faster until the blast
            float gs0 = CollapseAt - 0.55f;
            if (t > gs0 && t < BlastAt)
            {
                float gt = t - gs0;
                float gin = S(gs0, gs0 + 0.25f, t) * (1f - S(BlastAt - 0.04f, BlastAt, t));
                float rOut = R * 4f;
                const int Arms = 12, NP = 26;
                for (int k = 0; k < Arms; k++)
                {
                    float ph = k * 0.381966f;
                    float phi = gt * 1.7f + gt * gt * 2.4f + ph;           // accelerating inflow
                    phi -= Mathf.Floor(phi);
                    float rh = rOut * Mathf.Pow(1f - phi, 1.7f);              // head radius
                    float th0 = k * (6.2832f / Arms) + (k % 2 == 0 ? 0.3f : -0.2f);
                    float sgn = k % 3 == 0 ? -1f : 1f;
                    sp.Clear(); sa.Clear();
                    for (int j = 0; j < NP; j++)
                    {
                        float u = j / (float)(NP - 1);                      // 0 tail .. 1 head
                        float rr = Mathf.Min(rOut, rh + R * 1.6f * (1f - u));
                        float th = th0 + sgn * 3.2f * Mathf.Pow(1f - rr / rOut, 1.4f);
                        sp.Add(pos + new Vector3(Mathf.Cos(th), 0f, Mathf.Sin(th)) * rr);
                        sa.Add(u * u * (1f - S(0.85f, 1f, phi)) * S(0f, 0.08f, phi));
                    }
                    Color gc = k % 4 == 0 ? new Color(1f, 0.95f, 0.95f, gin) : new Color(1f, 0.42f, 0.48f, gin);
                    Strip(sp, sa, R * (0.08f + 0.06f * (k % 3)), gc, y + 0.003f);
                }
            }
            Flush(ref streamMesh);
        }

        // ------------------------------------------------------------------ drawing
        private static void Quad(Material m, Vector3 p, float size, float y)
        {
            p.y = y;
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(p, Quaternion.identity, new Vector3(size, 1f, size)), m, 0, null, 0, props);
        }

        private void Flare(Vector3 p, float size, float y, float core, float spikes, float rot, float ring, float ringR, float cross, float streaks)
        {
            if (size <= 0.01f) return;
            props.Clear();
            props.SetFloat("_T", t);
            props.SetFloat("_Core", core);
            props.SetFloat("_Spikes", spikes);
            props.SetFloat("_Rot", rot);
            props.SetFloat("_Ring", ring);
            props.SetFloat("_RingR", ringR);
            props.SetFloat("_Cross", cross);
            props.SetFloat("_Streaks", streaks);
            Quad(AcheronShaders.Flare, p, size, y);
        }

        public void Draw(float dt)
        {
            if (!AcheronShaders.FxAvailable) { t = Duration; return; }
            t += dt;
            Events();
            // the camera pushes out of the flash: starts close on the dome and eases back (ultimate only)
            // ...and is drawn back in toward the core just before it goes (the blast then punches it out)
            if (fx.CameraFocused && t < BlastAt) fx.ZoomFocused(Mathf.Lerp(0.8f, 1.08f, S(0f, 1.4f, t)) * (1f - 0.07f * S(CollapseAt, BlastAt, t)));
            float y = Alt(0f);

            // dome scale: pops in with a slight overshoot, collapses to a point
            float grow = S(0.08f, GrowEnd, t);
            float over = 1f + 0.08f * Mathf.Sin(Mathf.Clamp01((t - 0.08f) / (GrowEnd + 0.3f)) * Mathf.PI);
            float col = S(CollapseAt, CrossAt, t);
            float domeScale = grow * over * (1f - col * col);
            float domeR = R * domeScale;
            bool domeOn = t > 0.08f && t < CrossAt;

            // from the collapse to the blast the ring's middle is a dark, opaque core of space (the map never shows)
            if (t >= CollapseAt && t < BlastAt + 0.12f)
            {
                float vr = R * 0.9f * S(CollapseAt, CollapseAt + 0.15f, t);
                props.Clear();
                props.SetFloat("_T", t); props.SetFloat("_Alpha", 1f - S(BlastAt + 0.04f, BlastAt + 0.12f, t)); props.SetFloat("_Core", 0f);
                props.SetFloat("_Refract", 0f); props.SetFloat("_Void", 1f);
                Quad(AcheronShaders.Dome, pos, vr * 2f, y - 0.004f);
            }

            // grey turbulent smoke swirling around the dome (under it, so the dome refracts it)
            float smokeA = S(0.6f, 1.2f, t) * (1f - S(CollapseAt, CrossAt, t));
            if (smokeA > 0.01f)
            {
                props.Clear();
                props.SetFloat("_T", t); props.SetFloat("_Alpha", smokeA); props.SetFloat("_Ribbon", 0.35f); props.SetFloat("_Smoke", 1f);
                props.SetFloat("_Twist", 1.4f); props.SetFloat("_Spin", 1.6f); props.SetFloat("_R0", 0.36f); props.SetFloat("_R1", 0.96f); props.SetFloat("_Bands", 4f);
                Quad(AcheronShaders.FluidSmoke, pos, R * 2.7f * Mathf.Lerp(1f, 0.3f, col), y - 0.01f);
            }

            if (domeOn && domeScale > 0.01f)
            {
                float pulse = 1f + 0.15f * Mathf.Sin(t * 23f) + 0.6f * col;
                props.Clear();
                props.SetFloat("_T", t); props.SetFloat("_Alpha", Mathf.Min(1f, grow * 1.6f)); props.SetFloat("_Core", pulse);
                props.SetFloat("_Refract", 0.05f); props.SetFloat("_Void", 0f);
                Quad(AcheronShaders.Dome, pos, domeR * 2f, y);

                // flames erupt the instant it detonates (tall), then settle into the crown at the dome's base
                float fireA = S(0.0f, 0.12f, t) * (1f - S(CollapseAt, CollapseAt + 0.2f, t));
                if (fireA > 0.01f)
                {
                    float fh = 0.55f + 1.1f * Mathf.Exp(-t / 0.35f);
                    float fq = 0.93f + fh + 0.12f;
                    float fr = Mathf.Max(domeR, R * 0.6f);
                    props.Clear();
                    props.SetFloat("_T", t); props.SetFloat("_Alpha", fireA);
                    props.SetFloat("_R0", 0.93f / fq); props.SetFloat("_H", fh / fq);
                    Quad(AcheronShaders.Fire, pos, fr * 2f * fq, y + 0.004f);
                }
            }

            // swirling filaments (shader) around the dome
            float filA = S(StreamsAt - 0.1f, StreamsAt + 0.4f, t) * (1f - S(CollapseAt + 0.05f, CrossAt, t));
            if (filA > 0.01f)
            {
                props.Clear();
                props.SetFloat("_T", t); props.SetFloat("_Alpha", filA); props.SetFloat("_Ribbon", 1f); props.SetFloat("_Smoke", 0f);
                props.SetFloat("_Twist", 1.8f); props.SetFloat("_Spin", 4.2f); props.SetFloat("_R0", 0.42f); props.SetFloat("_R1", 0.95f); props.SetFloat("_Bands", 5f);
                Quad(AcheronShaders.FluidRibbon, pos, R * 2.3f * Mathf.Lerp(1f, 0.15f, col), y + 0.006f);
            }

            // emitters
            if (t > 0.45f && t < CollapseAt) Embers(dt, 110f, domeR);
            if (t > 0.4f && t < CollapseAt - 0.05f && t >= nextBolt)
            {
                nextBolt = t + Rf(0.07f, 0.16f);
                float a = Rf(0f, 360f);
                Vector3 d = Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward;
                Vector3 from = pos + d * R * Rf(1.9f, 2.8f) + Vector3.forward * R * 0.6f;
                Vector3 to = rng.NextDouble() < 0.4 ? pos + new Vector3(0f, 0f, -0.18f * domeR) : pos + d * domeR * Rf(0.7f, 1f);
                AddBolt(from, to, R * 0.09f, Rf(0.12f, 0.22f), 1);
            }
            if (t > StreamsAt && t < CollapseAt && rng.NextDouble() < 0.6)
            {
                Spark s = new Spark();
                float a = Rf(0f, 6.283f);
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                s.p = pos + d * R * Rf(1.1f, 1.6f);
                s.v = Vector3.Cross(Vector3.up, d) * R * Rf(7f, 12f);
                s.life = Rf(0.15f, 0.3f); s.size = R * 0.06f; s.stretch = 0.05f; s.drag = 2f;
                s.c = new Color(1f, 0.85f, 0.85f, 1f);
                sparks.Add(s);
            }

            // the inhale before the detonation: an accelerating storm of sparks and lightning dragged into the core
            if (t > CollapseAt && t < BlastAt)
            {
                float pre = S(CollapseAt, BlastAt, t);
                implodeAcc += dt * Mathf.Lerp(260f, 1300f, pre * pre);
                int n = (int)implodeAcc; implodeAcc -= n;
                Implode(n, 0.25f + 0.55f * pre, 1f + 0.5f * pre);
                if (t >= nextPreBolt)
                {
                    nextPreBolt = t + Mathf.Lerp(0.07f, 0.02f, pre);
                    float a = Rf(0f, 360f);
                    Vector3 d = Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward;
                    Color bc = rng.NextDouble() < 0.3f + 0.5f * pre ? new Color(1f, 0.9f, 0.9f, 1f) : new Color(1f, 0.25f, 0.3f, 1f);
                    AddBolt(pos + d * R * Rf(2.2f, 3.8f), pos + d * R * Rf(0f, 0.15f), R * (0.06f + 0.06f * pre), Rf(0.06f, 0.11f), 1, bc);
                }
            }

            BuildStreams(y + 0.008f,Mathf.Lerp(1f, 0.05f, S(CollapseAt, CrossAt, t)));
            props.Clear(); props.SetFloat("_T", t);
            Graphics.DrawMesh(streamMesh, Matrix4x4.identity, AcheronShaders.Ribbon, 0, null, 0, props);

            // lights
            Vector3 core = pos + new Vector3(0f, 0f, -0.18f * domeR);
            float flash = Mathf.Exp(-t / 0.13f);
            Flare(pos, R * 26f, y + 0.012f, 1.6f * flash, 0f, 0f, 0f, 0.6f, 0f, 0f);
            Flare(pos, R * 7f, y + 0.013f, 1.5f * flash, 2.2f * flash, 0f, 0f, 0.6f, 0f, 1.6f * flash);
            // the detonation throws two long horizontal beams out of the core (ref 4.2-4.3 s)
            float beam = Mathf.Exp(-t / 0.32f);
            if (beam > 0.02f)
            {
                props.Clear();
                props.SetFloat("_T", t); props.SetFloat("_Core", 2.4f * beam); props.SetFloat("_Spikes", 0f);
                props.SetFloat("_Ring", 0f); props.SetFloat("_Cross", 0f); props.SetFloat("_Streaks", 0f);
                Vector3 bp = core; bp.y = y + 0.0125f;
                Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(bp, Quaternion.identity, new Vector3(R * 34f, 1f, R * 2.4f)), AcheronShaders.Flare, 0, null, 0, props);
            }
            if (domeOn) Flare(core, R * 3.2f, y + 0.014f, (0.75f + 0.25f * Mathf.Sin(t * 31f) + 1.8f * col) * grow, 0.35f * grow, t * 0.4f, 0f, 0.6f, 0f, 0.7f * grow);
            float ct = (t - CrossAt) / (BlastAt + 0.15f - CrossAt);
            if (ct > 0f && ct < 1f)
            {
                float e = Mathf.Sin(Mathf.Sqrt(ct) * Mathf.PI);
                Flare(pos, R * 3.6f, y + 0.015f, 1.2f * e, 0.6f * e, 0.3f, 1.6f * e, Mathf.Lerp(0.45f, 0.64f, ct), 1.3f * e, 0.8f * e);
            }
            // the flash before the detonation: rings snap inward, the core swells into a flickering white star with
            // a long anamorphic streak, and the whole view brightens toward the blast so it lands on a peak
            if (t > CollapseAt && t < BlastAt + 0.12f)
            {
                float pre = S(CollapseAt, BlastAt, t), p2 = pre * pre;
                float tail = 1f - S(BlastAt, BlastAt + 0.12f, t);
                float flick = 0.82f + 0.18f * Mathf.Sin(t * 95f) + 0.2f * (float)rng.NextDouble();
                for (int k = 0; k < 3; k++)
                {
                    float rt = (t - (CollapseAt + k * 0.13f)) / 0.24f;
                    if (rt <= 0f || rt >= 1f) continue;
                    float e = Mathf.Sin(rt * Mathf.PI);
                    Flare(pos, R * Mathf.Lerp(8f, 0.7f, rt * rt), y + 0.0145f + k * 0.0002f, 0f, 0f, 0f, 1.5f * e, 0.6f, 0f, 0f);
                }
                Flare(pos, R * Mathf.Lerp(1.6f, 6f, p2), y + 0.019f, (0.6f + 3.4f * p2) * flick * tail, (0.4f + 2.6f * p2) * tail, t * 2.5f, 0f, 0.6f, 0f, (0.3f + 2.2f * p2) * tail);
                float an = S(CrossAt - 0.1f, BlastAt, t) * tail * flick;
                if (an > 0.02f)
                {
                    props.Clear();
                    props.SetFloat("_T", t); props.SetFloat("_Core", 2.8f * an); props.SetFloat("_Spikes", 0f);
                    props.SetFloat("_Ring", 0f); props.SetFloat("_Cross", 0f); props.SetFloat("_Streaks", 0f);
                    Vector3 ap = pos; ap.y = y + 0.0192f;
                    Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(ap, Quaternion.identity, new Vector3(R * Mathf.Lerp(6f, 44f, an), 1f, R * Mathf.Lerp(0.25f, 1.1f, an))), AcheronShaders.Flare, 0, null, 0, props);
                    props.SetFloat("_Core", 1.4f * an);
                    Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(ap, Quaternion.identity, new Vector3(R * Mathf.Lerp(0.2f, 0.7f, an), 1f, R * Mathf.Lerp(3f, 16f, an))), AcheronShaders.Flare, 0, null, 0, props);
                }
                float sw = S(BlastAt - 0.14f, BlastAt, t) * tail;
                if (sw > 0.01f) Flare(pos, R * 30f, y + 0.0195f, 2.2f * sw, 0f, 0f, 0f, 0.6f, 0f, 0f);
            }

            float bt = t - BlastAt;
            if (bt > 0f && !chained)
            {
                float e = Mathf.Exp(-bt / 0.28f);
                Flare(pos, R * 30f, y + 0.016f, 2.2f * e, 0f, 0f, 0f, 0.6f, 0f, 0f);
                Flare(pos, R * 14f, y + 0.017f, 2.5f * e, 1.5f * e, 0.15f, 0f, 0.6f, 0f, 3f * e);
            }
            float st = (t - StarAt) / (Duration - StarAt);
            if (st > 0f && st < 1f && !chained)
            {
                float tw = Mathf.Sin(st * Mathf.PI) * (0.8f + 0.2f * Mathf.Sin(t * 40f));
                Flare(pos, R * 2.4f, y + 0.018f, 0.7f * tw, 1.4f * tw, 0.2f + st * 0.6f, 0f, 0.6f, 0f, 0.3f * tw);
            }

            BuildLines(dt, y + 0.02f);
            props.Clear(); props.SetFloat("_T", t);
            Graphics.DrawMesh(lineMesh, Matrix4x4.identity, AcheronShaders.Line, 0, null, 0, props);

            // space itself warps just before the detonation: the whole picture twists and is dragged in toward
            // the core, with a colour split and ripples running inward, building to a peak at the blast
            float warpIn = S(CollapseAt - 0.45f, BlastAt, t);
            if (AcheronShaders.Filter != null && warpIn > 0.001f && t < BlastAt && Find.Camera != null)
            {
                float ws = 0.12f + 0.75f * warpIn * warpIn + 0.25f * S(BlastAt - 0.1f, BlastAt, t);
                Vector3 cp = Find.Camera.transform.position;
                float half = Find.Camera.orthographicSize;
                float sz = half * 2f * Mathf.Max(1f, Find.Camera.aspect) * 1.25f;
                cp.y = AltitudeLayer.MetaOverlays.AltitudeFor() + 0.6f;
                props.Clear();
                props.SetFloat("_Mode", 7f);
                props.SetFloat("_T", t);
                props.SetFloat("_Amount", S(CollapseAt - 0.45f, CollapseAt - 0.25f, t));
                props.SetVector("_CenterW", new Vector4(pos.x, pos.y, pos.z, 1f));
                props.SetFloat("_Radius", R * Mathf.Lerp(3.2f, 2.2f, warpIn) / (half * 2f));
                props.SetFloat("_Strength", ws);
                Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(cp, Quaternion.identity, new Vector3(sz, 1f, sz)), AcheronShaders.Filter, 0, null, 0, props);
            }
        }

        public void Dispose()
        {
            if (lineMesh != null) UnityEngine.Object.Destroy(lineMesh);
            if (streamMesh != null) UnityEngine.Object.Destroy(streamMesh);
        }
    }
}
