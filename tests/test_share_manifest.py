"""Use disposable non-private fixtures; no Dropbox or remote access."""

import hashlib
import importlib.util
import io
import json
import os
import subprocess
import sys
import tempfile
import unittest
from contextlib import redirect_stdout
from pathlib import Path
from unittest.mock import patch


SCRIPT = Path(__file__).parents[1] / "scripts" / "share-manifest.py"
SPEC = importlib.util.spec_from_file_location("share_manifest", SCRIPT)
SHARE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(SHARE)


class ShareManifestTests(unittest.TestCase):
    def setUp(self):
        self.directory = tempfile.TemporaryDirectory()
        self.addCleanup(self.directory.cleanup)
        self.root = Path(self.directory.name)
        self.source = self.root / "source"
        self.destination = self.root / "destination"
        self.source.mkdir()
        self.destination.mkdir()
        self.manifest = self.root / "manifest.json"
        self.payload = b"non-private fixture\x00\xff"
        (self.source / "sample.bin").write_bytes(self.payload)
        (self.destination / "sample.bin").write_bytes(self.payload)

    def make_manifest(self):
        return SHARE.create_manifest(self.source, ["sample.bin"], self.manifest)

    def write_manifest(self, value):
        self.manifest.write_text(json.dumps(value), encoding="utf-8")

    def test_explicit_files_have_relative_names_sizes_and_sha256(self):
        (self.source / "not-selected.bin").write_bytes(b"not requested")
        value = self.make_manifest()
        self.assertEqual(value, {"version": 1, "algorithm": "sha256", "files": [
            {"path": "sample.bin", "size": len(self.payload), "sha256": hashlib.sha256(self.payload).hexdigest()}]})
        self.assertNotIn(str(self.source), self.manifest.read_text(encoding="utf-8"))

    def test_same_manifest_checks_another_root(self):
        self.make_manifest()
        report = SHARE.check_manifest(self.destination, self.manifest)
        self.assertEqual(report, {"status": "passed", "expected_files": 1, "matched_files": 1, "issues": []})

    def test_missing_file_fails(self):
        self.make_manifest()
        (self.destination / "sample.bin").unlink()
        report = SHARE.check_manifest(self.destination, self.manifest)
        self.assertEqual(report["status"], "failed")
        self.assertEqual(report["matched_files"], 0)

    def test_size_mismatch_fails(self):
        self.make_manifest()
        (self.destination / "sample.bin").write_bytes(b"short")
        self.assertEqual(SHARE.check_manifest(self.destination, self.manifest)["issues"][0]["reason"], "size mismatch")

    def test_same_size_modification_fails_sha256(self):
        self.make_manifest()
        (self.destination / "sample.bin").write_bytes(b"x" * len(self.payload))
        self.assertEqual(SHARE.check_manifest(self.destination, self.manifest)["issues"][0]["reason"], "SHA-256 mismatch")

    def test_nested_unicode_name_and_empty_file(self):
        for root in (self.source, self.destination):
            (root / "資料").mkdir()
            (root / "資料" / "empty file.bin").write_bytes(b"")
        SHARE.create_manifest(self.source, ["資料/empty file.bin"], self.manifest)
        self.assertEqual(SHARE.check_manifest(self.destination, self.manifest)["status"], "passed")

    def test_windows_command_line_separators_become_portable_paths(self):
        (self.source / "sub").mkdir()
        (self.source / "sub" / "file.bin").write_bytes(b"sample")
        value = SHARE.create_manifest(self.source, ["sub\\file.bin"], self.manifest)
        self.assertEqual(value["files"][0]["path"], "sub/file.bin")

    def test_create_rejects_paths_outside_the_selected_root(self):
        for name in ("../outside", "/absolute", "C:/absolute", "C:relative", "..\\outside", "sub/../sample.bin"):
            with self.subTest(name=name):
                with self.assertRaises(ValueError):
                    SHARE.create_manifest(self.source, [name], self.manifest)
        self.assertFalse(self.manifest.exists())

    def test_invalid_manifest_paths_are_rejected_before_hashing(self):
        value = self.make_manifest()
        for name in ("../outside", "/absolute", "C:/outside", "sub\\file.bin", "sub//file.bin", "./sample.bin"):
            with self.subTest(name=name):
                value["files"][0]["path"] = name
                self.write_manifest(value)
                with patch.object(SHARE, "fingerprint") as fingerprint:
                    with self.assertRaises(ValueError):
                        SHARE.check_manifest(self.destination, self.manifest)
                    fingerprint.assert_not_called()

    def test_duplicate_and_empty_file_sets_are_rejected(self):
        for names in ([], ["sample.bin", "sample.bin"]):
            with self.assertRaises(ValueError):
                SHARE.create_manifest(self.source, names, self.manifest)
        value = self.make_manifest()
        value["files"].append(value["files"][0])
        self.write_manifest(value)
        with self.assertRaises(ValueError):
            SHARE.check_manifest(self.destination, self.manifest)
        value["files"] = []
        self.write_manifest(value)
        with self.assertRaises(ValueError):
            SHARE.check_manifest(self.destination, self.manifest)

    def test_malformed_size_hash_and_algorithm_are_rejected(self):
        original = self.make_manifest()
        for key, value in (("size", -1), ("size", True), ("sha256", "short"), ("sha256", 42)):
            with self.subTest(key=key, value=value):
                malformed = json.loads(json.dumps(original))
                malformed["files"][0][key] = value
                self.write_manifest(malformed)
                with self.assertRaises(ValueError):
                    SHARE.check_manifest(self.destination, self.manifest)
        original["algorithm"] = "md5"
        self.write_manifest(original)
        with self.assertRaises(ValueError):
            SHARE.check_manifest(self.destination, self.manifest)

    def test_incomplete_json_is_not_a_completed_manifest(self):
        self.manifest.write_text('{"version":1,"files":[', encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "incomplete"):
            SHARE.check_manifest(self.destination, self.manifest)

    def test_create_failure_preserves_existing_manifest(self):
        self.make_manifest()
        previous = self.manifest.read_bytes()
        with self.assertRaises(OSError):
            SHARE.create_manifest(self.source, ["sample.bin", "missing.bin"], self.manifest)
        self.assertEqual(self.manifest.read_bytes(), previous)

    def test_atomic_replace_failure_preserves_original_and_cleans_temp(self):
        self.make_manifest()
        previous = self.manifest.read_bytes()
        with patch.object(SHARE.os, "replace", side_effect=OSError("injected replace failure")):
            with self.assertRaises(OSError):
                self.make_manifest()
        self.assertEqual(self.manifest.read_bytes(), previous)
        self.assertEqual(list(self.root.glob(".manifest-*.tmp")), [])

    def test_manifest_cannot_overwrite_a_selected_source(self):
        with self.assertRaisesRegex(ValueError, "overwrite"):
            SHARE.create_manifest(self.source, ["sample.bin"], self.source / "sample.bin")
        self.assertEqual((self.source / "sample.bin").read_bytes(), self.payload)

    def make_symlink(self, link, target, directory=False):
        try:
            link.symlink_to(target, target_is_directory=directory)
        except (OSError, NotImplementedError) as error:
            self.skipTest("Symlink creation unavailable: " + str(error))

    def test_symlink_file_is_rejected(self):
        self.make_symlink(self.source / "link.bin", self.destination / "sample.bin")
        with self.assertRaisesRegex(ValueError, "Symlink"):
            SHARE.create_manifest(self.source, ["link.bin"], self.manifest)

    def test_symlink_directory_is_rejected(self):
        self.make_symlink(self.source / "linkdir", self.destination, directory=True)
        with self.assertRaisesRegex(ValueError, "Symlink"):
            SHARE.create_manifest(self.source, ["linkdir/sample.bin"], self.manifest)

    def test_destination_symlink_is_rejected(self):
        self.make_manifest()
        (self.destination / "sample.bin").unlink()
        self.make_symlink(self.destination / "sample.bin", self.source / "sample.bin")
        self.assertEqual(SHARE.check_manifest(self.destination, self.manifest)["status"], "failed")

    @unittest.skipUnless(os.name == "nt", "Windows junction test")
    def test_windows_junction_directory_is_rejected(self):
        link = self.source / "junction"
        created = subprocess.run(["cmd.exe", "/d", "/c", "mklink", "/J", str(link), str(self.destination)],
                                 capture_output=True, text=True)
        self.assertEqual(created.returncode, 0, created.stderr)
        try:
            with self.assertRaisesRegex(ValueError, "junction"):
                SHARE.create_manifest(self.source, ["junction/sample.bin"], self.manifest)
        finally:
            link.rmdir()
        self.assertEqual((self.destination / "sample.bin").read_bytes(), self.payload)

    def test_root_symlink_is_rejected(self):
        self.make_symlink(self.root / "linkroot", self.source, directory=True)
        with self.assertRaisesRegex(ValueError, "root"):
            SHARE.create_manifest(self.root / "linkroot", ["sample.bin"], self.manifest)

    def test_nonregular_selected_path_is_rejected(self):
        (self.source / "directory").mkdir()
        with self.assertRaisesRegex(ValueError, "regular file"):
            SHARE.create_manifest(self.source, ["directory"], self.manifest)

    def test_file_changed_during_read_is_rejected(self):
        actual_fstat = SHARE.os.fstat
        calls = 0

        def change_after_read(descriptor):
            nonlocal calls
            calls += 1
            if calls == 2:
                (self.source / "sample.bin").write_bytes(b"changed")
            return actual_fstat(descriptor)

        with patch.object(SHARE.os, "fstat", side_effect=change_after_read):
            with self.assertRaisesRegex(ValueError, "changed while"):
                self.make_manifest()
        self.assertFalse(self.manifest.exists())

    def test_cli_returns_nonzero_on_mismatch_without_printing_contents(self):
        self.make_manifest()
        (self.destination / "sample.bin").write_bytes(b"private-like fixture content")
        with redirect_stdout(io.StringIO()) as output:
            code = SHARE.main(["check", "--root", str(self.destination), "--manifest", str(self.manifest)])
        self.assertEqual(code, 1)
        self.assertEqual(json.loads(output.getvalue())["status"], "failed")
        self.assertNotIn("private-like fixture content", output.getvalue())

    def test_actual_cli_creates_and_checks_fixture_manifest(self):
        created = subprocess.run([sys.executable, "-B", str(SCRIPT), "create", "--root", str(self.source),
                                  "--file", "sample.bin", "--output", str(self.manifest)], capture_output=True, text=True)
        self.assertEqual(created.returncode, 0, created.stderr)
        self.assertEqual(json.loads(created.stdout)["status"], "created")
        checked = subprocess.run([sys.executable, "-B", str(SCRIPT), "check", "--root", str(self.destination),
                                  "--manifest", str(self.manifest)], capture_output=True, text=True)
        self.assertEqual(checked.returncode, 0, checked.stderr)
        self.assertEqual(json.loads(checked.stdout)["status"], "passed")


if __name__ == "__main__":
    unittest.main()
