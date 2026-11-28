#!/usr/bin/env python3
"""Build/check this project's upload ZIP. No upload or Git operation is performed."""
import argparse
import io
import json
from pathlib import Path, PurePosixPath
import re
import struct
import subprocess
from urllib.parse import urlparse
import xml.etree.ElementTree as ET
import zipfile
import zlib

ROOT = Path(__file__).resolve().parents[1]
DEPENDENCIES = {
    "denikson-BepInExPack_Valheim-5.4.2360",
    "Flap-Wanted-1.0.2",
    "ValheimModding-JsonDotNET-13.0.4",
}
TEMPLATE = "plugins/WantedExtensions/friends.valheim.wantedextensions.cfg.example"
REQUIRED = {"manifest.json", "README.md", "icon.png", "LICENSE", "NOTICE.md", "plugins/WantedExtensions/WantedExtensions.dll", TEMPLATE}
ALLOWED = REQUIRED | {"CHANGELOG.md", "plugins/WantedExtensions/WantedExtensions.pdb"}


def need(condition, message):
    if not condition:
        raise ValueError(message)


def validate_icon(data):
    """Check our non-interlaced 8-bit RGB/RGBA icon, including chunk CRC and pixels."""
    need(data.startswith(b"\x89PNG\r\n\x1a\n"), "icon.png must be a PNG")
    need(len(data) <= 6 * 1024 * 1024, "icon.png exceeds the checked upstream size limit")
    stream = io.BytesIO(data[8:])
    pixels = bytearray()
    header = None
    ended = False
    while stream.tell() < len(data) - 8:
        raw = stream.read(8)
        need(len(raw) == 8, "Truncated PNG chunk")
        size, kind = struct.unpack(">I4s", raw)
        payload = stream.read(size)
        crc = stream.read(4)
        need(len(payload) == size and len(crc) == 4, "Truncated PNG data")
        need(zlib.crc32(kind + payload) & 0xFFFFFFFF == struct.unpack(">I", crc)[0], "PNG CRC mismatch")
        if header is None:
            need(kind == b"IHDR" and size == 13, "PNG must start with IHDR")
            header = struct.unpack(">IIBBBBB", payload)
            width, height, depth, colour, compression, filtering, interlace = header
            need((width, height) == (256, 256), "icon.png must be 256x256")
            need(depth == 8 and colour in (2, 6) and compression == filtering == interlace == 0,
                 "This checker supports the project's non-interlaced 8-bit RGB/RGBA icon")
        if kind == b"IDAT":
            pixels.extend(payload)
        if kind == b"IEND":
            need(size == 0 and stream.tell() == len(data) - 8, "Invalid PNG end")
            ended = True
            break
    need(header is not None and ended and pixels, "Incomplete PNG")
    row_size = 256 * (4 if header[3] == 6 else 3) + 1
    decoder = zlib.decompressobj()
    decoded = decoder.decompress(bytes(pixels), 256 * row_size + 1)
    need(decoder.eof and not decoder.unused_data and len(decoded) == 256 * row_size,
         "Invalid PNG pixel stream")
    need(all(decoded[i] <= 4 for i in range(0, len(decoded), row_size)), "Invalid PNG row filter")


def validate_manifest(manifest):
    fields = {"name", "version_number", "website_url", "description", "dependencies"}
    need(isinstance(manifest, dict) and set(manifest) == fields, "Manifest needs exactly the five project fields")
    for key in fields - {"dependencies"}:
        need(isinstance(manifest[key], str), f"{key} must be a string")
    name, version = manifest["name"], manifest["version_number"]
    need(name == "WantedExtensions" and len(name) <= 128, "Package identity must remain WantedExtensions")
    need(re.fullmatch(r"[A-Za-z0-9_]+", name), "Invalid package name")
    need(re.fullmatch(r"(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)", version) and len(version) <= 16,
         "Version must be canonical Major.Minor.Patch, without a preview suffix")
    need(len(manifest["description"]) <= 256, "Description exceeds checked upstream limit")
    url = manifest["website_url"]
    need(len(url) <= 1024 and (not url or (urlparse(url).scheme in ("http", "https") and urlparse(url).netloc)),
         "website_url must be blank or a valid HTTP(S) URL")
    dependencies = manifest["dependencies"]
    need(isinstance(dependencies, list) and all(isinstance(d, str) for d in dependencies), "Invalid dependency list")
    need(len(dependencies) == len(set(dependencies)), "Duplicate dependency")
    component = r"[A-Za-z0-9]+(?:[A-Za-z0-9_]*[A-Za-z0-9])?"
    need(all(re.fullmatch(component + "-" + component + r"-[0-9]+\.[0-9]+\.[0-9]+", d) for d in dependencies),
         "Dependencies need Namespace-Package-Major.Minor.Patch")
    need(set(dependencies) == DEPENDENCIES, "Dependencies must match the reviewed Wanted/BepInEx/JsonDotNET requirements")


def validate_archive(path, expected_dll=None):
    with zipfile.ZipFile(path) as archive:
        names = archive.namelist()
        need(len(names) == len({n.lower() for n in names}), "Duplicate archive path")
        for name in names:
            p = PurePosixPath(name)
            need(not p.is_absolute() and ".." not in p.parts and "\\" not in name and "//" not in name,
                 "Unsafe archive path")
        need(REQUIRED <= set(names), "Required files must be directly at ZIP root / reviewed plugin path")
        need(set(names) <= ALLOWED, "Unexpected files: don't distribute live configs, receipts, dependencies or game DLLs")
        need(archive.testzip() is None, "ZIP CRC failure")
        manifest = json.loads(archive.read("manifest.json").decode("utf-8"))
        validate_manifest(manifest)
        validate_icon(archive.read("icon.png"))
        template = archive.read(TEMPLATE).decode("utf-8")
        need("[Chest]" in template and "[Reroll]" in template and "CostAmount = 100" in template,
             "Missing or invalid config example")
        for name in ("README.md", "CHANGELOG.md", "LICENSE", "NOTICE.md"):
            if name in names:
                raw = archive.read(name)
                need(not raw.startswith(b"\xef\xbb\xbf"), f"{name} has a UTF-8 BOM")
                text = raw.decode("utf-8")
                need(bool(text.strip()) and len(text) <= 100000, f"{name} is empty or too large")
        binary = archive.read("plugins/WantedExtensions/WantedExtensions.dll")
        need(binary.startswith(b"MZ"), "Plugin must be a compiled PE assembly")
        if expected_dll:
            need(binary == Path(expected_dll).read_bytes(), "Packaged DLL differs from checked build")
        return manifest


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", default="dotnet", help="Path to the .NET 8 SDK command")
    parser.add_argument("--dll", type=Path, default=ROOT / "src/WantedExtensions/bin/Release/net48/WantedExtensions.dll")
    parser.add_argument("--check", type=Path, help="Validate an existing archive without building or uploading")
    args = parser.parse_args()
    if args.check:
        manifest = validate_archive(args.check)
        print(f"PASS local package checks: {manifest['name']} {manifest['version_number']}")
        print("Live dependency resolution, namespace ownership and server upload acceptance are not checked.")
        return
    manifest = json.loads((ROOT / "thunderstore/manifest.json").read_text(encoding="utf-8"))
    validate_manifest(manifest)
    version = manifest["version_number"]
    project_version = ET.parse(ROOT / "src/WantedExtensions/WantedExtensions.csproj").findtext(".//Version")
    plugin_source = (ROOT / "src/WantedExtensions/Plugin.cs").read_text()
    need(project_version == version and f'PluginVersion = "{version}"' in plugin_source, "Manifest/project/plugin versions differ")
    need(args.dll.is_file(), "Build the Release DLL first")
    # These checks inspect the actual built assembly version and forbidden old API bindings.
    subprocess.run([args.dotnet, "run", "--project", str(ROOT / "tests/WantedExtensions.Tests"), "-c", "Release", "--",
                    str(args.dll.resolve()), version + ".0"], cwd=ROOT, check=True)
    output = ROOT / f"artifacts/WantedExtensions-{version}-thunderstore.zip"
    output.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(output, "w", compression=zipfile.ZIP_DEFLATED) as archive:
        for name in ("manifest.json", "icon.png", "README.md", "CHANGELOG.md"):
            archive.write(ROOT / "thunderstore" / name, name)
        for name in ("LICENSE", "NOTICE.md"):
            archive.write(ROOT / name, name)
        archive.write(args.dll, "plugins/WantedExtensions/WantedExtensions.dll")
        archive.write(ROOT / "thunderstore/friends.valheim.wantedextensions.cfg.example", TEMPLATE)
        pdb = args.dll.with_suffix(".pdb")
        if pdb.is_file():
            archive.write(pdb, "plugins/WantedExtensions/WantedExtensions.pdb")
    validate_archive(output, args.dll)
    print(f"PASS built and locally validated: {output}")
    print("No upload performed. Live dependency and namespace checks remain for Thunderstore.")


if __name__ == "__main__":
    main()
