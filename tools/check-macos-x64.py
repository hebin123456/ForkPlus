"""Check the Intel Mac publish directory on Ubuntu without executing macOS code."""
import json
from pathlib import Path
import struct
import subprocess
import sys

root = Path(sys.argv[1])
hosts = ["ForkPlus", "ForkPlus.AskPass", "ForkPlus.RI", "ForkPlus.AutoUpdater"]


def has_signature(path):
    # .NET 10 generates a thin Mach-O apphost with an ad-hoc signature.
    # Check the load command and blob bounds. Only macOS can run codesign verification.
    data = path.read_bytes()
    if struct.unpack_from("<II", data) != (0xFEEDFACF, 0x01000007):
        return False
    offset = 32
    for _ in range(struct.unpack_from("<I", data, 16)[0]):
        cmd, size = struct.unpack_from("<II", data, offset)
        if size < 8 or offset + size > len(data):
            return False
        if cmd == 0x1D:  # LC_CODE_SIGNATURE
            start, length = struct.unpack_from("<II", data, offset + 8)
            return (length >= 12 and start + length <= len(data)
                    and data[start:start + 4] == bytes.fromhex("fade0cc0"))
        offset += size
    return False


for name in hosts:
    if not has_signature(root / name):
        sys.exit(f"{name}: expected an x86_64 Mach-O apphost with embedded signature")
    deps = json.loads((root / (name + ".deps.json")).read_text(encoding="utf-8-sig"))
    if not deps["runtimeTarget"]["name"].endswith("/osx-x64"):
        sys.exit(f"{name}: wrong runtime target")

for path in [root / "tokei", *root.rglob("*.dylib")]:
    info = subprocess.check_output(["file", "-b", str(path)], text=True)
    if "Mach-O" not in info or "x86_64" not in info:
        sys.exit(f"{path}: missing Intel Mac slice ({info.strip()})")

print("Intel Mac apphosts, runtime targets and native dependencies OK")
