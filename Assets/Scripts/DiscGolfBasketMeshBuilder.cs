using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DiscGolfTour
{
    public enum BasketBaseStyle
    {
        PortableRing = 0,
        InGroundCollar = 1
    }

    [Serializable]
    public struct DiscGolfBasketSpec
    {
        [Header("Base")]
        public BasketBaseStyle BaseStyle;
        public float PoleRadius;
        public float BaseRingRadius;
        public int BaseStrutCount;

        [Header("Top Band")]
        public float BandBottomY;
        public float BandTopY;
        public float BandRadius;
        public float BandThickness;

        [Header("Catcher Tray")]
        public float TrayBottomY;
        public float TrayTopY;
        public float TrayBottomRadius;
        public float TrayTopRadius;
        public int TraySpokeCount;
        public float WireRadius;
        public float RimWireRadius;

        [Header("Chains")]
        public int OuterChainCount;
        public int InnerChainCount;
        public float OuterHangerRadius;
        public float InnerHangerRadius;
        public float ChainTopY;
        public float OuterBottomRingRadius;
        public float OuterBottomRingY;
        public float InnerBottomRingRadius;
        public float InnerBottomRingY;

        public static DiscGolfBasketSpec Default => new DiscGolfBasketSpec
        {
            BaseStyle = BasketBaseStyle.PortableRing,
            PoleRadius = 0.022f,
            BaseRingRadius = 0.30f,
            BaseStrutCount = 4,

            BandBottomY = 1.33f,
            BandTopY = 1.44f,
            BandRadius = 0.285f,
            BandThickness = 0.006f,

            TrayBottomY = 0.62f,
            TrayTopY = 0.82f,
            TrayBottomRadius = 0.285f,
            TrayTopRadius = 0.335f,
            TraySpokeCount = 16,
            WireRadius = 0.0045f,
            RimWireRadius = 0.0060f,

            OuterChainCount = 12,
            InnerChainCount = 12,
            OuterHangerRadius = 0.268f,
            InnerHangerRadius = 0.165f,
            ChainTopY = 1.335f,
            OuterBottomRingRadius = 0.048f,
            OuterBottomRingY = 0.665f,
            InnerBottomRingRadius = 0.038f,
            InnerBottomRingY = 0.685f
        };
    }

    /// <summary>
    /// Builds a watertight, PDGA-proportioned procedural Disc Golf Basket mesh
    /// with 3 submeshes: Top Band (0), Frame/Pole/Tray/Base (1), and Chains/Rings (2).
    /// Pivot is at ground level (0, 0, 0).
    /// </summary>
    public static class DiscGolfBasketMeshBuilder
    {
        private const int BandRadialSegments = 48;
        private const int PoleRadialSegments = 20;
        private const int TrayRingMajorSegments = 36;
        private const int WireTubeSides = 5;
        private const int BaseRingMajorSegments = 40;
        private const int BaseRingMinorSegments = 8;

        private sealed class MeshBuffers
        {
            public readonly List<Vector3> Vertices = new List<Vector3>(24000);
            public readonly List<Vector2> UVs = new List<Vector2>(24000);
            public readonly List<int>[] SubmeshTriangles =
            {
                new List<int>(4096),
                new List<int>(16384),
                new List<int>(48000)
            };
        }

        public static Mesh BuildMesh(DiscGolfBasketSpec spec)
        {
            spec = SanitizeSpec(spec);
            var buf = new MeshBuffers();

            BuildTopBand(buf, spec, submesh: 0);
            BuildFrame(buf, spec, submesh: 1);
            BuildChains(buf, spec, submesh: 2);

            var mesh = new Mesh
            {
                name = "DiscGolfBasket"
            };

            if (buf.Vertices.Count > 65000)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.SetVertices(buf.Vertices);
            mesh.SetUVs(0, buf.UVs);
            mesh.subMeshCount = 3;
            for (int s = 0; s < 3; s++)
            {
                mesh.SetTriangles(buf.SubmeshTriangles[s], s);
            }

            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static DiscGolfBasketSpec SanitizeSpec(DiscGolfBasketSpec spec)
        {
            spec.PoleRadius = Mathf.Max(0.012f, spec.PoleRadius);
            spec.BaseRingRadius = Mathf.Max(0.18f, spec.BaseRingRadius);
            spec.BaseStrutCount = Mathf.Clamp(spec.BaseStrutCount, 3, 8);

            spec.BandRadius = Mathf.Max(0.18f, spec.BandRadius);
            spec.BandThickness = Mathf.Clamp(spec.BandThickness, 0.002f, 0.02f);
            spec.BandBottomY = Mathf.Max(1.0f, spec.BandBottomY);
            spec.BandTopY = Mathf.Max(spec.BandBottomY + 0.04f, spec.BandTopY);

            spec.TrayBottomY = Mathf.Max(0.30f, spec.TrayBottomY);
            spec.TrayTopY = Mathf.Max(spec.TrayBottomY + 0.10f, spec.TrayTopY);
            spec.TrayBottomRadius = Mathf.Max(0.15f, spec.TrayBottomRadius);
            spec.TrayTopRadius = Mathf.Max(spec.TrayBottomRadius, spec.TrayTopRadius);
            spec.TraySpokeCount = Mathf.Clamp(spec.TraySpokeCount, 8, 24);
            spec.WireRadius = Mathf.Clamp(spec.WireRadius, 0.002f, 0.012f);
            spec.RimWireRadius = Mathf.Clamp(spec.RimWireRadius, spec.WireRadius, 0.015f);

            spec.OuterChainCount = Mathf.Clamp(spec.OuterChainCount, 6, 24);
            spec.InnerChainCount = Mathf.Clamp(spec.InnerChainCount, 0, 18);
            spec.OuterHangerRadius = Mathf.Clamp(spec.OuterHangerRadius, 0.12f, spec.BandRadius - spec.BandThickness - 0.004f);
            spec.InnerHangerRadius = Mathf.Clamp(spec.InnerHangerRadius, spec.PoleRadius + 0.04f, spec.OuterHangerRadius - 0.03f);
            spec.ChainTopY = Mathf.Clamp(spec.ChainTopY, spec.TrayTopY + 0.25f, spec.BandTopY - 0.01f);
            spec.OuterBottomRingRadius = Mathf.Max(spec.PoleRadius + 0.012f, spec.OuterBottomRingRadius);
            spec.InnerBottomRingRadius = Mathf.Max(spec.PoleRadius + 0.008f, spec.InnerBottomRingRadius);
            return spec;
        }

        private static void BuildTopBand(MeshBuffers buf, DiscGolfBasketSpec spec, int submesh)
        {
            float rOuter = spec.BandRadius;
            float rInner = spec.BandRadius - spec.BandThickness;
            float y0 = spec.BandBottomY;
            float y1 = spec.BandTopY;

            // Outer cylindrical wall (outward-facing)
            AddCylinderWall(buf, submesh, rOuter, y0, y1, BandRadialSegments, outward: true);

            // Inner cylindrical wall (inward-facing)
            AddCylinderWall(buf, submesh, rInner, y0, y1, BandRadialSegments, outward: false);

            // Flat top and bottom annulus lips (separate vertices for crisp normals)
            AddAnnulus(buf, submesh, rInner, rOuter, y1, BandRadialSegments, faceUp: true);
            AddAnnulus(buf, submesh, rInner, rOuter, y0, BandRadialSegments, faceUp: false);

            // Top pole end-cap & 8 radial crown support struts connecting pole hub to inner band wall
            float hubY = Mathf.Lerp(y0, y1, 0.72f);
            AddClosedCylinder(buf, submesh, spec.PoleRadius * 1.45f, hubY - 0.018f, y1 + 0.005f, 16);

            const int crownStrutCount = 8;
            for (int i = 0; i < crownStrutCount; i++)
            {
                float theta = (i / (float)crownStrutCount) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta));
                Vector3 p0 = dir * (spec.PoleRadius * 1.2f) + Vector3.up * hubY;
                Vector3 p1 = dir * (rInner + 0.001f) + Vector3.up * (hubY + 0.008f);
                AddStraightTube(buf, submesh, p0, p1, 0.005f, 5);
            }
        }

        private static void BuildFrame(MeshBuffers buf, DiscGolfBasketSpec spec, int submesh)
        {
            float poleBottomY = spec.BaseStyle == BasketBaseStyle.InGroundCollar ? -0.18f : 0.005f;
            float poleTopY = spec.BandTopY - 0.005f;

            // 1. Center pole
            AddClosedCylinder(buf, submesh, spec.PoleRadius, poleBottomY, poleTopY, PoleRadialSegments);

            // 2. Base
            if (spec.BaseStyle == BasketBaseStyle.PortableRing)
            {
                float ringY = 0.007f;
                AddHorizontalTorus(buf, submesh, spec.BaseRingRadius, ringY, 0.007f, BaseRingMajorSegments, BaseRingMinorSegments);

                // Lower pole collar
                AddClosedCylinder(buf, submesh, spec.PoleRadius * 1.38f, 0.008f, 0.155f, 16);

                for (int i = 0; i < spec.BaseStrutCount; i++)
                {
                    float theta = (i / (float)spec.BaseStrutCount) * Mathf.PI * 2f + Mathf.PI * 0.25f;
                    Vector3 radial = new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta));

                    // Lower horizontal spoke
                    Vector3 innerLow = radial * (spec.PoleRadius * 1.15f) + Vector3.up * 0.014f;
                    Vector3 outerLow = radial * (spec.BaseRingRadius - 0.002f) + Vector3.up * ringY;
                    AddStraightTube(buf, submesh, innerLow, outerLow, 0.0055f, 5);

                    // Angled diagonal brace
                    Vector3 innerHigh = radial * (spec.PoleRadius * 1.25f) + Vector3.up * 0.145f;
                    AddStraightTube(buf, submesh, innerHigh, outerLow, 0.0055f, 5);
                }
            }
            else
            {
                // In-ground concrete/turf collar flange
                AddClosedCylinder(buf, submesh, spec.PoleRadius * 2.15f, -0.025f, 0.032f, 20);
            }

            // 3. Catcher tray mounting collar
            AddClosedCylinder(buf, submesh, spec.PoleRadius * 1.60f, spec.TrayBottomY - 0.045f, spec.TrayBottomY + 0.025f, 16);

            // 4. Catcher tray horizontal wire rings
            float midY = Mathf.Lerp(spec.TrayBottomY, spec.TrayTopY, 0.50f);
            float midR = Mathf.Lerp(spec.TrayBottomRadius, spec.TrayTopRadius, 0.50f);
            float innerFloorR = Mathf.Lerp(spec.PoleRadius, spec.TrayBottomRadius, 0.48f);

            AddHorizontalTorus(buf, submesh, spec.TrayTopRadius, spec.TrayTopY, spec.RimWireRadius, TrayRingMajorSegments, 6);
            AddHorizontalTorus(buf, submesh, midR, midY, spec.WireRadius, TrayRingMajorSegments, 6);
            AddHorizontalTorus(buf, submesh, spec.TrayBottomRadius, spec.TrayBottomY, spec.WireRadius * 1.1f, TrayRingMajorSegments, 6);
            AddHorizontalTorus(buf, submesh, innerFloorR, spec.TrayBottomY, spec.WireRadius, 28, 6);

            // 5. Catcher tray radial + flared vertical wire ribs with top rim hook nubs
            for (int i = 0; i < spec.TraySpokeCount; i++)
            {
                float theta = (i / (float)spec.TraySpokeCount) * Mathf.PI * 2f;
                Vector3 radial = new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta));

                float rHub = spec.PoleRadius * 1.35f;
                float rFloorEnd = spec.TrayBottomRadius - 0.014f;
                float rCorner = spec.TrayBottomRadius;
                float rTop = spec.TrayTopRadius;

                Vector3[] ribPath =
                {
                    radial * rHub + Vector3.up * spec.TrayBottomY,
                    radial * (rFloorEnd * 0.55f) + Vector3.up * spec.TrayBottomY,
                    radial * rFloorEnd + Vector3.up * spec.TrayBottomY,
                    radial * (rCorner - 0.002f) + Vector3.up * (spec.TrayBottomY + 0.014f),
                    radial * midR + Vector3.up * midY,
                    radial * rTop + Vector3.up * spec.TrayTopY,
                    radial * (rTop + 0.004f) + Vector3.up * (spec.TrayTopY + 0.007f),
                    radial * (rTop - 0.005f) + Vector3.up * (spec.TrayTopY + 0.004f)
                };

                AddSweptTube(buf, submesh, ribPath, spec.WireRadius, WireTubeSides, closedLoop: false);
            }

            // 6. Top chain hanger wire rings tucked under the top band
            float hangerRingY = spec.ChainTopY + 0.004f;
            AddHorizontalTorus(buf, submesh, spec.OuterHangerRadius, hangerRingY, spec.WireRadius, 32, 6);
            if (spec.InnerChainCount > 0)
            {
                AddHorizontalTorus(buf, submesh, spec.InnerHangerRadius, hangerRingY, spec.WireRadius, 24, 6);
            }
        }

        private static void BuildChains(MeshBuffers buf, DiscGolfBasketSpec spec, int submesh)
        {
            // Loose sliding rings around the center pole inside the tray
            AddHorizontalTorus(buf, submesh, spec.OuterBottomRingRadius, spec.OuterBottomRingY, 0.0045f, 28, 6);
            if (spec.InnerChainCount > 0)
            {
                AddHorizontalTorus(buf, submesh, spec.InnerBottomRingRadius, spec.InnerBottomRingY, 0.0040f, 24, 6);
            }

            // Outer chain strands
            for (int i = 0; i < spec.OuterChainCount; i++)
            {
                float theta = (i / (float)spec.OuterChainCount) * Mathf.PI * 2f;
                BuildChainStrand(
                    buf,
                    submesh,
                    theta,
                    spec.OuterHangerRadius,
                    spec.ChainTopY,
                    spec.OuterBottomRingRadius,
                    spec.OuterBottomRingY);
            }

            // Inner chain strands (staggered half-step in azimuth)
            float innerPhase = spec.InnerChainCount > 0 ? Mathf.PI / spec.InnerChainCount : 0f;
            for (int i = 0; i < spec.InnerChainCount; i++)
            {
                float theta = (i / (float)spec.InnerChainCount) * Mathf.PI * 2f + innerPhase;
                BuildChainStrand(
                    buf,
                    submesh,
                    theta,
                    spec.InnerHangerRadius,
                    spec.ChainTopY,
                    spec.InnerBottomRingRadius,
                    spec.InnerBottomRingY);
            }
        }

        private static void BuildChainStrand(
            MeshBuffers buf,
            int submesh,
            float theta,
            float rTop,
            float yTop,
            float rBot,
            float yBot)
        {
            Vector3 radial = new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta));
            Vector3 azimuthTangent = new Vector3(-Mathf.Sin(theta), 0f, Mathf.Cos(theta));

            // Top attachment loop around the hanger ring
            Vector3 hangerPos = radial * rTop + Vector3.up * (yTop + 0.004f);
            AddOrientedTorus(buf, submesh, hangerPos, Vector3.up, radial, 0.0085f, 0.0028f, 8, 5);

            // Sample smooth catenary-like drape curve
            const int curveSamples = 24;
            Vector3[] curvePts = new Vector3[curveSamples + 1];
            float[] cumLen = new float[curveSamples + 1];

            for (int i = 0; i <= curveSamples; i++)
            {
                float t = i / (float)curveSamples;
                float r = Mathf.Lerp(rTop, rBot, 0.72f * t + 0.28f * t * t);
                float y = Mathf.Lerp(yTop, yBot, Mathf.Pow(t, 0.88f));
                curvePts[i] = radial * r + Vector3.up * y;

                if (i > 0)
                {
                    cumLen[i] = cumLen[i - 1] + Vector3.Distance(curvePts[i - 1], curvePts[i]);
                }
            }

            float totalLen = cumLen[curveSamples];
            const float linkPitch = 0.036f;
            const float linkHalfLen = 0.022f;
            const float linkHalfWidth = 0.0095f;
            const float linkWireRadius = 0.0033f;

            int linkCount = Mathf.Max(4, Mathf.FloorToInt(totalLen / linkPitch));
            float actualStep = totalLen / linkCount;

            for (int k = 0; k < linkCount; k++)
            {
                float targetDist = (k + 0.5f) * actualStep;
                SampleCurveAtDistance(curvePts, cumLen, targetDist, out Vector3 pos, out Vector3 tangent);

                // Alternate link orientation 90 degrees so consecutive links interlock
                Vector3 planeNormal = (k & 1) == 0
                    ? azimuthTangent
                    : Vector3.Cross(tangent, azimuthTangent).normalized;

                AddChainLink(buf, submesh, pos, tangent, planeNormal, linkHalfLen, linkHalfWidth, linkWireRadius);
            }
        }

        private static void SampleCurveAtDistance(
            Vector3[] pts,
            float[] cumLen,
            float dist,
            out Vector3 pos,
            out Vector3 tangent)
        {
            int last = pts.Length - 1;
            dist = Mathf.Clamp(dist, 0f, cumLen[last]);

            for (int i = 0; i < last; i++)
            {
                if (dist <= cumLen[i + 1] || i == last - 1)
                {
                    float segLen = Mathf.Max(1e-5f, cumLen[i + 1] - cumLen[i]);
                    float u = Mathf.Clamp01((dist - cumLen[i]) / segLen);
                    pos = Vector3.Lerp(pts[i], pts[i + 1], u);
                    tangent = (pts[i + 1] - pts[i]).normalized;
                    return;
                }
            }

            pos = pts[last];
            tangent = (pts[last] - pts[last - 1]).normalized;
        }

        private static void AddChainLink(
            MeshBuffers buf,
            int submesh,
            Vector3 center,
            Vector3 majorAxis,
            Vector3 planeNormal,
            float halfLength,
            float halfWidth,
            float wireRadius)
        {
            Vector3 T = majorAxis.normalized;
            Vector3 N = Vector3.Cross(planeNormal, T);
            if (N.sqrMagnitude < 1e-6f)
            {
                N = Vector3.Cross(Vector3.right, T);
            }
            N.Normalize();

            // 10-point stadium (rounded rectangle) spine in the (T, N) plane
            const int spineCount = 10;
            float straightHalf = Mathf.Max(0.002f, halfLength - halfWidth);
            Vector3[] spine = new Vector3[spineCount];

            // Build stadium loop: top semicircle (3 pts), side, bottom semicircle (3 pts), side
            spine[0] = center + T * straightHalf + N * halfWidth;
            spine[1] = center + T * (straightHalf + halfWidth * 0.72f) + N * (halfWidth * 0.72f);
            spine[2] = center + T * (straightHalf + halfWidth);
            spine[3] = center + T * (straightHalf + halfWidth * 0.72f) - N * (halfWidth * 0.72f);
            spine[4] = center + T * straightHalf - N * halfWidth;
            spine[5] = center - T * straightHalf - N * halfWidth;
            spine[6] = center - T * (straightHalf + halfWidth * 0.72f) - N * (halfWidth * 0.72f);
            spine[7] = center - T * (straightHalf + halfWidth);
            spine[8] = center - T * (straightHalf + halfWidth * 0.72f) + N * (halfWidth * 0.72f);
            spine[9] = center - T * straightHalf + N * halfWidth;

            AddSweptTube(buf, submesh, spine, wireRadius, 5, closedLoop: true);
        }

        private static void AddCylinderWall(
            MeshBuffers buf,
            int submesh,
            float radius,
            float y0,
            float y1,
            int segments,
            bool outward)
        {
            int startIdx = buf.Vertices.Count;
            List<int> tris = buf.SubmeshTriangles[submesh];

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float theta = u * Mathf.PI * 2f;
                float x = Mathf.Cos(theta) * radius;
                float z = Mathf.Sin(theta) * radius;

                buf.Vertices.Add(new Vector3(x, y0, z));
                buf.UVs.Add(new Vector2(u, 0f));

                buf.Vertices.Add(new Vector3(x, y1, z));
                buf.UVs.Add(new Vector2(u, 1f));
            }

            for (int i = 0; i < segments; i++)
            {
                int a = startIdx + i * 2;
                int d = a + 1;
                int b = a + 2;
                int c = a + 3;

                if (outward)
                {
                    tris.Add(a);
                    tris.Add(d);
                    tris.Add(c);

                    tris.Add(a);
                    tris.Add(c);
                    tris.Add(b);
                }
                else
                {
                    tris.Add(a);
                    tris.Add(b);
                    tris.Add(c);

                    tris.Add(a);
                    tris.Add(c);
                    tris.Add(d);
                }
            }
        }

        private static void AddAnnulus(
            MeshBuffers buf,
            int submesh,
            float rInner,
            float rOuter,
            float y,
            int segments,
            bool faceUp)
        {
            int startIdx = buf.Vertices.Count;
            List<int> tris = buf.SubmeshTriangles[submesh];

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float theta = u * Mathf.PI * 2f;
                float cos = Mathf.Cos(theta);
                float sin = Mathf.Sin(theta);

                buf.Vertices.Add(new Vector3(cos * rInner, y, sin * rInner));
                buf.UVs.Add(new Vector2(u, 0f));

                buf.Vertices.Add(new Vector3(cos * rOuter, y, sin * rOuter));
                buf.UVs.Add(new Vector2(u, 1f));
            }

            for (int i = 0; i < segments; i++)
            {
                int in0 = startIdx + i * 2;
                int out0 = in0 + 1;
                int in1 = in0 + 2;
                int out1 = in0 + 3;

                if (faceUp)
                {
                    tris.Add(in0);
                    tris.Add(in1);
                    tris.Add(out1);

                    tris.Add(in0);
                    tris.Add(out1);
                    tris.Add(out0);
                }
                else
                {
                    tris.Add(in0);
                    tris.Add(out0);
                    tris.Add(out1);

                    tris.Add(in0);
                    tris.Add(out1);
                    tris.Add(in1);
                }
            }
        }

        private static void AddDiskCap(
            MeshBuffers buf,
            int submesh,
            float radius,
            float y,
            int segments,
            bool faceUp)
        {
            int centerIdx = buf.Vertices.Count;
            buf.Vertices.Add(new Vector3(0f, y, 0f));
            buf.UVs.Add(new Vector2(0.5f, 0.5f));

            int ringStart = buf.Vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float theta = (i / (float)segments) * Mathf.PI * 2f;
                float cos = Mathf.Cos(theta);
                float sin = Mathf.Sin(theta);
                buf.Vertices.Add(new Vector3(cos * radius, y, sin * radius));
                buf.UVs.Add(new Vector2(0.5f + cos * 0.5f, 0.5f + sin * 0.5f));
            }

            List<int> tris = buf.SubmeshTriangles[submesh];
            for (int i = 0; i < segments; i++)
            {
                int a = ringStart + i;
                int b = ringStart + i + 1;
                if (faceUp)
                {
                    tris.Add(centerIdx);
                    tris.Add(b);
                    tris.Add(a);
                }
                else
                {
                    tris.Add(centerIdx);
                    tris.Add(a);
                    tris.Add(b);
                }
            }
        }

        private static void AddClosedCylinder(
            MeshBuffers buf,
            int submesh,
            float radius,
            float y0,
            float y1,
            int segments)
        {
            AddCylinderWall(buf, submesh, radius, y0, y1, segments, outward: true);
            AddDiskCap(buf, submesh, radius, y1, segments, faceUp: true);
            AddDiskCap(buf, submesh, radius, y0, segments, faceUp: false);
        }

        private static void AddHorizontalTorus(
            MeshBuffers buf,
            int submesh,
            float majorRadius,
            float y,
            float minorRadius,
            int majorSegments,
            int minorSegments)
        {
            Vector3[] spine = new Vector3[majorSegments];
            for (int i = 0; i < majorSegments; i++)
            {
                float theta = (i / (float)majorSegments) * Mathf.PI * 2f;
                spine[i] = new Vector3(Mathf.Cos(theta) * majorRadius, y, Mathf.Sin(theta) * majorRadius);
            }

            AddSweptTube(buf, submesh, spine, minorRadius, minorSegments, closedLoop: true);
        }

        private static void AddOrientedTorus(
            MeshBuffers buf,
            int submesh,
            Vector3 center,
            Vector3 axisU,
            Vector3 axisV,
            float majorRadius,
            float minorRadius,
            int majorSegments,
            int minorSegments)
        {
            Vector3 u = axisU.normalized;
            Vector3 v = axisV.normalized;
            Vector3[] spine = new Vector3[majorSegments];
            for (int i = 0; i < majorSegments; i++)
            {
                float theta = (i / (float)majorSegments) * Mathf.PI * 2f;
                spine[i] = center + (u * Mathf.Cos(theta) + v * Mathf.Sin(theta)) * majorRadius;
            }

            AddSweptTube(buf, submesh, spine, minorRadius, minorSegments, closedLoop: true);
        }

        private static void AddStraightTube(
            MeshBuffers buf,
            int submesh,
            Vector3 start,
            Vector3 end,
            float radius,
            int sides)
        {
            Vector3[] spine = { start, end };
            AddSweptTube(buf, submesh, spine, radius, sides, closedLoop: false);
        }

        private static void AddSweptTube(
            MeshBuffers buf,
            int submesh,
            Vector3[] spine,
            float radius,
            int sides,
            bool closedLoop)
        {
            int count = spine.Length;
            if (count < 2 || sides < 3)
            {
                return;
            }

            int ringCount = closedLoop ? count + 1 : count;
            int startIdx = buf.Vertices.Count;
            List<int> tris = buf.SubmeshTriangles[submesh];

            Vector3 prevTangent = Vector3.zero;
            Vector3 prevNormal = Vector3.zero;

            for (int i = 0; i < ringCount; i++)
            {
                int idx = i % count;
                Vector3 tangent;
                if (closedLoop)
                {
                    Vector3 prev = spine[(idx - 1 + count) % count];
                    Vector3 next = spine[(idx + 1) % count];
                    tangent = (next - prev).normalized;
                }
                else if (idx == 0)
                {
                    tangent = (spine[1] - spine[0]).normalized;
                }
                else if (idx == count - 1)
                {
                    tangent = (spine[count - 1] - spine[count - 2]).normalized;
                }
                else
                {
                    tangent = (spine[idx + 1] - spine[idx - 1]).normalized;
                }

                if (tangent.sqrMagnitude < 1e-6f)
                {
                    tangent = Vector3.up;
                }

                Vector3 normal;
                if (i == 0)
                {
                    Vector3 refAxis = Mathf.Abs(Vector3.Dot(tangent, Vector3.up)) < 0.92f
                        ? Vector3.up
                        : Vector3.right;
                    normal = Vector3.Cross(tangent, refAxis).normalized;
                }
                else
                {
                    // Parallel transport to prevent twist along curved ribs and chain links
                    Quaternion deltaRot = Quaternion.FromToRotation(prevTangent, tangent);
                    normal = (deltaRot * prevNormal).normalized;
                }

                Vector3 binormal = Vector3.Cross(tangent, normal).normalized;
                prevTangent = tangent;
                prevNormal = normal;

                float vCoord = i / (float)(ringCount - 1);
                Vector3 center = spine[idx];

                for (int j = 0; j <= sides; j++)
                {
                    float uCoord = j / (float)sides;
                    float phi = uCoord * Mathf.PI * 2f;
                    Vector3 offset = (normal * Mathf.Cos(phi) + binormal * Mathf.Sin(phi)) * radius;

                    buf.Vertices.Add(center + offset);
                    buf.UVs.Add(new Vector2(uCoord, vCoord));
                }
            }

            int stride = sides + 1;
            for (int i = 0; i < ringCount - 1; i++)
            {
                for (int j = 0; j < sides; j++)
                {
                    int v00 = startIdx + i * stride + j;
                    int v01 = v00 + 1;
                    int v10 = v00 + stride;
                    int v11 = v10 + 1;

                    tris.Add(v00);
                    tris.Add(v01);
                    tris.Add(v11);

                    tris.Add(v00);
                    tris.Add(v11);
                    tris.Add(v10);
                }
            }
        }
    }
}
