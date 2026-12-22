// Acheron's Blade and Coat - the cut-in's frames. Cinematics/cutin.pack lists every frame in the order in which they are
// shown (tools/pack_video.py). The moving clips are H.264 video in short files (Cinematics/cutin_NNN.mp4, each beginning
// with a key frame), read by Windows Media Foundation (AcheronMfReader.cs); the few still frames and the see-through
// overlay are DXT1 / DXT5 blocks, deflated, inside the pack. While the cut-in plays, threads read and decode ahead, and the
// main thread only hands a finished frame to the graphics card: a video frame goes up as brightness and colour, and the
// Acheron/Nv12 shader turns it into a picture. Only a handful of textures exist at any time and all buffers are used
// again, so there is nothing to load when the game starts, little memory is needed and no garbage is made.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    /// <summary>One clip of the pack; used like an array of textures.</summary>
    public class AcheronClip
    {
        private readonly int id;
        public readonly int Length;
        public AcheronClip(int id, int length) { this.id = id; Length = length; }
        /// <summary>Frame i. If it is not ready yet, the clip's nearest one; null if the pack has no such frame.</summary>
        public Texture this[int i] { get { return AcheronCine.Get(id, i); } }
    }

    public static class AcheronCine
    {
        private class Entry { public int clip, index, w, h, length, raw, seg; public bool planes, video; public TextureFormat format; public long offset; }
        private class Slot { public Texture2D tex, uv; public RenderTexture rt; public int k = -1, used = -1; public bool video; public TextureFormat format; public int w, h; }

        private const int Keep = 6, AheadUnpacked = 26, AheadRead = 64, AheadVideo = 24, SlotsPerFormat = 7, VideoThreads = 2;
        private const byte None = 0, Reading = 1, Packed = 2, Unpacking = 3, Ready = 4, Shown = 5;

        private static Entry[] entries;
        private static int[][] where;                       // where[clip][index] -> position in the pack, -1: not there
        private static int[][] segs;                        // the pack positions of every video file's frames, in order
        private static string path, dir;
        private static int maxPacked, maxRaw, videoRaw;
        private static bool anyStill;

        private static readonly object gate = new object();
        private static bool running;
        private static int generation, epoch, cur, readPos, freed, packedCount;
        private static byte[] state;
        private static byte[][] data;                       // packed or unpacked, as the state says
        private static bool[] segBusy, segDone;
        private static readonly Stack<byte[]> packedPool = new Stack<byte[]>(), rawPool = new Stack<byte[]>(), videoPool = new Stack<byte[]>();
        private static string failure;

        private static readonly List<Slot> slots = new List<Slot>();
        private static float lastUse;
        private static int shown, misses;
        private static float waited;

        private static bool Open()
        {
            if (entries != null) return entries.Length > 0;
            entries = new Entry[0];
            try
            {
                string root = null;
                foreach (ModContentPack m in LoadedModManager.RunningModsListForReading)
                    if (m.assemblies != null && m.assemblies.loadedAssemblies.Contains(typeof(AcheronCine).Assembly)) { root = m.RootDir; break; }
                if (root == null) return false;
                dir = Path.Combine(root, "Cinematics");
                path = Path.Combine(dir, "cutin.pack");
                if (!File.Exists(path)) { Log.Warning("[Acheron] " + path + " is missing: the cut-in plays without its pictures"); return false; }
                using (BinaryReader r = new BinaryReader(File.OpenRead(path)))
                {
                    int version = r.ReadInt32() == 0x4B504341 ? r.ReadInt32() : -1;
                    if (version != 1 && version != 2) { Log.Warning("[Acheron] cutin.pack could not be read (another version)"); return false; }
                    int n = r.ReadInt32(), clips = r.ReadInt32();
                    Entry[] e = new Entry[n];
                    int[] size = new int[clips];
                    int segCount = 0;
                    for (int i = 0; i < n; i++)
                    {
                        Entry x = new Entry { clip = r.ReadInt32(), index = r.ReadInt32() };
                        int f = r.ReadInt32();
                        x.video = f == 3;
                        x.format = f == 3 ? TextureFormat.R8 : f == 2 ? TextureFormat.BC7 : f == 1 ? TextureFormat.DXT5 : TextureFormat.DXT1;
                        x.planes = r.ReadInt32() != 0;
                        x.w = r.ReadInt32(); x.h = r.ReadInt32(); x.length = r.ReadInt32(); x.raw = r.ReadInt32(); x.offset = r.ReadInt64();
                        if (x.video)
                        {
                            x.seg = (int)x.offset;                    // which file; length: the frame's place in it
                            segCount = Mathf.Max(segCount, x.seg + 1);
                            videoRaw = Mathf.Max(videoRaw, x.raw);
                            if (AcheronShaders.Nv12 == null) { Log.Warning("[Acheron] the shader for the cut-in's video is missing: the cut-in plays without its pictures"); return false; }
                        }
                        else
                        {
                            if (!SystemInfo.SupportsTextureFormat(x.format)) { Log.Warning("[Acheron] this graphics card cannot show " + x.format + " textures: the cut-in plays without its pictures"); return false; }
                            maxPacked = Mathf.Max(maxPacked, x.length); maxRaw = Mathf.Max(maxRaw, x.raw); anyStill = true;
                        }
                        e[i] = x;
                        size[x.clip] = Mathf.Max(size[x.clip], x.index + 1);
                    }
                    where = new int[clips][];
                    for (int c = 0; c < clips; c++) { where[c] = new int[size[c]]; for (int i = 0; i < size[c]; i++) where[c][i] = -1; }
                    for (int i = 0; i < n; i++) where[e[i].clip][e[i].index] = i;
                    List<int>[] s = new List<int>[segCount];
                    for (int i = 0; i < segCount; i++) s[i] = new List<int>();
                    for (int i = 0; i < n; i++) if (e[i].video) s[e[i].seg].Add(i);
                    segs = new int[segCount][];
                    for (int i = 0; i < segCount; i++)
                    {
                        s[i].Sort(delegate(int a, int b) { return e[a].length.CompareTo(e[b].length); });
                        segs[i] = s[i].ToArray();
                        if (!File.Exists(SegPath(i))) { Log.Warning("[Acheron] " + SegPath(i) + " is missing: the cut-in plays without its pictures"); return false; }
                    }
                    entries = e;
                }
            }
            catch (Exception e) { Log.Warning("[Acheron] cutin.pack could not be read: " + e.Message); entries = new Entry[0]; }
            return entries.Length > 0;
        }

        private static string SegPath(int s) { return Path.Combine(dir, "cutin_" + s.ToString("000") + ".mp4"); }

        /// <summary>Starts reading (a few seconds before the cut-in, so that its beginning is ready).</summary>
        public static void Begin()
        {
            lastUse = Time.realtimeSinceStartup + 20f;
            if (!Open()) return;
            if (running) { if (cur > 0) Restart(0); return; }
            lock (gate)
            {
                running = true; failure = null;
                state = new byte[entries.Length]; data = new byte[entries.Length][];
                segBusy = new bool[segs.Length]; segDone = new bool[segs.Length];
                cur = readPos = freed = packedCount = 0; generation++;
            }
            shown = misses = 0; waited = 0f;
            int g = generation;
            if (anyStill)
            {
                Start("read", delegate { ReadLoop(g); });
                Start("unpack", delegate { UnpackLoop(g); });
            }
            for (int i = 0; i < (segs.Length > 0 ? VideoThreads : 0); i++) Start("video" + i, delegate { VideoLoop(g); });
            Warm();
        }

        /// <summary>Makes the video's textures and runs the shader once now, during the stance, and not on the cut-in's first frame.</summary>
        private static void Warm()
        {
            Entry e = null;
            foreach (Entry x in entries) if (x.video) { e = x; break; }
            if (e == null) return;
            try
            {
                for (int i = 0; i < SlotsPerFormat; i++)
                {
                    Slot slot = NewSlot(e);
                    RenderTexture before = RenderTexture.active;
                    AcheronShaders.Nv12.SetTexture("_UVTex", slot.uv);
                    Graphics.Blit(slot.tex, slot.rt, AcheronShaders.Nv12);
                    RenderTexture.active = before;
                }
            }
            catch (Exception x) { Log.Warning("[Acheron] the cut-in's textures could not be made early: " + x.Message); }
        }

        private static Slot NewSlot(Entry e)
        {
            Slot slot = new Slot { video = e.video, format = e.format, w = e.w, h = e.h, tex = new Texture2D(e.w, e.h, e.format, false) };
            slot.tex.wrapMode = TextureWrapMode.Clamp;
            slot.tex.filterMode = FilterMode.Bilinear;
            if (e.video)
            {
#if WAYLITH
                // 1.7: same bytes as one R8 texture, filtered in the Acheron/Nv12R8 shader
                slot.uv = new Texture2D(e.w, e.h / 2, TextureFormat.R8, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
#else
                slot.uv = new Texture2D(e.w / 2, e.h / 2, TextureFormat.RG16, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
#endif
                slot.rt = new RenderTexture(e.w, e.h, 0, RenderTextureFormat.ARGB32) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                slot.rt.Create();
            }
            slots.Add(slot);
            return slot;
        }

        private static int session;
        private static void Start(string name, ThreadStart run)
        {
            Thread t = new Thread(delegate()
            {
                try { run(); }
                catch (Exception e) { lock (gate) { failure = e.Message; Monitor.PulseAll(gate); } }
            });
            t.IsBackground = true; t.Name = "Acheron " + name + " " + (++session);
            t.Start();
        }

        /// <summary>Once a frame: lets everything go when the pictures have not been used for a while.</summary>
        public static void Tick()
        {
            if (running && Time.realtimeSinceStartup > lastUse) End();
        }

        /// <summary>Stops the threads and frees every texture and buffer.</summary>
        public static void End()
        {
            if (!running) return;
            lock (gate)
            {
                running = false; generation++;
                state = null; data = null;
                packedPool.Clear(); rawPool.Clear(); videoPool.Clear();
                Monitor.PulseAll(gate);
            }
            foreach (Slot s in slots)
            {
                if (s.tex != null) UnityEngine.Object.Destroy(s.tex);
                if (s.uv != null) UnityEngine.Object.Destroy(s.uv);
                if (s.rt != null) { s.rt.Release(); UnityEngine.Object.Destroy(s.rt); }
            }
            slots.Clear();
            if (failure != null) Log.Warning("[Acheron] the cut-in's pictures stopped: " + failure);
            AcheronPerf.Note("pictures: " + shown + " shown, " + misses + " times not ready, waited " + (waited * 1000f).ToString("0") + " ms");
        }

        private static void Free(int i)
        {
            if (state[i] == Packed) { packedPool.Push(data[i]); packedCount--; }
            else if (state[i] == Ready) (entries[i].video ? videoPool : rawPool).Push(data[i]);
        }

        /// <summary>Goes to another place (a jump back).</summary>
        private static void Restart(int k)
        {
            lock (gate)
            {
                if (!running) return;
                for (int i = 0; i < entries.Length; i++)
                {
                    Free(i);
                    if (state[i] == Reading || state[i] == Unpacking) continue;       // its thread sees that it is not wanted, or keeps it
                    data[i] = null; state[i] = None;
                }
                for (int s = 0; s < segDone.Length; s++) segDone[s] = false;
                epoch++;
                cur = readPos = freed = k;
                Monitor.PulseAll(gate);
            }
        }

        // ---------------------------------------------------------------- the threads
        private static void ReadLoop(int g)
        {
            using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.SequentialScan))
            {
                while (true)
                {
                    int k; byte[] buf;
                    lock (gate)
                    {
                        while (true)
                        {
                            if (generation != g) return;
                            if (readPos < cur) readPos = cur;
                            while (readPos < entries.Length && (state[readPos] != None || entries[readPos].video)) readPos++;
                            if (readPos < entries.Length && packedCount < AheadRead) break;
                            Monitor.Wait(gate);
                        }
                        k = readPos++;
                        state[k] = Reading; packedCount++;
                        buf = packedPool.Count > 0 ? packedPool.Pop() : null;
                    }
                    if (buf == null) buf = new byte[maxPacked];
                    Entry e = entries[k];
                    if (f.Position != e.offset) f.Position = e.offset;
                    int n = 0;
                    while (n < e.length) { int q = f.Read(buf, n, e.length - n); if (q <= 0) throw new EndOfStreamException("cutin.pack is too short"); n += q; }
                    lock (gate)
                    {
                        if (generation != g) return;
                        if (k < cur - Keep) { packedPool.Push(buf); packedCount--; state[k] = None; }
                        else { data[k] = buf; state[k] = Packed; }
                        Monitor.PulseAll(gate);
                    }
                }
            }
        }

        private static void UnpackLoop(int g)
        {
            byte[] temp = null;
            while (true)
            {
                int k = -1; byte[] src, dst;
                lock (gate)
                {
                    while (true)
                    {
                        if (generation != g) return;
                        for (int i = Mathf.Max(0, cur); i < Mathf.Min(entries.Length, cur + AheadUnpacked); i++) if (state[i] == Packed) { k = i; break; }
                        if (k >= 0) break;
                        Monitor.Wait(gate);
                    }
                    state[k] = Unpacking;
                    src = data[k]; data[k] = null;
                    dst = rawPool.Count > 0 ? rawPool.Pop() : null;
                }
                if (dst == null) dst = new byte[maxRaw];
                Entry e = entries[k];
                byte[] to = dst;
                if (e.planes) { if (temp == null) temp = new byte[maxRaw]; to = temp; }
                using (MemoryStream m = new MemoryStream(src, 0, e.length, false))
                using (DeflateStream d = new DeflateStream(m, CompressionMode.Decompress))
                {
                    int n = 0;
                    while (n < e.raw) { int q = d.Read(to, n, e.raw - n); if (q <= 0) throw new EndOfStreamException("a frame of cutin.pack is too short"); n += q; }
                }
                if (e.planes)
                {
                    int blocks = e.raw / 8;                              // the first bytes of all blocks, then the second ones ...
                    for (int p = 0; p < 8; p++) { int o = p * blocks; for (int i = 0, j = p; i < blocks; i++, j += 8) dst[j] = temp[o + i]; }
                }
                lock (gate)
                {
                    if (generation != g) return;
                    packedPool.Push(src); packedCount--;
                    if (k < cur - Keep) { rawPool.Push(dst); state[k] = None; }
                    else { data[k] = dst; state[k] = Ready; }
                    Monitor.PulseAll(gate);
                }
            }
        }

        /// <summary>Takes the first video file that has frames wanted soon and decodes it from its key frame, frame after
        /// frame, never more than AheadVideo frames ahead of the one shown.</summary>
        private static void VideoLoop(int g)
        {
            byte[] scratch = null;
            while (true)
            {
                int s = -1, myEpoch;
                lock (gate)
                {
                    while (true)
                    {
                        if (generation != g) return;
                        for (int i = 0; i < segs.Length && s < 0; i++)
                        {
                            if (segBusy[i] || segDone[i]) continue;
                            int[] ks = segs[i];
                            if (ks[ks.Length - 1] < cur - Keep || ks[0] >= cur + AheadVideo) continue;
                            foreach (int k in ks) if (k >= cur - Keep && state[k] == None) { s = i; break; }
                        }
                        if (s >= 0) break;
                        Monitor.Wait(gate);
                    }
                    segBusy[s] = true; myEpoch = epoch;
                }
                bool whole = true;
                try
                {
                    using (MfReader reader = new MfReader(SegPath(s)))
                    {
                        foreach (int k in segs[s])
                        {
                            byte[] buf = null; bool keep;
                            lock (gate)
                            {
                                while (generation == g && epoch == myEpoch && k >= cur + AheadVideo) Monitor.Wait(gate);
                                if (generation != g) return;
                                if (epoch != myEpoch) { whole = false; break; }
                                keep = k >= cur - Keep && state[k] == None;
                                if (keep) { state[k] = Unpacking; buf = videoPool.Count > 0 ? videoPool.Pop() : null; }
                            }
                            if (!keep)
                            {
                                if (scratch == null) scratch = new byte[videoRaw];
                                if (!reader.Next(scratch)) break;
                                continue;
                            }
                            if (buf == null) buf = new byte[videoRaw];
                            bool got = reader.Next(buf);
                            lock (gate)
                            {
                                if (generation != g) return;
                                if (!got || epoch != myEpoch || k < cur - Keep) { videoPool.Push(buf); if (state[k] == Unpacking) state[k] = None; }
                                else { data[k] = buf; state[k] = Ready; }
                                Monitor.PulseAll(gate);
                            }
                            if (!got) { whole = false; break; }
                        }
                    }
                }
                finally
                {
                    lock (gate)
                    {
                        if (generation == g) { segBusy[s] = false; if (whole && epoch == myEpoch) segDone[s] = true; Monitor.PulseAll(gate); }
                    }
                }
            }
        }

        // ---------------------------------------------------------------- the main thread
        public static Texture Get(int clip, int index)
        {
            if (!Open() || clip >= where.Length || index < 0 || index >= where[clip].Length) return null;
            int k = where[clip][index];
            if (k < 0) return null;
            if (!running) Begin();
            lastUse = Time.realtimeSinceStartup + 5f;
            int frame = Time.frameCount;
            foreach (Slot s in slots) if (s.k == k) { s.used = frame; return s.video ? (Texture)s.rt : s.tex; }
            if (k < cur - 60) Restart(k);

            byte[] buf = null;
            lock (gate)
            {
                if (k > cur) cur = k;
                for (; freed < cur - Keep; freed++)
                {
                    if (state[freed] == Reading || state[freed] == Unpacking) continue;
                    Free(freed);
                    data[freed] = null; state[freed] = None;
                }
                Monitor.PulseAll(gate);
                if (state[k] != Ready && !HasOther(clip))
                {
                    // the very first picture of a clip: better a short wait than an empty screen
                    float t0 = Time.realtimeSinceStartup;
                    while (state[k] != Ready && failure == null && Time.realtimeSinceStartup - t0 < 0.4f) Monitor.Wait(gate, 20);
                    waited += Time.realtimeSinceStartup - t0;
                }
                if (state[k] == Ready) { buf = data[k]; data[k] = null; state[k] = Shown; }
            }
            if (buf == null)
            {
                misses++;
                Slot best = null;
                foreach (Slot s in slots) if (s.k >= 0 && entries[s.k].clip == clip && (best == null || Mathf.Abs(s.k - k) < Mathf.Abs(best.k - k))) best = s;
                if (best == null) return null;
                best.used = frame;
                return best.video ? (Texture)best.rt : best.tex;
            }
            Entry e = entries[k];
            Slot slot = null; int count = 0;
            foreach (Slot s in slots)
            {
                if (s.video != e.video || s.format != e.format || s.w != e.w || s.h != e.h) continue;
                count++;
                if (s.used < frame && (slot == null || s.used < slot.used)) slot = s;
            }
            if (slot == null || count < SlotsPerFormat) slot = NewSlot(e);
            try
            {
                if (e.video)
                {
                    slot.tex.SetPixelData(buf, 0, 0);
                    slot.uv.SetPixelData(buf, 0, e.w * e.h);
                    slot.tex.Apply(false, false); slot.uv.Apply(false, false);
                    Material m = AcheronShaders.Nv12;
                    m.SetTexture("_UVTex", slot.uv);
                    m.SetVector("_ChromaSize", new Vector4(e.w / 2, e.h / 2, 0f, 0f));
                    RenderTexture before = RenderTexture.active;
                    Graphics.Blit(slot.tex, slot.rt, m);
                    RenderTexture.active = before;
                }
                else { slot.tex.LoadRawTextureData(buf); slot.tex.Apply(false, false); }
                slot.k = k;
            }
            catch (Exception x) { slot.k = -1; if (failure == null) failure = x.Message; }
            slot.used = frame;
            shown++;
            lock (gate) { if (running) (e.video ? videoPool : rawPool).Push(buf); }
            return e.video ? (Texture)slot.rt : slot.tex;
        }

        private static bool HasOther(int clip)
        {
            foreach (Slot s in slots) if (s.k >= 0 && entries[s.k].clip == clip) return true;
            return false;
        }
    }
}
