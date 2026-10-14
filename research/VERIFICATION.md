# Candidate verification (2026-10-14)

The exact source commit for each package is recorded in its `PROVENANCE.json` and generated `dist` receipt. No installed game files were changed and no game process was launched for this round.

Passed:

- Native DLL SHA-256, all 25 capacity-table entries, and five code-site byte guards match the supported game build.
- Pure capacity and visual-saturation rules tests pass for every supported vanilla good.
- Release build succeeds with zero warnings/errors against the installed Script Extender 2.14.1.0 bundle.
- `AbiCheck --plugin` passes with zero warnings.
- The package was rebuilt from a clean Git archive of the committed source. The package SHA-256 is in `dist/SHCDEExpandedStorage-0.1.0-candidate.json` (that file is generated, not committed).

Pending:

- A windowless in-game run that proves the hooks install and a pile holds beyond its old limit.
- Author visual/gameplay QA at the old and new boundaries, including Armory graphics and save/reload.
- Medium Armor, Rawhide, and Fish integration in a later release.

The shared game installation has multiple concurrent owners. At the time of this candidate, the available physical RAM was about 10.8 GB, below the existing private-desktop harness's 11 GB S0/S1 preflight floor. To avoid disturbing other work, the candidate was packaged but not installed into the shared game. Do not relabel it as a tested release on the strength of offline checks alone.
