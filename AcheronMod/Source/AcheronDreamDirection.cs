// Acheron's Blade and Coat - the Dream ultimate's direction file: the first attack played from a hand-written timeline.
//  Where it is read from (the first that exists wins):
//    <save-data folder>/AcheronDirection/first_attack.json
//    <mod folder>/Direction/first_attack.json
//  Made with Direction/direction_editor.html (open it in a browser). It is read again whenever the first attack starts, so
//  a saved change shows on the next cast. If it is missing or cannot be read, the built-in first attack plays.
//  What it holds:
//    length                   seconds the first attack lasts
//    pose[]   t x z ox lift lean crouch turn blade yaw edge hx hy hz back show after reverse ease   her place on the stage (x toward them, z depth),
//             her body (turn: its width, 1 whole, toward 0 turning away, over 1 stretched), the blade (AcheronBlade3D.cs), her hand
//    camera[] t pos[3] look[3] fov holeX holeSize ease  the virtual camera; holeX = where the black hole stands across the view
//    fx[]     type t ...      cues: bladeTrail, arc, lines, flare, burst, strike, redFlash, whiteFlash, shake, grade
//             grade: neg (s of negative), bw (s of black and white), hold (s of grey), fade (s back to colour) - over
//             everything of the Dream, her and the creatures included (Acheron/DreamGrade); it runs with the clip too
//  ease: smooth, out, in, linear, back, hold (holds the previous value until the key, then jumps: a cut).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    public partial class AcheronSlashFx
    {
        private class DirPose { public float t, x, z, ox, lift, lean, crouch, blade, back, rev, edge, reach, yaw, hx, hy, hz, turn, show, after, run; public int ease; }
        private class DirCam { public float t, fov, holeX, holeSize, roll; public Vector3 pos, look; public int ease; }
        private class DirFx
        {
            public string type; public float t; public Dictionary<string, object> p;
            public float F(string k, float d) { object o; return p.TryGetValue(k, out o) && o is double ? (float)(double)o : d; }
            public bool B(string k, bool d) { object o; return p.TryGetValue(k, out o) && o is bool ? (bool)o : d; }
        }
        private class Direction { public float len = 1.1f; public readonly List<DirPose> pose = new List<DirPose>(); public readonly List<DirCam> cam = new List<DirCam>(); public readonly List<DirFx> fx = new List<DirFx>(); }

        // the directed attacks: 0 = the first (first_attack.json, clip a1_*), 1 = the second (second_attack.json, clip a2_*)
        private static readonly string[] DirFile = { "first_attack.json", "second_attack.json" }, ClipName = { "a1", "a2" };
        private static readonly Direction[] direction = new Direction[2]; private static readonly string[] directionPath = new string[2];
        private static readonly DateTime[] directionTime = new DateTime[2]; private static readonly bool[] directionBad = new bool[2];

        /// <summary>The direction for the first attack, read again if the file changed; null when there is none (or it is broken).</summary>
        private static readonly string[] directionSha1 = new string[2];      // of the direction file in use (the pre-rendered clip must match it)
        private static Direction LoadDirection(int which = 0)
        {
            if (which < 0 || which > 1) return null;
            string path = null;
            try
            {
                string a = Path.Combine(Path.Combine(GenFilePaths.SaveDataFolderPath, "AcheronDirection"), DirFile[which]);
                if (File.Exists(a)) path = a;
                else
                    foreach (ModContentPack m in LoadedModManager.RunningModsListForReading)
                        if (m.assemblies != null && m.assemblies.loadedAssemblies.Contains(typeof(AcheronSlashFx).Assembly))
                        {
                            string b = Path.Combine(Path.Combine(m.RootDir, "Direction"), DirFile[which]);
                            if (File.Exists(b)) path = b;
                            break;
                        }
            }
            catch (Exception e) { Log.WarningOnce("[Acheron] direction file lookup failed: " + e.Message, 7718402); }
            if (path == null) { direction[which] = null; directionPath[which] = null; return null; }
            DateTime wt = File.GetLastWriteTimeUtc(path);
            if (path == directionPath[which] && wt == directionTime[which]) return directionBad[which] ? null : direction[which];
            directionPath[which] = path; directionTime[which] = wt;
            try
            {
                byte[] raw = File.ReadAllBytes(path);
                Direction dd = direction[which] = ParseDirection(Encoding.UTF8.GetString(raw));
                using (var sha = System.Security.Cryptography.SHA1.Create()) directionSha1[which] = BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", "").ToLowerInvariant();
                directionBad[which] = false;
                Log.Message("[Acheron] direction loaded: " + path + " (" + dd.pose.Count + " poses, " + dd.cam.Count + " camera keys, " + dd.fx.Count + " cues, " + dd.len.ToString("0.00") + " s)");
            }
            catch (Exception e)
            {
                direction[which] = null; directionBad[which] = true;
                Log.Warning("[Acheron] direction file " + path + " could not be read (" + e.Message + "); the built-in attack plays.");
            }
            return direction[which];
        }

        private static int EaseCode(object o)
        {
            switch (o as string)
            {
                case "out": return 1;
                case "in": return 2;
                case "linear": return 3;
                case "back": return 4;
                case "hold": case "cut": return 5;
                default: return 0;
            }
        }
        private static float Num(Dictionary<string, object> d, string k, float def) { object o; return d.TryGetValue(k, out o) && o is double ? (float)(double)o : def; }
        private static Vector3 Vec(Dictionary<string, object> d, string k, Vector3 def)
        {
            object o; List<object> l;
            if (!d.TryGetValue(k, out o) || (l = o as List<object>) == null || l.Count < 3) return def;
            return new Vector3((float)(double)l[0], (float)(double)l[1], (float)(double)l[2]);
        }

        private static Direction ParseDirection(string text)
        {
            var root = JParse(text) as Dictionary<string, object>;
            if (root == null) throw new FormatException("the file is not a JSON object");
            Direction d = new Direction { len = Mathf.Clamp(Num(root, "length", 1.1f), 0.2f, 8f) };
            object o;
            if (root.TryGetValue("pose", out o) && o is List<object>)
                foreach (object e in (List<object>)o)
                {
                    var k = e as Dictionary<string, object>; if (k == null) continue;
                    d.pose.Add(new DirPose { t = Num(k, "t", 0f), x = Num(k, "x", 0f), z = Num(k, "z", 0f), ox = Num(k, "ox", 0f), lift = Num(k, "lift", 0f), lean = Num(k, "lean", 0f),
                                             crouch = Num(k, "crouch", 1f), blade = Num(k, "blade", 0f), back = Num(k, "back", 0f), rev = Num(k, "reverse", 0f), edge = Num(k, "edge", 0f), reach = Num(k, "reach", 1f),
                                             yaw = Num(k, "yaw", 0f), hx = Num(k, "hx", 0f), hy = Num(k, "hy", 0f), hz = Num(k, "hz", 0f), turn = Num(k, "turn", 1f), show = Num(k, "show", 1f), after = Num(k, "after", 0f), run = Num(k, "run", 0f), ease = EaseCode(k.TryGetValue("ease", out o) ? o : null) });
                }
            if (root.TryGetValue("camera", out o) && o is List<object>)
                foreach (object e in (List<object>)o)
                {
                    var k = e as Dictionary<string, object>; if (k == null) continue;
                    d.cam.Add(new DirCam { t = Num(k, "t", 0f), pos = Vec(k, "pos", new Vector3(-2.7f, 0.5f, -2.2f)), look = Vec(k, "look", new Vector3(6f, 1.05f, 1f)), fov = Mathf.Clamp(Num(k, "fov", 40f), 5f, 120f),
                                           holeX = Num(k, "holeX", 0.8f), holeSize = Mathf.Clamp(Num(k, "holeSize", 22f), 1f, 80f), roll = Num(k, "roll", 0f), ease = EaseCode(k.TryGetValue("ease", out o) ? o : null) });
                }
            if (root.TryGetValue("fx", out o) && o is List<object>)
                foreach (object e in (List<object>)o)
                {
                    var k = e as Dictionary<string, object>; if (k == null) continue;
                    d.fx.Add(new DirFx { type = k.TryGetValue("type", out o) ? o as string : null, t = Num(k, "t", 0f), p = k });
                }
            d.pose.Sort((a, b) => a.t.CompareTo(b.t));
            d.cam.Sort((a, b) => a.t.CompareTo(b.t));
            d.fx.Sort((a, b) => a.t.CompareTo(b.t));
            if (d.pose.Count == 0) throw new FormatException("no pose keys");
            return d;
        }

        // ---------------------------------------------------------------- a small JSON reader (objects, arrays, numbers, strings, true/false/null)
        private static object JParse(string s) { int i = 0; object v = JVal(s, ref i); JWs(s, ref i); if (i < s.Length) throw JErr(s, i, "end of file"); return v; }
        private static void JWs(string s, ref int i) { while (i < s.Length && (char.IsWhiteSpace(s[i]) || s[i] == '﻿')) i++; }
        private static FormatException JErr(string s, int i, string want)
        {
            int line = 1; for (int k = 0; k < i && k < s.Length; k++) if (s[k] == '\n') line++;
            return new FormatException("line " + line + ": expected " + want);
        }
        private static object JVal(string s, ref int i)
        {
            JWs(s, ref i);
            if (i >= s.Length) throw JErr(s, i, "a value");
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>(); i++; JWs(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; return d; }
                while (true)
                {
                    JWs(s, ref i);
                    if (i >= s.Length || s[i] != '"') throw JErr(s, i, "a \"name\"");
                    string key = (string)JVal(s, ref i);
                    JWs(s, ref i); if (i >= s.Length || s[i] != ':') throw JErr(s, i, "':'"); i++;
                    d[key] = JVal(s, ref i);
                    JWs(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == '}') { i++; return d; }
                    throw JErr(s, i, "',' or '}'");
                }
            }
            if (c == '[')
            {
                var l = new List<object>(); i++; JWs(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(JVal(s, ref i));
                    JWs(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == ']') { i++; return l; }
                    throw JErr(s, i, "',' or ']'");
                }
            }
            if (c == '"')
            {
                var sb = new StringBuilder(); i++;
                while (i < s.Length && s[i] != '"')
                {
                    if (s[i] == '\\' && i + 1 < s.Length)
                    {
                        char e = s[++i];
                        if (e == 'u' && i + 4 < s.Length) { sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 5; continue; }
                        sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e == 'r' ? '\r' : e); i++;
                    }
                    else sb.Append(s[i++]);
                }
                if (i >= s.Length) throw JErr(s, i, "'\"'");
                i++; return sb.ToString();
            }
            if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            double v;
            if (i == st || !double.TryParse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) throw JErr(s, st, "a number");
            return v;
        }

        // ---------------------------------------------------------------- the dream plays it
        private partial class Dream
        {
            private Direction d1;                                   // this first attack's direction (null: the built-in one)
            private readonly Track d1x = new Track(), d1z = new Track(), d1rev = new Track();
            /// <summary>How far the hilt sits from her hand: 0.3 held normally, about 0 held reversed (the blade leaves the bottom of her fist).</summary>
            private float GripOff(float tau) { return d1 != null && attack < 2 && ph == Ph.Attack ? Mathf.Lerp(0.3f, -0.02f, Mathf.Clamp01(d1rev.At(tau))) : 0.3f; }
            private bool[] d1Fired = new bool[0];
            // the grade of the strongest hit (cue "grade"): when it began on the Dream's clock, and its four spans
            private float gradeAt = -1f, gNeg, gBw, gHold, gFade;
            /// <summary>The grade now: x = negative, y = black and white, z = grey (the red light keeps its colour). All
            /// hard cuts but the grey's return, which eases out (an impact frame, then the colour seeps back).</summary>
            private Vector3 GradeNow()
            {
                if (gradeAt < 0f) return Vector3.zero;
                float k = t - gradeAt;
                if (k < 0f) return Vector3.zero;
                if (k < gNeg) return new Vector3(1f, 0f, 0f);
                k -= gNeg;
                if (k < gBw) return new Vector3(0f, 1f, 0f);
                k -= gBw;
                if (k < gHold) return new Vector3(0f, 0f, 1f);
                k -= gHold;
                float q = Mathf.Clamp01(k / Mathf.Max(gFade, 1e-3f));
                if (q >= 1f) { gradeAt = -1f; return Vector3.zero; }
                q = 1f - q; return new Vector3(0f, 0f, q * q * (3f - 2f * q));
            }
            /// <summary>The Dream's katana: the same size as in the ultimate's draw (AcheronPrep), not the field technique's.</summary>
            private const float DSword = 1.18f;
            private const float DThin = 0.68f;                 // the blade drawn slimmer: keen, not heavy
            private const float DBlade = DSword * 1.12f;       // from the grip to the real tip of the texture's blade

            // ---- the pre-rendered clip of the first attack (AcheronDreamClip.cs)
            private DreamClip clip; private int clipTried = -1, clipFor = -1;
            /// <summary>The first attack (and the wait before it) is shown from the clip.</summary>
            private bool ClipOn { get { return clip != null && !clip.Failed && attack == clipFor && (ph == Ph.Wait || (ph == Ph.Attack && d1 != null)); } }
            /// <summary>This attack is played from a direction file (the first two can be).</summary>
            private bool Directed { get { return attack < 2 && d1 != null; } }
            private void OpenClip(int which = 0)
            {
                if (clipTried >= which) return;
                clipTried = which;
                if (trackDump) return;                                  // the track is taken from the live attack
                Direction d = LoadDirection(which);
                if (d == null) return;
                CloseClip();
                clip = DreamClip.Open(directionSha1[which], ClipName[which]);
                if (clip != null) { d1 = d; clipFor = which; Log.Message(which == 0 ? "[Acheron] first attack clip opened" : "[Acheron] second attack clip opened"); }
            }
            private void CloseClip() { if (clip != null) { clip.Dispose(); clip = null; } clipFor = -1; }
            /// <summary>Puts the clip's frame for now on its textures (the first frame while she waits).</summary>
            private void ClipFrame()
            {
                if (!ClipOn) return;
                int k = ph == Ph.Wait ? 0 : Mathf.FloorToInt(pt * 60f + 0.001f);
                bool ok = clip.Show(k, 15);
                if (k % 20 == 0 && dreamShots && ph == Ph.Attack) Log.Message("[Acheron] clip frame " + k + " shown " + ok + " back " + (clip.Back != null));
            }
            private static readonly bool trackDump = GenCommandLine.CommandLineArgPassed("acherontrack");
            private bool dumpPending;

            /// <summary>-acherontrack: writes the directed first attack's camera, her blade and the pulled foes at 60 fps to
            /// AcheronShots/a1_track.json, for the pre-rendered clip (tools/a1clip).</summary>
            private void DumpTrack()
            {
                var sb = new System.Text.StringBuilder();
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                System.Func<Vector3, string> v3 = q => "[" + q.x.ToString("0.#####", ci) + "," + q.y.ToString("0.#####", ci) + "," + q.z.ToString("0.#####", ci) + "]";
                float hx = herX, hz = herZ, shake = camShake; camShake = 0f;
                int n = Mathf.CeilToInt(d1.len * 60f);
                sb.Append("{\"aspect\":").Append(Aspect.ToString("0.#####", ci)).Append(",\"len\":").Append(d1.len.ToString(ci)).Append(",\"sword\":").Append(DSword.ToString(ci));
                sb.Append(",\"foes\":[");
                for (int i = 0; i < foes.Count; i++) { if (i > 0) sb.Append(","); sb.Append(v3(foes[i].pos)); }
                sb.Append("],\"frames\":[").Append('\n');
                for (int f = 0; f <= n; f++)
                {
                    float tau = f / 60f;
                    DirectedCam(tau);
                    herX = d1x.At(tau); herZ = d1z.At(tau);
                    Vector3 h = HerAnchor; float fl = Flip;
                    float ang = BladeAng(tau);
                    if (f > 0) sb.Append(",").Append('\n');
                    sb.Append("{\"t\":").Append(tau.ToString("0.#####", ci));
                    sb.Append(",\"pos\":").Append(v3(cPos)).Append(",\"r\":").Append(v3(cRs)).Append(",\"u\":").Append(v3(cUs)).Append(",\"f\":").Append(v3(cF));
                    sb.Append(",\"tanH\":").Append(tanH.ToString("0.#####", ci)).Append(",\"bhDir\":").Append(v3(bhDir)).Append(",\"bhRight\":").Append(v3(bhRight)).Append(",\"bhTan\":").Append(bhTan.ToString("0.#####", ci));
                    sb.Append(",\"her\":").Append(v3(h)).Append(",\"flip\":").Append(fl.ToString(ci)).Append(",\"back\":").Append(Cur.back.At(tau).ToString("0.###", ci));
                    sb.Append(",\"hand\":").Append(v3(HandW(tau))).Append(",\"grip\":").Append(v3(BladeW(tau, 0f))).Append(",\"tip\":").Append(v3(BladeW(tau, 1f))).Append(",\"edge\":").Append(BladeFace(tau).ToString("0.###", ci));
                    sb.Append(",\"edgeDir\":").Append(v3(EdgeW(tau))).Append(",\"turn\":").Append(Cur.sx.At(tau).ToString("0.###", ci));
                    sb.Append(",\"ang\":").Append(ang.ToString("0.###", ci)).Append("}");
                }
                sb.Append('\n').Append("]}").Append('\n');
                herX = hx; herZ = hz; camShake = shake; DirectedCam(pt);
                string dir = System.IO.Path.Combine(GenFilePaths.SaveDataFolderPath, "AcheronShots");
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, ClipName[attack] + "_track.json"), sb.ToString());
                Log.Message("[Acheron] " + ClipName[attack] + " track written: " + (n + 1) + " frames");
            }
            private int d1Strike;

            private Act MakeDirected(Direction d)
            {
                Act a = new Act { len = d.len };
                a.oy.K(0f, 0f); a.out_.K(0f, 1f); a.dash.K(0f, 0f);
                d1x.Clear(); d1z.Clear(); d1rev.Clear();
                foreach (DirPose k in d.pose)
                {
                    a.ox.K(k.t, k.ox, k.ease); a.lift.K(k.t, k.lift, k.ease); a.lean.K(k.t, k.lean, k.ease); a.crouch.K(k.t, k.crouch, k.ease); a.ang.K(k.t, k.blade, k.ease);
                    d1x.K(k.t, k.x, k.ease); d1z.K(k.t, k.z, k.ease); d1rev.K(k.t, k.rev, k.ease); a.back.K(k.t, k.back, 5);
                    a.edge.K(k.t, k.edge, k.ease); a.shorten.K(k.t, 1f - k.reach, k.ease);
                    a.yaw.K(k.t, k.yaw, k.ease); a.hx.K(k.t, k.hx, k.ease); a.hy.K(k.t, k.hy, k.ease); a.hz.K(k.t, k.hz, k.ease); a.sx.K(k.t, k.turn, k.ease);
                    a.vis.K(k.t, k.show, k.ease); a.after.K(k.t, k.after, k.ease); a.run.K(k.t, k.run, 5);
                }
                d1Fired = new bool[d.fx.Count]; d1Strike = 0; gradeAt = -1f;
                dumpPending = trackDump;
                btOn = false;
                return a;
            }

            /// <summary>While she waits for the first attack: the direction's first pose (its grip, its edge), held.</summary>
            private Act DirectedWait()
            {
                Direction d = d1 ?? LoadDirection(attack);
                if (d == null || d.pose.Count == 0) return null;
                DirPose k = d.pose[0];
                Act a = new Act();
                a.oy.K(0f, 0f); a.sx.K(0f, k.turn); a.dash.K(0f, 0f); a.out_.K(0f, 1f); a.back.K(0f, k.back);
                a.yaw.K(0f, k.yaw); a.hx.K(0f, k.hx); a.hy.K(0f, k.hy); a.hz.K(0f, k.hz);
                a.ox.K(0f, k.ox); a.lift.K(0f, k.lift); a.lean.K(0f, k.lean); a.crouch.K(0f, k.crouch); a.ang.K(0f, k.blade);
                a.edge.K(0f, k.edge); a.shorten.K(0f, 1f - k.reach);
                return a;
            }

            /// <summary>The directed camera at time tau (eased between its keys).</summary>
            private bool DirectedCam(float tau) { return DirectedCam(d1, tau); }
            private bool DirectedCam(Direction dd, float tau)
            {
                if (dd == null || dd.cam.Count == 0) return false;
                List<DirCam> c = dd.cam;
                DirCam a = c[0], b = c[0]; float k = 0f;
                if (tau > c[0].t)
                {
                    a = b = c[c.Count - 1];
                    for (int i = 1; i < c.Count; i++)
                        if (tau < c[i].t) { a = c[i - 1]; b = c[i]; k = Ease((tau - a.t) / Mathf.Max(1e-4f, b.t - a.t), b.ease); break; }
                }
                SetCam(Vector3.LerpUnclamped(a.pos, b.pos, k), Vector3.LerpUnclamped(a.look, b.look, k), Mathf.LerpUnclamped(a.fov, b.fov, k), Mathf.LerpUnclamped(a.holeX, b.holeX, k), false, Mathf.LerpUnclamped(a.holeSize, b.holeSize, k), Mathf.LerpUnclamped(a.roll, b.roll, k));
                return true;
            }

            /// <summary>Fires the cues whose time has come.</summary>
            private void DirectedCues(bool here)
            {
                for (int i = 0; i < d1.fx.Count; i++)
                {
                    if (d1Fired[i] || pt < d1.fx[i].t) continue;
                    d1Fired[i] = true;
                    DirFx f = d1.fx[i];
                    if (ClipOn && f.type != "strike" && f.type != "grade") continue;      // the clip carries the looks; only the hits (and the grade over her) are real
                    try
                    {
                        switch (f.type)
                        {
                            case "bladeTrail":
                                btOn = true; bt0 = f.t; bt1 = Mathf.Max(f.t + 0.01f, f.F("end", f.t + 0.065f)); btInner = f.F("inner", 0.5f); btBulge = f.F("bulge", 0.18f); btLife = Mathf.Max(0.05f, f.F("life", 0.41f));
                                break;
                            case "arc":
                                StartArc(f.F("mid", 0.55f), f.F("bend", 0.1f), f.F("endX", 0.18f), f.F("endY", -0.02f), f.B("fromFoe", false), f.F("width", 0.13f), f.B("flip", true), f.B("twin", false), f.F("life", 0.44f), f.F("tip", 0.9f));
                                break;
                            case "lines":
                                FxLines(Mathf.Clamp(Mathf.RoundToInt(f.F("count", 3f)), 1, 12), f.F("spread", 7f), f.F("tilt", 5f), f.F("scale", 1f), f.F("life", 0.36f), f.F("back", 0.55f), Mathf.Clamp(Mathf.RoundToInt(f.F("dashes", 7f)), 0, 30));
                                break;
                            case "flare":
                                FxFlare(f.F("size", 0.46f), f.F("life", 0.42f), f.F("flat", 0.4f));
                                break;
                            case "burst":
                                bursts.Add(new Spikes { w = FoeCentre + V(0f, 0.8f, 0f), axis = f.F("axis", 6f), born = t, life = Mathf.Max(0.1f, f.F("life", 0.7f)), size = f.F("size", 0.56f), seed = rng.Next(1, 9999), mark = f.B("diamond", true) });
                                break;
                            case "strike":
                                StrikeAll(d1Strike++, f.B("big", false), here);
                                break;
                            case "grade":
                                gradeAt = t - (pt - f.t); gNeg = f.F("neg", 0.034f); gBw = f.F("bw", 0.033f); gHold = f.F("hold", 0.2f); gFade = f.F("fade", 0.35f);
                                break;
                            case "redFlash":
                                flashRed = Mathf.Max(flashRed, f.F("amount", 0.45f));
                                break;
                            case "whiteFlash":
                                flashWhite = Mathf.Max(flashWhite, f.F("amount", 0.5f));
                                break;
                            case "shake":
                                camShake = Mathf.Max(camShake, f.F("amount", 1f));
                                if (here) Find.CameraDriver.shaker.DoShake(f.F("amount", 1f) * 1.5f);
                                break;
                            default:
                                Log.WarningOnce("[Acheron] direction: unknown cue type '" + f.type + "'", 7718403);
                                break;
                        }
                    }
                    catch (Exception e) { Log.Error("[Acheron] direction cue " + f.type + " failed: " + e); }
                }
            }
        }
    }
}
