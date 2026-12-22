using System;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace AbyssalCantor
{
    /// <summary>Screen-space presentation: ultimate cut-in banner, dome darkness overlay, foam flash.</summary>
    public class AC_CutInManager : GameComponent
    {
        private float cutRemaining;
        private float cutTotal = 1f;

        private int domeTicksLeft;
        private int domeTicksTotal = 1;

        private float flashRemaining;
        private const float FlashTotal = 0.55f;

        private Texture2D banner;
        private bool bannerTried;
        private Texture2D[] cutFrames;

        public AC_CutInManager(Game game) { }

        public static AC_CutInManager Instance => Current.Game?.GetComponent<AC_CutInManager>();

        public void TriggerCutIn(float seconds)
        {
            if (ACMod.S != null && !ACMod.S.showCutIn) return;
            cutTotal = Mathf.Max(0.3f, seconds);
            cutRemaining = cutTotal;
            try
            {
                if (ACMod.S == null || ACMod.S.playSfx) AC_DefOf.AC_Sound_CutIn?.PlayOneShotOnCamera();
            }
            catch { }
        }

        public void BeginDome(int ticks)
        {
            domeTicksTotal = Mathf.Max(1, ticks);
            domeTicksLeft = domeTicksTotal;
        }

        public void EndDome()
        {
            domeTicksLeft = 0;
        }

        public void TriggerFlash()
        {
            flashRemaining = FlashTotal;
        }

        public override void GameComponentTick()
        {
            if (domeTicksLeft > 0) domeTicksLeft--;
        }

        public override void GameComponentUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            if (cutRemaining > 0f) cutRemaining = Mathf.Max(0f, cutRemaining - dt);
            if (flashRemaining > 0f) flashRemaining = Mathf.Max(0f, flashRemaining - dt);
        }

        public override void GameComponentOnGUI()
        {
            if (cutRemaining <= 0f && domeTicksLeft <= 0 && flashRemaining <= 0f) return;
            Color old = GUI.color;
            try
            {
                float vig = ACMod.S != null ? ACMod.S.vignette : 0.6f;
                Rect full = new Rect(0f, 0f, UI.screenWidth, UI.screenHeight);

                if (domeTicksLeft > 0 && vig > 0.01f)
                {
                    float t = 1f - (float)domeTicksLeft / domeTicksTotal;
                    float env = t < 0.2f ? t / 0.2f : (t > 0.85f ? (1f - t) / 0.15f : 1f);
                    GUI.color = new Color(0.01f, 0.06f, 0.12f, Mathf.Clamp01(env) * vig * 0.85f);
                    GUI.DrawTexture(full, BaseContent.WhiteTex);
                    // faint gold corona line along the edges
                    GUI.color = new Color(0.1f, 0.9f, 0.8f, Mathf.Clamp01(env) * vig * 0.35f);
                    float e = 3f;
                    GUI.DrawTexture(new Rect(0f, 0f, full.width, e), BaseContent.WhiteTex);
                    GUI.DrawTexture(new Rect(0f, full.height - e, full.width, e), BaseContent.WhiteTex);
                }

                if (cutRemaining > 0f) DrawBanner(vig);

                if (flashRemaining > 0f && vig > 0.01f)
                {
                    float f = flashRemaining / FlashTotal;
                    GUI.color = new Color(0.8f, 1f, 0.98f, f * f * Mathf.Lerp(0.3f, 0.85f, vig));
                    GUI.DrawTexture(full, BaseContent.WhiteTex);
                }
            }
            catch
            {
                cutRemaining = 0f; flashRemaining = 0f; domeTicksLeft = 0;
            }
            finally
            {
                GUI.color = old;
            }
        }

        private void EnsureFrames()
        {
            if (cutFrames != null) return;
            var list = new System.Collections.Generic.List<Texture2D>(ContentFinder<Texture2D>.GetAllInFolder("UI/CutIn"));
            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            cutFrames = list.ToArray();
        }

        /// <summary>Plays the frame sequence in Textures/UI/CutIn across the cut-in's length, between two sliding letterbox bars.</summary>
        private bool DrawFlipbook(float vig)
        {
            EnsureFrames();
            if (cutFrames.Length == 0) return false;
            float t = Mathf.Clamp01(1f - cutRemaining / cutTotal);
            int idx = Mathf.Min(cutFrames.Length - 1, (int)(t * cutFrames.Length));
            float fade = t < 0.06f ? t / 0.06f : (t > 0.9f ? (1f - t) / 0.1f : 1f);
            fade = Mathf.Clamp01(fade);
            float bar = Mathf.Min(UI.screenHeight * 0.14f, 120f) * Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((1f - t) / 0.08f);
            Rect full = new Rect(0f, 0f, UI.screenWidth, UI.screenHeight);

            GUI.color = new Color(0.02f, 0.05f, 0.09f, fade * 0.55f * Mathf.Max(0.3f, vig));
            GUI.DrawTexture(full, BaseContent.WhiteTex);

            // 16:9 picture, as wide as the screen allows, centred
            float w = UI.screenWidth, h = w * 9f / 16f;
            if (h > UI.screenHeight - bar * 2f) { h = UI.screenHeight - bar * 2f; w = h * 16f / 9f; }
            Rect pic = new Rect((UI.screenWidth - w) * 0.5f, (UI.screenHeight - h) * 0.5f, w, h);
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTexture(pic, cutFrames[idx], ScaleMode.StretchToFill);

            GUI.color = new Color(0.04f, 0.9f, 0.8f, fade);
            GUI.DrawTexture(new Rect(0f, bar - 2f, UI.screenWidth, 2f), BaseContent.WhiteTex);
            GUI.DrawTexture(new Rect(0f, UI.screenHeight - bar, UI.screenWidth, 2f), BaseContent.WhiteTex);
            GUI.color = new Color(0f, 0.01f, 0.03f, fade);
            GUI.DrawTexture(new Rect(0f, 0f, UI.screenWidth, bar - 2f), BaseContent.WhiteTex);
            GUI.DrawTexture(new Rect(0f, UI.screenHeight - bar + 2f, UI.screenWidth, bar), BaseContent.WhiteTex);
            return true;
        }

        private void DrawBanner(float vig)
        {
            if (DrawFlipbook(vig)) return;
            if (!bannerTried)
            {
                bannerTried = true;
                banner = ContentFinder<Texture2D>.Get("VFX/AC_CutInBanner", false);
            }
            float t = 1f - cutRemaining / cutTotal;
            float alpha = t < 0.15f ? t / 0.15f : (t > 0.75f ? (1f - t) / 0.25f : 1f);
            alpha = Mathf.Clamp01(alpha);

            // dark backdrop
            GUI.color = new Color(0.10f, 0.063f, 0.19f, alpha * 0.6f * Mathf.Max(0.3f, vig));
            GUI.DrawTexture(new Rect(0f, 0f, UI.screenWidth, UI.screenHeight), BaseContent.WhiteTex);

            float h = Mathf.Min(230f, UI.screenHeight * 0.3f);
            float y = (UI.screenHeight - h) * 0.4f;
            // slide in from the left, then drift slowly
            float slide = t < 0.2f ? Mathf.Lerp(-UI.screenWidth * 0.35f, 0f, 1f - Mathf.Pow(1f - t / 0.2f, 3f)) : Mathf.Lerp(0f, UI.screenWidth * 0.03f, (t - 0.2f) / 0.8f);
            Rect r = new Rect(slide, y, UI.screenWidth, h);

            GUI.color = new Color(1f, 0.77f, 0.24f, alpha);
            GUI.DrawTexture(new Rect(0f, y - 3f, UI.screenWidth, 3f), BaseContent.WhiteTex);
            GUI.DrawTexture(new Rect(0f, y + h, UI.screenWidth, 3f), BaseContent.WhiteTex);

            if (banner != null)
            {
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(r, banner, ScaleMode.ScaleAndCrop);
            }
            else
            {
                GUI.color = new Color(0.04f, 0.02f, 0.08f, alpha * 0.9f);
                GUI.DrawTexture(new Rect(0f, y, UI.screenWidth, h), BaseContent.WhiteTex);
                GUI.color = new Color(1f, 0.77f, 0.24f, alpha);
                Text.Font = GameFont.Medium;
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(new Rect(0f, y, UI.screenWidth, h), "A B Y S S A L   D E S C E N T");
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Small;
            }
        }
    }
}
