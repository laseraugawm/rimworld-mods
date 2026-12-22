using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace EclipseWarden
{
    public class CompProperties_EW_Saber : CompProperties
    {
        public int auraIntervalTicks = 30;
        public float auraScale = 0.8f;

        public CompProperties_EW_Saber()
        {
            compClass = typeof(CompEW_Saber);
        }
    }

    /// <summary>Aura while the wielder is drafted; draw/sheath feedback.</summary>
    public class CompEW_Saber : ThingComp
    {
        private int tick;
        private bool wasDrafted;

        public CompProperties_EW_Saber Props => (CompProperties_EW_Saber)props;

        public override void CompTick()
        {
            base.CompTick();
            if (parent == null) return;
            Pawn pawn = (parent.ParentHolder as Pawn_EquipmentTracker)?.pawn;
            if (pawn == null || !pawn.Spawned || pawn.Dead || pawn.Map == null) { wasDrafted = false; return; }

            if (pawn.Drafted && !wasDrafted)
            {
                EWFx.Sfx(EW_DefOf.EW_Sound_Draw, pawn.Position, pawn.Map);
                EWFx.Fleck(pawn.Map, pawn.DrawPos, EW_DefOf.EW_GlintStar, 0.9f, Rand.Range(0f, 360f));
                EWFx.Fleck(pawn.Map, pawn.DrawPos, EW_DefOf.EW_CoronaRing, 0.9f, 0f);
            }
            else if (!pawn.Drafted && wasDrafted)
            {
                EWFx.Sfx(EW_DefOf.EW_Sound_Sheath, pawn.Position, pawn.Map);
            }
            wasDrafted = pawn.Drafted;

            bool mantle = HasApparel(pawn, EW_DefOf.EW_VesperMantle);
            bool circlet = HasApparel(pawn, EW_DefOf.EW_EclipseCirclet);
            int interval = Math.Max(10, Props.auraIntervalTicks / (mantle ? 2 : 1));
            tick++;
            if (tick < interval) return;
            tick = 0;
            if (!pawn.Drafted) return;

            float s = Props.auraScale * (mantle ? 1.2f : 1f) * Rand.Range(0.75f, 1.1f);
            Vector3 pos = pawn.DrawPos + new Vector3(Rand.Range(-0.25f, 0.25f), 0.1f, Rand.Range(-0.15f, 0.35f));
            EWFx.Fleck(pawn.Map, pos, Rand.Chance(0.5f) ? EW_DefOf.EW_ShadowWisp : EW_DefOf.EW_Ember, s, Rand.Range(0f, 360f));
            if (circlet && Rand.Chance(0.35f))
            {
                EWFx.Fleck(pawn.Map, pawn.DrawPos + new Vector3(0f, 0.2f, 0.45f), EW_DefOf.EW_GlintStar, 0.4f, Rand.Range(0f, 360f));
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
