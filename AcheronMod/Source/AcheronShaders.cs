using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    /// <summary>
    /// Custom refraction shaders shipped in AssetBundles/acheronshaders_win (built with Unity 2022.3.35f1):
    /// Acheron/Lens (gravitational lensing), Acheron/Shockwave (expanding refraction ring) and
    /// Acheron/Haze (heat haze inside a mask). If the bundle is missing for this OS, everything falls back
    /// to the vanilla effects.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class AcheronShaders
    {
        public static readonly Material Lens;
        public static readonly Material Shock;
        public static readonly Material Haze;
        // dome burst (AcheronDome.cs)
        public static readonly Material Dome, FluidSmoke, FluidRibbon, Flare, Fire, Ribbon, Line;
        // final explosion (AcheronFinalBlast.cs)
        public static readonly Material Blast, Wind, Particle, FireTop, FlareTop, LineTop, FluidTop;
        // full-screen halftone / glitch filter for a few frames at the detonation (optional)
        public static readonly Material Filter;
        // unlit vertex-coloured sprite (the ultimate's prep puppet and effects)
        public static readonly Shader SpriteShader;
        // the special attack's crystal facets (refract a screen copy) and the black hole's rings
        // RimWorld 1.7 only: copies with the blend baked in (1.7 ignores blend set from code) and the grey wave as a grab quad
        public static readonly Shader SpriteAddShader, VfxLineInkShader, VfxSpriteInkShader;
        public static readonly Material GrayGrab;
        public static readonly Shader CrystalShader, RingsShader, VfxLineShader, VfxSpriteShader, VfxBurstShader, VfxSlashShader, VfxRockShader, BlackHoleRTShader, CrescentShader, SlashLayerShader, FlipbookShader, SlashDistortShader, PetalShader, DreamSeaShader, DreamCutShader, DreamBurstShader, DreamTrailShader, DreamSlashShader, ClipFxShader, DreamGradeShader;
        // the prep stance's grey wave (image effect)
        public static readonly Material GrayWave;
        // turns a decoded video frame of the cut-in into a picture (AcheronCine.cs)
        public static readonly Material Nv12;
        public static bool BlastAvailable { get { return FxAvailable && Blast != null && Wind != null && Particle != null && FireTop != null && FlareTop != null && LineTop != null && FluidTop != null; } }
        public static bool Available { get { return Lens != null; } }
        public static bool FxAvailable { get { return Dome != null && FluidSmoke != null && Flare != null && Fire != null && Ribbon != null; } }

        private static readonly MaterialPropertyBlock props = new MaterialPropertyBlock();

        static AcheronShaders()
        {
            Shader lens = null, shock = null, haze = null;
            Dictionary<string, Shader> all = new Dictionary<string, Shader>();
            foreach (ModContentPack mod in LoadedModManager.RunningModsListForReading)
            {
                if (mod.assetBundles == null) continue;
                foreach (AssetBundle b in mod.assetBundles.loadedAssetBundles)
                {
                    if (b == null) continue;
                    foreach (Shader s in b.LoadAllAssets<Shader>())
                    {
                        if (s == null) continue;
                        all[s.name] = s;
                        if (s.name == "Acheron/Lens") lens = s;
                        else if (s.name == "Acheron/Shockwave") shock = s;
                        else if (s.name == "Acheron/Haze") haze = s;
                    }
                }
            }
            if (lens != null && lens.isSupported) Lens = new Material(lens);
            if (shock != null && shock.isSupported) Shock = new Material(shock);
            if (haze != null && haze.isSupported)
            {
                Haze = new Material(haze);
                Haze.mainTexture = ContentFinder<Texture2D>.Get("Things/Acheron/Fx/Slash", false);
            }
            Dome = Make(all, "Acheron/Dome", -1);
            FluidSmoke = Make(all, "Acheron/Fluid", 3115);     // under the dome, so the dome refracts the smoke
            FluidRibbon = Make(all, "Acheron/Fluid", 3128);
            Flare = Make(all, "Acheron/Flare", -1);
            Fire = Make(all, "Acheron/Fire", -1);
            Ribbon = Make(all, "Acheron/Ribbon", -1);
            Line = Make(all, "Acheron/Ribbon", 3138);
            if (Line != null) Line.SetFloat("_Mode", 1f);
            Blast = Make(all, "Acheron/Blast", -1);
            Wind = Make(all, "Acheron/Wind", -1);
            Particle = Make(all, "Acheron/Particle", -1);
            Filter = Make(all, "Acheron/Filter", -1);
            Shader sp;
            if (all.TryGetValue("Acheron/Sprite", out sp) && sp != null && sp.isSupported) SpriteShader = sp;
            if (all.TryGetValue("Acheron/Crystal", out sp) && sp != null && sp.isSupported) CrystalShader = sp;
            if (all.TryGetValue("Acheron/Rings", out sp) && sp != null && sp.isSupported) RingsShader = sp;
            if (all.TryGetValue("Acheron/VfxLine", out sp) && sp != null && sp.isSupported) VfxLineShader = sp;
            if (all.TryGetValue("Acheron/VfxSprite", out sp) && sp != null && sp.isSupported) VfxSpriteShader = sp;
            if (all.TryGetValue("Acheron/VfxBurst", out sp) && sp != null && sp.isSupported) VfxBurstShader = sp;
            if (all.TryGetValue("Acheron/VfxSlash", out sp) && sp != null && sp.isSupported) VfxSlashShader = sp;
            if (all.TryGetValue("Acheron/VfxRock", out sp) && sp != null && sp.isSupported) VfxRockShader = sp;
            if (all.TryGetValue("Acheron/Crescent", out sp) && sp != null && sp.isSupported) CrescentShader = sp;
            if (all.TryGetValue("Acheron/SlashLayer", out sp) && sp != null && sp.isSupported) SlashLayerShader = sp;
            if (all.TryGetValue("Acheron/Flipbook", out sp) && sp != null && sp.isSupported) FlipbookShader = sp;
            if (all.TryGetValue("Acheron/Petal", out sp) && sp != null && sp.isSupported) PetalShader = sp;
#if WAYLITH
            if (all.TryGetValue("Acheron/SlashDistort", out sp) && sp != null && sp.isSupported) SlashDistortShader = sp;
            if (all.TryGetValue("Acheron/DreamSea", out sp) && sp != null && sp.isSupported) DreamSeaShader = sp;
            if (all.TryGetValue("Acheron/DreamCut", out sp) && sp != null && sp.isSupported) DreamCutShader = sp;
            if (all.TryGetValue("Acheron/DreamBurst", out sp) && sp != null && sp.isSupported) DreamBurstShader = sp;
            if (all.TryGetValue("Acheron/DreamTrail", out sp) && sp != null && sp.isSupported) DreamTrailShader = sp;
            if (all.TryGetValue("Acheron/DreamSlash", out sp) && sp != null && sp.isSupported) DreamSlashShader = sp;
            if (all.TryGetValue("Acheron/ClipFx", out sp) && sp != null && sp.isSupported) ClipFxShader = sp;
            if (all.TryGetValue("Acheron/DreamGrade", out sp) && sp != null && sp.isSupported) DreamGradeShader = sp;
#endif
            if (all.TryGetValue("Acheron/BlackHoleRT", out sp) && sp != null && sp.isSupported) BlackHoleRTShader = sp;
            if (all.TryGetValue("Acheron/GrayWave", out sp) && sp != null && sp.isSupported) GrayWave = new Material(sp);
            if (all.TryGetValue("Acheron/Nv12", out sp) && sp != null && sp.isSupported) Nv12 = new Material(sp);
#if WAYLITH
            // 1.7: the colour plane is an R8 texture of the same bytes (no RG16 there)
            if (all.TryGetValue("Acheron/Nv12R8", out sp) && sp != null && sp.isSupported) Nv12 = new Material(sp); else Nv12 = null;
#endif
            if (all.TryGetValue("Acheron/SpriteAdd", out sp) && sp != null && sp.isSupported) SpriteAddShader = sp;
            if (all.TryGetValue("Acheron/VfxLineInk", out sp) && sp != null && sp.isSupported) VfxLineInkShader = sp;
            if (all.TryGetValue("Acheron/VfxSpriteInk", out sp) && sp != null && sp.isSupported) VfxSpriteInkShader = sp;
            if (all.TryGetValue("Acheron/GrayGrab", out sp) && sp != null && sp.isSupported) GrayGrab = new Material(sp);
            FireTop = Make(all, "Acheron/Fire", 3146);          // the fireball's rim of flames, over the fireball
            FlareTop = Make(all, "Acheron/Flare", 3155);
            LineTop = Make(all, "Acheron/Ribbon", 3152);
            FluidTop = Make(all, "Acheron/Fluid", 3147);       // flow over the fireball's rim
            if (LineTop != null) LineTop.SetFloat("_Mode", 1f);
#if WAYLITH
            // 1.7 takes a GrabPass copy at the shader's own queue, not the material's: these copies have the +700 written in,
            // so the filter and the dome see the fireball and the smoke drawn before them (as in 1.6)
            if (all.TryGetValue("Acheron/Dome17", out sp) && sp != null && sp.isSupported) Dome = new Material(sp);
            if (all.TryGetValue("Acheron/Filter17", out sp) && sp != null && sp.isSupported) Filter = new Material(sp);
#endif
            if (Lens == null) Log.Message("[Acheron] refraction shaders not loaded; using vanilla distortion.");
        }

        private static Material Make(Dictionary<string, Shader> all, string name, int queue)
        {
            Shader s;
            if (!all.TryGetValue(name, out s) || s == null || !s.isSupported) return null;
            Material m = new Material(s);
            // +700: above the fog of war and roof overlays, so unexplored rock never punches holes in the effects
            m.renderQueue = (queue > 0 ? queue : s.renderQueue) + 700;
            return m;
        }

        private static float Alt(float offset)
        {
            return AltitudeLayer.MoteOverhead.AltitudeFor() + offset;
        }

        /// <summary>Lens quad centred on pos; size in cells. einstein/horizon are fractions of the quad.</summary>
        public static void DrawLens(Vector3 pos, float size, float alpha, float einstein = 0.15f, float horizon = 0.055f)
        {
            if (Lens == null || alpha <= 0.001f) return;
            pos.y = Alt(-0.02f);
            props.Clear();
            props.SetFloat("_Einstein", einstein);
            props.SetFloat("_Horizon", horizon);
            props.SetFloat("_Alpha", alpha);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(size, 1f, size)), Lens, 0, null, 0, props);
        }

        public static void DrawShock(Vector3 pos, float size, float radius, float width, float strength, float alpha)
        {
            if (Shock == null || alpha <= 0.001f) return;
            pos.y = Alt(-0.01f);
            props.Clear();
            props.SetFloat("_Radius", radius);
            props.SetFloat("_Width", width);
            props.SetFloat("_Strength", strength);
            props.SetFloat("_Alpha", alpha);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(size, 1f, size)), Shock, 0, null, 0, props);
        }

        public static void DrawHaze(Vector3 pos, float angle, float size, float strength, float alpha)
        {
            if (Haze == null || alpha <= 0.001f) return;
            pos.y = Alt(-0.015f);
            props.Clear();
            props.SetFloat("_Strength", strength);
            props.SetFloat("_Alpha", alpha);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos, Quaternion.AngleAxis(angle, Vector3.up), new Vector3(size, 1f, size)), Haze, 0, null, 0, props);
        }
    }

    /// <summary>A short-lived refraction effect placed in the world (shockwave ring or heat haze).</summary>
    public class AcheronRefractFX
    {
        public bool haze;
        public Vector3 pos;
        public float size, angle, strength, duration, elapsed;

        public bool Finished { get { return elapsed >= duration; } }

        public void Draw(float dt)
        {
            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / duration);
            if (haze)
            {
                float a = Mathf.Clamp01(elapsed / 0.06f) * (1f - t * t);
                AcheronShaders.DrawHaze(pos, angle, size, strength, a);
            }
            else
            {
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                float radius = Mathf.Lerp(0.04f, 0.46f, ease);
                float width = Mathf.Lerp(0.025f, 0.06f, t);
                AcheronShaders.DrawShock(pos, size, radius, width, strength, 1f - t);
            }
        }
    }
}

namespace AcheronMod
{
    /// <summary>Dev-mode tools (Debug actions → Acheron) to place the refraction effects for testing.</summary>
    public static class AcheronDebugActions
    {
        [LudeonTK.DebugAction("Acheron", "Black hole (lens)", false, false, false, false, false, 0, false, actionType = LudeonTK.DebugActionType.ToolMap, allowedGameStates = LudeonTK.AllowedGameStates.PlayingOnMap)]
        private static void BlackHole()
        {
            Map map = Find.CurrentMap;
            MapComponent_AcheronFX.For(map).AddBlackHole(UI.MouseMapPosition(), 6f, 8f);
        }

        [LudeonTK.DebugAction("Acheron", "Dome burst", false, false, false, false, false, 0, false, actionType = LudeonTK.DebugActionType.ToolMap, allowedGameStates = LudeonTK.AllowedGameStates.PlayingOnMap)]
        private static void DomeBurst()
        {
            MapComponent_AcheronFX.For(Find.CurrentMap).AddDomeBurst(UI.MouseMapPosition(), 7f);
        }

        [LudeonTK.DebugAction("Acheron", "Final explosion", false, false, false, false, false, 0, false, actionType = LudeonTK.DebugActionType.ToolMap, allowedGameStates = LudeonTK.AllowedGameStates.PlayingOnMap)]
        private static void FinalBlast()
        {
            MapComponent_AcheronFX.For(Find.CurrentMap).AddFinalBlast(UI.MouseMapPosition());
        }

        [LudeonTK.DebugAction("Acheron", "Play ultimate (no damage)", false, false, false, false, false, 0, false, actionType = LudeonTK.DebugActionType.ToolMapForPawns, allowedGameStates = LudeonTK.AllowedGameStates.PlayingOnMap)]
        private static void PlayUltimate(Pawn p)
        {
            CompAbilityEffect_AcheronUltimate.Run(p, false, true, null, false);
        }

        [LudeonTK.DebugAction("Acheron", "Shockwave", false, false, false, false, false, 0, false, actionType = LudeonTK.DebugActionType.ToolMap, allowedGameStates = LudeonTK.AllowedGameStates.PlayingOnMap)]
        private static void Shockwave()
        {
            MapComponent_AcheronFX.For(Find.CurrentMap).AddShock(UI.MouseMapPosition(), 22f, 0.05f, 1.6f);
        }

        [LudeonTK.DebugAction("Acheron", "Slash + haze", false, false, false, false, false, 0, false, actionType = LudeonTK.DebugActionType.ToolMap, allowedGameStates = LudeonTK.AllowedGameStates.PlayingOnMap)]
        private static void Slash()
        {
            AcheronUtility.SlashAt(Find.CurrentMap, UI.MouseMapPosition(), Rand.Range(0f, 360f), 4f);
        }
    }
}
