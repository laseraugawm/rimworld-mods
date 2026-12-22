// Acheron's Blade and Coat - the Dream ultimate's blade in three dimensions.
//  On the Dream's stage her katana is a real 3D model (AcheronBladeModel.cs, made by tools/blade3d/make_blade.py): a long,
//  slightly curved red blade with a silver hilt and a winged guard. Every frame its vertices are turned to where she holds
//  it, lit, looked at through the stage camera and drawn as triangles, the far ones first; the outline gets a soft rim one
//  pixel wide. Parts behind her card are drawn before her, the rest over her, so the blade passes round her body.
//  v26 (user: the sword should not look 3D or be lit up, no electric look): it is shaded flat, in two tones like the
//  rest of the picture (no specular, no rim light), with a soft dark outline like the pawns' own; there is no glow
//  round it but a faint red breath, and only now and then a spark leaves its edge for an instant.
//  How she holds it (all in her card's frame: x where she faces, y up, z toward the viewer):
//    blade   the blade's angle in the card's plane (degrees, 0 = where she faces, 90 = up)
//    yaw     how far it leaves that plane: + toward the viewer, - away into the picture
//    edge    turned about its own axis: 0 edge down, 0.5 edge away from the viewer, 1 edge up (while it swings the edge
//            turns by itself to lead the cut)
//    hx hy hz   her hand, moved from where it rests by her chest
//  Off the stage (the opening on the field, the other skills) the flat katana picture is drawn as before.
using System;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    public partial class AcheronSlashFx
    {
        private static readonly Batch blade3B = new Batch(), blade3BackB = new Batch();
        private static Mesh blade3Mesh, blade3BackMesh;
        private static Material blade3Mat;
        private static bool blade3Tried;
        private static readonly Vector3[] b3P = new Vector3[BladeModel.VertexCount];
        private static readonly Vector2[] b3S = new Vector2[BladeModel.VertexCount];
        private static readonly float[] b3Shade = new float[BladeModel.VertexCount];
        private static readonly bool[] b3Front = new bool[BladeModel.TriangleCount];
        private static readonly float[] b3Key = new float[BladeModel.TriangleCount + BladeModel.EdgeCount];
        private static readonly int[] b3Item = new int[BladeModel.TriangleCount + BladeModel.EdgeCount];

        private static bool Blade3Ready
        {
            get
            {
                if (blade3Mat != null) return true;
                if (blade3Tried) return false;
                blade3Tried = true;
                if (AcheronShaders.SpriteShader == null) return false;
                Texture2D tex = ContentFinder<Texture2D>.Get("Things/Acheron/Fx/BladeHF", false);
                if (tex == null) { Log.Warning("[Acheron] the blade's texture (Things/Acheron/Fx/BladeHF) is missing; the flat katana is drawn instead."); return false; }
                tex.wrapMode = TextureWrapMode.Clamp;
                blade3Mat = Sprite(tex, false);
                return true;
            }
        }
        private static void EmitBlade3Back() { Emit(blade3BackB, ref blade3BackMesh, blade3Mat); }
        private static void EmitBlade3() { Emit(blade3B, ref blade3Mesh, blade3Mat); }

        private partial class Dream
        {
            /// <summary>How she holds the blade, in her card's frame.</summary>
            private struct BladePose { public Vector3 hand, dir, edge; }

            /// <summary>How far the blade leaves her card's plane (degrees; + toward the viewer). An older direction's
            /// "reach" (the blade drawn shorter) counts as pointing away.</summary>
            private float BladeYaw(float tau)
            {
                Act a = Cur;
                float sh = Mathf.Clamp(a.shorten.At(tau), 0f, 0.97f);
                return a.yaw.At(tau) - Mathf.Acos(1f - sh) * Mathf.Rad2Deg;
            }
            private Vector3 BladeDirCard(float tau)
            {
                float th = BladeAng(tau) * Mathf.Deg2Rad, ps = BladeYaw(tau) * Mathf.Deg2Rad, c = Mathf.Cos(ps);
                return new Vector3(c * Mathf.Cos(th), c * Mathf.Sin(th), Mathf.Sin(ps));
            }
            private Vector3 HandCard(float tau)
            {
                Act a = Cur; Vector2 h = Hand(tau);
                return new Vector3(h.x + a.hx.At(tau), h.y + a.hy.At(tau), 0.05f + a.hz.At(tau));
            }
            private BladePose PoseCard(float tau)
            {
                Vector3 d = BladeDirCard(tau);
                float th = BladeAng(tau) * Mathf.Deg2Rad;
                Vector3 e0 = new Vector3(Mathf.Sin(th), -Mathf.Cos(th), 0f), n0 = Vector3.Cross(d, e0);
                float rho = Cur.edge.At(tau) * Mathf.PI;
                Vector3 e = e0 * Mathf.Cos(rho) + n0 * Mathf.Sin(rho);
                // while it swings the edge leads: turned toward where the blade is going, the faster the more
                const float h = 1f / 120f;
                Vector3 dd = BladeDirCard(tau + h) - BladeDirCard(tau - h);
                dd -= d * Vector3.Dot(dd, d);
                float w = dd.magnitude / (2f * h);
                if (w > 3f)
                {
                    Vector3 el = dd.normalized;
                    float delta = Mathf.Atan2(Vector3.Dot(Vector3.Cross(e, el), d), Vector3.Dot(e, el)) * Smooth((w - 3f) / 9f);
                    e = e * Mathf.Cos(delta) + Vector3.Cross(d, e) * Mathf.Sin(delta);
                }
                return new BladePose { hand = HandCard(tau), dir = d, edge = e.normalized };
            }
            /// <summary>How far the guard sits from her hand along the blade (the 3D blade's hilt is short).</summary>
            private float GripOff3(float tau) { return GripOff(tau) * (0.2f / 0.3f); }
            /// <summary>A point of her card's frame on the stage.</summary>
            private Vector3 ToStage(Vector3 q) { return HerAnchor + cR * (Flip * q.x) + Vector3.up * q.y + Vector3.Cross(Vector3.up, cR) * q.z; }
            /// <summary>Her hand, the guard and a point of the blade (k: 0 the guard .. 1 the tip) on the stage.</summary>
            private Vector3 HandW(float tau) { return ToStage(HandCard(tau)); }
            private Vector3 BladeW(float tau, float k) { BladePose p = PoseCard(tau); return ToStage(p.hand + p.dir * (GripOff3(tau) + DBlade * k)); }
            /// <summary>The cutting edge's direction on the stage (for the track).</summary>
            private Vector3 EdgeW(float tau) { BladePose p = PoseCard(tau); return cR * (Flip * p.edge.x) + Vector3.up * p.edge.y + Vector3.Cross(Vector3.up, cR) * p.edge.z; }

            /// <summary>Her blade on the stage, as a lit 3D model; reflection: its image in the water.</summary>
            private void Blade3D(float y, bool reflection)
            {
                if (!Blade3Ready) return;
                float tau = Tau;
                float endA = ph == Ph.Finale ? 1f - Smooth((pt - 3.2f) / 0.3f) : 1f;
                float outA = Cur.out_.At(tau) * endA * Vis(tau);
                if (outA <= 0.01f) return;
                BladePose p = PoseCard(tau);
                Vector3 X = cR * Flip, Y = Vector3.up, Z = Vector3.Cross(Vector3.up, cR), anchor = HerAnchor;
                Vector3 d = X * p.dir.x + Y * p.dir.y + Z * p.dir.z;
                Vector3 bk = -(X * p.edge.x + Y * p.edge.y + Z * p.edge.z);      // the model's +y: the blade's back
                Vector3 n = Vector3.Cross(d, bk);                                // the model's +z: across the flat
                Vector3 g = anchor + X * p.hand.x + Y * p.hand.y + Z * p.hand.z + d * GripOff3(tau);
                Vector3 key = (-cF * 0.55f + cU * 0.65f - cR * 0.5f).normalized, hole = bhDir;
                float[] P = BladeModel.Pos, Nn = BladeModel.Nrm, Gl = BladeModel.Glow, U = BladeModel.Uv;
                int nv = BladeModel.VertexCount;
                Color tint = reflection ? new Color(0.6f, 0.6f, 0.66f, outA * 0.42f) : new Color(1f, 1f, 1f, outA);
                for (int i = 0; i < nv; i++)
                {
                    int j = i * 3;
                    Vector3 w = g + d * P[j] + bk * P[j + 1] + n * P[j + 2];
                    Vector3 nw = d * Nn[j] + bk * Nn[j + 1] + n * Nn[j + 2];
                    Vector3 view = (cPos - w).normalized;
                    float diff = Mathf.Max(0f, Vector3.Dot(nw, key));
                    float back = Mathf.Max(0f, Vector3.Dot(nw, hole));
                    // flat, two tones (a soft step between lit and shade), a little of the hole's light on the back; the red
                    // blade itself stays nearly flat (it is a colour, not a mirror)
                    float cel = Smooth((diff + 0.12f * back - 0.22f) / 0.16f);
                    float lit = Mathf.Lerp(Mathf.Lerp(0.66f, 0.9f, cel), Mathf.Lerp(0.84f, 0.97f, cel), Gl[i]);
                    if (reflection)
                    {
                        float hgt = w.y;
                        w.y = -hgt * 0.92f;
                        w += cR * (0.03f * Mathf.Sin(hgt * 8f + t * 3f) + 0.012f * Mathf.Sin(hgt * 23f - t * 5f));
                        lit *= Mathf.Clamp01(1f - hgt / 2.6f);
                    }
                    b3Shade[i] = Mathf.Min(lit, 1f);
                    b3P[i] = w; b3S[i] = Proj(w);
                }
                // the triangles that face the camera, by how far they are
                int[] T = BladeModel.Tri;
                int nt = BladeModel.TriangleCount, items = 0;
                float sgn = reflection ? -1f : 1f;
                for (int k = 0; k < nt; k++)
                {
                    Vector3 A = b3P[T[k * 3]], B = b3P[T[k * 3 + 1]], C = b3P[T[k * 3 + 2]];
                    Vector3 mid = (A + B + C) * (1f / 3f);
                    bool front = Vector3.Dot(Vector3.Cross(B - A, C - A), mid - cPos) * sgn < 0f;
                    b3Front[k] = front;
                    if (!front) continue;
                    b3Key[items] = Vector3.Dot(mid - cPos, cF); b3Item[items] = k; items++;
                }
                int[] E = BladeModel.Edge;
                if (!reflection)
                    for (int k = 0; k < BladeModel.EdgeCount; k++)
                    {
                        int t0 = E[k * 8 + 3], t1 = E[k * 8 + 7];
                        bool f0 = b3Front[t0], f1 = t1 >= 0 && b3Front[t1];
                        if (f0 == f1) continue;                                   // inside the picture, or wholly turned away
                        Vector3 m2 = (b3P[E[k * 8]] + b3P[E[k * 8 + 1]]) * 0.5f;
                        b3Key[items] = Vector3.Dot(m2 - cPos, cF) - 0.002f; b3Item[items] = -1 - k; items++;
                    }
                Array.Sort(b3Key, b3Item, 0, items);
                float px = 2f * HalfH / Mathf.Max(Screen.height, 1) * 2.2f;      // the soft dark outline's width on the map
                for (int q = items - 1; q >= 0; q--)
                {
                    int it = b3Item[q];
                    if (it >= 0)
                    {
                        int a = T[it * 3], b = T[it * 3 + 1], c = T[it * 3 + 2];
                        Vector3 mid = (b3P[a] + b3P[b] + b3P[c]) * (1f / 3f);
                        Batch bt = reflection || Vector3.Dot(mid - anchor, Z) < -0.03f ? blade3BackB : blade3B;
                        int k0 = bt.v.Count;
                        B3Vertex(bt, a, y, tint, 1f, Vector2.zero); B3Vertex(bt, b, y, tint, 1f, Vector2.zero); B3Vertex(bt, c, y, tint, 1f, Vector2.zero);
                        bt.i.Add(k0); bt.i.Add(k0 + 1); bt.i.Add(k0 + 2);
                    }
                    else
                    {
                        int k = -1 - it, o = b3Front[E[k * 8 + 3]] ? k * 8 : k * 8 + 4;
                        int a = E[o], b = E[o + 1], c = E[o + 2];
                        Vector2 dir = b3S[b] - b3S[a]; float len = dir.magnitude;
                        if (len < 1e-6f) continue;
                        Vector2 nr = new Vector2(-dir.y, dir.x) / len;
                        if (Vector2.Dot(nr, b3S[c] - b3S[a]) > 0f) nr = -nr;     // away from its triangle
                        nr *= px;
                        Vector3 mid = (b3P[a] + b3P[b]) * 0.5f;
                        Batch bt = Vector3.Dot(mid - anchor, Z) < -0.03f ? blade3BackB : blade3B;
                        int k0 = bt.v.Count;
                        // the outline: ink at the silhouette, gone a little over two pixels out (like the pawns' outlines)
                        Color ink = new Color(0.05f, 0.025f, 0.04f, tint.a * 0.92f);
                        B3Ink(bt, a, y, ink, Vector2.zero); B3Ink(bt, b, y, ink, Vector2.zero); B3Ink(bt, b, y, new Color(ink.r, ink.g, ink.b, 0f), nr); B3Ink(bt, a, y, new Color(ink.r, ink.g, ink.b, 0f), nr);
                        bt.i.Add(k0); bt.i.Add(k0 + 1); bt.i.Add(k0 + 2); bt.i.Add(k0); bt.i.Add(k0 + 2); bt.i.Add(k0 + 3);
                    }
                }
                if (reflection || ph == Ph.Intro) return;

                // v26 no glow on the steel: only a faint red breath close to it (it is the Dream's blade, not a lamp), and
                // now and then a spark that leaves the edge for an instant - a white-hot point that eases out, two or three
                // sparks flicked off it that arc and cool, all of it gone in about a fifth of a second. Never a flicker:
                // each lives once, eased in and out; the gaps between them are irregular (two grids of slots, some empty).
                Vector3 tipW = g + d * BladeModel.Len, midW = g + d * (BladeModel.Len * 0.55f);
                float sc = Scale(Depth(midW));
                Vector2 a2 = Proj(g + d * 0.1f), b2 = Proj(tipW);
                float seen = Mathf.Clamp01((b2 - a2).magnitude / (0.45f * sc));        // pointing at us or away: little of it shows
                float behind = Vector3.Dot(midW - anchor, Z) < -0.05f ? 0.45f : 1f;
                float ga = outA * seen * behind;
                Strip(glow, a2, b2, 0.05f * sc, new Color(1f, 0.06f, 0.14f, 0.09f * ga), y, 0, true);
                float[] L = BladeModel.EdgeLine;
                int nl = L.Length / 2;
                for (int s = 0; s < 2; s++)
                {
                    const float Slot = 1.35f;
                    float tt = t + s * 0.67f;
                    int si = Mathf.FloorToInt(tt / Slot);
                    float h1 = Hash01(si * 7 + s * 131 + 1), h2 = Hash01(si * 7 + s * 131 + 2), h3 = Hash01(si * 7 + s * 131 + 3);
                    if (h3 < 0.4f) continue;                                         // some slots have none
                    float age = tt - (si + 0.1f + 0.75f * h1) * Slot;
                    if (age < 0f || age > 0.24f) continue;
                    float fk = (0.4f + 0.55f * h2) * (nl - 1);
                    int i0 = Mathf.Clamp(Mathf.FloorToInt(fk), 0, nl - 2); float fr = fk - i0;
                    float ex = Mathf.Lerp(L[i0 * 2], L[i0 * 2 + 2], fr), ey = Mathf.Lerp(L[i0 * 2 + 1], L[i0 * 2 + 3], fr);
                    Vector3 pw = g + d * ex + bk * ey;
                    float pa = Smooth(age / 0.012f) * (1f - Smooth((age - 0.02f) / 0.085f)) * outA * behind;
                    if (pa > 0.01f) Dot(glow, Proj(pw), (0.045f + 0.035f * (1f - Smooth(age / 0.1f))) * sc, new Color(1f, 0.93f, 0.86f, 0.85f * pa), y, 3);
                    // the sparks: off the edge (-bk), a little up and along the blade, braking and falling
                    for (int k = 0; k < 3; k++)
                    {
                        float hk = Hash01(si * 17 + s * 59 + k * 5 + 7), hj = Hash01(si * 23 + s * 41 + k * 3 + 11);
                        if (k == 2 && hk < 0.5f) continue;
                        float life = 0.12f + 0.1f * hj, ka = age - 0.008f * k;
                        if (ka <= 0f || ka > life) continue;
                        Vector3 v0 = (-bk * (0.7f + 0.5f * hk) + Vector3.up * (0.35f + 0.5f * hj) + d * (hk - 0.4f) * 0.9f) * (1.1f + 0.9f * hj);
                        System.Func<float, Vector3> at = q => pw + v0 * ((1f - Mathf.Exp(-6f * q)) / 6f) + Vector3.down * (1.6f * q * q);
                        float heat = 1f - Smooth(ka / life);
                        float al = Smooth(ka / 0.01f) * heat * outA * behind;
                        if (al < 0.01f) continue;
                        Vector2 h = Proj(at(ka)), tl = Proj(at(Mathf.Max(0f, ka - 0.03f)));
                        Color col = Color.Lerp(new Color(1f, 0.3f, 0.26f), new Color(1f, 0.92f, 0.84f), heat * heat);
                        Strip(glow, tl, h, (0.007f + 0.006f * heat) * sc, new Color(col.r, col.g, col.b, 0.9f * al), y, 0, true);
                    }
                }
            }

            private static float Hash01(int n) { return Mathf.Repeat(Mathf.Sin(n * 12.9898f + 78.233f) * 43758.5453f, 1f); }

            /// <summary>An outline vertex: its own colour (ink), not the texture's.</summary>
            private static void B3Ink(Batch bt, int i, float y, Color col, Vector2 off)
            {
                Vector2 m = b3S[i] + off;
                bt.v.Add(new Vector3(m.x, y, m.y));
                bt.u.Add(new Vector2(BladeModel.Uv[i * 2], BladeModel.Uv[i * 2 + 1]));
                bt.c.Add(col);
            }

            private static void B3Vertex(Batch bt, int i, float y, Color tint, float alpha, Vector2 off)
            {
                Vector2 m = b3S[i] + off; float s = b3Shade[i];
                bt.v.Add(new Vector3(m.x, y, m.y));
                bt.u.Add(new Vector2(BladeModel.Uv[i * 2], BladeModel.Uv[i * 2 + 1]));
                bt.c.Add(new Color(tint.r * s, tint.g * s, tint.b * s, tint.a * alpha));
            }
        }
    }
}
