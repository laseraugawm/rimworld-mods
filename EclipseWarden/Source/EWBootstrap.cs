using System;
using HarmonyLib;
using Verse;

namespace EclipseWarden
{
    [StaticConstructorOnStartup]
    public static class EWBootstrap
    {
        static EWBootstrap()
        {
            try
            {
                var harmony = new Harmony("original.eclipsewarden");
                harmony.PatchAll(typeof(EWBootstrap).Assembly);
                Log.Message("[EclipseWarden] Harmony patches applied.");
            }
            catch (Exception ex)
            {
                Log.Error("[EclipseWarden] Harmony patching failed: " + ex);
            }
        }
    }
}
