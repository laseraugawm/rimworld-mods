// Acheron's Blade and Coat - time nearly stops while she takes her stance for the ultimate.
// The game's speed (TickManager.TickRateMultiplier) is scaled down, so everything that runs on game time slows with it:
// pawns, projectiles, weather, flecks, fire. She herself and the stance's effects follow the BGM's clock (AcheronPrep)
// and keep full speed; MapComponent_AcheronFX.GameDelta divides the factor out again for the mod's own effects.
// It ends the moment the cut-in takes over, so the cut-in's schedule (in ticks) and the music stay exactly in step.
namespace AcheronMod
{
    public static class AcheronTime
    {
        /// <summary>How slow the world gets: 1/40 of normal speed.</summary>
        public const float Deep = 0.025f;

        /// <summary>1 normally; less while the ultimate's stance or a technique's cut is going.</summary>
        public static float Factor
        {
            get
            {
                AcheronPrep p = AcheronPrep.Active;
                float f = p == null ? 1f : p.TimeFactor;
                float s = AcheronSlashFx.TimeFactor;               // the technique slows the world while its cut plays
                if (s < f) f = s;
                return f > 0.001f ? f : 0.001f;
            }
        }
    }
}
