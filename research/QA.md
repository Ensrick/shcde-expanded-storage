# Release QA

1. Confirm installed Script Extender, BepInEx, and native DLL versions. Unknown native DLL hashes must fail closed before any write.
2. In a clean single-player save, test Wood at 47, 48, 49, 191, and 192 in one Stockpile pile. Check that the count rises, a new pile starts only after 192, and appearance from 48 through 192 is identical at each camera direction.
3. Repeat representative 16-cap (pitch/hops), 32-cap (flour/wheat), and 48-cap (stone/iron) goods. Check removal from full to 47/15/31 for visual transition.
4. Fill one Armory to 49, 50, 51, 199, and 200 total mixed items. Confirm new Armory is chosen only after 200, worker deliveries, trading, recruitment, and weapon drawings remain correct.
5. Save/reload at intermediate and full capacities. Check no stock is lost, duplicated, or shifted to another building.
6. Confirm no extra goods or visual sprites appear beyond the vanilla full-pile look.
7. Check startup and runtime logs for hook failures. Run the host repository's AbiCheck after any shared game installation.
8. Test coexistence with the Byzantine expansion only after its Medium Armor capacity ledger is updated. Do not claim Medium Armor support in this version.
