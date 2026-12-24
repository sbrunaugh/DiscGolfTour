using UnityEngine;

namespace DiscGolfTour
{
    public enum TreeZoneType
    {
        Trunk = 0,
        Branch = 1,
        Foliage = 2
    }

    public enum TreeSpecies
    {
        Pine = 0,
        Hardwood = 1
    }

    /// <summary>
    /// Semantic collision zone tag attached to trunk, branch, and foliage colliders
    /// so upcoming disc collision physics can differentiate wood hits vs. foliage drag.
    /// </summary>
    public class TreePartZone : MonoBehaviour
    {
        [SerializeField] private TreeZoneType zoneType;

        public TreeZoneType ZoneType => zoneType;

        public void SetZoneType(TreeZoneType type)
        {
            zoneType = type;
        }
    }
}
