using System;
using SHCDEExpandedStorage;

static class StorageRulesChecks
{
    static void Equal(int expected, int actual, string label)
    {
        if (actual != expected) throw new Exception($"{label}: expected {expected}, got {actual}");
    }

    static void Main()
    {
        Equal(25, StorageRules.VanillaGoodCapacity.Length, "native good count");
        for (int good = 0; good < 25; good++)
        {
            bool stock = StorageRules.IsStockpileGood(good);
            bool armory = StorageRules.IsArmoryGood(good);
            if (stock == armory && (stock || armory)) throw new Exception("Overlapping storage good " + good);
            if (stock)
            {
                int oldCap = StorageRules.VanillaGoodCapacity[good];
                Equal(oldCap * 4, StorageRules.ExpandedCapacity(good), "expanded good " + good);
                Equal(oldCap, StorageRules.VisibleMax(good, oldCap * 4), "draw max " + good);
                foreach (int offset in new[] { 0, 1, 3, oldCap / 2 })
                {
                    Equal(oldCap - offset, StorageRules.VisibleAmount(good, oldCap - offset, offset),
                        "vanilla full draw " + good + "/" + offset);
                    Equal(oldCap - offset, StorageRules.VisibleAmount(good, oldCap * 4 - offset, offset),
                        "expanded full draw " + good + "/" + offset);
                    Equal(oldCap - offset - 1, StorageRules.VisibleAmount(good, oldCap - offset - 1, offset),
                        "one below vanilla full " + good + "/" + offset);
                }
            }
            if (armory) Equal(200, StorageRules.ExpandedCapacity(good), "expanded armory good " + good);
            if (!stock)
            {
                Equal(103, StorageRules.VisibleAmount(good, 103, 0), "unmanaged draw " + good);
                Equal(103, StorageRules.VisibleMax(good, 103), "unmanaged max " + good);
            }
        }
        foreach (int good in new[] { 10, 11, 12, 13, 15 })
            if (StorageRules.IsStockpileGood(good) || StorageRules.IsArmoryGood(good))
                throw new Exception("Granary/gold unexpectedly managed: " + good);
        Console.WriteLine("StorageRules checks passed: vanilla capacities, x4 mapping, and full-pile visual saturation.");
    }
}
