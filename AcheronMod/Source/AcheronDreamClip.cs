// Acheron's Blade and Coat - the Dream ultimate's first attack as a pre-rendered clip (like the cut-in): the stage (the black
// sky, the black hole, the mirror sea) and the effects (the crescent cuts, the flying arc, the stars, the lines, the burst)
// were rendered offline along the directed camera (tools/a1clip) and come as two H.264 files in Cinematics/:
//   a1_back.mp4  the stage, opaque
//   a1_fx.mp4    the effects, the light (premultiplied colour) in the top half and the cover (alpha) in the bottom half
//   a1_clip.txt  the SHA-1 of the Direction/first_attack.json they were made from: if the direction in use differs, the
//                clip does not fit it and the attack is drawn live as before.
// The live puppet and the pulled foes are drawn between the two. Each file is read by its own thread a few frames ahead;
// while she waits for E the first frame stands still, on E it plays, frame by frame with the attack's time.
using System;
using System.IO;
using System.Threading;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    public sealed class DreamClip : IDisposable
    {
        private const int Ring = 8;

        private sealed class Stream
        {
            public string file;
            public int w, h, decoded = -1, shown = -1, wanted;
            public byte[][] ring = new byte[Ring][];
            public Texture2D y, uv;
            public RenderTexture rt;
            public bool ended;
        }

        private readonly Stream back = new Stream(), fx = new Stream();
        private readonly object gate = new object();
        private volatile bool stop;
        private string failure;
        private Material nv12;
        private bool told;
        public bool Failed { get { if (failure != null && !told) { told = true; Log.Warning("[Acheron] first attack clip failed: " + failure + "; drawn live instead"); } return failure != null; } }

        private static string root;
        private static string Dir()
        {
            if (root != null) return root;
            foreach (ModContentPack m in LoadedModManager.RunningModsListForReading)
                if (m.assemblies != null && m.assemblies.loadedAssemblies.Contains(typeof(DreamClip).Assembly)) { root = Path.Combine(m.RootDir, "Cinematics"); break; }
            return root;
        }

        /// <summary>The clip for this direction, or null (no files, other direction, no decoder shader).</summary>
        public static DreamClip Open(string directionSha1, string name = "a1")
        {
#if WAYLITH
            try
            {
                string d = Dir();
                if (d == null || directionSha1 == null || AcheronShaders.Nv12 == null || AcheronShaders.ClipFxShader == null) return null;
                string meta = Path.Combine(d, name + "_clip.txt"), b = Path.Combine(d, name + "_back.mp4"), f = Path.Combine(d, name + "_fx.mp4");
                if (!File.Exists(meta) || !File.Exists(b) || !File.Exists(f)) return null;
                string[] lines = File.ReadAllLines(meta);
                string want = lines.Length > 0 ? lines[0].Trim().ToLowerInvariant() : "";
                float aspect = 16f / 9f;
                if (lines.Length > 1) float.TryParse(lines[1].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out aspect);
                if (Mathf.Abs(Find.Camera.aspect - aspect) > 0.03f) { Log.Message("[Acheron] " + name + " clip skipped: made for aspect " + aspect.ToString("0.00") + ", the screen is " + Find.Camera.aspect.ToString("0.00")); return null; }
                if (want != directionSha1) { Log.Message("[Acheron] " + name + " clip skipped: it was made for another direction"); return null; }
                DreamClip c = new DreamClip();
                c.back.file = b; c.fx.file = f;
                c.nv12 = new Material(AcheronShaders.Nv12.shader);
                c.Run(c.back); c.Run(c.fx);
                return c;
            }
            catch (Exception e) { Log.Warning("[Acheron] first attack clip could not be opened: " + e.Message); return null; }
#else
            return null;
#endif
        }

        private void Run(Stream s)
        {
            Thread t = new Thread(delegate ()
            {
                try { Decode(s); }
                catch (Exception e) { lock (gate) { failure = e.ToString(); Monitor.PulseAll(gate); } }
            });
            t.IsBackground = true; t.Name = "Acheron clip " + Path.GetFileNameWithoutExtension(s.file);
            t.Start();
        }

        private void Decode(Stream s)
        {
            using (MfReader r = new MfReader(s.file))
            {
                lock (gate) { s.w = r.Width; s.h = r.Height; }
                int size = r.Width * (r.Height + r.Height / 2);
                for (int k = 0; !stop; k++)
                {
                    lock (gate)
                    {
                        while (!stop && k >= s.wanted + Ring) Monitor.Wait(gate);       // keeps at most Ring frames ahead of the one shown
                        if (stop) return;
                    }
                    byte[] buf = s.ring[k % Ring];
                    if (buf == null || buf.Length != size) buf = s.ring[k % Ring] = new byte[size];
                    if (!r.Next(buf)) { lock (gate) { s.ended = true; Monitor.PulseAll(gate); } return; }
                    lock (gate) { s.decoded = k; Monitor.PulseAll(gate); }
                }
            }
        }

        public RenderTexture Back { get { return back.rt; } }
        public RenderTexture Fx { get { return fx.rt; } }

        /// <summary>Shows frame k (or the last one there is). waitMs: how long it may wait for the decoder (0 for none).
        /// False while neither picture is ready yet.</summary>
        public bool Show(int k, int waitMs)
        {
            if (failure != null) return false;
            k = Mathf.Max(0, k);
            bool ok = Show(back, k, waitMs);
            ok &= Show(fx, k, waitMs);
            return ok;
        }

        private bool Show(Stream s, int k, int waitMs)
        {
            int have; byte[] buf = null;
            lock (gate)
            {
                if (s.ended && k > s.decoded) k = s.decoded;            // past the end: the last frame stays
                s.wanted = Mathf.Max(s.wanted, Mathf.Min(k, Mathf.Max(s.decoded, 0)));
                Monitor.PulseAll(gate);
                if (waitMs > 0 && s.decoded < k && !s.ended && failure == null) Monitor.Wait(gate, waitMs);
                have = Mathf.Min(k, s.decoded);
                if (have < 0) return s.rt != null;
                if (have < s.decoded - Ring + 1) have = s.decoded - Ring + 1;   // never older than the ring holds
                s.wanted = Mathf.Max(s.wanted, have);
                if (have != s.shown) buf = s.ring[have % Ring];
            }
            if (buf == null) return s.rt != null;
            if (s.y == null)
            {
                s.y = new Texture2D(s.w, s.h, TextureFormat.R8, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                s.uv = new Texture2D(s.w, s.h / 2, TextureFormat.R8, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
                s.rt = new RenderTexture(s.w, s.h, 0, RenderTextureFormat.ARGB32) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                s.rt.Create();
            }
            s.y.SetPixelData(buf, 0, 0);
            s.uv.SetPixelData(buf, 0, s.w * s.h);
            s.y.Apply(false, false); s.uv.Apply(false, false);
            nv12.SetTexture("_UVTex", s.uv);
            nv12.SetVector("_ChromaSize", new Vector4(s.w / 2, s.h / 2, 0f, 0f));
            RenderTexture before = RenderTexture.active;
            Graphics.Blit(s.y, s.rt, nv12);
            RenderTexture.active = before;
            s.shown = have;
            return true;
        }

        public void Dispose()
        {
            lock (gate) { stop = true; Monitor.PulseAll(gate); }
            foreach (Stream s in new[] { back, fx })
            {
                if (s.y != null) UnityEngine.Object.Destroy(s.y);
                if (s.uv != null) UnityEngine.Object.Destroy(s.uv);
                if (s.rt != null) { s.rt.Release(); UnityEngine.Object.Destroy(s.rt); }
                s.y = null; s.uv = null; s.rt = null; s.ring = new byte[Ring][];
            }
        }
    }
}
