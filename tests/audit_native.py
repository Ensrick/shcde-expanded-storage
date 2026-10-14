"""Read-only gate for the specific native DLL supported by Expanded Storage."""

import hashlib
import os
import struct
import sys
from pathlib import Path

EXPECTED_HASH = "fbcb93195fc7efca9bdac5204852efdd76f9818f59a6711750d77c9cef2831e2"
EXPECTED_TABLE = (0, 48, 48, 16, 48, 48, 48, 16, 16, 32,
                  250, 250, 250, 250, 16, 0, 32, 50, 50, 50, 50, 50, 50, 50, 50)
SITES = {
    0x6E6B8: bytes.fromhex("420fb78403decc4c066683f8247564392dc36450"),
    0x6E916: bytes.fromhex("412bcd8bc183e0038d144085c9790383c1038b87"),
    0x6E951: bytes.fromhex("412bcd8d1488418d48ff03caeb1e8b9768e70402"),
    0xC6EE7: bytes.fromhex("32000000"),
    0xC6FF0: bytes.fromhex("32000000"),
}


def sections(blob):
    pe = struct.unpack_from("<I", blob, 0x3C)[0]
    assert blob[pe:pe + 4] == b"PE\0\0"
    count = struct.unpack_from("<H", blob, pe + 6)[0]
    optional = struct.unpack_from("<H", blob, pe + 20)[0]
    first = pe + 24 + optional
    for index in range(count):
        row = first + index * 40
        virtual_size, rva, raw_size, raw_offset = struct.unpack_from("<IIII", blob, row + 8)
        yield rva, raw_offset, min(virtual_size, raw_size)


def at(blob, rows, rva, size):
    for section_rva, raw_offset, length in rows:
        if section_rva <= rva and rva + size <= section_rva + length:
            offset = raw_offset + rva - section_rva
            return blob[offset:offset + size]
    raise AssertionError(f"RVA 0x{rva:x} not in a mapped section")


def main():
    root = Path(os.environ.get("SHCDE_GAME_DIR", r"C:\Program Files (x86)\Steam\steamapps\common\Stronghold Crusader Definitive Edition"))
    path = Path(sys.argv[1]) if len(sys.argv) > 1 else root / "Stronghold Crusader Definitive Edition_Data" / "Plugins" / "x86_64" / "CrusaderDE.dll"
    blob = path.read_bytes()
    actual_hash = hashlib.sha256(blob).hexdigest()
    assert actual_hash == EXPECTED_HASH, f"Unsupported DLL: {actual_hash}"
    rows = tuple(sections(blob))
    table = struct.unpack("<25i", at(blob, rows, 0x2E5FA0, 100))
    assert table == EXPECTED_TABLE, table
    for rva, expected in SITES.items():
        assert at(blob, rows, rva, len(expected)) == expected, f"Site 0x{rva:x} changed"
    print(f"Native audit passed: {path.name}, 25 capacities, {len(SITES)} guarded sites, SHA-256 {actual_hash}")


if __name__ == "__main__":
    main()
