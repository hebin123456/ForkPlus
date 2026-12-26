"""Build the Scoop manifest from the exact Windows ZIPs attached to this release."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import zipfile


def write_manifest(directory, tag):
    if not re.fullmatch(r"v[0-9]+\.[0-9]+\.[0-9]+(?:[-.][A-Za-z0-9.-]+)?", tag):
        raise ValueError(f"Unexpected release tag {tag}")
    version = tag[1:]
    homepage = "https://github.com/hebin123456/ForkPlus"
    architectures = {}
    updates = {}
    for platform, key in (("x64", "64bit"), ("arm64", "arm64")):
        filename = f"ForkPlus-{version}-windows-{platform}.zip"
        folder = f"ForkPlus-windows-{platform}"
        package = directory / filename
        with zipfile.ZipFile(package) as archive:
            for exe in ("ForkPlus", "ForkPlus.AutoUpdater", "ForkPlus.AskPass", "ForkPlus.RI"):
                if not archive.getinfo(f"{folder}/{exe}.exe").file_size:
                    raise ValueError(f"{filename} contains empty executable {exe}")
        with package.open("rb") as stream:
            digest = hashlib.file_digest(stream, "sha256").hexdigest()
        architectures[key] = {
            "url": f"{homepage}/releases/download/{tag}/{filename}",
            "hash": digest,
            "extract_dir": folder,
        }
        updates[key] = {
            "url": f"{homepage}/releases/download/v$version/ForkPlus-$version-windows-{platform}.zip",
            "hash": {
                "url": f"{homepage}/releases/download/v$version/forkplus.json",
                "jsonpath": f"$.architecture['{key}'].hash",
            },
        }
    manifest = {
        "version": version,
        "description": "Desktop Git client with a commit graph, diff viewer and multi-repository workspaces",
        "homepage": homepage,
        "license": "MIT",
        "architecture": architectures,
        "bin": "ForkPlus.exe",
        "shortcuts": [["ForkPlus.exe", "ForkPlus"]],
        "checkver": "github",
        "autoupdate": {"architecture": updates},
    }
    (directory / "forkplus.json").write_text(json.dumps(manifest, indent=4) + "\n", encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("tag")
    args = parser.parse_args()
    write_manifest(args.directory, args.tag)
