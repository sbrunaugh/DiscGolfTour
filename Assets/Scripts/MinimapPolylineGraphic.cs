using System;
using UnityEngine;
using UnityEngine.UI;

namespace DiscGolfTour
{
    /// <summary>
    /// Lightweight uGUI graphic rendering a 2D polyline strip inside a minimap viewport,
    /// with an optional terminal ring+dot landing marker.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(CanvasRenderer))]
    public class MinimapPolylineGraphic : MaskableGraphic
    {
        private Vector2[] _points = new Vector2[128];
        private int _count;
        private float _thickness = 2f;
        private bool _showEndMarker;
        private float _endMarkerRadius = 4.8f;

        public void SetPoints(
            Vector2[] points,
            int count,
            float thickness,
            bool showEndMarker = false,
            float endMarkerRadius = 4.8f)
        {
            if (points == null || count < 2)
            {
                if (_count != 0)
                {
                    _count = 0;
                    _showEndMarker = false;
                    SetVerticesDirty();
                }

                return;
            }

            if (_points.Length < count)
            {
                Array.Resize(ref _points, Mathf.NextPowerOfTwo(count));
            }

            bool changed =
                _count != count ||
                Mathf.Abs(_thickness - thickness) > 1e-4f ||
                _showEndMarker != showEndMarker ||
                Mathf.Abs(_endMarkerRadius - endMarkerRadius) > 1e-4f;

            if (!changed)
            {
                for (int i = 0; i < count; i++)
                {
                    if ((_points[i] - points[i]).sqrMagnitude > 1e-4f)
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (!changed)
            {
                return;
            }

            Array.Copy(points, _points, count);
            _count = count;
            _thickness = Mathf.Max(0.5f, thickness);
            _showEndMarker = showEndMarker;
            _endMarkerRadius = endMarkerRadius;
            SetVerticesDirty();
        }

        public void Clear()
        {
            if (_count != 0)
            {
                _count = 0;
                _showEndMarker = false;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_count < 2)
            {
                return;
            }

            Color32 col32 = color;
            float halfWidth = _thickness * 0.5f;
            int vertBase = 0;

            for (int i = 0; i < _count - 1; i++)
            {
                Vector2 a = _points[i];
                Vector2 b = _points[i + 1];
                Vector2 delta = b - a;
                float len = delta.magnitude;
                if (len < 0.01f)
                {
                    continue;
                }

                Vector2 dir = delta / len;
                Vector2 perp = new Vector2(-dir.y, dir.x) * halfWidth;

                vh.AddVert(a - perp, col32, new Vector4(0f, 0f, 0f, 0f));
                vh.AddVert(a + perp, col32, new Vector4(0f, 1f, 0f, 0f));
                vh.AddVert(b + perp, col32, new Vector4(1f, 1f, 0f, 0f));
                vh.AddVert(b - perp, col32, new Vector4(1f, 0f, 0f, 0f));

                vh.AddTriangle(vertBase + 0, vertBase + 1, vertBase + 2);
                vh.AddTriangle(vertBase + 0, vertBase + 2, vertBase + 3);
                vertBase += 4;
            }

            if (_showEndMarker && _endMarkerRadius > 0.5f)
            {
                Vector2 tip = _points[_count - 1];

                Color32 darkRingCol = new Color32(
                    10,
                    22,
                    16,
                    (byte)Mathf.Clamp(Mathf.RoundToInt(col32.a * 0.65f), 0, 255));
                AddRing(vh, ref vertBase, tip, _endMarkerRadius * 0.48f, _endMarkerRadius + 1.2f, 16, darkRingCol);

                Color32 brightRingCol = new Color32(
                    col32.r,
                    col32.g,
                    col32.b,
                    (byte)Mathf.Min(255, col32.a + 55));
                AddRing(vh, ref vertBase, tip, _endMarkerRadius * 0.56f, _endMarkerRadius, 16, brightRingCol);

                Color32 dotCol = new Color32(
                    235,
                    252,
                    255,
                    (byte)Mathf.Min(255, col32.a + 65));
                AddDisc(vh, ref vertBase, tip, _endMarkerRadius * 0.28f, 10, dotCol);
            }
        }

        private static void AddRing(
            VertexHelper vh,
            ref int vertBase,
            Vector2 center,
            float innerRadius,
            float outerRadius,
            int segments,
            Color32 col)
        {
            int ringStart = vertBase;
            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * (Mathf.PI * 2f);
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                vh.AddVert(center + dir * innerRadius, col, Vector4.zero);
                vh.AddVert(center + dir * outerRadius, col, Vector4.zero);
            }

            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                int a = ringStart + i * 2;
                int b = ringStart + next * 2;
                vh.AddTriangle(a + 0, a + 1, b + 0);
                vh.AddTriangle(a + 1, b + 1, b + 0);
            }

            vertBase += segments * 2;
        }

        private static void AddDisc(
            VertexHelper vh,
            ref int vertBase,
            Vector2 center,
            float radius,
            int segments,
            Color32 col)
        {
            int centerIdx = vertBase;
            vh.AddVert(center, col, Vector4.zero);

            int rimStart = vertBase + 1;
            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * (Mathf.PI * 2f);
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                vh.AddVert(center + dir * radius, col, Vector4.zero);
            }

            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                vh.AddTriangle(centerIdx, rimStart + i, rimStart + next);
            }

            vertBase += 1 + segments;
        }
    }
}
