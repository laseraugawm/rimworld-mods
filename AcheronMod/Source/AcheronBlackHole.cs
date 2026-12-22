// Acheron's Blade and Coat - realistic black hole, played as a 48-frame loop with frame blending.
// Used full-screen in the follow-up cut-in and in the world for the ultimate.
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AcheronMod
{
    [StaticConstructorOnStartup]
    public static class AcheronBlackHole
    {
        public const int Frames = 48;
        public const float Fps = 30f;
        public static readonly Texture2D[] Tex = new Texture2D[Frames];
        private static readonly Material worldMat;
        private static readonly MaterialPropertyBlock props = new MaterialPropertyBlock();
        private static Material distortMat;
        private static bool distortTried;

        static AcheronBlackHole()
        {
            for (int i = 0; i < Frames; i++)
            {
                Tex[i] = ContentFinder<Texture2D>.Get("Things/Acheron/Fx/BH/BH_" + i.ToString("00"), true);
            }
            worldMat = new Material(ShaderDatabase.Transparent);
            worldMat.mainTexture = Tex[0];
            if (AcheronShaders.Available) worldMat.renderQueue = 3200;   // drawn after the lens has bent the map
        }

        private static void FrameAt(float seconds, out int a, out int b, out float blend)
        {
            float f = Mathf.Repeat(seconds * Fps, Frames);
            a = (int)f;
            b = (a + 1) % Frames;
            blend = f - a;
        }

        /// <summary>Screen-space draw (call from OnGUI on Repaint).</summary>
        public static void DrawGUI(Rect r, float seconds, float alpha)
        {
            if (alpha <= 0.001f) return;
            int a, b;
            float blend;
            FrameAt(seconds, out a, out b, out blend);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(r, Tex[a], ScaleMode.StretchToFill, true);
            GUI.color = new Color(1f, 1f, 1f, alpha * blend);
            GUI.DrawTexture(r, Tex[b], ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
        }

        /// <summary>Bends the map behind the black hole, using the vanilla background-distortion shader.</summary>
        public static void DrawDistortion(Vector3 pos, float size, float strength)
        {
            if (strength <= 0.001f) return;
            if (!distortTried)
            {
                distortTried = true;
                ShaderTypeDef st = DefDatabase<ShaderTypeDef>.GetNamedSilentFail("MoteGlowDistortBackground");
                Texture2D mask = ContentFinder<Texture2D>.Get("Things/Mote/PsycastDistortionMask", false);
                Texture2D black = ContentFinder<Texture2D>.Get("Things/Mote/Black", false);
                if (st != null && st.Shader != null && mask != null)
                {
                    distortMat = new Material(st.Shader);
                    distortMat.mainTexture = black;
                    distortMat.SetTexture("_DistortionTex", mask);
                    distortMat.SetFloat("_brightnessMultiplier", 1.0f);
                }
                else
                {
                    Log.Warning("[Acheron] distortion shader not found; black hole drawn without distortion.");
                }
            }
            if (distortMat == null) return;
            distortMat.SetFloat("_distortionIntensity", 0.12f * strength);
            pos.y = AltitudeLayer.MoteLow.AltitudeFor() - 0.01f;
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(size, 1f, size)), distortMat, 0);
        }

        /// <summary>World-space draw (call every frame from an Update).</summary>
        public static void DrawWorld(Vector3 pos, float size, float seconds, float alpha)
        {
            if (alpha <= 0.001f) return;
            int a, b;
            float blend;
            FrameAt(seconds, out a, out b, out blend);
            pos.y = AltitudeLayer.MoteLow.AltitudeFor();
            Matrix4x4 m = Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(size, 1f, size));
            props.Clear();
            props.SetTexture("_MainTex", Tex[a]);
            props.SetColor("_Color", new Color(1f, 1f, 1f, alpha));
            Graphics.DrawMesh(MeshPool.plane10, m, worldMat, 0, null, 0, props);
            m = Matrix4x4.TRS(pos + new Vector3(0f, 0.001f, 0f), Quaternion.identity, new Vector3(size, 1f, size));
            props.Clear();
            props.SetTexture("_MainTex", Tex[b]);
            props.SetColor("_Color", new Color(1f, 1f, 1f, alpha * blend));
            Graphics.DrawMesh(MeshPool.plane10, m, worldMat, 0, null, 0, props);
        }
    }

    /// <summary>One black hole placed in the world: grows in, spins, collapses.</summary>
    public class AcheronWorldBlackHole
    {
        public Vector3 pos;
        public float size;
        public float duration;   // seconds of game time at 1x speed
        public float elapsed;

        public bool Finished
        {
            get { return elapsed >= duration; }
        }

        public void Draw(float dt)
        {
            elapsed += dt;
            float grow = Mathf.Clamp01(elapsed / 0.45f);
            float collapse = Mathf.Clamp01((duration - elapsed) / 0.35f);
            float scale = size * Mathf.SmoothStep(0.15f, 1f, grow) * Mathf.Lerp(0.05f, 1f, collapse);
            float alpha = Mathf.Min(grow * 1.5f, 1f) * Mathf.Min(collapse * 2f, 1f);
            if (AcheronShaders.Available) AcheronShaders.DrawLens(pos, scale * 3.4f, alpha);
            else AcheronBlackHole.DrawDistortion(pos, scale * 1.9f, alpha);
            AcheronBlackHole.DrawWorld(pos, scale, elapsed, alpha);
        }
    }
}
