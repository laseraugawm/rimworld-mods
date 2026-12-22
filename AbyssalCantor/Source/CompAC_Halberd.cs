using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AbyssalCantor
{
    public class CompProperties_AC_Halberd : CompProperties
    {
        public int auraIntervalTicks = 30;
        public float auraScale = 0.8f;

        public CompProperties_AC_Halberd()
        {
            compClass = typeof(CompAC_Halberd);
        }
    }

    /// <summary>Aura while the wielder is drafted; draw/sheath feedback.</summary>
    public class CompAC_Halberd : ThingComp
    {
        private int tick;
        private bool wasDrafted;

        public CompProperties_AC_Halberd Props => (CompProperties_AC_Halberd)props;

        public override void CompTick()
        {
            base.CompTick();
            if (parent == null) return;
            Pawn pawn = (parent.ParentHolder as Pawn_EquipmentTracker)?.pawn;
            if (pawn == null || !pawn.Spawned || pawn.Dead || pawn.Map == null) { wasDrafted = false; return; }

            if (pawn.Drafted && !wasDrafted)
            {
                ACFx.Sfx(AC_DefOf.AC_Sound_Draw, pawn.Position, pawn.Map);
                ACFx.Fleck(pawn.Map, pawn.DrawPos, AC_DefOf.AC_PearlGlint, 0.9f, Rand.Range(0f, 360f));
                ACFx.Flip(pawn.Map, pawn.DrawPos, AC_MoteDefOf.AC_Mote_Ripple, 1.6f, 0f);
                ACTide.Add(pawn, 10f);
            }
            else if (!pawn.Drafted && wasDrafted)
            {
                ACFx.Sfx(AC_DefOf.AC_Sound_Sheath, pawn.Position, pawn.Map);
            }
            wasDrafted = pawn.Drafted;

            bool mantle = HasApparel(pawn, AC_DefOf.AC_AbyssCloak);
            bool circlet = HasApparel(pawn, AC_DefOf.AC_CantorCrown);
            int interval = Math.Max(10, Props.auraIntervalTicks / (mantle ? 2 : 1));
            tick++;
            if (tick < interval) return;
            tick = 0;
            if (!pawn.Drafted) return;

            float s = Props.auraScale * (mantle ? 1.2f : 1f) * Rand.Range(0.75f, 1.1f);
            Vector3 pos = pawn.DrawPos + new Vector3(Rand.Range(-0.25f, 0.25f), 0.1f, Rand.Range(-0.15f, 0.35f));
            ACFx.Fleck(pawn.Map, pos, Rand.Chance(0.5f) ? AC_DefOf.AC_TideWisp : AC_DefOf.AC_Bubble, s, Rand.Range(0f, 360f));
            if (circlet && Rand.Chance(0.35f))
            {
                ACFx.Fleck(pawn.Map, pawn.DrawPos + new Vector3(0f, 0.2f, 0.45f), AC_DefOf.AC_PearlGlint, 0.4f, Rand.Range(0f, 360f));
            }
        }

        public static bool HasApparel(Pawn pawn, ThingDef def)
        {
            if (pawn?.apparel == null || def == null) return false;
            var list = pawn.apparel.WornApparel;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].def == def) return true;
            }
            return false;
        }
    }
}
