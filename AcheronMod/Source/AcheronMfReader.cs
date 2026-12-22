// Acheron's Blade and Coat - reads the frames of an H.264 file with Windows Media Foundation (part of Windows since 7).
// Plain calls through the COM tables, so that it works the same in Mono and in .NET: no COM interop of the runtime is used.
// Every frame comes out as NV12 (the decoder uses several threads by itself): the brightness of every pixel, then the colour of every 2x2 square.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace AcheronMod
{
    public sealed class MfReader : IDisposable
    {
        [DllImport("ole32.dll")] private static extern int CoInitializeEx(IntPtr reserved, int flags);
        [DllImport("mfplat.dll")] private static extern int MFStartup(int version, int flags);
        [DllImport("mfplat.dll")] private static extern int MFCreateAttributes(out IntPtr attributes, int size);
        [DllImport("mfplat.dll")] private static extern int MFCreateMediaType(out IntPtr type);
        [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] private static extern int MFCreateSourceReaderFromURL(string url, IntPtr attributes, out IntPtr reader);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int FRelease(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int FSetGuid(IntPtr self, ref Guid key, ref Guid value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int FSetU32(IntPtr self, ref Guid key, int value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int FGetU32(IntPtr self, ref Guid key, out int value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int FGetU64(IntPtr self, ref Guid key, out long value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int FSetStream(IntPtr self, int stream, bool on);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int FSetType(IntPtr self, int stream, IntPtr reserved, IntPtr type);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int FGetType(IntPtr self, int stream, out IntPtr type);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int FRead(IntPtr self, int stream, int control, out int actual, out int flags, out long time, out IntPtr sample);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int FSeek(IntPtr self, ref Guid format, IntPtr propvariant);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int FOut(IntPtr self, out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int FLock(IntPtr self, out IntPtr data, out int max, out int length);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int FUnlock(IntPtr self);

        private static Guid MajorType = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), SubType = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
        private static Guid Video = new Guid("73646976-0000-0010-8000-00AA00389B71"), NV12 = new Guid("3231564E-0000-0010-8000-00AA00389B71");
        private static Guid FrameSize = new Guid("1652c33d-d6b2-4012-b834-72030849a37d"), Stride = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
        private static Guid NoTime = Guid.Empty;
        private const int VideoStream = unchecked((int)0xFFFFFFFC), AllStreams = unchecked((int)0xFFFFFFFE), EndOfStream = 2, TypeChanged = 0x20;

        private static bool started;
        [ThreadStatic] private static bool comReady;
        private static readonly object startGate = new object();
        private IntPtr reader;
        public int Width, Height, Pitch;          // Pitch: bytes from one row of the picture to the next
        public long Time;                         // of the last frame read, in 100 ns

        private static readonly Dictionary<IntPtr, Delegate> calls = new Dictionary<IntPtr, Delegate>();
        private static T Fn<T>(IntPtr self, int slot) where T : class
        {
            IntPtr fn = Marshal.ReadIntPtr(Marshal.ReadIntPtr(self), slot * IntPtr.Size);
            Delegate d;
            lock (calls)                                       // one delegate per function: no garbage for every frame
                if (!calls.TryGetValue(fn, out d) || !(d is T)) calls[fn] = d = Marshal.GetDelegateForFunctionPointer(fn, typeof(T));
            return d as T;
        }
        private static void Release(IntPtr p) { if (p != IntPtr.Zero) Fn<FRelease>(p, 2)(p); }
        private static void Check(int hr, string what) { if (hr < 0) throw new Exception(what + " failed (0x" + hr.ToString("X8") + ")"); }

        public MfReader(string file)
        {
            if (!comReady) { CoInitializeEx(IntPtr.Zero, 0); comReady = true; }   // Mono does not do this for its threads
            lock (startGate) { if (!started) { Check(MFStartup(0x00020070, 1), "Media Foundation"); started = true; } }   // MFSTARTUP_LITE
            IntPtr attr, type = IntPtr.Zero;
            Check(MFCreateAttributes(out attr, 2), "attributes");
            try
            {
                Check(MFCreateSourceReaderFromURL(file, attr, out reader), "opening " + file);
            }
            finally { Release(attr); }
            Check(Fn<FSetStream>(reader, 4)(reader, AllStreams, false), "streams");
            Check(Fn<FSetStream>(reader, 4)(reader, VideoStream, true), "video stream");
            Check(MFCreateMediaType(out type), "media type");
            try
            {
                Fn<FSetGuid>(type, 24)(type, ref MajorType, ref Video);
                Fn<FSetGuid>(type, 24)(type, ref SubType, ref NV12);
                Check(Fn<FSetType>(reader, 7)(reader, VideoStream, IntPtr.Zero, type), "asking for NV12");
            }
            finally { Release(type); }
            ReadType();
        }

        private void ReadType()
        {
            IntPtr type;
            Check(Fn<FGetType>(reader, 6)(reader, VideoStream, out type), "current type");
            try
            {
                long size; int stride;
                Check(Fn<FGetU64>(type, 8)(type, ref FrameSize, out size), "frame size");
                Width = (int)(size >> 32); Height = (int)(size & 0xFFFFFFFF);
                Pitch = Fn<FGetU32>(type, 7)(type, ref Stride, out stride) >= 0 && stride > 0 ? stride : Width;
            }
            finally { Release(type); }
        }

        /// <summary>Goes to the key frame at or before the time (100 ns); the next frames read come from there.</summary>
        public void Seek(long time)
        {
            IntPtr pv = Marshal.AllocHGlobal(24);
            try
            {
                for (int i = 0; i < 24; i++) Marshal.WriteByte(pv, i, 0);
                Marshal.WriteInt16(pv, 20);                     // VT_I8
                Marshal.WriteInt64(pv, 8, time);
                Check(Fn<FSeek>(reader, 8)(reader, ref NoTime, pv), "seeking");
            }
            finally { Marshal.FreeHGlobal(pv); }
        }

        /// <summary>The next frame, as NV12 rows of Width bytes (Width x Height, then Width x Height/2) in dst; false at the end.</summary>
        public bool Next(byte[] dst)
        {
            while (true)
            {
                int actual, flags; long time; IntPtr sample;
                Check(Fn<FRead>(reader, 9)(reader, VideoStream, 0, out actual, out flags, out time, out sample), "reading a frame");
                if ((flags & TypeChanged) != 0) ReadType();
                if ((flags & EndOfStream) != 0) { Release(sample); return false; }
                if (sample == IntPtr.Zero) continue;
                IntPtr buffer = IntPtr.Zero;
                try
                {
                    Check(Fn<FOut>(sample, 41)(sample, out buffer), "frame buffer");
                    IntPtr p; int max, length;
                    Check(Fn<FLock>(buffer, 3)(buffer, out p, out max, out length), "locking a frame");
                    try
                    {
                        int rows = Height + Height / 2;
                        int alignedHeight = Pitch > 0 ? (length / Pitch) * 2 / 3 : Height;   // the decoder may keep more rows than shown
                        if (Pitch == Width && alignedHeight == Height) Marshal.Copy(p, dst, 0, Width * rows);
                        else
                        {
                            for (int y = 0; y < Height; y++) Marshal.Copy(new IntPtr(p.ToInt64() + (long)y * Pitch), dst, y * Width, Width);
                            long uv = (long)alignedHeight * Pitch;
                            for (int y = 0; y < Height / 2; y++) Marshal.Copy(new IntPtr(p.ToInt64() + uv + (long)y * Pitch), dst, (Height + y) * Width, Width);
                        }
                    }
                    finally { Fn<FUnlock>(buffer, 4)(buffer); }
                }
                finally { Release(buffer); Release(sample); }
                Time = time;
                return true;
            }
        }

        public void Dispose() { Release(reader); reader = IntPtr.Zero; }
    }
}
