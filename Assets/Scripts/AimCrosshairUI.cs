using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DiscGolfTour
{
    /// <summary>
    /// Draggable screen-space target circle/crosshair projected onto a 20 m aim sphere
    /// around the disc release point so dragging directly sets initial yaw and launch angle.
    /// </summary>
    [DisallowMultipleComponent]
    public class AimCrosshairUI : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        IPointerDownHandler,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler
    {
        public const float AimDistanceMeters = 20f;
        private const float CanvasEdgePaddingPx = 38f;
        private const float ScreenEdgePaddingPx = 28f;
        private const int ReticleTexSize = 128;
        private const float FadeRate = 10f;

        [Header("References")]
        [SerializeField] private ThrowTestController throwController;
        [SerializeField] private RectTransform canvasRect;
        [SerializeField] private RectTransform crosshairRect;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RawImage reticleImage;

        private Texture2D _reticleTex;
        private bool _isHovered;
        private bool _isDragging;
        private Vector2 _dragScreenOffset;

        private static Color IdleColor => new Color(0.74f, 0.96f, 1.00f, 0.92f);
        private static Color HoverColor => new Color(0.92f, 0.99f, 1.00f, 1.00f);
        private static Color DragColor => new Color(1.00f, 0.90f, 0.42f, 1.00f);

        public bool IsDragging => _isDragging;
        public float CurrentAlpha => canvasGroup != null ? canvasGroup.alpha : 0f;
        public bool IsInteractable => canvasGroup != null && canvasGroup.blocksRaycasts;
        public Vector2 AnchoredPosition => crosshairRect != null ? crosshairRect.anchoredPosition : Vector2.zero;

        private bool CanInteract =>
            throwController != null &&
            throwController.Phase == ThrowTestController.GameplayPhase.PreThrow &&
            throwController.ActiveCameraPreset == 0;

        private void Awake()
        {
            ResolveFallbackReferences();
            EnsureReticleTexture();
            RefreshPositionImmediate();
        }

        private void OnDestroy()
        {
            if (_reticleTex != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_reticleTex);
                }
                else
                {
                    DestroyImmediate(_reticleTex);
                }

                _reticleTex = null;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!CanInteract || crosshairRect == null)
            {
                return;
            }

            Vector2 curScreen = RectTransformUtility.WorldToScreenPoint(null, crosshairRect.position);
            _dragScreenOffset = curScreen - eventData.position;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!CanInteract)
            {
                _isDragging = false;
                return;
            }

            _isDragging = true;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_isDragging || !CanInteract)
            {
                return;
            }

            ApplyScreenAimPosition(eventData.position + _dragScreenOffset);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            _isDragging = false;
        }

        public bool ApplyScreenAimPosition(Vector2 targetScreenPos)
        {
            ResolveFallbackReferences();
            if (!CanInteract)
            {
                return false;
            }

            Camera cam = Camera.main;
            if (cam == null)
            {
                return false;
            }

            float maxX = Mathf.Max(ScreenEdgePaddingPx + 1f, Screen.width - ScreenEdgePaddingPx);
            float maxY = Mathf.Max(ScreenEdgePaddingPx + 1f, Screen.height - ScreenEdgePaddingPx);
            Vector2 clampedScreen = new Vector2(
                Mathf.Clamp(targetScreenPos.x, ScreenEdgePaddingPx, maxX),
                Mathf.Clamp(targetScreenPos.y, ScreenEdgePaddingPx, maxY));

            Ray ray = cam.ScreenPointToRay(clampedScreen);
            Vector3 u = ray.direction.normalized;

            float yawGuessDeg = throwController.BaseLieYawDeg + throwController.IntendedAimYawDeg;
            float launchDeg = throwController.IntendedLaunchAngleDeg;
            Vector3 baseOrigin = throwController.ThrowOriginWorld;

            Vector3 releaseLocalOffset = ThrowTestController.GetPreviewReleaseLocalOffset(throwController.IsPuttingMode);

            for (int iter = 0; iter < 2; iter++)
            {
                Vector3 releaseOrigin = baseOrigin + Quaternion.Euler(0f, yawGuessDeg, 0f) * releaseLocalOffset;
                Vector3 m = ray.origin - releaseOrigin;
                float b = Vector3.Dot(m, u);
                float c = m.sqrMagnitude - AimDistanceMeters * AimDistanceMeters;
                float disc = b * b - c;
                if (disc <= 1e-6f)
                {
                    return false;
                }

                float t = -b + Mathf.Sqrt(disc);
                if (t <= 0.05f)
                {
                    return false;
                }

                Vector3 dir = ((ray.origin + u * t) - releaseOrigin).normalized;
                launchDeg = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;
                if (dir.x * dir.x + dir.z * dir.z > 1e-6f)
                {
                    yawGuessDeg = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                }
            }

            float relYawDeg = Mathf.DeltaAngle(throwController.BaseLieYawDeg, yawGuessDeg);
            throwController.IntendedAimYawDeg = relYawDeg;
            throwController.IntendedLaunchAngleDeg = launchDeg;
            RefreshPositionImmediate();
            return true;
        }

        public void RefreshPositionImmediate()
        {
            ResolveFallbackReferences();
            if (crosshairRect == null)
            {
                return;
            }

            if (CanInteract && TryProjectAimToCanvas(out Vector2 localPos))
            {
                crosshairRect.anchoredPosition = localPos;
            }
        }

        private void LateUpdate()
        {
            ResolveFallbackReferences();
            if (canvasGroup == null || crosshairRect == null)
            {
                return;
            }

            float dt = Mathf.Max(0f, Time.deltaTime);

            if (!CanInteract || !TryProjectAimToCanvas(out Vector2 localPos))
            {
                _isDragging = false;
                _isHovered = false;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
                canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, 0f, FadeRate * dt);
                return;
            }

            crosshairRect.anchoredPosition = localPos;
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;
            canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, 1f, FadeRate * dt);

            float targetScale = _isDragging ? 1.11f : (_isHovered ? 1.07f : 1.00f);
            crosshairRect.localScale = new Vector3(targetScale, targetScale, 1f);

            if (reticleImage != null)
            {
                reticleImage.color = _isDragging ? DragColor : (_isHovered ? HoverColor : IdleColor);
            }
        }

        private Vector3 ComputeAimWorldPoint()
        {
            float worldYawDeg = throwController.BaseLieYawDeg + throwController.IntendedAimYawDeg;
            float launchDeg = throwController.IntendedLaunchAngleDeg;
            Vector3 releaseOrigin = throwController.ThrowOriginWorld
                + Quaternion.Euler(0f, worldYawDeg, 0f) * ThrowTestController.GetPreviewReleaseLocalOffset(throwController.IsPuttingMode);
            float yawRad = worldYawDeg * Mathf.Deg2Rad;
            float launchRad = launchDeg * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(
                Mathf.Cos(launchRad) * Mathf.Sin(yawRad),
                Mathf.Sin(launchRad),
                Mathf.Cos(launchRad) * Mathf.Cos(yawRad));
            return releaseOrigin + dir * AimDistanceMeters;
        }

        private bool TryProjectAimToCanvas(out Vector2 localPos)
        {
            localPos = Vector2.zero;
            if (throwController == null || canvasRect == null)
            {
                return false;
            }

            Camera cam = Camera.main;
            if (cam == null)
            {
                return false;
            }

            Vector3 aimWorld = ComputeAimWorldPoint();
            Vector3 sp = cam.WorldToScreenPoint(aimWorld);
            if (sp.z <= 0.1f)
            {
                return false;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    canvasRect,
                    new Vector2(sp.x, sp.y),
                    null,
                    out localPos))
            {
                return false;
            }

            float halfW = canvasRect.rect.width * 0.5f;
            float halfH = canvasRect.rect.height * 0.5f;
            if (halfW > CanvasEdgePaddingPx && halfH > CanvasEdgePaddingPx)
            {
                float clampX = halfW - CanvasEdgePaddingPx;
                float clampY = halfH - CanvasEdgePaddingPx;
                localPos.x = Mathf.Clamp(localPos.x, -clampX, clampX);
                localPos.y = Mathf.Clamp(localPos.y, -clampY, clampY);
            }
            return true;
        }

        private void EnsureReticleTexture()
        {
            if (reticleImage == null)
            {
                return;
            }

            if (_reticleTex == null)
            {
                _reticleTex = BuildReticleTexture();
            }

            if (reticleImage.texture != _reticleTex)
            {
                reticleImage.texture = _reticleTex;
            }
        }

        private static Texture2D BuildReticleTexture()
        {
            Texture2D tex = new Texture2D(ReticleTexSize, ReticleTexSize, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "AimCrosshairReticleTex"
            };

            Color[] pixels = new Color[ReticleTexSize * ReticleTexSize];
            const float center = (ReticleTexSize - 1) * 0.5f;

            for (int y = 0; y < ReticleTexSize; y++)
            {
                float dy = y - center;
                float absDy = Mathf.Abs(dy);

                for (int x = 0; x < ReticleTexSize; x++)
                {
                    float dx = x - center;
                    float absDx = Mathf.Abs(dx);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);

                    // Foreground shapes
                    float ringFg = 1f - SmoothEdge(1.6f, 2.9f, Mathf.Abs(r - 42f));
                    float dotFg = 1f - SmoothEdge(2.8f, 4.1f, r);

                    float hBandFg = 1f - SmoothEdge(1.4f, 2.6f, absDy);
                    float hInnerFg = SmoothEdge(14.0f, 15.2f, absDx) * (1f - SmoothEdge(33.8f, 35.0f, absDx));
                    float hOuterFg = SmoothEdge(48.0f, 49.2f, absDx) * (1f - SmoothEdge(56.8f, 58.0f, absDx));
                    float hTickFg = hBandFg * Mathf.Max(hInnerFg, hOuterFg);

                    float vBandFg = 1f - SmoothEdge(1.4f, 2.6f, absDx);
                    float vInnerFg = SmoothEdge(14.0f, 15.2f, absDy) * (1f - SmoothEdge(33.8f, 35.0f, absDy));
                    float vOuterFg = SmoothEdge(48.0f, 49.2f, absDy) * (1f - SmoothEdge(56.8f, 58.0f, absDy));
                    float vTickFg = vBandFg * Mathf.Max(vInnerFg, vOuterFg);

                    float fgMask = Mathf.Clamp01(Mathf.Max(ringFg, Mathf.Max(dotFg, Mathf.Max(hTickFg, vTickFg))));

                    // Dark outline halo (~1.8 px wider) for contrast against bright sky & dark foliage
                    float ringOut = 1f - SmoothEdge(3.4f, 4.7f, Mathf.Abs(r - 42f));
                    float dotOut = 1f - SmoothEdge(4.6f, 5.9f, r);

                    float hBandOut = 1f - SmoothEdge(3.2f, 4.4f, absDy);
                    float hInnerOut = SmoothEdge(12.2f, 13.4f, absDx) * (1f - SmoothEdge(35.6f, 36.8f, absDx));
                    float hOuterOut = SmoothEdge(46.2f, 47.4f, absDx) * (1f - SmoothEdge(58.6f, 59.8f, absDx));
                    float hTickOut = hBandOut * Mathf.Max(hInnerOut, hOuterOut);

                    float vBandOut = 1f - SmoothEdge(3.2f, 4.4f, absDx);
                    float vInnerOut = SmoothEdge(12.2f, 13.4f, absDy) * (1f - SmoothEdge(35.6f, 36.8f, absDy));
                    float vOuterOut = SmoothEdge(46.2f, 47.4f, absDy) * (1f - SmoothEdge(58.6f, 59.8f, absDy));
                    float vTickOut = vBandOut * Mathf.Max(vInnerOut, vOuterOut);

                    float outlineMask = Mathf.Clamp01(Mathf.Max(ringOut, Mathf.Max(dotOut, Mathf.Max(hTickOut, vTickOut)))) * 0.65f;
                    float outAlpha = fgMask + outlineMask * (1f - fgMask);

                    if (outAlpha <= 1e-4f)
                    {
                        pixels[y * ReticleTexSize + x] = new Color(1f, 1f, 1f, 0f);
                    }
                    else
                    {
                        float fgWeight = Mathf.Clamp01(fgMask / outAlpha);
                        float cr = Mathf.Lerp(0.03f, 1f, fgWeight);
                        float cg = Mathf.Lerp(0.06f, 1f, fgWeight);
                        float cb = Mathf.Lerp(0.09f, 1f, fgWeight);
                        pixels[y * ReticleTexSize + x] = new Color(cr, cg, cb, outAlpha);
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static float SmoothEdge(float edge0, float edge1, float x)
        {
            float span = edge1 - edge0;
            if (Mathf.Abs(span) <= 1e-6f)
            {
                return x >= edge0 ? 1f : 0f;
            }

            float t = Mathf.Clamp01((x - edge0) / span);
            return t * t * (3f - 2f * t);
        }

        private void ResolveFallbackReferences()
        {
            if (throwController == null)
            {
                throwController = FindAnyObjectByType<ThrowTestController>();
            }

            if (crosshairRect == null)
            {
                crosshairRect = GetComponent<RectTransform>();
            }

            if (canvasRect == null)
            {
                Canvas parentCanvas = GetComponentInParent<Canvas>();
                if (parentCanvas != null)
                {
                    canvasRect = parentCanvas.GetComponent<RectTransform>();
                }
            }

            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }

            if (reticleImage == null)
            {
                reticleImage = GetComponent<RawImage>();
            }
        }
    }
}
