using UnityEngine;

namespace DiscGolfTour
{
    /// <summary>
    /// Picture-in-picture follow camera in the bottom-right corner.
    /// Positions itself a constant distance behind the disc along the exact 3D line
    /// from the throw point through the current disc position.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class FollowCamController : MonoBehaviour
    {
        public const int HiddenTrailLayer = 31;

        [SerializeField] private float followDistance = 2.5f;
        [SerializeField] private float verticalOffset = 0.6f;
        [SerializeField] private Rect viewportRect = new Rect(0.68f, 0.04f, 0.28f, 0.28f);

        private Camera _cam;
        private Vector3 _throwPoint;
        private Vector3 _fallbackDirection = Vector3.forward;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _cam.depth = 1f;
            _cam.rect = viewportRect;
            _cam.cullingMask &= ~(1 << HiddenTrailLayer);
            _cam.enabled = false;
        }

        public void StartFollow(Vector3 throwPoint, Vector3 initialDirection)
        {
            _throwPoint = throwPoint;
            _fallbackDirection = initialDirection.sqrMagnitude > 1e-6f
                ? initialDirection.normalized
                : Vector3.forward;

            if (_cam == null)
            {
                _cam = GetComponent<Camera>();
            }

            _cam.rect = viewportRect;
            _cam.enabled = true;
            UpdateFollow(throwPoint);
        }

        public void UpdateFollow(Vector3 discPosition)
        {
            if (_cam == null || !_cam.enabled)
            {
                return;
            }

            Vector3 fromThrow = discPosition - _throwPoint;
            Vector3 lineDir = fromThrow.sqrMagnitude > 1e-6f
                ? fromThrow.normalized
                : _fallbackDirection;

            Vector3 camPos = discPosition - (lineDir * followDistance) + (Vector3.up * verticalOffset);
            Terrain activeTerrain = Terrain.activeTerrain;
            if (activeTerrain != null)
            {
                float terrainY = activeTerrain.SampleHeight(new Vector3(camPos.x, 0f, camPos.z)) + activeTerrain.GetPosition().y;
                camPos.y = Mathf.Max(camPos.y, terrainY + 0.35f);
            }
            transform.position = camPos;
            transform.LookAt(discPosition);
        }

        public void Hide()
        {
            if (_cam != null)
            {
                _cam.enabled = false;
            }
        }

        private void OnGUI()
        {
            if (_cam == null || !_cam.enabled)
            {
                return;
            }

            // Draw a crisp 2px border around the bottom-right follow-cam viewport.
            float x = viewportRect.x * Screen.width;
            float y = (1f - viewportRect.y - viewportRect.height) * Screen.height;
            float w = viewportRect.width * Screen.width;
            float h = viewportRect.height * Screen.height;

            const float thickness = 2f;
            GUI.Box(new Rect(x - thickness, y - thickness, w + thickness * 2f, thickness), GUIContent.none);
            GUI.Box(new Rect(x - thickness, y + h, w + thickness * 2f, thickness), GUIContent.none);
            GUI.Box(new Rect(x - thickness, y, thickness, h), GUIContent.none);
            GUI.Box(new Rect(x + w, y, thickness, h), GUIContent.none);
        }
    }
}
