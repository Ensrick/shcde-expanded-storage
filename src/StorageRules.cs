using System;

namespace SHCDEExpandedStorage
{
    // Vanilla goods only. Granary and gold deliberately remain outside this mod.
    internal static class StorageRules
    {
        internal const int Multiplier = 4;
        internal const int VanillaArmoryCapacity = 50;
        internal const int ExpandedArmoryCapacity = 200;
        internal static readonly int[] VanillaGoodCapacity =
        {
            0, 48, 48, 16, 48, 48, 48, 16, 16, 32,
            250, 250, 250, 250, 16, 0, 32, 50, 50, 50,
            50, 50, 50, 50, 50
        };

        internal static bool IsStockpileGood(int good) =>
            good >= 1 && good <= 9 || good == 14 || good == 16;

        internal static bool IsArmoryGood(int good) => good >= 17 && good <= 24;

        internal static int ExpandedCapacity(int good) => checked(VanillaGoodCapacity[good] * Multiplier);

        internal static int VisibleMax(int good, int actualMax) =>
            IsStockpileGood(good) ? VanillaGoodCapacity[good] : actualMax;

        // r13d in the native tile draw function is amount minus its tile offset.
        // Clamp to what the same tile would draw at its vanilla full-pile amount.
        internal static int VisibleAmount(int good, int actualAfterOffset, int tileOffset)
        {
            if (!IsStockpileGood(good)) return actualAfterOffset;
            return Math.Min(actualAfterOffset, Math.Max(0, VanillaGoodCapacity[good] - tileOffset));
        }
    }
}
