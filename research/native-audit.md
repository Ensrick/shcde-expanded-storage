# Native capacity audit

Target `CrusaderDE.dll` SHA-256: `fbcb93195fc7efca9bdac5204852efdd76f9818f59a6711750d77c9cef2831e2`. Addresses below are module-relative and must never be applied to a different build.

- RVA `0x2e5fa0`: native 25-entry `int32` capacity table. Indices 1–9, 14, 16 are Stockpile goods (16/32/48). Indices 17–24 are Armory goods (50). Indices 10–13 are Granary (250) and remain untouched; 0/15 are null/gold.
- RVA `0xc6ee7`: four-byte immediate for `mov ecx, 50` in Armory capacity helper at `0xc6ea0`; change to 200.
- RVA `0xc6ff0`: four-byte immediate for `mov edx, 50` in Armory free-space helper at `0xc6fc0`; change to 200.
- RVA `0x6e6b8`: tile draw path immediately after `r13d = CurrentGoodStackAmount - tileOffset`. For building type 10 (Stockpile), type and good IDs live in the building record. Clamp `r13d` to native full-pile amount minus tile offset. This is draw-only; the actual stored quantity stays untouched. Armory type 11 does not consume `r13d` in this draw routine.
- RVAs `0x6e916` and `0x6e951`: the two Stockpile sprite branches use `r_MaxGoodStackAmount - r13d`. Their loaded `ecx` max must also be presented as the vanilla cap during drawing; clamping only `r13d` can still generate invalid sprite IDs if the record's max grows to 4×.
- The Script Extender `OnGoodsyardAddGood` Pre event exposes the caller's Capacity. Its value must be widened for vanilla Armory additions that pass a literal 50. Only a matching Armory, good 17–24, and Capacity 50 should be changed.

The source of truth for offsets and types is the installed Script Extender `GameBuilding`/`eStructs` interop plus disassembly of the pinned native DLL. A release build must verify live instruction bytes and original table values before installing hooks or patching data.
