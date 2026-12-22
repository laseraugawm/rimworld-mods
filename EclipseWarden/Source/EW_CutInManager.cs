using System;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace EclipseWarden
{
    /// <summary>Screen-space presentation: ultimate cut-in banner, dome darkness overlay, gold flash.</summary>
    public class EW_CutInManager : GameComponent
    {
        private float cutRemaining;
        private float cutTotal = 1f;

        private int domeTicksLeft;
        private int domeTicksTotal = 1;

        private float flashRemaining;
        private const float FlashTotal = 0.55f;

        private Texture2D banner;
        private bool bannerTried;

        public EW_CutInManager(Game game) { }

        public static EW_CutInManager Instance => Current.Game?.GetComponent<EW_CutInManager>();

        public void TriggerCutIn(float seconds)
        {
            if (EWMod.S != null && !EWMod.S.showCutIn) return;
            cutTotal = Mathf.Max(0.3f, seconds);
            cutRemaining = cutTotal;
            try
            {
                if (EWMod.S == null || EWMod.S.playSfx) EW_DefOf.EW_Sound_CutIn?.PlayOneShotOnCamera();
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
                float vig = EWMod.S != null ? EWMod.S.vignette : 0.6f;
                Rect full = new Rect(0f, 0f, UI.screenWidth, UI.screenHeight);

                if (domeTicksLeft > 0 && vig > 0.01f)
                {
                    float t = 1f - (float)domeTicksLeft / domeTicksTotal;
                    float env = t < 0.2f ? t / 0.2f : (t > 0.85f ? (1f - t) / 0.15f : 1f);
                    GUI.color = new Color(0.10f, 0.063f, 0.19f, Mathf.Clamp01(env) * vig * 0.85f);
                    GUI.DrawTexture(full, BaseContent.WhiteTex);
                    // faint gold corona line along the edges
                    GUI.color = new Color(1f, 0.77f, 0.24f, Mathf.Clamp01(env) * vig * 0.35f);
                    float e = 3f;
                    GUI.DrawTexture(new Rect(0f, 0f, full.width, e), BaseContent.WhiteTex);
                    GUI.DrawTexture(new Rect(0f, full.height - e, full.width, e), BaseContent.WhiteTex);
                }

                if (cutRemaining > 0f) DrawBanner(vig);

                if (flashRemaining > 0f && vig > 0.01f)
                {
                    float f = flashRemaining / FlashTotal;
                    GUI.color = new Color(1f, 0.95f, 0.8f, f * f * Mathf.Lerp(0.3f, 0.85f, vig));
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

        private void DrawBanner(float vig)
        {
            if (!bannerTried)
            {
                bannerTried = true;
                banner = ContentFinder<Texture2D>.Get("VFX/EW_CutInBanner", false);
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
                Widgets.Label(new Rect(0f, y, UI.screenWidth, h), "T O T A L I T Y");
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Small;
            }
        }
    }
}
