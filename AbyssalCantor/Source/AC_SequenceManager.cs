using System;
using System.Collections.Generic;
using Verse;

namespace AbyssalCantor
{
    /// <summary>Base class for a timed, tick-driven ability sequence. Saved with the map, so a save/load mid-sequence resumes it.</summary>
    public abstract class AC_Seq : IExposable
    {
        public int age;
        /// <summary>True for the first ticks after the sequence was restored from a save.</summary>
        public bool loaded;

        public virtual void ExposeData()
        {
            Scribe_Values.Look(ref age, "age", 0);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) loaded = true;
        }

        /// <summary>Advance one tick. Return true when finished.</summary>
        public abstract bool Tick(Map map);
        /// <summary>Called when the sequence is dropped early (map removed, exception).</summary>
        public virtual void Abort(Map map) { }
    }

    public class AC_SequenceManager : MapComponent
    {
        private List<AC_Seq> active = new List<AC_Seq>();

        public AC_SequenceManager(Map map) : base(map) { }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref active, "seqs", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (active == null) active = new List<AC_Seq>();
                active.RemoveAll(x => x == null); // a sequence type that no longer exists
            }
        }

        public int ActiveCount => active.Count;

        public void Enqueue(AC_Seq seq)
        {
            if (seq != null) active.Add(seq);
        }

        public override void MapComponentTick()
        {
            if (active.Count == 0) return;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                AC_Seq s = active[i];
                bool done;
                try
                {
                    s.age++;
                    done = s.Tick(map);
                }
                catch (Exception ex)
                {
                    Log.Warning("[AbyssalCantor] sequence " + s.GetType().Name + " failed: " + ex);
                    try { s.Abort(map); } catch { }
                    done = true;
                }
                if (done) active.RemoveAt(i);
            }
        }

        public override void MapRemoved()
        {
            base.MapRemoved();
            for (int i = 0; i < active.Count; i++)
            {
                try { active[i].Abort(map); } catch { }
            }
            active.Clear();
        }

        public static AC_SequenceManager For(Map map)
        {
            return map?.GetComponent<AC_SequenceManager>();
        }
    }
}
