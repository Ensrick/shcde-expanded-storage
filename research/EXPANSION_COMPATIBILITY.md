# Later: Expansion goods compatibility

This is deferred scope for a later Expanded Storage release, after the Expansion mod fixes the goods' native or virtual identities. The first release covers vanilla Stockpile and Armory goods only.

- **Rawhide:** Vanilla cow hides already occupy good ID 5 and receive the Stockpile 4× rule. The Expansion's Rawhide production, art, trading and save path still need a separate integration test. Do not infer full Rawhide support from the vanilla ID alone.
- **Fish:** Determine whether Fish is a native good, a reused good ID, or a virtual ledger item; identify its actual storage building and visual counter before assigning a capacity. If it is Granary food, keep its initial behavior unchanged until the expansion design is settled.
- **Medium Armor:** The current Byzantine Armorer plugin owns a separate Armory ledger with a 50-item free-space calculation. Expanded Storage intentionally leaves the Armory at 50 when that plugin is present. Coordinate on one shared 200-item total and test production, trade, recruitment, saves and removal before enabling 4× Armories in that combination.

For each good, test quantities immediately below/at/above both old and new limits, save/reload, inbound production, purchases, consumption, rendering, and coexistence with other mods. Add support without changing the original vanilla capacity behavior for unaffected goods.
