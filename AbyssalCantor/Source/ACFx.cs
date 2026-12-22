using System;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace AbyssalCantor
{
    public static class ACFx
    {
        public static float Scale => ACMod.S != null ? ACMod.S.vfxScale : 1f;

        public static void Fleck(Map map, Vector3 pos, FleckDef def, float scale, float rotation)
        {
            if (map == null || def == null) return;
            try
            {
                FleckCreationData data = FleckMaker.GetDataStatic(pos, map, def, scale * Scale);
                data.rotation = rotation;
                map.flecks.CreateFleck(data);
            }
            catch (Exception ex)
            {
                Log.Warning("[AbyssalCantor] fleck error: " + ex.Message);
            }
        }

        /// <summary>Spawns a flipbook mote (frame-sequence animation) at a world position.</summary>
        public static void Flip(Map map, Vector3 pos, ThingDef def, float scale, float rotation)
        {
            if (map == null || def == null) return;
            try
            {
                Mote mote = (Mote)ThingMaker.MakeThing(def);
                mote.exactPosition = pos;
                mote.exactRotation = rotation;
                AC_FlipbookMote fm = mote as AC_FlipbookMote;
                if (fm != null) fm.drawScale = scale * Scale; else mote.Scale = scale * Scale;
                GenSpawn.Spawn(mote, pos.ToIntVec3(), map);
            }
            catch (Exception ex)
            {
                Log.Warning("[AbyssalCantor] flipbook error: " + ex.Message);
            }
        }

        public static void Sfx(SoundDef sound, IntVec3 cell, Map map)
        {
            try
            {
                if (sound == null || map == null || !cell.IsValid) return;
                if (ACMod.S != null && !ACMod.S.playSfx) return;
                sound.PlayOneShot(new TargetInfo(cell, map));
            }
            catch { }
        }

        /// <summary>Lays a chain of lightning-arc flecks between two world points.</summary>
        public static void ArcLine(Map map, Vector3 from, Vector3 to, float scale)
        {
            Vector3 d = to - from;
            d.y = 0f;
            float len = d.magnitude;
            if (len < 0.05f) return;
            float angle = d.AngleFlat();
            int n = Mathf.Max(1, Mathf.CeilToInt(len / 1.2f));
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.5f) / n;
                Vector3 p = from + d * t;
                Fleck(map, p, AC_DefOf.AC_TideArc, scale * Mathf.Min(1.6f, len / n + 0.4f), angle + Rand.Range(-8f, 8f));
            }
        }

        /// <summary>Spawns a ring of flecks around a centre.</summary>
        public static void Ring(Map map, Vector3 center, FleckDef def, float radius, int count, float scale, float angleOffset = 0f)
        {
            for (int i = 0; i < count; i++)
            {
                float a = angleOffset + 360f * i / count;
                Vector3 off = Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward * radius;
                Fleck(map, center + off, def, scale, a);
            }
        }

        public static void Burst(Map map, Vector3 center, int count, float spread, FleckDef def, float scale)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 off = new Vector3(Rand.Range(-spread, spread), 0f, Rand.Range(-spread, spread));
                Fleck(map, center + off, def, scale * Rand.Range(0.7f, 1.2f), Rand.Range(0f, 360f));
            }
        }
    }
}
