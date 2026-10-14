# Expanded Storage for Stronghold Crusader DE

Standalone BepInEx / Script Extender mod for single-player games. Stockpile piles hold four times their native number of goods, with their rendered pile frozen at the normal full-pile appearance. The Armory target is four times its native shared 50-item limit (200 items per building). Granary food and gold are unchanged. Multiplayer is not supported because the capacity patch is native and global.

This version is pinned to one native `CrusaderDE.dll` build (SHA-256 `fbcb93195fc7efca9bdac5204852efdd76f9818f59a6711750d77c9cef2831e2`). An unrecognized build must remain unmodified. Do not redistribute the game's DLL or the Script Extender binaries with this mod.

Expansion goods such as Rawhide, Fish, and Medium Armor are intentionally deferred. A later compatibility update will add them after their storage identities and save behavior are final. In particular, the current Byzantine Medium Armor plugin has a separate 50-item Armory ledger. When that plugin is installed, Expanded Storage leaves the Armory at its native capacity while still expanding vanilla Stockpile goods. Medium Armor's cowhide replacement art and stock accounting are outside this mod's support promise.

The future integration checklist is in [research/EXPANSION_COMPATIBILITY.md](research/EXPANSION_COMPATIBILITY.md).

## Status

Implementation candidate. **Not yet author-accepted in game.** Build and native-site checks alone do not prove that full piles store and render correctly. Do not publish as a tested release until the [QA checklist](research/QA.md) passes.

## Build

Run `dotnet build src/ExpandedStorage.csproj -c Release` with BepInEx and Script Extender installed. Override `-p:GameDir=...` if the game is in another directory. The output DLL and `info.json` belong together under `BepInEx/plugins/SHCDEExpandedStorage/` once the game is closed and installation can be reviewed.

The release package is built from a clean commit with `py -3 tools/package.py`, which repeats offline rules, native-byte, build, and ABI checks. The package includes a source-commit receipt. It never writes to the game installation.
