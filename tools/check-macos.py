"""Check a macOS publish directory on Ubuntu without executing macOS code."""
import argparse
import hashlib
import json
import xml.etree.ElementTree as ET
from pathlib import Path
import struct
import subprocess
import sys

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("root", type=Path)
parser.add_argument("rid", choices=("osx-x64", "osx-arm64"))
args = parser.parse_args()
root = args.root
arm = args.rid == "osx-arm64"
cpu = 0x0100000C if arm else 0x01000007
arch = "arm64" if arm else "x86_64"
hosts = ["ForkPlus", "ForkPlus.AskPass", "ForkPlus.RI", "ForkPlus.AutoUpdater"]


def has_signature(path):
    # .NET 10 generates a thin Mach-O apphost with an ad-hoc signature.
    # Check the load command and blob bounds. Only macOS can run codesign verification.
    data = path.read_bytes()
    if len(data) < 32 or struct.unpack_from("<II", data) != (0xFEEDFACF, cpu):
        return False
    offset = 32
    for _ in range(struct.unpack_from("<I", data, 16)[0]):
        if offset + 8 > len(data):
            return False
        cmd, size = struct.unpack_from("<II", data, offset)
        if size < 8 or offset + size > len(data):
            return False
        if cmd == 0x1D:  # LC_CODE_SIGNATURE
            if size < 16:
                return False
            start, length = struct.unpack_from("<II", data, offset + 8)
            return (length >= 12 and start + length <= len(data)
                    and data[start:start + 4] == bytes.fromhex("fade0cc0"))
        offset += size
    return False


def verify_managed(path, machine):
    # .NET assemblies are PE files even on macOS. RID-independent plug-ins
    # must contain IL that can run in both the x64 and the arm64 host.
    data = path.read_bytes()
    pe = struct.unpack_from("<I", data, 0x3C)[0]
    magic, actual, count = struct.unpack_from("<4sHH", data, pe)
    if magic != b"PE\0\0" or actual != machine:
        sys.exit(f"{path}: unexpected managed binary architecture {actual:#x}")
    if machine != 0x14C:
        return
    optional = pe + 24
    cli_rva = struct.unpack_from("<I", data, optional + 96 + 14 * 8)[0]
    sections = optional + struct.unpack_from("<H", data, pe + 20)[0]
    for index in range(count):
        size, address, _, start = struct.unpack_from("<IIII", data, sections + index * 40 + 8)
        if address <= cli_rva < address + size:
            flags = struct.unpack_from("<I", data, start + cli_rva - address + 16)[0]
            if flags & 1 and not flags & 2:  # ILONLY without 32BITREQUIRED
                return
    sys.exit(f"{path}: expected an AnyCPU plug-in")


for name in hosts:
    verify_managed(root / (name + ".dll"), 0xAA64 if arm else 0x8664)
    if not has_signature(root / name):
        sys.exit(f"{name}: expected {arch} Mach-O apphost with embedded signature")
    deps = json.loads((root / (name + ".deps.json")).read_text(encoding="utf-8-sig"))
    if not deps["runtimeTarget"]["name"].endswith("/" + args.rid):
        sys.exit(f"{name}: wrong runtime target")

for name in ("ForkPlus.Plugins.Abstractions", "ForkPlus.Plugins.Ui"):
    verify_managed(root / (name + ".dll"), 0x14C)
for name in ("ForkPlus.Plugins.Image", "ForkPlus.Plugins.Hex"):
    verify_managed(root / "plugins" / name / (name + ".dll"), 0x14C)

for path in [root / "tokei", root / "ForkPlus.GoRegex", *root.rglob("*.dylib")]:
    info = subprocess.check_output(["file", "-b", str(path)], text=True)
    # tokei is currently Intel-only. Rosetta 2 is required only for code statistics.
    expected = "x86_64" if path == root / "tokei" else arch
    if "Mach-O" not in info or expected not in info:
        sys.exit(f"{path}: missing {expected} slice ({info.strip()})")

manifest = Path(__file__).resolve().parents[1] / "src/ForkPlus/Git/BundledGit.props"
bundle = ET.parse(manifest).find(f".//GitBundle[@Include='{args.rid}']")
with (root / "git.tar.gz").open("rb") as archive:
    if hashlib.file_digest(archive, "sha256").hexdigest() != bundle.attrib["Sha256"]:
        sys.exit(f"Wrong Git bundle for {args.rid}")

print(f"{args.rid} apphosts, plug-ins, runtime targets, native dependencies and bundled Git OK")
