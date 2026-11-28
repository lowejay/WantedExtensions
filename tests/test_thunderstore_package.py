import copy
import importlib.util
import json
from pathlib import Path
import struct
import tempfile
import unittest
import zipfile
import zlib

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("package_thunderstore", ROOT / "tools/package_thunderstore.py")
package = importlib.util.module_from_spec(spec)
spec.loader.exec_module(package)


def png(width=256, height=256):
    def chunk(kind, payload):
        return struct.pack(">I", len(payload)) + kind + payload + struct.pack(">I", zlib.crc32(kind + payload) & 0xFFFFFFFF)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)) +
            chunk(b"IDAT", zlib.compress((b"\0" + b"\0\0\0\xff" * width) * height)) + chunk(b"IEND", b""))


class PackageChecks(unittest.TestCase):
    def setUp(self):
        self.folder = tempfile.TemporaryDirectory()
        self.addCleanup(self.folder.cleanup)
        self.path = Path(self.folder.name) / "upload.zip"
        self.manifest = json.loads((ROOT / "thunderstore/manifest.json").read_text())
        self.files = {
            "manifest.json": json.dumps(self.manifest).encode(),
            "README.md": b"# Test package\n",
            "icon.png": png(),
            "LICENSE": (ROOT / "LICENSE").read_bytes(),
            "NOTICE.md": (ROOT / "NOTICE.md").read_bytes(),
            "plugins/WantedExtensions/WantedExtensions.dll": b"MZ-test-fixture-not-a-real-assembly",
            package.TEMPLATE: (ROOT / "thunderstore/friends.valheim.wantedextensions.cfg.example").read_bytes(),
        }

    def check_files(self, files=None):
        with zipfile.ZipFile(self.path, "w", zipfile.ZIP_DEFLATED) as archive:
            for name, data in (self.files if files is None else files).items():
                archive.writestr(name, data)
        return package.validate_archive(self.path)

    def test_valid_layout_and_blank_website(self):
        self.assertEqual(self.check_files()["name"], "WantedExtensions")

    def test_original_badge_is_valid(self):
        package.validate_icon((ROOT / "thunderstore/icon.png").read_bytes())

    def test_missing_root_manifest(self):
        del self.files["manifest.json"]
        with self.assertRaises(ValueError): self.check_files()

    def test_missing_safe_config_example(self):
        del self.files[package.TEMPLATE]
        with self.assertRaises(ValueError): self.check_files()

    def test_enclosing_folder_is_not_upload_layout(self):
        with self.assertRaises(ValueError): self.check_files({"WantedExtensions/" + n: v for n, v in self.files.items()})

    def test_duplicate_case_insensitive_paths(self):
        self.files["readme.md"] = b"duplicate"
        with self.assertRaises(ValueError): self.check_files()

    def test_path_traversal(self):
        self.files["../other.txt"] = b"bad"
        with self.assertRaises(ValueError): self.check_files()

    def test_private_and_external_files_rejected(self):
        for name in ["BepInEx/config/payment.receipts.json", "BepInEx/config/friends.valheim.wantedextensions.limits.42.json", "BepInEx/config/friends.valheim.wantedextensions.reward-recovery.example.json", "config/friends.valheim.wantedextensions.cfg", "plugins/Wanted.dll", "plugins/Newtonsoft.Json.dll"]:
            with self.subTest(name=name):
                files = dict(self.files, **{name: b"not allowed"})
                with self.assertRaises(ValueError): self.check_files(files)

    def test_icon_dimensions(self):
        with self.assertRaises(ValueError): package.validate_icon(png(128, 128))

    def test_icon_crc_corruption(self):
        damaged = bytearray(png()); damaged[-1] ^= 1
        with self.assertRaises(ValueError): package.validate_icon(bytes(damaged))

    def test_icon_not_png(self):
        with self.assertRaises(ValueError): package.validate_icon(b"not a PNG")

    def test_markdown_bom(self):
        self.files["README.md"] = b"\xef\xbb\xbf# Test"
        with self.assertRaises(ValueError): self.check_files()

    def test_invalid_markdown_encoding(self):
        self.files["README.md"] = b"\xff"
        with self.assertRaises(UnicodeError): self.check_files()

    def test_semantic_version_without_preview_or_leading_zero(self):
        for version in ["0.1.5-preview", "00.1.5", "0.1"]:
            with self.subTest(version=version):
                m = copy.deepcopy(self.manifest); m["version_number"] = version
                with self.assertRaises(ValueError): package.validate_manifest(m)

    def test_manifest_fields_and_description(self):
        m = copy.deepcopy(self.manifest); del m["dependencies"]
        with self.assertRaises(ValueError): package.validate_manifest(m)
        m = copy.deepcopy(self.manifest); m["description"] = "a" * 257
        with self.assertRaises(ValueError): package.validate_manifest(m)

    def test_dependencies_are_required_and_not_duplicated(self):
        for deps in [[], self.manifest["dependencies"] * 2, ["Wanted"]]:
            with self.subTest(deps=deps):
                m = copy.deepcopy(self.manifest); m["dependencies"] = deps
                with self.assertRaises(ValueError): package.validate_manifest(m)

    def test_optional_real_website(self):
        m = copy.deepcopy(self.manifest); m["website_url"] = "https://github.com/example/WantedExtensions"
        package.validate_manifest(m)
        m["website_url"] = "repository goes here"
        with self.assertRaises(ValueError): package.validate_manifest(m)

    def test_plugin_and_expected_bytes(self):
        self.files["plugins/WantedExtensions/WantedExtensions.dll"] = b"source code"
        with self.assertRaises(ValueError): self.check_files()


if __name__ == "__main__":
    unittest.main()
