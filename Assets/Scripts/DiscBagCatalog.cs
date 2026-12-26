using DiscFlightEngine;
using UnityEngine;

namespace DiscGolfTour
{
    public enum DiscCategory
    {
        Putter = 0,
        Midrange = 1,
        FairwayDriver = 2,
        DistanceDriver = 3
    }

    public enum DiscStability
    {
        Understable = 0,
        Straight = 1,
        Overstable = 2
    }

    public readonly struct DiscPreset
    {
        public string Name { get; }
        public DiscCategory Category { get; }
        public DiscStability Stability { get; }
        public DiscProperties Properties { get; }
        public Color DiscColor { get; }

        public DiscPreset(
            string name,
            DiscCategory category,
            DiscStability stability,
            DiscProperties properties,
            Color discColor)
        {
            Name = name;
            Category = category;
            Stability = stability;
            Properties = properties;
            DiscColor = discColor;
        }

        public string CategoryLabel
        {
            get
            {
                switch (Category)
                {
                    case DiscCategory.Putter: return "Putter";
                    case DiscCategory.Midrange: return "Midrange";
                    case DiscCategory.FairwayDriver: return "Fairway Driver";
                    default: return "Distance Driver";
                }
            }
        }

        public string FlightNumbersLabel =>
            $"{Properties.Speed:0.#}  |  {Properties.Glide:0.#}  |  {Properties.Turn:0.#}  |  {Properties.Fade:0.#}";
    }

    /// <summary>
    /// Fixed 12-disc bag (4 speed tiers x 3 stabilities).
    /// </summary>
    public static class DiscBagCatalog
    {
        public const int Count = 12;
        public const int DefaultIndex = 7;
        public const int DefaultPutterIndex = 1;

        private const float StandardMassKg = 0.175f;
        private const float StandardDiameterM = 0.212f;

        public static bool IsPutter(int index)
        {
            return GetPreset(index).Category == DiscCategory.Putter;
        }

        public static int GetNextDiscIndex(int currentIndex, int delta, bool puttersOnly)
        {
            int wrapped = ((currentIndex % Count) + Count) % Count;
            if (!puttersOnly)
            {
                return (((wrapped + delta) % Count) + Count) % Count;
            }

            if (delta == 0)
            {
                return IsPutter(wrapped) ? wrapped : DefaultPutterIndex;
            }

            int step = delta > 0 ? 1 : -1;
            int remaining = Mathf.Abs(delta);
            int candidate = wrapped;
            while (remaining > 0)
            {
                for (int guard = 0; guard < Count; guard++)
                {
                    candidate = (((candidate + step) % Count) + Count) % Count;
                    if (IsPutter(candidate))
                    {
                        break;
                    }
                }

                remaining--;
            }

            return IsPutter(candidate) ? candidate : DefaultPutterIndex;
        }

        public static DiscPreset GetPreset(int index)
        {
            int wrapped = ((index % Count) + Count) % Count;
            switch (wrapped)
            {
                case 0:
                    return new DiscPreset(
                        "Understable Putter", DiscCategory.Putter, DiscStability.Understable,
                        new DiscProperties(2f, 4f, -1.5f, 0.5f, StandardMassKg, StandardDiameterM),
                        new Color(0.28f, 0.76f, 0.96f, 1f));
                case 1:
                    return new DiscPreset(
                        "Straight Putter", DiscCategory.Putter, DiscStability.Straight,
                        new DiscProperties(2f, 3f, 0f, 1f, StandardMassKg, StandardDiameterM),
                        new Color(0.88f, 0.96f, 0.92f, 1f));
                case 2:
                    return new DiscPreset(
                        "Overstable Putter", DiscCategory.Putter, DiscStability.Overstable,
                        new DiscProperties(3f, 3f, 0f, 3f, StandardMassKg, StandardDiameterM),
                        new Color(0.22f, 0.44f, 0.92f, 1f));
                case 3:
                    return new DiscPreset(
                        "Understable Mid", DiscCategory.Midrange, DiscStability.Understable,
                        new DiscProperties(5f, 5f, -2f, 1f, StandardMassKg, StandardDiameterM),
                        new Color(0.20f, 0.85f, 0.72f, 1f));
                case 4:
                    return new DiscPreset(
                        "Straight Mid", DiscCategory.Midrange, DiscStability.Straight,
                        new DiscProperties(5f, 5f, -0.5f, 1f, StandardMassKg, StandardDiameterM),
                        new Color(0.98f, 0.82f, 0.18f, 1f));
                case 5:
                    return new DiscPreset(
                        "Overstable Mid", DiscCategory.Midrange, DiscStability.Overstable,
                        new DiscProperties(5f, 4f, 0f, 3f, StandardMassKg, StandardDiameterM),
                        new Color(0.96f, 0.56f, 0.14f, 1f));
                case 6:
                    return new DiscPreset(
                        "Understable Fairway", DiscCategory.FairwayDriver, DiscStability.Understable,
                        new DiscProperties(7f, 6f, -2.5f, 1f, StandardMassKg, StandardDiameterM),
                        new Color(0.98f, 0.44f, 0.52f, 1f));
                case 7:
                    return new DiscPreset(
                        "Straight Fairway", DiscCategory.FairwayDriver, DiscStability.Straight,
                        new DiscProperties(7f, 5f, -0.5f, 2f, StandardMassKg, StandardDiameterM),
                        new Color(1.00f, 0.58f, 0.12f, 1f));
                case 8:
                    return new DiscPreset(
                        "Overstable Fairway", DiscCategory.FairwayDriver, DiscStability.Overstable,
                        new DiscProperties(9f, 4f, 0f, 3.5f, StandardMassKg, StandardDiameterM),
                        new Color(0.92f, 0.22f, 0.22f, 1f));
                case 9:
                    return new DiscPreset(
                        "Understable Driver", DiscCategory.DistanceDriver, DiscStability.Understable,
                        new DiscProperties(11f, 6f, -3f, 1.5f, StandardMassKg, StandardDiameterM),
                        new Color(0.56f, 0.94f, 0.22f, 1f));
                case 10:
                    return new DiscPreset(
                        "Straight Driver", DiscCategory.DistanceDriver, DiscStability.Straight,
                        new DiscProperties(12f, 5f, -1f, 3f, StandardMassKg, StandardDiameterM),
                        new Color(0.64f, 0.36f, 0.96f, 1f));
                default:
                    return new DiscPreset(
                        "Overstable Driver", DiscCategory.DistanceDriver, DiscStability.Overstable,
                        new DiscProperties(12f, 4f, 0f, 4f, StandardMassKg, StandardDiameterM),
                        new Color(0.92f, 0.24f, 0.68f, 1f));
            }
        }
    }
}
