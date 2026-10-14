"""Create an installable candidate zip from one clean committed source revision.

This script reads the game DLL and installed dependencies but never edits the game.
"""

import argparse
import hashlib
import json
import subprocess
import tempfile
import zipfile
from datetime import datetime, timezone
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
DEFAULT_GAME = Path(r"C:\Program Files (x86)\Steam\steamapps\common\Stronghold Crusader Definitive Edition")


def run(*args, cwd=None):
    subprocess.run(args, cwd=cwd, check=True)


def output(*args, cwd=None):
    return subprocess.check_output(args, cwd=cwd, text=True).strip()


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game", type=Path, default=DEFAULT_GAME)
    parser.add_argument("--abi-check", type=Path, default=ROOT.parent / "shcde-byzantine-mod" / "tools" / "abi" / "AbiCheck" / "bin" / "Release" / "net9.0" / "AbiCheck.dll")
    args = parser.parse_args()
    if output("git", "status", "--porcelain", "--untracked-files=normal", cwd=ROOT):
        raise SystemExit("Commit all package inputs before packaging. _work and dist are ignored.")
    commit = output("git", "rev-parse", "HEAD", cwd=ROOT)
    if not args.abi_check.is_file():
        raise SystemExit("ABI checker is missing; pass --abi-check to a built AbiCheck.dll")
    with tempfile.TemporaryDirectory(prefix="expanded-storage-package-") as temp:
        temporary = Path(temp)
        source_zip = temporary / "source.zip"
        run("git", "archive", "--format=zip", "-o", str(source_zip), commit, cwd=ROOT)
        source = temporary / "source"
        source.mkdir()
        with zipfile.ZipFile(source_zip) as archive:
            for member in archive.infolist():
                dest = (source / member.filename).resolve()
                if not dest.is_relative_to(source.resolve()):
                    raise SystemExit("Unsafe source archive path")
            archive.extractall(source)
        native = args.game / "Stronghold Crusader Definitive Edition_Data" / "Plugins" / "x86_64" / "CrusaderDE.dll"
        run("py", "-3", "tests/audit_native.py", str(native), cwd=source)
        run("dotnet", "run", "--project", "tests/StorageRulesChecks.csproj", "-c", "Release", "--no-launch-profile", cwd=source)
        run("dotnet", "build", "src/ExpandedStorage.csproj", "-c", "Release", "--nologo", "-v:q", f"-p:GameDir={args.game}", cwd=source)
        dll = source / "src" / "bin" / "Release" / "net481" / "SHCDEExpandedStorage.dll"
        run("dotnet", str(args.abi_check), "--game", str(args.game), "--plugin", str(dll), cwd=source)
        version = json.loads((source / "info.json").read_text(encoding="utf-8"))["Version"]
        receipt = {
            "schema": "shcde-expanded-storage-package/1",
            "version": version,
            "sourceCommit": commit,
            "createdAtUtc": datetime.now(timezone.utc).isoformat(),
            "nativeSha256": digest(native),
            "pluginSha256": digest(dll),
            "status": "candidate: offline checks pass; gameplay and visual QA pending",
            "expansionGoods": "deferred",
        }
        dist = ROOT / "dist"
        dist.mkdir(exist_ok=True)
        zip_path = dist / f"SHCDEExpandedStorage-{version}-candidate.zip"
        with zipfile.ZipFile(zip_path, "w", compression=zipfile.ZIP_DEFLATED) as archive:
            prefix = "SHCDEExpandedStorage/"
            for src, name in ((dll, "SHCDEExpandedStorage.dll"),
                              (source / "info.json", "info.json"),
                              (source / "README.md", "README.md"),
                              (source / "CHANGELOG.md", "CHANGELOG.md"),
                              (source / "research" / "QA.md", "QA.md"),
                              (source / "research" / "VERIFICATION.md", "VERIFICATION.md"),
                              (source / "research" / "EXPANSION_COMPATIBILITY.md", "EXPANSION_COMPATIBILITY.md")):
                archive.write(src, prefix + name)
            archive.writestr(prefix + "PROVENANCE.json", json.dumps(receipt, indent=2) + "\n")
        receipt["packageSha256"] = digest(zip_path)
        (dist / f"SHCDEExpandedStorage-{version}-candidate.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
        print(f"Candidate: {zip_path}\nSHA-256: {receipt['packageSha256']}\nSource: {commit}")


if __name__ == "__main__":
    main()
