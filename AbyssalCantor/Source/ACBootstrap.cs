using System;
using HarmonyLib;
using Verse;

namespace AbyssalCantor
{
    [StaticConstructorOnStartup]
    public static class ACBootstrap
    {
        static ACBootstrap()
        {
            try
            {
                var harmony = new Harmony("original.abyssalcantor");
                harmony.PatchAll(typeof(ACBootstrap).Assembly);
                Log.Message("[AbyssalCantor] Harmony patches applied.");
            }
            catch (Exception ex)
            {
                Log.Error("[AbyssalCantor] Harmony patching failed: " + ex);
            }
        }
    }
}
