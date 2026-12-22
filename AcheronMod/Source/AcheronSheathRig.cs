// Acheron's Blade and Coat - the ultimate cut-in: she sheathes her blade. A small skeleton (hips, chest, head, three
// hair bones, two coat bones) bends her own portrait, two arms are worked out from where the hands are, hair and coat
// are damped springs that lag behind the body. The camera only goes forward: up to the mouth of the scabbard (there the
// sword of the pictures, in MidOver, takes over from this one), past her, on to the black hole.
// The same formulas and numbers are in tools/sheath_rig.py (previews) and AcheronVfx24.cs (the big sword, where she is).
// f = Mid frame (30 per second). Everything is in her heights from her middle (x right, y down); angles in degrees,
// clockwise on the screen.
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    public partial class AcheronUltimateCutIn
    {
        private const float SheathAng = 21f;       // the scabbard, mouth -> tip (behind her, to the lower right)
        private const float MouthS = 0.22f, TipS = 0.965f, GripS = 0.125f;      // mouth / guard, tip and hand along the sword texture
        private const float SwordLen = 0.80f, RigPic = 1.55f;                   // her heights: the sword, the side of the portrait's square
        private const float ClickF = 69.9f;                                     // (an accent of the music; shown by the big sword)
        private static readonly Vector2 MouthP = new Vector2(0.14f, 0.20f);
        private static readonly float[] StopF = { 46.6f, 53.0f };               // the blade is out / its tip is in the mouth
        private static bool clickLogged;
        private static Vector3 fitSheath, fitBlade; private static bool fitted; // centre line = x + y s + z s s (uv units off the diagonal, toward the spine)

        // where she is in the picture (shares of it) and how tall: two values a frame, from the camera of the pictures
        private const int HerFrom = 72;
        private static readonly float[] HerTrack = {
            0.59828f, 0.52775f, 0.35943f, 0.59791f, 0.52649f, 0.36834f, 0.59710f, 0.52405f, 0.37604f, 0.59713f, 0.52326f, 0.38267f,
            0.59643f, 0.52268f, 0.38838f, 0.59631f, 0.52075f, 0.39330f, 0.59569f, 0.52047f, 0.39753f, 0.59606f, 0.52032f, 0.40119f,
            0.59550f, 0.51819f, 0.40438f, 0.59552f, 0.51822f, 0.40716f, 0.59499f, 0.51832f, 0.40961f, 0.59533f, 0.51689f, 0.41178f,
            0.59483f, 0.51710f, 0.41373f, 0.59491f, 0.51734f, 0.41550f, 0.59443f, 0.51602f, 0.41711f, 0.59504f, 0.51632f, 0.41860f,
            0.59457f, 0.51665f, 0.41999f, 0.59468f, 0.51484f, 0.42129f, 0.59422f, 0.51520f, 0.42253f, 0.59463f, 0.51557f, 0.42372f,
            0.59417f, 0.51432f, 0.42487f, 0.59430f, 0.51469f, 0.42608f, 0.59381f, 0.51501f, 0.42760f, 0.59432f, 0.51355f, 0.42972f,
            0.59374f, 0.51358f, 0.43269f, 0.59368f, 0.51338f, 0.43674f, 0.59286f, 0.51036f, 0.44207f, 0.59271f, 0.50929f, 0.44888f,
            0.59134f, 0.50763f, 0.45734f, 0.59024f, 0.50349f, 0.46766f, 0.58810f, 0.50036f, 0.48004f, 0.58684f, 0.49642f, 0.49471f,
            0.58384f, 0.48965f, 0.51193f, 0.58110f, 0.48388f, 0.53200f, 0.57716f, 0.47719f, 0.55526f, 0.57393f, 0.46653f, 0.58209f,
            0.56906f, 0.45772f, 0.61293f, 0.56458f, 0.44785f, 0.64830f, 0.55876f, 0.43424f, 0.68876f, 0.55419f, 0.42198f, 0.73493f,
            0.54745f, 0.40852f, 0.78750f, 0.54135f, 0.39054f, 0.84717f, 0.53363f, 0.37428f, 0.91465f, 0.52742f, 0.35667f, 0.99055f,
            0.51877f, 0.33219f, 1.07534f, 0.51120f, 0.31148f, 1.16914f, 0.50165f, 0.28961f, 1.27159f, 0.49527f, 0.26154f, 1.38160f,
            0.48531f, 0.23795f, 1.49718f, 0.47750f, 0.21458f, 1.61523f, 0.46778f, 0.18562f, 1.73151f, 0.46237f, 0.16501f, 1.84077f,
            0.45419f, 0.14757f, 1.93745f, 0.44991f, 0.12292f, 2.01681f, 0.44421f, 0.11360f, 2.07612f, 0.44490f, 0.10860f, 2.11558f,
            0.44154f, 0.09882f, 2.13870f, 0.44175f, 0.09929f, 2.15181f, 0.43920f, 0.10055f, 2.16113f, 0.44119f, 0.09365f, 2.16955f,
            0.43869f, 0.09514f, 2.17778f, 0.43920f, 0.09665f, 2.18605f, 0.43668f, 0.08689f, 2.19439f, 0.44014f, 0.08838f, 2.20279f,
            0.43760f, 0.08988f, 2.21125f, 0.43811f, 0.08283f, 2.21977f, 0.43555f, 0.08433f, 2.22837f, 0.43760f, 0.08583f, 2.23703f,
            0.43501f, 0.07868f, 2.24575f, 0.43553f, 0.08018f, 2.25455f, 0.43294f, 0.08170f, 2.26340f, 0.43642f, 0.07164f, 2.27240f,
            0.43595f, 0.07347f, 2.28190f, 0.44099f, 0.07557f, 2.29256f, 0.44581f, 0.06899f, 2.30526f, 0.45881f, 0.07138f, 2.32105f,
            0.47072f, 0.07372f, 2.34118f, 0.48981f, 0.06668f, 2.36706f, 0.50973f, 0.06818f, 2.40028f, 0.54019f, 0.06890f, 2.44270f,
            0.56884f, 0.05427f, 2.49645f, 0.60571f, 0.05207f, 2.56415f, 0.64419f, 0.04789f, 2.64904f, 0.69404f, 0.03054f, 2.75528f,
            0.74498f, 0.02005f, 2.88842f, 0.80806f, 0.00519f, 3.05602f, 0.87714f, -0.02802f, 3.26885f, 0.96791f, -0.05744f, 3.54280f,
            1.06903f, -0.09808f, 3.90238f, 1.20282f, -0.17769f, 4.38760f, 1.37281f, -0.26372f, 5.06853f, 1.62573f, -0.39442f, 6.08005f,
            2.00325f, -0.63954f, 7.71943f, 2.70564f, -1.06014f, 10.79547f
        };

        private static bool HerAt(float j, out float x, out float y, out float h)
        {
            x = y = h = 0f;
            int i = Mathf.FloorToInt(j) - HerFrom, n = HerTrack.Length / 3;
            float u = j - Mathf.Floor(j);
            if (i < 0 || i >= n || (i == n - 1 && u > 0.0001f)) return false;
            int k = Mathf.Min(i + 1, n - 1);
            x = Mathf.Lerp(HerTrack[i * 3], HerTrack[k * 3], u);
            y = Mathf.Lerp(HerTrack[i * 3 + 1], HerTrack[k * 3 + 1], u);
            h = Mathf.Exp(Mathf.Lerp(Mathf.Log(HerTrack[i * 3 + 2]), Mathf.Log(HerTrack[k * 3 + 2]), u));
            return true;
        }

        /// <summary>0 -> 1 between t0 and t1: a short soft start, fast, then a long soft arrival (it looks at rest
        /// after about two thirds of the time).</summary>
        private static float Snap(float f, float t0, float t1)
        {
            float x = Mathf.Clamp01((f - t0) / (t1 - t0));
            x = 1f - Mathf.Pow(1f - x, 1.9f);
            return x * x * x * (x * (6f * x - 15f) + 10f);
        }
        private static float S5(float f, float t0, float t1) { float x = Mathf.Clamp01((f - t0) / (t1 - t0)); return x * x * x * (x * (6f * x - 15f) + 10f); }
        /// <summary>0 the sword is held out, 0.325 the pose the sheathing starts from, 1 its tip is in the mouth.</summary>
        private static float TurnAt(float f) { return 0.325f * S5(f, 43.4f, 48.4f) + 0.675f * S5(f, 47.2f, 53f); }
        /// <summary>Up quickly and back slowly around a stop (0 .. 1).</summary>
        private static float Jolt(float f, float at, float rise, float fall)
        {
            float x = f - at;
            return x < -rise ? 0f : x < 0f ? Mathf.SmoothStep(0f, 1f, (x + rise) / rise) : Mathf.Exp(-x / fall) * (1f + x / fall);
        }
        /// <summary>How far the blade is in: one long flowing push, then the click.</summary>
        private static float SheathIn(float f)
        {
            return Mathf.Min(1f, 0.36f * S5(f, 51.4f, 58f) + 0.34f * S5(f, 56.8f, 64f) + 0.05f * Phase(f, 60f, 68f) + 0.25f * Mathf.Pow(Phase(f, 67.8f, ClickF), 2f));
        }

        // ---------------------------------------------------------------- the skeleton
        private struct Bone { public float a, b, x, c, d, y; }                  // x' = a x + b y + x ; y' = c x + d y + y
        private const int HIP = 0, CHEST = 1, HEAD = 2, H1 = 3, H2 = 4, H3 = 5, C1 = 6, C2 = 7, Bones = 8;
        private static readonly int[] BoneParent = { -1, 0, 1, 2, 3, 4, 0, 6 };
        private static readonly float[] BoneX = { 0.50f, 0.50f, 0.50f, 0.575f, 0.625f, 0.66f, 0.51f, 0.53f };
        private static readonly float[] BoneY = { 0.70f, 0.64f, 0.485f, 0.40f, 0.50f, 0.60f, 0.62f, 0.70f };
        // springs, H1 .. C2: swing time (frames), damping, lag behind turns, lag behind moves, hangs at, sways by, sway speed
        private static readonly float[,] Spring = {
            { 14f, 0.32f, 0.75f, 190f, -6f, 1.8f, 0.115f }, { 17f, 0.28f, 0.75f, 170f, -6f, 2.6f, 0.115f }, { 20f, 0.25f, 0.70f, 150f, -5f, 3.6f, 0.115f },
            { 15f, 0.32f, 0.60f, 170f, -3f, 1.6f, 0.085f }, { 19f, 0.27f, 0.60f, 170f, -4f, 2.6f, 0.085f } };

        /// <summary>The keyed part: the body's place (0, 1) and the turns of hips, chest and head (2, 3, 4).</summary>
        private static void RigKey(float f, float[] o)
        {
            float back = Jolt(f, 41.2f, 3.4f, 2.4f), flick = S5(f, 41.8f, 46.8f), turn = TurnAt(f), push = Jolt(f, 55.5f, 4f, 3f) + 0.8f * Jolt(f, 61.5f, 4f, 3f);
            float rest = S5(f, 73f, 88f), click = Jolt(f, ClickF, 1.6f, 2.4f), sw = flick - turn;
            o[0] = 0.030f * back - 0.045f * sw - 0.018f * push - 0.016f * click;
            o[1] = 0.012f * sw + 0.016f * push + 0.020f * click + 0.010f * Mathf.Sin(f * 0.085f) - 0.012f * rest;
            o[2] = 2f * back - 3f * sw - push + 0.5f * rest;
            o[3] = -2f + 5f * back - 7f * sw + 2f * turn - 4f * push - 3.5f * click + 1.5f * rest + 0.8f * Mathf.Sin(f * 0.10f);
            o[4] = -1f - 3f * back + 5f * (S5(f, 42.8f, 47.8f) - S5(f, 48f, 54f)) - 4f * S5(f, 47f, 54f) + 2.5f * Jolt(f, 56.4f, 4f, 3.2f)
                + 3.5f * S5(f, 74f, 86f) + 0.6f * Mathf.Sin(f * 0.10f - 0.7f);
        }

        private const float SimFrom = 30f, SimTo = 110f, SimStep = 0.125f;
        private static float[,] rigSim;

        /// <summary>Hair and coat, worked out once from the same start in the same steps, so every showing is the same.</summary>
        private static void RigSimulate()
        {
            int n = (int)((SimTo - SimFrom) / SimStep) + 1;
            rigSim = new float[n, 5];
            float[] an = new float[5], v = new float[5], k0 = new float[5], k1 = new float[5], k2 = new float[5];
            for (int b = 0; b < 5; b++) an[b] = Spring[b, 4];
            const float e = 0.5f;
            for (int i = 0; i < n; i++)
            {
                float f = SimFrom + i * SimStep;
                RigKey(f - e, k0); RigKey(f, k1); RigKey(f + e, k2);
                float ax = (k2[0] - 2f * k1[0] + k0[0]) / (e * e), th = (k2[2] - 2f * k1[2] + k0[2]) / (e * e);
                float tb = (k2[3] - 2f * k1[3] + k0[3] + k2[4] - 2f * k1[4] + k0[4]) / (e * e);
                for (int b = 0; b < 5; b++)
                {
                    rigSim[i, b] = an[b];
                    float w = 2f * Mathf.PI / Spring[b, 0], s = Spring[b, 5], sp = Spring[b, 6];
                    float goal = Spring[b, 4] + s * Mathf.Sin(f * sp - b * 0.9f) + 0.6f * s * Mathf.Sin(f * sp * 1.7f - b * 0.6f + 1f);
                    float acc = w * w * (goal - an[b]) - 2f * Spring[b, 1] * w * v[b] - Spring[b, 2] * (th + (b < 3 ? tb : 0f)) + Spring[b, 3] * ax;
                    v[b] += acc * SimStep;
                    an[b] = Mathf.Clamp(an[b] + v[b] * SimStep, -45f, 45f);
                }
            }
        }

        private static Vector2 At(Bone m, float x, float y) { return new Vector2(m.a * x + m.b * y + m.x, m.c * x + m.d * y + m.y); }

        private static Bone[] RigBones(float f)
        {
            if (rigSim == null) RigSimulate();
            float[] k = new float[5], an = new float[Bones];
            RigKey(f, k);
            float u = (f - SimFrom) / SimStep;
            int i = Mathf.Clamp((int)u, 0, rigSim.GetLength(0) - 2);
            u = Mathf.Clamp01(u - i);
            an[HIP] = k[2]; an[CHEST] = k[3]; an[HEAD] = k[4];
            for (int b = 0; b < 5; b++) an[H1 + b] = Mathf.Lerp(rigSim[i, b], rigSim[i + 1, b], u);
            Bone[] m = new Bone[Bones];
            for (int b = 0; b < Bones; b++)
            {
                float px = (BoneX[b] - 0.5f) * RigPic, py = (BoneY[b] - 0.5f) * RigPic, c = Mathf.Cos(an[b] * Mathf.Deg2Rad), s = Mathf.Sin(an[b] * Mathf.Deg2Rad), gx = 1f, gy = 1f;
                if (b == CHEST) { gx = 1f + 0.004f * Mathf.Sin(f * 0.16f); gy = 1f + 0.010f * Mathf.Sin(f * 0.16f); }      // breathing
                Bone l = new Bone { a = c * gx, b = -s * gy, c = s * gx, d = c * gy };
                l.x = px - (l.a * px + l.b * py); l.y = py - (l.c * px + l.d * py);
                int p = BoneParent[b];
                if (p < 0) { l.x += k[0]; l.y += k[1]; m[b] = l; continue; }
                Bone q = m[p];
                m[b] = new Bone { a = q.a * l.a + q.b * l.c, b = q.a * l.b + q.b * l.d, x = q.a * l.x + q.b * l.y + q.x, c = q.c * l.a + q.d * l.c, d = q.c * l.b + q.d * l.d, y = q.c * l.x + q.d * l.y + q.y };
            }
            return m;
        }

        private const int RigN = 40;                        // squares of the portrait's net, each way
        private static float[,] rigW;                       // how much every bone holds every point of the net
        private static float S01(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }

        private static void RigWeights()
        {
            rigW = new float[(RigN + 1) * (RigN + 1), Bones];
            for (int j = 0; j <= RigN; j++)
                for (int i = 0; i <= RigN; i++)
                {
                    float u = i / (float)RigN, v = j / (float)RigN;
                    int n = j * (RigN + 1) + i;
                    float hair = S01(0.490f, 0.690f, u) * S01(0.300f, 0.520f, v) * (1f - S01(0.66f, 0.84f, v));                      // she looks to the left: the hair's ends are at the right
                    float h3 = S01(0.54f, 0.68f, v) * hair, h2 = S01(0.43f, 0.56f, v) * hair - h3, h1 = hair - h2 - h3, rest = 1f - hair;
                    float hd = (1f - S01(0.455f, 0.515f, v)) * rest, co = S01(0.585f, 0.72f, v) * rest, c2 = co * S01(0.66f, 0.80f, v), low = rest - hd - co, ch = low * (1f - S01(0.56f, 0.68f, v));
                    rigW[n, HIP] = low - ch; rigW[n, CHEST] = ch; rigW[n, HEAD] = hd; rigW[n, H1] = Mathf.Max(0f, h1); rigW[n, H2] = Mathf.Max(0f, h2); rigW[n, H3] = h3; rigW[n, C1] = co - c2; rigW[n, C2] = c2;
                }
        }

        private static Vector2[] RigBend(Bone[] m)
        {
            if (rigW == null) RigWeights();
            Vector2[] p = new Vector2[(RigN + 1) * (RigN + 1)];
            for (int n = 0; n < p.Length; n++)
            {
                float x = ((n % (RigN + 1)) / (float)RigN - 0.5f) * RigPic, y = ((n / (RigN + 1)) / (float)RigN - 0.5f) * RigPic;
                Vector2 s = Vector2.zero;
                for (int b = 0; b < Bones; b++) if (rigW[n, b] > 0.0001f) s += At(m[b], x, y) * rigW[n, b];
                p[n] = s;
            }
            return p;
        }

        // ---------------------------------------------------------------- drawing
        private static Material rigGray, rigTint, rigColor;
        // RimWorld 1.7 (Waylith): GL draws with the texture and the vertex colour only (a material's colour is ignored) and
        // a picture of her own does not come through; so there every layer is drawn straight onto the screen, tinted here
        private static Color dTint = Color.white;
        private static System.Action pending;

        /// <summary>The bent portrait. c = her middle, h = her height (pixels). gray: RimWorld's grey GUI material (it only
        /// takes the alpha, not the colour); otherwise one flat colour in her shape (the text shader: colour from here,
        /// alpha from the picture).</summary>
        private static void RigPlain(Texture tex, Vector2[] p, Vector2 c, float h)
        {
            if (tex == null) return;
            if (rigColor == null) rigColor = new Material(ShaderDatabase.Transparent);
            rigColor.mainTexture = tex;
            RigNet(rigColor, p, c, h, dTint);
        }
        private static void RigDraw(Texture tex, Vector2[] p, Vector2 c, float h, Color col, bool gray)
        {
            if (tex == null || col.a <= 0.001f) return;
            Material m;
            if (gray)
            {
                if (rigGray == null) rigGray = new Material(TexUI.GrayscaleGUI);
                m = rigGray;
            }
            else
            {
                if (rigTint == null) rigTint = new Material(Shader.Find("GUI/Text Shader") ?? ShaderDatabase.Transparent);
                m = rigTint; m.color = col;
            }
            m.mainTexture = tex;
#if WAYLITH
            if (!gray) return;              // a flat-coloured silhouette is not possible there (it would be a second copy of her)
            RigNet(m, p, c, h, new Color(dTint.r * 0.92f, dTint.g * 0.92f, dTint.b * 0.92f, col.a * dTint.a));
#else
            RigNet(m, p, c, h, gray ? new Color(0.5f, 0.5f, 0.5f, col.a) : Color.white);
#endif
        }
        private static void RigNet(Material m, Vector2[] p, Vector2 c, float h, Color vert)
        {
            m.SetPass(0);
            GL.Begin(GL.TRIANGLES);
            GL.Color(vert);
            for (int j = 0; j < RigN; j++)
                for (int i = 0; i < RigN; i++)
                {
                    int n = j * (RigN + 1) + i;
                    RigVert(p, n, c, h); RigVert(p, n + 1, c, h); RigVert(p, n + RigN + 2, c, h);
                    RigVert(p, n, c, h); RigVert(p, n + RigN + 2, c, h); RigVert(p, n + RigN + 1, c, h);
                }
            GL.End();
        }
        private static void RigVert(Vector2[] p, int n, Vector2 c, float h)
        {
            GL.TexCoord2((n % (RigN + 1)) / (float)RigN, 1f - (n / (RigN + 1)) / (float)RigN);
            GL.Vertex3(c.x + p[n].x * h, c.y + p[n].y * h, 0f);
        }

        private static void TriBoth(Vector2 a, Vector2 b, Vector2 c)
        {
            GL.Vertex3(a.x, a.y, 0f); GL.Vertex3(b.x, b.y, 0f); GL.Vertex3(c.x, c.y, 0f);
            GL.Vertex3(a.x, a.y, 0f); GL.Vertex3(c.x, c.y, 0f); GL.Vertex3(b.x, b.y, 0f);
        }
        private static void Disk(Vector2 c, float r)
        {
            const int N = 22;
            for (int i = 0; i < N; i++)
            {
                float a = i * 2f * Mathf.PI / N, b = (i + 1) * 2f * Mathf.PI / N;
                TriBoth(c, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, c + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r);
            }
        }
        private static void Seg(Vector2 a, Vector2 b, float ra, float rb)
        {
            Vector2 v = b - a;
            if (v.sqrMagnitude < 0.0001f) v = Vector2.right;
            v.Normalize();
            Vector2 n = new Vector2(-v.y, v.x);
            TriBoth(a + n * ra, b + n * rb, b - n * rb);
            TriBoth(a + n * ra, b - n * rb, a - n * ra);
            Disk(a, ra); Disk(b, rb);
        }
        private static void Solid(Color col, System.Action emit)
        {
            Material m = AcheronUltTex.RimMat;
            m.color = col;
            m.SetPass(0);
            GL.Begin(GL.TRIANGLES);
#if WAYLITH
            GL.Color(new Color(col.r * dTint.r, col.g * dTint.g, col.b * dTint.b, col.a * dTint.a));
#else
            GL.Color(Color.white);
#endif
            GL.TexCoord2(0.5f, 0.5f);
            emit();
            GL.End();
        }

        /// <summary>Shoulder and hand -> elbow; a hand that is too far away comes back as far as the arm reaches.</summary>
        private static Vector2 Elbow(Vector2 s, ref Vector2 hand, float l1, float l2, float side)
        {
            Vector2 d = hand - s;
            float n = Mathf.Max(0.0001f, d.magnitude), m = Mathf.Min(n, (l1 + l2) * 0.995f);
            d /= n;
            hand = s + d * m;
            float c = Mathf.Clamp((l1 * l1 + m * m - l2 * l2) / (2f * l1 * m), -1f, 1f);
            return s + d * (l1 * c) + new Vector2(-d.y, d.x) * (side * l1 * Mathf.Sqrt(Mathf.Max(0f, 1f - c * c)));
        }

        /// <summary>One arm (screen pixels): the outlined sleeve, or the hand that goes over the sword.</summary>
        private static void DrawArm(Vector2 s, Vector2 e, Vector2 t, float h, Color sleeve, Color skin, bool hand, float alpha)
        {
            Vector2 up = new Vector2(-0.004f, -0.010f) * h, wr = t + (e - t) * 0.10f;
            float o = 0.010f * h, a = 0.036f * h, b = 0.037f * h, w = 0.046f * h;
            Color ink = new Color(0.047f, 0.027f, 0.043f, alpha);
            sleeve.a = alpha; skin.a = alpha;
            if (hand)
            {
                Solid(ink, delegate { Disk(t, a + o); });
                Solid(skin, delegate { Disk(t, a); });
                Solid(new Color(skin.r * 1.12f, skin.g * 1.12f, skin.b * 1.12f, alpha), delegate { Disk(t + up, 0.022f * h); });
                return;
            }
            Solid(ink, delegate { Seg(s, e, a + o, b + o); Seg(e, wr, b + o, w + o); });
            Solid(sleeve, delegate { Seg(s, e, a, b); Seg(e, wr, b, w); });
            Solid(new Color(sleeve.r * 1.35f, sleeve.g * 1.35f, sleeve.b * 1.35f, alpha), delegate { Seg(s + up, e + up, 0.016f * h, 0.016f * h); Seg(e + up, wr + up, 0.016f * h, 0.020f * h); });
        }

        // she is put together in a picture of her own (so that her layers never show through each other), which is then
        // laid over the screen, as often as her movement needs
        private const int HerRes = 2048;
        private const float HerBox = RigPic * 1.24f;            // her heights: the side of that picture
        private static RenderTexture herTex;
        private static Material herMat;

        private static void Compose(System.Action draw)
        {
#if WAYLITH
            pending = draw; return;
#endif
            if (herTex == null) { herTex = new RenderTexture(HerRes, HerRes, 0, RenderTextureFormat.ARGB32); herTex.filterMode = FilterMode.Bilinear; herTex.wrapMode = TextureWrapMode.Clamp; herTex.name = "AcheronHer"; }
            if (!herTex.IsCreated()) herTex.Create();
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = herTex;
            GL.Clear(false, true, new Color(0f, 0f, 0f, 0f));
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, HerRes, HerRes, 0f);
            draw();
            GL.PopMatrix();
            RenderTexture.active = before;
        }

        /// <summary>Lays that picture over the screen at every step of her movement; each step has the alpha
        /// 1 / (number + 1), which makes their average.</summary>
        private static void Lay(Vector2[] at, float[] h, int n, float alpha, float light)
        {
            alpha *= fadeA;
            if (alpha <= 0.001f) return;
#if WAYLITH
            if (pending == null) return;
            float pxw = Screen.width / (float)UI.screenWidth;
            for (int i = 0; i < n; i++)
            {
                dTint = new Color(light, light * (0.90f + 0.10f * light), light * (0.94f + 0.06f * light), alpha / (i + 1f));
                float s = h[i] * HerBox * 0.5f * pxw;
                Vector2 c = at[i] * pxw;
                GL.PushMatrix();
                GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);
                GL.MultMatrix(Matrix4x4.TRS(new Vector3(c.x - s, c.y - s, 0f), Quaternion.identity, new Vector3(2f * s / HerRes, 2f * s / HerRes, 1f)));
                pending();
                GL.PopMatrix();
            }
            dTint = Color.white; pending = null;
            return;
#endif
            if (herMat == null) herMat = new Material(ShaderDatabase.Transparent);
            herMat.mainTexture = herTex;
            float px = Screen.width / (float)UI.screenWidth;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);
            for (int i = 0; i < n; i++)
            {
                herMat.color = new Color(light, light * (0.90f + 0.10f * light), light * (0.94f + 0.06f * light), alpha / (i + 1f));
                herMat.SetPass(0);
                float s = h[i] * HerBox * 0.5f * px;
                Vector2 c = at[i] * px;
                GL.Begin(GL.QUADS);
                GL.Color(Color.white);
                GL.TexCoord2(0f, 1f); GL.Vertex3(c.x - s, c.y - s, 0f);
                GL.TexCoord2(1f, 1f); GL.Vertex3(c.x + s, c.y - s, 0f);
                GL.TexCoord2(1f, 0f); GL.Vertex3(c.x + s, c.y + s, 0f);
                GL.TexCoord2(0f, 0f); GL.Vertex3(c.x - s, c.y + s, 0f);
                GL.End();
            }
            GL.PopMatrix();
        }

        /// <summary>The blade's pose (her heights). pt is where texture position at lies. Outside: held by the guard,
        /// flicked, then turned round to the mouth (through the depth of the picture, so it gets shorter on the way).
        /// Inside: the point of its curved centre line that is at the mouth always lies exactly in the mouth and runs in
        /// the mouth's direction, so the blade follows its own curve in.</summary>
        private static void SheathPose(float f, Bone[] m, out Vector2 pt, out float at, out float ang, out float k, out Vector2 mouth)
        {
            float q = SwordLen / 1.18f, pull = 0.012f * Jolt(f, 57f, 3.4f, 3f) + 0.020f * Jolt(f, ClickF, 1.4f, 1.8f);
            mouth = At(m[HIP], MouthP.x, MouthP.y) - Dir(SheathAng) * pull;
            float tan = SheathAng - FitSlope(fitSheath, MouthS), turn = TurnAt(f);
            at = Mathf.Lerp(TipS, MouthS, SheathIn(f));
            ang = tan + FitSlope(fitBlade, at);
            pt = mouth - Dir(ang - 90f) * FitAt(fitBlade, at) * q;
            k = 1f;
            if (turn >= 0.99999f) return;
            float back = Jolt(f, 41.2f, 3.4f, 2.4f), flick = S5(f, 41.8f, 46.8f), a0 = 212f + 12f * back - 64f * flick, lift = Mathf.Sin(turn * Mathf.PI);
            Vector2 g0 = At(m[CHEST], -0.10f, 0.02f) + new Vector2(-0.25f, 0.12f) + new Vector2(0.06f, -0.10f) * back + new Vector2(-0.06f, 0.06f) * flick;
            Vector2 g1 = pt - Dir(ang) * ((at - MouthS) * 1.2658f * q);                // the guard when the tip rests on the mouth
            pt = Vector2.Lerp(g0, g1, turn) + new Vector2(-0.03f, -0.07f) * lift;
            ang = Mathf.Lerp(a0, ang, turn);
            k = 1f - 0.50f * lift;
            at = MouthS;
        }

        /// <summary>When the game starts: what would otherwise be worked out in the middle of the cut-in.</summary>
        public static void Prewarm()
        {
            try { FitSwords(); if (rigSim == null) RigSimulate(); if (rigW == null) RigWeights(); }
            catch (System.Exception e) { Log.Warning("[Acheron] prewarm: " + e.Message); }
        }

        /// <summary>Frees the textures read for measuring (also called by the prep stance after its own measuring).</summary>
        internal static void FreeMeasured() { foreach (Texture2D t in measured.Values) Object.Destroy(t); measured.Clear(); }

        private static void FitSwords()
        {
            if (fitted) return;
            fitted = true;
            fitSheath = CentreFit("Textures/UI/Acheron/Ult/CutScabbard.png", 0.24f, 0.82f, new Vector3(-0.0279f, -0.1555f, 0.1938f));
            fitBlade = CentreFit("Textures/Things/Acheron/Katana.png", 0.24f, 0.96f, new Vector3(0.0485f, -0.277f, 0.2097f));
            Log.Message("[Acheron] sword curves: scabbard " + fitSheath.ToString("0.000") + " blade " + fitBlade.ToString("0.000"));
            foreach (Texture2D t in measured.Values) Object.Destroy(t);
            measured.Clear();
        }

        private Texture Portrait(Rot4 rot)
        {
            return PortraitsCache.Get(caster, new Vector2(HerRes, HerRes), rot, Vector3.zero, 1f, true, true, true, true, null, null, false, null);
        }

        /// <summary>She and her sword over the picture r. While she goes past the lens she is drawn several times along
        /// her way (each with the alpha 1 / (number + 1), which is their average), so she is blurred like the debris.</summary>
        private void DrawHer(float f, Rect r)
        {
            if (f < 38.5f || caster == null || Event.current.type != EventType.Repaint) return;
            float x, y, h, x1, y1, h1;
            if (!HerAt(f * 2f, out x, out y, out h)) return;
            FitSwords();
            if (!clickLogged && f >= ClickF) { clickLogged = true; Log.Message("[Acheron] sheath click at mid frame " + f.ToString("0.00")); }
            int n = 1;
            if (HerAt(f * 2f - 0.5f, out x1, out y1, out h1)) n = Mathf.Clamp((int)(Mathf.Abs(x - x1) * 480f + Mathf.Abs(h - h1) * 102f), 1, 14);
            Vector2[] at = new Vector2[n];
            float[] hs = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (!HerAt(f * 2f - 0.5f * i / n, out x1, out y1, out h1)) { n = i; break; }
                at[i] = new Vector2(r.x + r.width * x1, r.y + r.height * y1);
                hs[i] = r.height * h1;
            }
            if (n > 0) DrawHerAt(f, at, hs, n, h);
        }

        private void DrawHerAt(float f, Vector2[] places, float[] sizes, int steps, float share)
        {
            Vector2 c = places[0];
            float h = sizes[0];
            const float alpha = 1f;
            if (c.x - h * 0.60f > UI.screenWidth) return;
            float dark = Ease(Phase(share, 0.62f, 1.25f)), lit = 1f - 0.86f * dark;
            // the sword and the arms give way to the big sword; the rim of light keeps its width while she grows
            float sword = alpha * (1f - Ease(Phase(f, 54f, 56.2f))), ha = alpha * (1f - Ease(Phase(share, 0.80f, 1.30f))), rw = Mathf.Min(1f, 0.62f / Mathf.Max(share, 0.01f));
            Texture me = Portrait(Rot4.West);
            if (me != null && me.filterMode != FilterMode.Bilinear) me.filterMode = FilterMode.Bilinear;
            Bone[] m = RigBones(f);
            Vector2[] net = RigBend(m);
            System.Func<Vector2, Vector2> P = delegate(Vector2 v) { return c + v * h; };
            Vector2 pt, mouth; float at, ang, k;
            SheathPose(f, m, out pt, out at, out ang, out k, out mouth);
            float len = SwordLen * h, q = len / 1.18f;
            Vector2 sr = At(m[CHEST], -0.055f, 0.035f), sl = At(m[CHEST], 0.085f, 0.045f);
            Vector2 hr = pt + Dir(ang) * ((GripS - at) * 1.2658f * SwordLen / 1.18f * k), hl = mouth + Dir(SheathAng) * 0.075f;
            Vector2 er = Elbow(sr, ref hr, 0.245f, 0.245f, f < 62f ? -1f : 1f), el = Elbow(sl, ref hl, 0.150f, 0.150f, -1f);
            float lum = 0.78f;
            if (caster.story != null) { Color sk = caster.story.SkinColor; lum = Mathf.Clamp(0.3f * sk.r + 0.59f * sk.g + 0.11f * sk.b, 0.25f, 0.88f); }
            Color sleeve = new Color(0.290f * lit, 0.259f * lit, 0.314f * lit), skin = new Color(lum * lit, lum * 0.93f * lit, lum * 0.95f * lit);
            // in her own picture: hp pixels are her height, mid is her middle
            const float hp = HerRes / HerBox;
            Vector2 mid = new Vector2(HerRes * 0.5f, HerRes * 0.5f);
            Vector2 slP = mid + sl * hp, elP = mid + el * hp, hlP = mid + hl * hp, srP = mid + sr * hp, erP = mid + er * hp, hrP = mid + hr * hp;
            // the red rim at her back and a thin line in front (dark, red when she is a dark shape); then herself, grey with a
            // breath of her own colours. Every layer is solid in its own picture: nothing may shine through her
            Compose(delegate
            {
                RigDraw(me, net, mid + new Vector2(0.016f, -0.004f) * hp * rw, hp, new Color(1f - 0.45f * dark, 0.12f * (1f - 0.45f * dark), 0.22f * (1f - 0.45f * dark), 1f), false);
                RigDraw(me, net, mid + new Vector2(-0.007f, -0.002f) * hp * rw, hp, Color.Lerp(new Color(0.10f, 0f, 0.02f), new Color(0.95f, 0.07f, 0.15f), dark), false);
            });
            Lay(places, sizes, steps, alpha, 1f);
            Compose(delegate { RigDraw(me, net, mid, hp, Color.white, true); });
            Lay(places, sizes, steps, alpha, lit);
            Compose(delegate { RigPlain(me, net, mid, hp); });
            Lay(places, sizes, steps, 0.30f * alpha, lit);
            if (ha > 0.01f)
            {
                Compose(delegate { DrawArm(slP, elP, hlP, hp, sleeve, skin, false, 1f); DrawArm(srP, erP, hrP, hp, sleeve, skin, false, 1f); });
                Lay(places, sizes, steps, ha, 1f);
            }
            // the light along the blade, so that it can be read from far away
            bool inside = f >= 53f;
            Vector2 b0 = P(pt) + Dir(ang) * ((0.20f - at) * 1.2658f * q * k), b1 = P(pt) + Dir(ang) * (((inside ? at : TipS) - at) * 1.2658f * q * k);
            float bl = (b1 - b0).magnitude, shine = sword * (1f - dark) * Mathf.Clamp01(bl / (0.12f * h));
            Rect wide = Box((b0 + b1) * 0.5f, bl * 1.30f, 0.110f * h), thin = Box((b0 + b1) * 0.5f + Dir(ang + 90f) * 0.006f * h, bl * 1.30f, 0.022f * h);
            if (bl > 2f) Rotated(wide, ang, delegate { AddTint(wide, AcheronUltTex.Glow, new Color(1f, 0.10f, 0.20f), shine); });
            Texture scab = AcheronUltTex.CutScabbard;
            float os = FitAt(fitSheath, MouthS);
            Vector2 mouthS = P(mouth) - Dir(SheathAng - 90f) * os * q;
            if (!inside) DrawSwordPart(scab, mouthS, MouthS, SheathAng, len, MouthS - 0.006f, 1f, sword, os);
            if (f > 42f && f < 53f)
                for (int g = 8; g >= 1; g--)                                           // a short even trail while it moves fast
                {
                    Vector2 gp, gm; float gt, gn, gk;
                    SheathPose(f - g * 0.17f, RigBones(f - g * 0.17f), out gp, out gt, out gn, out gk, out gm);
                    float moved = Mathf.Clamp01(Mathf.Abs(gn - ang) / (2.2f * g));
                    if (moved < 0.02f || gt != MouthS) continue;
                    DrawSwordAt(AcheronUltTex.Katana, P(gp), MouthS, gn, len, gk, 0.15f * moved * alpha * (1f - g / 9f));
                }
            if (inside)
            {
                // only what is still outside is drawn: from the pommel to the point that lies in the mouth
                DrawSwordPart(AcheronUltTex.Katana, P(pt), at, ang, len, 0f, at, sword, FitAt(fitBlade, at));
                DrawSwordPart(scab, mouthS, MouthS, SheathAng, len, MouthS - 0.006f, 1f, sword, os);
            }
            else DrawSwordAt(AcheronUltTex.Katana, P(pt), MouthS, ang, len, k, alpha);
            if (bl > 2f) Rotated(thin, ang, delegate { AddTint(thin, AcheronUltTex.Glow, new Color(1f, 0.62f, 0.70f), 0.95f * shine); });
            if (ha > 0.01f)
            {
                Compose(delegate { DrawArm(slP, elP, hlP, hp, sleeve, skin, true, 1f); DrawArm(srP, erP, hrP, hp, sleeve, skin, true, 1f); });
                Lay(places, sizes, steps, ha, 1f);
            }
            // light at the mouth and at the tip: it answers every stop and fades, nothing flickers
            float glow = 0.10f * Phase(f, 50f, 53f) + 0.35f * Jolt(f, 53f, 1.2f, 2f);
            AddTint(Around(P(mouth), len * 0.32f), AcheronUltTex.Glow, new Color(1f, 0.1f, 0.18f), glow * sword);
            for (int i = 0; i < StopF.Length; i++)
            {
                float e = f - StopF[i];
                if (e < 0f || e > 4f) continue;
                float fd = (1f - Phase(e, 0f, 4f)) * Mathf.Clamp01(e / 0.5f);
                Vector2 tip = i < 1 ? P(pt) + Dir(ang) * ((TipS - at) * 1.2658f * q * k) : P(mouth);
                Rect g1 = Box(tip, len * 0.30f, h * 0.030f), g2 = Box(tip, len * 0.17f, h * 0.024f);
                Rotated(g1, ang + 90f, delegate { AddTint(g1, AcheronUltTex.Flare, new Color(1f, 0.72f, 0.76f), 0.85f * fd * alpha); });
                Rotated(g2, ang, delegate { AddTint(g2, AcheronUltTex.Flare, new Color(1f, 0.72f, 0.76f), 0.5f * fd * alpha); });
            }
        }
    }
}
