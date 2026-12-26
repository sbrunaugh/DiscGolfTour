using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DiscGolfTour
{
    /// <summary>
    /// Renders chunked, frustum-culled, 2-LOD GPU-instanced 3D grass tufts around any active
    /// Game or SceneView camera via <see cref="RenderPipelineManager.beginCameraRendering"/>,
    /// using distinct short turf tufts on the fairway and tall wild fescue tufts in the rough.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class GrassFieldRenderer : MonoBehaviour
    {
        private sealed class GrassChunk
        {
            public Matrix4x4[] FairwayMatrices;
            public int FairwayCount;
            public Matrix4x4[] RoughMatrices;
            public int RoughCount;
            public Bounds WorldBounds;
            public int LastUsedTick;
        }

        private const int MaxCachedChunks = 1200;
        private const int MaxInstancesPerBatch = 1023;

        [Header("References")]
        [SerializeField] private Material grassMaterial;
        [SerializeField] private Transform groundTransform;

        [Header("Field Layout")]
        [SerializeField] private Vector2 fieldCenterXZ = new Vector2(28f, 75f);
        [SerializeField] private Vector2 fieldSizeXZ = new Vector2(250f, 240f);
        [SerializeField] private float chunkSize = 8f;
        [SerializeField, Range(8, 31)] private int gridPerChunk = 25;
        [SerializeField] private float lod0Distance = 20f;
        [SerializeField] private float fairwayMaxDrawDistance = 36f;
        [SerializeField] private float maxDrawDistance = 76f;

        [Header("Tee Pad Exclusion")]
        [SerializeField] private Rect teePadClearRect = new Rect(-1.05f, -1.75f, 2.10f, 3.90f);
        [SerializeField] private float teePadFeatherWidth = 0.35f;

        [Header("PiP Camera Optimization")]
        [SerializeField, Range(0.25f, 1.0f)] private float pipMaxDrawDistanceScale = 0.75f;
        [SerializeField, Range(0.25f, 1.0f)] private float pipFairwayDrawDistanceScale = 0.75f;
        [SerializeField, Range(0.25f, 1.0f)] private float pipLod0DistanceScale = 0.60f;

        private readonly Dictionary<long, GrassChunk> _chunkCache = new Dictionary<long, GrassChunk>();
        private readonly Plane[] _frustumPlanes = new Plane[6];
        private readonly List<Matrix4x4> _scratchFairway = new List<Matrix4x4>(MaxInstancesPerBatch);
        private readonly List<Matrix4x4> _scratchRough = new List<Matrix4x4>(MaxInstancesPerBatch);
        private readonly List<long> _evictKeys = new List<long>(256);
        private int _renderTick;
        private int _lastFairwayRevision = -1;

        private Mesh _fairwayLod0Mesh;
        private Mesh _fairwayLod1Mesh;
        private Mesh _roughLod0Mesh;
        private Mesh _roughLod1Mesh;

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            FairwayContour.EnsureGlobalShaderMap();
            EnsureMeshes();
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            DestroyMeshSafe(ref _fairwayLod0Mesh);
            DestroyMeshSafe(ref _fairwayLod1Mesh);
            DestroyMeshSafe(ref _roughLod0Mesh);
            DestroyMeshSafe(ref _roughLod1Mesh);
            _chunkCache.Clear();
            _renderTick = 0;
        }

        private void OnValidate()
        {
            chunkSize = Mathf.Max(2f, chunkSize);
            gridPerChunk = Mathf.Clamp(gridPerChunk, 8, 31);
            lod0Distance = Mathf.Max(2f, lod0Distance);
            fairwayMaxDrawDistance = Mathf.Max(lod0Distance + 2f, fairwayMaxDrawDistance);
            maxDrawDistance = Mathf.Max(fairwayMaxDrawDistance + 2f, maxDrawDistance);
            teePadFeatherWidth = Mathf.Max(0f, teePadFeatherWidth);
            pipMaxDrawDistanceScale = Mathf.Clamp(pipMaxDrawDistanceScale, 0.25f, 1.0f);
            pipFairwayDrawDistanceScale = Mathf.Clamp(pipFairwayDrawDistanceScale, 0.25f, 1.0f);
            pipLod0DistanceScale = Mathf.Clamp(pipLod0DistanceScale, 0.25f, 1.0f);
            ClearCache();
        }

        public void ApplyActiveHoleLayout()
        {
            CourseHoleDefinition hole = FairwayContour.ActiveHole;
            fieldCenterXZ = hole.GrassFieldCenterXZ;
            fieldSizeXZ = hole.GrassFieldSizeXZ;
            teePadClearRect = new Rect(
                hole.TeePositionXZ.x - 1.05f,
                hole.TeePositionXZ.y - 1.75f,
                2.10f,
                3.90f);
            _lastFairwayRevision = FairwayContour.Revision;
            ClearCache();
        }

        public void ClearCache()
        {
            _chunkCache.Clear();
            FairwayContour.EnsureGlobalShaderMap();
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (grassMaterial == null || cam == null)
            {
                return;
            }

            if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView)
            {
                return;
            }

            int layerMask = 1 << gameObject.layer;
            if ((cam.cullingMask & layerMask) == 0)
            {
                return;
            }

            if (!grassMaterial.enableInstancing)
            {
                grassMaterial.enableInstancing = true;
            }

            if (!Application.isPlaying)
            {
                ThrowTestController ctrl = FindAnyObjectByType<ThrowTestController>();
                if (ctrl != null && FairwayContour.ActiveHoleIndex != ctrl.ActiveHoleIndex)
                {
                    FairwayContour.SetActiveHole(ctrl.ActiveHoleIndex, forceRebuild: true);
                }
            }

            if (_lastFairwayRevision != FairwayContour.Revision)
            {
                ApplyActiveHoleLayout();
            }

            FairwayContour.EnsureGlobalShaderMap();
            EnsureMeshes();
            if (_fairwayLod0Mesh == null || _fairwayLod1Mesh == null || _roughLod0Mesh == null || _roughLod1Mesh == null)
            {
                return;
            }

            GeometryUtility.CalculateFrustumPlanes(cam, _frustumPlanes);
            _renderTick++;

            bool isPipCamera = cam.cameraType == CameraType.Game && (cam.rect.width * cam.rect.height < 0.5f);
            float effectiveMaxDist = isPipCamera ? maxDrawDistance * pipMaxDrawDistanceScale : maxDrawDistance;
            float effectiveFairwayDist = isPipCamera ? fairwayMaxDrawDistance * pipFairwayDrawDistanceScale : fairwayMaxDrawDistance;
            float effectiveLod0Dist = isPipCamera ? lod0Distance * pipLod0DistanceScale : lod0Distance;

            Vector3 camPos = cam.transform.position;
            int camCx = Mathf.FloorToInt(camPos.x / chunkSize);
            int camCz = Mathf.FloorToInt(camPos.z / chunkSize);
            int chunkRadius = Mathf.CeilToInt(effectiveMaxDist / chunkSize);
            float maxDistCheck = effectiveMaxDist + chunkSize * 0.75f;
            float maxDistCheckSq = maxDistCheck * maxDistCheck;
            float fairwayDistCheck = effectiveFairwayDist + chunkSize * 0.75f;
            float fairwayDistCheckSq = fairwayDistCheck * fairwayDistCheck;

            float fieldMinX = fieldCenterXZ.x - fieldSizeXZ.x * 0.5f;
            float fieldMaxX = fieldCenterXZ.x + fieldSizeXZ.x * 0.5f;
            float fieldMinZ = fieldCenterXZ.y - fieldSizeXZ.y * 0.5f;
            float fieldMaxZ = fieldCenterXZ.y + fieldSizeXZ.y * 0.5f;

            Terrain activeTerrain = Terrain.activeTerrain;
            bool hasTerrain = activeTerrain != null && activeTerrain.terrainData != null;
            Vector3 terrainPos = hasTerrain ? activeTerrain.transform.position : Vector3.zero;
            Vector3 terrainSize = hasTerrain ? activeTerrain.terrainData.size : Vector3.zero;
            float flatGroundY = groundTransform != null ? groundTransform.position.y : 0f;

            float approxCenterY = hasTerrain ? terrainPos.y + terrainSize.y * 0.5f : flatGroundY + 0.35f;
            float approxSizeY = hasTerrain ? terrainSize.y + 2f : 4f;
            float approxSpanXZ = chunkSize + 0.85f;

            RenderParams rp = new RenderParams(grassMaterial)
            {
                camera = cam,
                layer = gameObject.layer,
                receiveShadows = true,
                shadowCastingMode = ShadowCastingMode.Off
            };

            for (int dz = -chunkRadius; dz <= chunkRadius; dz++)
            {
                int cz = camCz + dz;
                float chunkMinZ = cz * chunkSize;
                float chunkMaxZ = chunkMinZ + chunkSize;
                if (chunkMaxZ < fieldMinZ || chunkMinZ > fieldMaxZ)
                {
                    continue;
                }

                float centerZ = chunkMinZ + chunkSize * 0.5f;
                float deltaZ = centerZ - camPos.z;

                for (int dx = -chunkRadius; dx <= chunkRadius; dx++)
                {
                    int cx = camCx + dx;
                    float chunkMinX = cx * chunkSize;
                    float chunkMaxX = chunkMinX + chunkSize;
                    if (chunkMaxX < fieldMinX || chunkMinX > fieldMaxX)
                    {
                        continue;
                    }

                    float centerX = chunkMinX + chunkSize * 0.5f;
                    float deltaX = centerX - camPos.x;

                    float horizDistSq = deltaX * deltaX + deltaZ * deltaZ;
                    if (horizDistSq > maxDistCheckSq)
                    {
                        continue;
                    }

                    Bounds approxBounds = new Bounds(
                        new Vector3(centerX, approxCenterY, centerZ),
                        new Vector3(approxSpanXZ, approxSizeY, approxSpanXZ));
                    if (!GeometryUtility.TestPlanesAABB(_frustumPlanes, approxBounds))
                    {
                        continue;
                    }

                    GrassChunk chunk = GetOrBuildChunk(
                        cx,
                        cz,
                        fieldMinX,
                        fieldMaxX,
                        fieldMinZ,
                        fieldMaxZ,
                        activeTerrain,
                        hasTerrain,
                        terrainPos,
                        terrainSize,
                        flatGroundY);
                    if (chunk == null || (chunk.FairwayCount == 0 && chunk.RoughCount == 0))
                    {
                        continue;
                    }

                    if (hasTerrain && !GeometryUtility.TestPlanesAABB(_frustumPlanes, chunk.WorldBounds))
                    {
                        continue;
                    }

                    float horizDist = Mathf.Sqrt(horizDistSq);
                    bool useLod0 = horizDist < effectiveLod0Dist;
                    rp.worldBounds = chunk.WorldBounds;

                    if (chunk.FairwayCount > 0 && horizDistSq <= fairwayDistCheckSq)
                    {
                        Mesh fwMesh = useLod0 ? _fairwayLod0Mesh : _fairwayLod1Mesh;
                        Graphics.RenderMeshInstanced(rp, fwMesh, 0, chunk.FairwayMatrices, chunk.FairwayCount);
                    }

                    if (chunk.RoughCount > 0)
                    {
                        Mesh roughMesh = useLod0 ? _roughLod0Mesh : _roughLod1Mesh;
                        Graphics.RenderMeshInstanced(rp, roughMesh, 0, chunk.RoughMatrices, chunk.RoughCount);
                    }
                }
            }
        }

        private GrassChunk GetOrBuildChunk(
            int cx,
            int cz,
            float fieldMinX,
            float fieldMaxX,
            float fieldMinZ,
            float fieldMaxZ,
            Terrain activeTerrain,
            bool hasTerrain,
            Vector3 terrainPos,
            Vector3 terrainSize,
            float flatGroundY)
        {
            long key = (((long)cx) << 32) ^ (uint)cz;
            if (_chunkCache.TryGetValue(key, out GrassChunk existing))
            {
                existing.LastUsedTick = _renderTick;
                return existing;
            }

            if (_chunkCache.Count >= MaxCachedChunks)
            {
                EvictStaleChunks();
            }

            GrassChunk built = BuildChunk(
                cx,
                cz,
                fieldMinX,
                fieldMaxX,
                fieldMinZ,
                fieldMaxZ,
                activeTerrain,
                hasTerrain,
                terrainPos,
                terrainSize,
                flatGroundY);
            built.LastUsedTick = _renderTick;
            _chunkCache[key] = built;
            return built;
        }

        private void EvictStaleChunks()
        {
            _evictKeys.Clear();
            int cutoffTick = _renderTick - 4;
            foreach (KeyValuePair<long, GrassChunk> kv in _chunkCache)
            {
                if (kv.Value.LastUsedTick < cutoffTick)
                {
                    _evictKeys.Add(kv.Key);
                }
            }

            if (_evictKeys.Count == 0)
            {
                foreach (KeyValuePair<long, GrassChunk> kv in _chunkCache)
                {
                    if (kv.Value.LastUsedTick < _renderTick)
                    {
                        _evictKeys.Add(kv.Key);
                    }
                }
            }

            for (int i = 0; i < _evictKeys.Count; i++)
            {
                _chunkCache.Remove(_evictKeys[i]);
            }

            _evictKeys.Clear();
        }

        private GrassChunk BuildChunk(
            int cx,
            int cz,
            float fieldMinX,
            float fieldMaxX,
            float fieldMinZ,
            float fieldMaxZ,
            Terrain activeTerrain,
            bool hasTerrain,
            Vector3 terrainPos,
            Vector3 terrainSize,
            float flatGroundY)
        {
            float chunkMinX = cx * chunkSize;
            float chunkMinZ = cz * chunkSize;
            float chunkMaxX = chunkMinX + chunkSize;
            float chunkMaxZ = chunkMinZ + chunkSize;

            if (chunkMaxX < fieldMinX || chunkMinX > fieldMaxX ||
                chunkMaxZ < fieldMinZ || chunkMinZ > fieldMaxZ)
            {
                return new GrassChunk();
            }

            _scratchFairway.Clear();
            _scratchRough.Clear();

            float step = chunkSize / gridPerChunk;
            float minY = float.MaxValue;
            float maxY = float.MinValue;
            Vector2 basketXZ = FairwayContour.BasketPositionXZ;

            for (int iz = 0; iz < gridPerChunk; iz++)
            {
                for (int ix = 0; ix < gridPerChunk; ix++)
                {
                    int idx = iz * gridPerChunk + ix;
                    uint h0 = Hash(cx, cz, idx * 5 + 0);
                    uint h1 = Hash(cx, cz, idx * 5 + 1);
                    uint h2 = Hash(cx, cz, idx * 5 + 2);
                    uint h3 = Hash(cx, cz, idx * 5 + 3);
                    uint h4 = Hash(cx, cz, idx * 5 + 4);

                    float x = chunkMinX + (ix + Hash01(h0)) * step;
                    float z = chunkMinZ + (iz + Hash01(h1)) * step;

                    if (x < fieldMinX || x > fieldMaxX || z < fieldMinZ || z > fieldMaxZ)
                    {
                        continue;
                    }

                    float dx = Mathf.Max(teePadClearRect.xMin - x, 0f, x - teePadClearRect.xMax);
                    float dz = Mathf.Max(teePadClearRect.yMin - z, 0f, z - teePadClearRect.yMax);
                    float distOutsidePad = Mathf.Sqrt(dx * dx + dz * dz);
                    if (distOutsidePad <= 0.02f)
                    {
                        continue;
                    }

                    float bdx = x - basketXZ.x;
                    float bdz = z - basketXZ.y;
                    if (bdx * bdx + bdz * bdz <= 0.55f * 0.55f)
                    {
                        continue;
                    }

                    float padScale = teePadFeatherWidth > 1e-4f
                        ? Mathf.Lerp(0.35f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(distOutsidePad / teePadFeatherWidth)))
                        : 1f;

                    SampleGround(x, z, activeTerrain, hasTerrain, terrainPos, terrainSize, flatGroundY, out float y, out Vector3 groundNormal);
                    FairwayContour.FairwaySample fwSample = FairwayContour.EvaluatePointFast(x, z);
                    float waterSd = fwSample.WaterSignedDistance;
                    if (waterSd > -0.72f)
                    {
                        continue;
                    }

                    float shoreScale = FairwayContour.HasWater
                        ? Mathf.SmoothStep(-0.72f, -1.55f, waterSd)
                        : 1f;
                    float sd = fwSample.SignedDistance;

                    float yawDeg = Hash01(h2) * 360f;
                    Quaternion tilt = Quaternion.FromToRotation(Vector3.up, groundNormal);
                    Quaternion rot = tilt * Quaternion.Euler(0f, yawDeg, 0f);

                    if (sd >= 0.15f)
                    {
                        if (_scratchFairway.Count >= MaxInstancesPerBatch) continue;

                        float greenScale = fwSample.DistToBasketM <= FairwayContour.Circle1RadiusM ? 0.78f : 1.0f;
                        float widthScale = Mathf.Lerp(0.85f, 1.15f, Hash01(h3));
                        float heightScale = Mathf.Lerp(0.80f, 1.12f, Hash01(h4)) * padScale * greenScale * shoreScale;
                        Vector3 scale = new Vector3(widthScale, heightScale, widthScale);
                        _scratchFairway.Add(Matrix4x4.TRS(new Vector3(x, y, z), rot, scale));
                    }
                    else
                    {
                        if (sd < -11f && Hash01(h4) < 0.35f)
                        {
                            continue;
                        }

                        if (_scratchRough.Count >= MaxInstancesPerBatch) continue;

                        float collarT = Mathf.SmoothStep(0.15f, -1.25f, sd);
                        float collarScale = Mathf.Lerp(0.48f, 1.0f, collarT);
                        float clump = Mathf.PerlinNoise(x * 0.24f + 37.1f, z * 0.24f - 19.4f);
                        float widthScale = Mathf.Lerp(0.95f, 1.35f, Hash01(h3));
                        float heightScale = Mathf.Lerp(0.85f, 1.48f, clump * 0.65f + Hash01(h4) * 0.35f) * collarScale * padScale * shoreScale;
                        Vector3 scale = new Vector3(widthScale, heightScale, widthScale);
                        _scratchRough.Add(Matrix4x4.TRS(new Vector3(x, y, z), rot, scale));
                    }

                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }

            int fwCount = _scratchFairway.Count;
            int roughCount = _scratchRough.Count;
            if (fwCount == 0 && roughCount == 0)
            {
                return new GrassChunk();
            }

            Vector3 boundsCenter = new Vector3(chunkMinX + chunkSize * 0.5f, (minY + maxY) * 0.5f + 0.32f, chunkMinZ + chunkSize * 0.5f);
            Vector3 boundsSize = new Vector3(chunkSize + 0.85f, (maxY - minY) + 0.75f, chunkSize + 0.85f);

            return new GrassChunk
            {
                FairwayMatrices = fwCount > 0 ? _scratchFairway.ToArray() : null,
                FairwayCount = fwCount,
                RoughMatrices = roughCount > 0 ? _scratchRough.ToArray() : null,
                RoughCount = roughCount,
                WorldBounds = new Bounds(boundsCenter, boundsSize)
            };
        }

        private static void SampleGround(
            float x,
            float z,
            Terrain terrain,
            bool hasTerrain,
            Vector3 terrainPos,
            Vector3 terrainSize,
            float flatGroundY,
            out float y,
            out Vector3 normal)
        {
            if (hasTerrain &&
                x >= terrainPos.x && x <= terrainPos.x + terrainSize.x &&
                z >= terrainPos.z && z <= terrainPos.z + terrainSize.z)
            {
                y = terrain.SampleHeight(new Vector3(x, 0f, z)) + terrainPos.y;
                float normX = (x - terrainPos.x) / terrainSize.x;
                float normZ = (z - terrainPos.z) / terrainSize.z;
                normal = terrain.terrainData.GetInterpolatedNormal(normX, normZ);
                return;
            }

            y = flatGroundY;
            normal = Vector3.up;
        }

        private void EnsureMeshes()
        {
            if (_fairwayLod0Mesh == null)
            {
                _fairwayLod0Mesh = BuildTuftMesh(
                    bladeCount: 7, segments: 2, baseWidth: 0.018f, bladeHeightBase: 0.062f, bladeArchBase: 0.012f, spreadRadius: 0.25f, seedOffset: 101u);
                _fairwayLod0Mesh.name = "FairwayTuft_LOD0";
            }

            if (_fairwayLod1Mesh == null)
            {
                _fairwayLod1Mesh = BuildTuftMesh(
                    bladeCount: 4, segments: 2, baseWidth: 0.024f, bladeHeightBase: 0.062f, bladeArchBase: 0.012f, spreadRadius: 0.25f, seedOffset: 307u);
                _fairwayLod1Mesh.name = "FairwayTuft_LOD1";
            }

            if (_roughLod0Mesh == null)
            {
                _roughLod0Mesh = BuildTuftMesh(
                    bladeCount: 9, segments: 4, baseWidth: 0.025f, bladeHeightBase: 0.34f, bladeArchBase: 0.15f, spreadRadius: 0.34f, seedOffset: 509u);
                _roughLod0Mesh.name = "RoughTuft_LOD0";
            }

            if (_roughLod1Mesh == null)
            {
                _roughLod1Mesh = BuildTuftMesh(
                    bladeCount: 5, segments: 2, baseWidth: 0.036f, bladeHeightBase: 0.34f, bladeArchBase: 0.14f, spreadRadius: 0.34f, seedOffset: 719u);
                _roughLod1Mesh.name = "RoughTuft_LOD1";
            }
        }

        private static Mesh BuildTuftMesh(
            int bladeCount,
            int segments,
            float baseWidth,
            float bladeHeightBase,
            float bladeArchBase,
            float spreadRadius,
            uint seedOffset)
        {
            int vertsPerBlade = segments * 2 + 1;
            int trisPerBlade = (segments - 1) * 2 + 1;

            Vector3[] vertices = new Vector3[bladeCount * vertsPerBlade];
            Vector3[] normals = new Vector3[bladeCount * vertsPerBlade];
            Color[] colors = new Color[bladeCount * vertsPerBlade];
            int[] triangles = new int[bladeCount * trisPerBlade * 3];

            int vOffset = 0;
            int tOffset = 0;

            for (int b = 0; b < bladeCount; b++)
            {
                uint h0 = Hash((int)seedOffset, b, 0);
                uint h1 = Hash((int)seedOffset, b, 1);
                uint h2 = Hash((int)seedOffset, b, 2);
                uint h3 = Hash((int)seedOffset, b, 3);
                uint h4 = Hash((int)seedOffset, b, 4);

                float angle = b * 2.3999632f + Hash01(h0) * 0.4f;
                float radial = 0.05f + (spreadRadius - 0.05f) * Mathf.Sqrt((b + 0.5f) / bladeCount);
                Vector3 basePos = new Vector3(Mathf.Cos(angle) * radial, 0f, Mathf.Sin(angle) * radial);

                float bladeYaw = Hash01(h1) * Mathf.PI * 2f;
                float bladeHeight = bladeHeightBase * Mathf.Lerp(0.80f, 1.22f, Hash01(h2));
                float bladeArch = bladeArchBase * Mathf.Lerp(0.70f, 1.35f, Hash01(h3));

                float randHue = Hash01(h3);
                float randPhase = Hash01(h4);

                Vector3 right = new Vector3(Mathf.Cos(bladeYaw), 0f, Mathf.Sin(bladeYaw));
                Vector3 forward = new Vector3(-right.z, 0f, right.x);
                Vector3 baseNormal = -forward;

                Vector3 leftNorm = Quaternion.AngleAxis(-22f, Vector3.up) * baseNormal;
                Vector3 rightNorm = Quaternion.AngleAxis(22f, Vector3.up) * baseNormal;

                int bladeStartVert = vOffset;

                for (int s = 0; s < segments; s++)
                {
                    float t = (float)s / segments;
                    float halfW = baseWidth * 0.5f * Mathf.Lerp(1f, 0.24f, t);
                    Vector3 spine = basePos + forward * (bladeArch * t * t) + Vector3.up * (bladeHeight * t);

                    vertices[vOffset] = spine - right * halfW;
                    normals[vOffset] = leftNorm;
                    colors[vOffset] = new Color(randHue, randPhase, t, 1f);
                    vOffset++;

                    vertices[vOffset] = spine + right * halfW;
                    normals[vOffset] = rightNorm;
                    colors[vOffset] = new Color(randHue, randPhase, t, 1f);
                    vOffset++;
                }

                // Tip vertex
                vertices[vOffset] = basePos + forward * bladeArch + Vector3.up * bladeHeight;
                normals[vOffset] = baseNormal;
                colors[vOffset] = new Color(randHue, randPhase, 1f, 1f);
                vOffset++;

                for (int s = 0; s < segments - 1; s++)
                {
                    int bl = bladeStartVert + s * 2;
                    int br = bl + 1;
                    int tl = bl + 2;
                    int tr = bl + 3;

                    triangles[tOffset++] = bl;
                    triangles[tOffset++] = br;
                    triangles[tOffset++] = tl;

                    triangles[tOffset++] = br;
                    triangles[tOffset++] = tr;
                    triangles[tOffset++] = tl;
                }

                int topL = bladeStartVert + (segments - 1) * 2;
                int topR = topL + 1;
                int tip = topL + 2;

                triangles[tOffset++] = topL;
                triangles[tOffset++] = topR;
                triangles[tOffset++] = tip;
            }

            Mesh mesh = new Mesh
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();

            Bounds bnd = mesh.bounds;
            bnd.Expand(0.25f);
            mesh.bounds = bnd;
            return mesh;
        }

        private static uint Hash(int x, int z, int salt)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) + (uint)(z * 668265263) + (uint)(salt * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        private static float Hash01(uint h)
        {
            return (h & 0x00FFFFFFu) / 16777215f;
        }

        private static void DestroyMeshSafe(ref Mesh mesh)
        {
            if (mesh == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(mesh);
            }
            else
            {
                DestroyImmediate(mesh);
            }

            mesh = null;
        }
    }
}
