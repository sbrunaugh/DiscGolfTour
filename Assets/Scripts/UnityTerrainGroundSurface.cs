using DiscFlightEngine;
using UnityEngine;
using SysVec3 = System.Numerics.Vector3;

namespace DiscGolfTour
{
    /// <summary>
    /// Deterministic <see cref="IGroundSurface"/> adapter backed by <see cref="Terrain.activeTerrain"/>.
    /// Safe to use in both Play Mode and Edit Mode (<c>[ExecuteAlways]</c>).
    /// </summary>
    public sealed class UnityTerrainGroundSurface : IGroundSurface
    {
        public static readonly UnityTerrainGroundSurface Shared = new UnityTerrainGroundSurface();

        public GroundSample Sample(float x, float z)
        {
            Terrain activeTerrain = Terrain.activeTerrain;
            if (activeTerrain == null)
            {
                return new GroundSample(0f, SysVec3.UnitY);
            }

            Vector3 terrainPos = activeTerrain.GetPosition();
            float heightY = activeTerrain.SampleHeight(new Vector3(x, 0f, z)) + terrainPos.y;

            TerrainData data = activeTerrain.terrainData;
            if (data == null || data.size.x <= 1e-4f || data.size.z <= 1e-4f)
            {
                return new GroundSample(heightY, SysVec3.UnitY);
            }

            float normX = Mathf.Clamp01((x - terrainPos.x) / data.size.x);
            float normZ = Mathf.Clamp01((z - terrainPos.z) / data.size.z);
            Vector3 n = data.GetInterpolatedNormal(normX, normZ);

            if (n.sqrMagnitude <= 1e-6f || n.y < 0f)
            {
                return new GroundSample(heightY, SysVec3.UnitY);
            }

            return new GroundSample(heightY, new SysVec3(n.x, n.y, n.z));
        }
    }
}
