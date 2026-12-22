using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AbyssalCantor
{
    /// <summary>The Tide gauge: a 0-100 resource built by melee hits and skills, spent by skills. Stored as a hediff severity (0-1) so it is saved with the pawn.</summary>
    public static class ACTide
    {
        public const float Max = 100f;

        public static float Get(Pawn p)
        {
            if (p?.health?.hediffSet == null || AC_DefOf.AC_TideGauge == null) return 0f;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(AC_DefOf.AC_TideGauge);
            return h == null ? 0f : Mathf.Clamp01(h.Severity) * Max;
        }

        private static void Set(Pawn p, float tide)
        {
            if (p?.health == null || p.Dead || AC_DefOf.AC_TideGauge == null) return;
            tide = Mathf.Clamp(tide, 0f, Max);
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(AC_DefOf.AC_TideGauge);
            if (h == null)
            {
                if (tide <= 0f) return;
                h = HediffMaker.MakeHediff(AC_DefOf.AC_TideGauge, p);
                h.Severity = tide / Max;
                p.health.AddHediff(h);
            }
            else h.Severity = tide / Max;
        }

        public static void Add(Pawn p, float amount)
        {
            if (amount <= 0f) return;
            float mult = ACMod.S != null ? ACMod.S.tideGainMult : 1f;
            Set(p, Get(p) + amount * mult);
        }

        public static bool TrySpend(Pawn p, float cost)
        {
            if (cost <= 0f) return true;
            float cur = Get(p);
            if (cur + 0.001f < cost) return false;
            Set(p, cur - cost);
            return true;
        }
    }

    [StaticConstructorOnStartup]
    public static class ACTideTex
    {
        public static readonly Texture2D Fill = SolidColorMaterials.NewSolidColorTexture(new Color(0.10f, 0.85f, 0.75f));
        public static readonly Texture2D FillFull = SolidColorMaterials.NewSolidColorTexture(new Color(0.55f, 0.45f, 1f));
        public static readonly Texture2D Back = SolidColorMaterials.NewSolidColorTexture(new Color(0.02f, 0.07f, 0.12f));
    }

    /// <summary>The gauge shown next to the wielder's skill buttons.</summary>
    public class Gizmo_TideGauge : Gizmo
    {
        private readonly Pawn pawn;
        private static readonly float[] Marks = { 15f, 20f, 25f, 35f, 40f };

        public Gizmo_TideGauge(Pawn p) { pawn = p; Order = -100f; }

        public override float GetWidth(float maxWidth) { return 156f; }

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            Rect rect = new Rect(topLeft.x, topLeft.y, GetWidth(maxWidth), 75f);
            Widgets.DrawWindowBackground(rect);
            Rect inner = rect.ContractedBy(7f);
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperLeft;
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 18f), "AC_TideGauge".Translate());
            float tide = ACTide.Get(pawn);
            Rect bar = new Rect(inner.x, inner.y + 22f, inner.width, 24f);
            Widgets.FillableBar(bar, tide / ACTide.Max, tide >= ACTide.Max - 0.5f ? ACTideTex.FillFull : ACTideTex.Fill, ACTideTex.Back, true);
            foreach (float m in Marks)
            {
                float x = bar.x + bar.width * m / ACTide.Max;
                Widgets.DrawBoxSolid(new Rect(x, bar.y + 2f, 1f, bar.height - 4f), new Color(1f, 1f, 1f, 0.35f));
            }
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(bar, Mathf.FloorToInt(tide) + " / " + (int)ACTide.Max);
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
            TooltipHandler.TipRegion(rect, "AC_TideGaugeDesc".Translate());
            return new GizmoResult(GizmoState.Clear);
        }
    }

    // ------------------------------------------------------------- shared skill base (Tide cost)
    public class CompProperties_ACSkill : CompProperties_AbilityEffect
    {
        public float tideCost = 0f;
    }

    public class CompAbilityEffect_ACSkill : CompAbilityEffect
    {
        public CompProperties_ACSkill ACProps { get { return (CompProperties_ACSkill)props; } }

        private bool Affordable(Pawn p) { return ACProps.tideCost <= 0f || ACTide.Get(p) + 0.001f >= ACProps.tideCost; }

        public override bool GizmoDisabled(out string reason)
        {
            Pawn p = parent != null ? parent.pawn : null;
            if (!Affordable(p))
            {
                reason = "AC_NeedTide".Translate(Mathf.CeilToInt(ACProps.tideCost), Mathf.FloorToInt(ACTide.Get(p)));
                return true;
            }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn p = parent != null ? parent.pawn : null;
            if (!Affordable(p))
            {
                if (throwMessages && p != null) Messages.Message("AC_NeedTide".Translate(Mathf.CeilToInt(ACProps.tideCost), Mathf.FloorToInt(ACTide.Get(p))), p, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            ACTide.TrySpend(parent != null ? parent.pawn : null, ACProps.tideCost);
        }
    }
}
