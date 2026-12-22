using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace AbyssalCantor
{
    /// <summary>Put on a MoteDef: the frames live in Textures/&lt;folder&gt;/ (sorted by name) and are played at fps.</summary>
    public class FlipbookExt : DefModExtension
    {
        public string folder;
        public float fps = 12f;
        public bool loop = false;
        public bool additive = true;
        public float fadeOutFraction = 0.2f;
        public float growTo = 1f; // scale multiplier reached at the end of the life
    }

    public static class ACFlipLib
    {
        private static readonly Dictionary<string, Material[]> cache = new Dictionary<string, Material[]>();

        public static Material[] Get(string folder, bool additive)
        {
            Material[] mats;
            if (cache.TryGetValue(folder, out mats)) return mats;
            List<Texture2D> tex = ContentFinder<Texture2D>.GetAllInFolder(folder).OrderBy(t => t.name, StringComparer.Ordinal).ToList();
            mats = new Material[tex.Count];
            for (int i = 0; i < tex.Count; i++)
                mats[i] = MaterialPool.MatFrom(new MaterialRequest(tex[i], additive ? ShaderDatabase.MoteGlow : ShaderDatabase.Transparent));
            cache[folder] = mats;
            if (tex.Count == 0) Log.Warning("[AbyssalCantor] flipbook folder has no frames: " + folder);
            return mats;
        }
    }

    /// <summary>A mote that draws a numbered frame sequence over its lifetime (used for slashes, ripples, vortex, rifts, tidal waves).</summary>
    public class AC_FlipbookMote : Mote
    {
        public float drawScale = 1f;
        private FlipbookExt ext;
        private Material[] frames;

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (ext == null) ext = def.GetModExtension<FlipbookExt>();
            if (ext == null) return;
            if (frames == null) frames = ACFlipLib.Get(ext.folder, ext.additive);
            if (frames.Length == 0) return;

            float age = AgeSecs;
            float life = Mathf.Max(0.01f, def.mote.solidTime + def.mote.fadeInTime + def.mote.fadeOutTime);
            int idx = (int)(age * ext.fps);
            idx = ext.loop ? idx % frames.Length : Mathf.Min(idx, frames.Length - 1);

            float t = Mathf.Clamp01(age / life);
            float scale = drawScale * Mathf.Lerp(1f, ext.growTo, t);

            Vector3 pos = drawLoc;
            pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            Matrix4x4 m = Matrix4x4.TRS(pos, Quaternion.AngleAxis(exactRotation, Vector3.up), new Vector3(scale, 1f, scale));
            // the frames carry their own fade-out; the material is drawn at full strength
            Graphics.DrawMesh(MeshPool.plane10, m, frames[idx], 0);
        }
    }

    [DefOf]
    public static class AC_MoteDefOf
    {
        public static ThingDef AC_Mote_SlashArc;
        public static ThingDef AC_Mote_Ripple;
        public static ThingDef AC_Mote_Vortex;
        public static ThingDef AC_Mote_Rift;
        public static ThingDef AC_Mote_Wave;
        public static ThingDef AC_Mote_Burst;
        public static ThingDef AC_Mote_Bubbles;

        static AC_MoteDefOf() { DefOfHelper.EnsureInitializedInCtor(typeof(AC_MoteDefOf)); }
    }
}
