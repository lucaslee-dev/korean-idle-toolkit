using UnityEngine;
using UnityEngine.UI;

namespace KoreanIdleToolkit
{
    /// <summary>
    /// One-line screen transition. Call ScreenFader.Reveal() on the same frame you switch screens:
    /// the switch is hidden behind a dark cover that then fades out, so nothing pops.
    /// Creates its own top-most overlay canvas, never blocks input and needs no setup.
    /// </summary>
    public sealed class ScreenFader : MonoBehaviour
    {
        private static ScreenFader instance;

        /// <summary>Cover color. Alpha is controlled by the fader.</summary>
        public static Color CoverColor = new Color(0.02f, 0.015f, 0.03f, 1f);

        private Image cover;
        private float startedAt = -99f, hold = 0.05f, fade = 0.34f;

        /// <param name="holdSeconds">How long the screen stays fully covered.</param>
        /// <param name="fadeSeconds">How long the cover takes to fade out.</param>
        public static void Reveal(float holdSeconds = 0.05f, float fadeSeconds = 0.34f)
        {
            if (!Application.isPlaying) return;
            EnsureInstance();
            if (instance == null) return;
            // A second switch during the first half of a running fade keeps that fade (no double blink).
            float running = Time.unscaledTime - instance.startedAt;
            if (running >= 0 && running < instance.hold + instance.fade * 0.5f) return;
            instance.hold = Mathf.Max(0f, holdSeconds);
            instance.fade = Mathf.Max(0.05f, fadeSeconds);
            instance.startedAt = Time.unscaledTime;
            instance.Apply();
        }

        /// <summary>Current cover opacity (0 = fully visible screen).</summary>
        public static float CurrentAlpha
        {
            get { return instance != null && instance.cover != null ? instance.cover.color.a : 0f; }
        }

        private static void EnsureInstance()
        {
            if (instance != null) return;
            // In the editor with domain reload disabled, a cover from the previous Play session can survive. Remove it.
            foreach (var old in Resources.FindObjectsOfTypeAll<ScreenFader>())
                if (old != null) Destroy(old.gameObject);

            var host = new GameObject("ScreenFader", typeof(RectTransform), typeof(Canvas));
            host.hideFlags = HideFlags.DontSave;
            DontDestroyOnLoad(host);
            var canvas = host.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;

            var child = new GameObject("Cover", typeof(RectTransform), typeof(Image));
            child.transform.SetParent(host.transform, false);
            var rect = (RectTransform)child.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            instance = host.AddComponent<ScreenFader>();
            instance.cover = child.GetComponent<Image>();
            instance.cover.raycastTarget = false;
            instance.cover.enabled = false;
        }

        private void Update() { Apply(); }

        private void Apply()
        {
            if (cover == null) return;
            float age = Time.unscaledTime - startedAt;
            float alpha = age < 0 ? 0f : age < hold ? 1f : age < hold + fade ? 1f - Smooth((age - hold) / fade) : 0f;
            cover.enabled = alpha > 0.001f;
            if (cover.enabled)
            {
                Color c = CoverColor;
                c.a = alpha;
                cover.color = c;
            }
        }

        private static float Smooth(float u)
        {
            u = Mathf.Clamp01(u);
            return u * u * (3f - 2f * u);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
