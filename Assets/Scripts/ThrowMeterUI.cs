using UnityEngine;
using UnityEngine.UI;

namespace DiscGolfTour
{
    /// <summary>
    /// Visual-only 2-tap throw execution meter:
    /// Tap 1 locks the rocking see-saw bar's hyzer tilt against a pre-slanted target slot.
    /// Tap 2 stops an oscillating release puck along that locked tilted bar, then fades out cleanly.
    /// Contains zero text elements.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class ThrowMeterUI : MonoBehaviour
    {
        private enum MeterStage
        {
            Idle = 0,
            SeeSaw = 1,
            Timing = 2,
            FadeOut = 3
        }

        public const float BarWidthPx = 560f;
        public const float TrackHalfSpanPx = 264f;
        private const float HoldAfterThrowSec = 0.85f;
        private const float FadeOutDurationSec = 0.65f;

        [Header("UI References")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RawImage backdropGlow;
        [SerializeField] private RectTransform targetSlotRoot;
        [SerializeField] private RectTransform targetUpperGuide;
        [SerializeField] private RectTransform targetLowerGuide;
        [SerializeField] private RawImage targetCenterFill;
        [SerializeField] private RectTransform seeSawBarRoot;
        [SerializeField] private RawImage seeSawBarFill;
        [SerializeField] private RectTransform timingOuterZone;
        [SerializeField] private RectTransform timingSweetZone;
        [SerializeField] private RectTransform releasePuckRect;
        [SerializeField] private RawImage releasePuckImage;
        [SerializeField] private RawImage centerFulcrumDot;

        private Texture2D _glowTex;
        private Texture2D _pillTex;
        private Texture2D _circleTex;

        private MeterStage _stage = MeterStage.Idle;
        private bool _isPuttMode;
        private float _intendedHyzerDeg;
        private ThrowErrorModel.MeterDifficultyParams _diff;
        private float _stageTime;
        private float _puckPhase;
        private float _fadeElapsed;

        private float _currentTiltDeg;
        private float _lockedTiltDeg;
        private float _currentPuckNorm;

        private void OnEnable()
        {
            EnsureReferences();
            EnsureTextures();
        }

        private void OnDisable()
        {
            DestroyTexSafe(ref _glowTex);
            DestroyTexSafe(ref _pillTex);
            DestroyTexSafe(ref _circleTex);
        }

        public void ConfigurePreThrow(float intendedHyzerDeg, ThrowErrorModel.MeterDifficultyParams diff)
        {
            EnsureReferences();
            EnsureTextures();

            _isPuttMode = false;
            _stage = MeterStage.Idle;
            _intendedHyzerDeg = intendedHyzerDeg;
            _diff = diff;
            _currentTiltDeg = intendedHyzerDeg;
            _currentPuckNorm = 0f;

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0.78f;
            }

            if (targetSlotRoot != null)
            {
                targetSlotRoot.gameObject.SetActive(true);
            }

            ApplyTargetSlotVisuals();
            ApplyBarRotation(intendedHyzerDeg);

            if (seeSawBarFill != null)
            {
                seeSawBarFill.color = new Color(0.86f, 0.92f, 0.96f, 0.78f);
            }

            SetStage2VisualsVisible(false);
        }

        public void ConfigurePreThrowPutt(float intendedHyzerDeg, ThrowErrorModel.MeterDifficultyParams diff)
        {
            EnsureReferences();
            EnsureTextures();

            _isPuttMode = true;
            _stage = MeterStage.Idle;
            _intendedHyzerDeg = intendedHyzerDeg;
            _lockedTiltDeg = intendedHyzerDeg;
            _diff = diff;
            _currentTiltDeg = intendedHyzerDeg;
            _currentPuckNorm = 0f;

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0.78f;
            }

            if (targetSlotRoot != null)
            {
                targetSlotRoot.gameObject.SetActive(false);
            }

            ApplyBarRotation(intendedHyzerDeg);

            if (seeSawBarFill != null)
            {
                seeSawBarFill.color = new Color(0.86f, 0.92f, 0.96f, 0.78f);
            }

            SetStage2VisualsVisible(true);

            if (timingSweetZone != null)
            {
                Vector2 sz = timingSweetZone.sizeDelta;
                sz.x = Mathf.Max(16f, (TrackHalfSpanPx * 2f) * _diff.TimingSweetSpotHalfNorm);
                timingSweetZone.sizeDelta = sz;
            }

            if (releasePuckImage != null)
            {
                releasePuckImage.color = new Color(1f, 1f, 1f, 0.85f);
            }

            ApplyPuckPosition(0f);
        }

        public void BeginStage1SeeSaw(float intendedHyzerDeg, ThrowErrorModel.MeterDifficultyParams diff)
        {
            EnsureReferences();
            EnsureTextures();

            _isPuttMode = false;
            _stage = MeterStage.SeeSaw;
            _intendedHyzerDeg = intendedHyzerDeg;
            _diff = diff;
            _stageTime = 0f;
            _currentTiltDeg = intendedHyzerDeg;

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1.0f;
            }

            if (targetSlotRoot != null)
            {
                targetSlotRoot.gameObject.SetActive(true);
            }

            ApplyTargetSlotVisuals();
            ApplyBarRotation(_currentTiltDeg);

            if (seeSawBarFill != null)
            {
                seeSawBarFill.color = new Color(0.95f, 0.98f, 1.0f, 0.94f);
            }

            SetStage2VisualsVisible(false);
        }

        public void BeginPuttTiming(float intendedHyzerDeg, ThrowErrorModel.MeterDifficultyParams diff)
        {
            EnsureReferences();
            EnsureTextures();

            _isPuttMode = true;
            _stage = MeterStage.Timing;
            _intendedHyzerDeg = intendedHyzerDeg;
            _lockedTiltDeg = intendedHyzerDeg;
            _diff = diff;
            _puckPhase = -Mathf.PI * 0.5f;
            _currentPuckNorm = -1.0f;

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1.0f;
            }

            if (targetSlotRoot != null)
            {
                targetSlotRoot.gameObject.SetActive(false);
            }

            ApplyBarRotation(_lockedTiltDeg);

            if (seeSawBarFill != null)
            {
                seeSawBarFill.color = new Color(0.82f, 0.96f, 0.90f, 0.96f);
            }

            SetStage2VisualsVisible(true);

            if (timingSweetZone != null)
            {
                Vector2 sz = timingSweetZone.sizeDelta;
                sz.x = Mathf.Max(16f, (TrackHalfSpanPx * 2f) * _diff.TimingSweetSpotHalfNorm);
                timingSweetZone.sizeDelta = sz;
            }

            if (releasePuckImage != null)
            {
                releasePuckImage.color = Color.white;
            }

            ApplyPuckPosition(_currentPuckNorm);
        }

        public float LockStage1AndBeginStage2()
        {
            _lockedTiltDeg = _currentTiltDeg;
            _stage = MeterStage.Timing;
            _puckPhase = -Mathf.PI * 0.5f;
            _currentPuckNorm = -1.0f;

            ApplyBarRotation(_lockedTiltDeg);

            bool hitHyzer = Mathf.Abs(_lockedTiltDeg - _intendedHyzerDeg) <= _diff.HyzerSweetSpotHalfDeg;
            if (seeSawBarFill != null)
            {
                seeSawBarFill.color = hitHyzer
                    ? new Color(0.75f, 1.0f, 0.84f, 0.96f)
                    : new Color(1.0f, 0.76f, 0.45f, 0.96f);
            }

            SetStage2VisualsVisible(true);

            if (timingSweetZone != null)
            {
                Vector2 sz = timingSweetZone.sizeDelta;
                sz.x = Mathf.Max(16f, (TrackHalfSpanPx * 2f) * _diff.TimingSweetSpotHalfNorm);
                timingSweetZone.sizeDelta = sz;
            }

            if (releasePuckImage != null)
            {
                releasePuckImage.color = Color.white;
            }

            ApplyPuckPosition(_currentPuckNorm);
            return _lockedTiltDeg;
        }

        public float LockStage2AndBeginFadeOut()
        {
            float lockedPuckNorm = _currentPuckNorm;
            _stage = MeterStage.FadeOut;
            _fadeElapsed = 0f;

            bool hitHyzer = Mathf.Abs(_lockedTiltDeg - _intendedHyzerDeg) <= _diff.HyzerSweetSpotHalfDeg;
            bool hitTiming = Mathf.Abs(lockedPuckNorm) <= _diff.TimingSweetSpotHalfNorm;

            if (releasePuckImage != null)
            {
                if (_isPuttMode)
                {
                    releasePuckImage.color = hitTiming
                        ? new Color(0.65f, 1.0f, 0.78f, 1f)
                        : new Color(1.0f, 0.42f, 0.36f, 1f);
                }
                else if (hitHyzer && hitTiming)
                {
                    releasePuckImage.color = new Color(0.65f, 1.0f, 0.78f, 1f);
                }
                else if (hitHyzer || hitTiming)
                {
                    releasePuckImage.color = new Color(1.0f, 0.82f, 0.30f, 1f);
                }
                else
                {
                    releasePuckImage.color = new Color(1.0f, 0.42f, 0.36f, 1f);
                }
            }

            return lockedPuckNorm;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            if (_stage == MeterStage.SeeSaw)
            {
                _stageTime += deltaTime;
                _currentTiltDeg = _intendedHyzerDeg +
                    ThrowErrorModel.SeeSawSweepDeg * Mathf.Sin(_stageTime * _diff.SeeSawFreqHz * Mathf.PI * 2f);
                ApplyBarRotation(_currentTiltDeg);
            }
            else if (_stage == MeterStage.Timing)
            {
                _puckPhase += deltaTime * _diff.PuckFreqHz * Mathf.PI * 2f;
                _currentPuckNorm = Mathf.Sin(_puckPhase);
                ApplyPuckPosition(_currentPuckNorm);
            }
            else if (_stage == MeterStage.FadeOut)
            {
                _fadeElapsed += deltaTime;
                if (canvasGroup != null)
                {
                    if (_fadeElapsed <= HoldAfterThrowSec)
                    {
                        canvasGroup.alpha = 1.0f;
                    }
                    else
                    {
                        float t = Mathf.Clamp01((_fadeElapsed - HoldAfterThrowSec) / FadeOutDurationSec);
                        canvasGroup.alpha = 1.0f - t;
                    }
                }
            }
        }

        private void ApplyTargetSlotVisuals()
        {
            float centerVisualDeg = MapVisualBarAngleDeg(_intendedHyzerDeg);
            float upperVisualDeg = MapVisualBarAngleDeg(_intendedHyzerDeg + _diff.HyzerSweetSpotHalfDeg);
            float lowerVisualDeg = MapVisualBarAngleDeg(_intendedHyzerDeg - _diff.HyzerSweetSpotHalfDeg);

            if (targetSlotRoot != null)
            {
                targetSlotRoot.localEulerAngles = new Vector3(0f, 0f, centerVisualDeg);
            }

            if (targetUpperGuide != null)
            {
                targetUpperGuide.localEulerAngles = new Vector3(0f, 0f, upperVisualDeg - centerVisualDeg);
            }

            if (targetLowerGuide != null)
            {
                targetLowerGuide.localEulerAngles = new Vector3(0f, 0f, lowerVisualDeg - centerVisualDeg);
            }

            if (targetCenterFill != null)
            {
                float t = Mathf.InverseLerp(2.0f, 6.0f, _diff.HyzerSweetSpotHalfDeg);
                Vector2 sz = targetCenterFill.rectTransform.sizeDelta;
                sz.y = Mathf.Lerp(28f, 68f, t);
                targetCenterFill.rectTransform.sizeDelta = sz;
            }
        }

        private void ApplyBarRotation(float deg)
        {
            if (seeSawBarRoot != null)
            {
                seeSawBarRoot.localEulerAngles = new Vector3(0f, 0f, MapVisualBarAngleDeg(deg));
            }
        }

        private static float MapVisualBarAngleDeg(float deg)
        {
            float abs = Mathf.Abs(deg);
            if (abs <= 35f)
            {
                return deg;
            }

            float sign = Mathf.Sign(deg);
            float extra = abs - 35f;
            float compressed = 35f + 22f * (float)System.Math.Tanh(extra / 38f);
            return sign * compressed;
        }

        private void ApplyPuckPosition(float norm)
        {
            if (releasePuckRect != null)
            {
                releasePuckRect.anchoredPosition = new Vector2(norm * TrackHalfSpanPx, 0f);
            }
        }

        private void SetStage2VisualsVisible(bool visible)
        {
            if (timingOuterZone != null)
            {
                timingOuterZone.gameObject.SetActive(visible);
            }

            if (timingSweetZone != null)
            {
                timingSweetZone.gameObject.SetActive(visible);
            }

            if (releasePuckImage != null)
            {
                releasePuckImage.enabled = visible;
            }
        }

        private void EnsureReferences()
        {
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }

            if (backdropGlow == null) backdropGlow = transform.Find("BackdropGlow")?.GetComponent<RawImage>();
            if (targetSlotRoot == null) targetSlotRoot = transform.Find("TargetSlotRoot") as RectTransform;
            if (targetSlotRoot != null)
            {
                if (targetUpperGuide == null) targetUpperGuide = targetSlotRoot.Find("TargetUpperGuide") as RectTransform;
                if (targetLowerGuide == null) targetLowerGuide = targetSlotRoot.Find("TargetLowerGuide") as RectTransform;
                if (targetCenterFill == null) targetCenterFill = targetSlotRoot.Find("TargetCenterFill")?.GetComponent<RawImage>();
            }

            if (seeSawBarRoot == null) seeSawBarRoot = transform.Find("SeeSawBarRoot") as RectTransform;
            if (seeSawBarRoot != null)
            {
                if (seeSawBarFill == null) seeSawBarFill = seeSawBarRoot.Find("SeeSawBarFill")?.GetComponent<RawImage>();
                if (timingOuterZone == null) timingOuterZone = seeSawBarRoot.Find("TimingOuterZone") as RectTransform;
                if (timingSweetZone == null) timingSweetZone = seeSawBarRoot.Find("TimingSweetZone") as RectTransform;
                if (releasePuckRect == null) releasePuckRect = seeSawBarRoot.Find("ReleasePuck") as RectTransform;
                if (releasePuckImage == null && releasePuckRect != null) releasePuckImage = releasePuckRect.GetComponent<RawImage>();
                if (centerFulcrumDot == null) centerFulcrumDot = seeSawBarRoot.Find("CenterFulcrumDot")?.GetComponent<RawImage>();
            }
        }

        private void EnsureTextures()
        {
            if (_glowTex == null)
            {
                _glowTex = BuildRadialGlowTexture(256);
            }

            if (_pillTex == null)
            {
                _pillTex = BuildRoundedPillTexture(256, 64);
            }

            if (_circleTex == null)
            {
                _circleTex = BuildCircleTexture(128);
            }

            if (backdropGlow != null && backdropGlow.texture != _glowTex) backdropGlow.texture = _glowTex;
            if (targetCenterFill != null && targetCenterFill.texture != _pillTex) targetCenterFill.texture = _pillTex;
            if (seeSawBarFill != null && seeSawBarFill.texture != _pillTex) seeSawBarFill.texture = _pillTex;
            if (releasePuckImage != null && releasePuckImage.texture != _circleTex) releasePuckImage.texture = _circleTex;
            if (centerFulcrumDot != null && centerFulcrumDot.texture != _circleTex) centerFulcrumDot.texture = _circleTex;

            if (timingOuterZone != null)
            {
                RawImage img = timingOuterZone.GetComponent<RawImage>();
                if (img != null && img.texture != _pillTex) img.texture = _pillTex;
            }

            if (timingSweetZone != null)
            {
                RawImage img = timingSweetZone.GetComponent<RawImage>();
                if (img != null && img.texture != _pillTex) img.texture = _pillTex;
            }
        }

        private static Texture2D BuildRadialGlowTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 1f - Smooth01(0.15f, 1.0f, r);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a * a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildRoundedPillTexture(int width, int height)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color32[] pixels = new Color32[width * height];
            float halfH = height * 0.5f;
            float innerHalfW = width * 0.5f - halfH;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float px = (x + 0.5f) - width * 0.5f;
                    float py = (y + 0.5f) - halfH;
                    float qx = Mathf.Max(0f, Mathf.Abs(px) - innerHalfW);
                    float dist = Mathf.Sqrt(qx * qx + py * py) - (halfH - 1.5f);
                    float a = 1f - Smooth01(-1.0f, 1.2f, dist);
                    pixels[y * width + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildCircleTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 1f - Smooth01(0.76f, 0.96f, r);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static float Smooth01(float edge0, float edge1, float x)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, x));
        }

        private static void DestroyTexSafe(ref Texture2D tex)
        {
            if (tex == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(tex);
            }
            else
            {
                DestroyImmediate(tex);
            }

            tex = null;
        }
    }
}
