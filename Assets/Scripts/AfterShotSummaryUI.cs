using UnityEngine;
using UnityEngine.UI;

namespace DiscGolfTour
{
    [DisallowMultipleComponent]
    public sealed class AfterShotSummaryUI : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Image accentBar;
        [SerializeField] private Text titleText;
        [SerializeField] private Text shotDistanceValueText;
        [SerializeField] private Text toPinValueText;

        [Header("Fade Timing")]
        [SerializeField] private float fadeInSpeed = 7f;
        [SerializeField] private float fadeOutSpeed = 5f;

        private static readonly Color NormalAccentColor = new Color(0.32f, 0.72f, 0.98f, 1f);
        private static readonly Color NormalTitleColor = new Color(0.84f, 0.90f, 0.97f, 1f);
        private static readonly Color HitAccentColor = new Color(0.24f, 0.88f, 0.54f, 1f);
        private static readonly Color HitTitleColor = new Color(0.42f, 0.96f, 0.68f, 1f);
        private static Color TreeAccentColor => new Color(0.95f, 0.62f, 0.20f, 1f);
        private static Color TreeTitleColor => new Color(1.00f, 0.78f, 0.40f, 1f);

        private float _targetAlpha;

        public float CurrentAlpha => canvasGroup != null ? canvasGroup.alpha : 0f;
        public string CurrentTitle => titleText != null ? titleText.text : string.Empty;

        private void Awake()
        {
            ResolveFallbackReferences();
            HideImmediate();
        }

        public void ShowSummary(int shotNumber, float shotDistanceM, float distanceToPinM, bool hitTarget, bool hitTree = false, string customHitTitle = null)
        {
            ResolveFallbackReferences();

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            if (hitTarget)
            {
                if (titleText != null)
                {
                    titleText.text = string.IsNullOrEmpty(customHitTitle) ? "TARGET HIT!" : customHitTitle;
                    titleText.color = HitTitleColor;
                }

                if (accentBar != null)
                {
                    accentBar.color = HitAccentColor;
                }

                if (toPinValueText != null)
                {
                    toPinValueText.text = "0.0 m";
                    toPinValueText.color = HitTitleColor;
                }
            }
            else if (hitTree)
            {
                if (titleText != null)
                {
                    titleText.text = $"SHOT {Mathf.Max(1, shotNumber)}  \u2022  TREE HIT";
                    titleText.color = TreeTitleColor;
                }

                if (accentBar != null)
                {
                    accentBar.color = TreeAccentColor;
                }

                if (toPinValueText != null)
                {
                    toPinValueText.text = $"{Mathf.Max(0f, distanceToPinM):0.0} m";
                    toPinValueText.color = Color.white;
                }
            }
            else
            {
                if (titleText != null)
                {
                    titleText.text = $"SHOT {Mathf.Max(1, shotNumber)} SUMMARY";
                    titleText.color = NormalTitleColor;
                }

                if (accentBar != null)
                {
                    accentBar.color = NormalAccentColor;
                }

                if (toPinValueText != null)
                {
                    toPinValueText.text = $"{Mathf.Max(0f, distanceToPinM):0.0} m";
                    toPinValueText.color = Color.white;
                }
            }

            if (shotDistanceValueText != null)
            {
                shotDistanceValueText.text = $"{Mathf.Max(0f, shotDistanceM):0.0} m";
            }

            _targetAlpha = 1f;
        }

        public void FadeOut()
        {
            _targetAlpha = 0f;
        }

        public void HideImmediate()
        {
            ResolveFallbackReferences();
            _targetAlpha = 0f;
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }
        }

        public void Tick(float deltaTime)
        {
            if (canvasGroup == null)
            {
                return;
            }

            float dt = Mathf.Max(0f, deltaTime);
            float rate = _targetAlpha > canvasGroup.alpha ? fadeInSpeed : fadeOutSpeed;
            canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, _targetAlpha, rate * dt);
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        private void ResolveFallbackReferences()
        {
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }

            if (accentBar == null)
            {
                Transform t = transform.Find("AccentBar");
                if (t != null) accentBar = t.GetComponent<Image>();
            }

            if (titleText == null)
            {
                Transform t = transform.Find("TitleText");
                if (t != null) titleText = t.GetComponent<Text>();
            }

            if (shotDistanceValueText == null)
            {
                Transform t = transform.Find("ShotDistanceValue");
                if (t != null) shotDistanceValueText = t.GetComponent<Text>();
            }

            if (toPinValueText == null)
            {
                Transform t = transform.Find("ToPinValue");
                if (t != null) toPinValueText = t.GetComponent<Text>();
            }
        }
    }
}
