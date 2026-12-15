"""Offline regression tests for audio expectation arithmetic and artifact integrity."""

import hashlib
import json
from pathlib import Path
import runpy
import struct
import tempfile
import types
import unittest

ROOT = Path(__file__).resolve().parents[1]
CHECK = types.SimpleNamespace(**runpy.run_path(str(ROOT / "scripts/check-audio-reference.py")))


class SquareWaveTests(unittest.TestCase):
    def test_phase_independent_square(self):
        values = ([0] * 4 + [7] * 4) * 5
        rotated = values[3:] + values[:3]
        CHECK.check_period(rotated, 32, "phase-shifted test")

    def test_constant_is_not_a_tone(self):
        with self.assertRaisesRegex(ValueError, "square wave"):
            CHECK.check_period([7] * 64, 32, "constant")

    def test_wrong_half_period_is_rejected(self):
        values = ([0] * 3 + [7] * 5) * 5
        with self.assertRaisesRegex(ValueError, "Half-period"):
            CHECK.check_period(values, 32, "wrong duty")

    def test_multiple_of_actual_period_is_not_fundamental(self):
        values = ([0] * 2 + [7] * 2) * 16
        with self.assertRaisesRegex(ValueError, "Half-period"):
            CHECK.check_period(values, 32, "wrong fundamental")


class SsgArithmeticTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        suite = json.loads((ROOT / "tests/audio/ssg-timer-cases.json").read_text())
        cls.cases = {case["id"]: case for case in suite["cases"]}

    def test_noise_first_shift_and_sample_hold(self):
        values = CHECK.ssg_model(self.cases["ssg_noise_lfsr"], "noise")
        # First SSG tick is sample 0; period 5 shifts at tick 10/sample 36.
        self.assertEqual(values[:36], [16382] * 36)
        self.assertEqual(values[36:100], [0] * 64)

    def test_envelope_first_steps_and_hold(self):
        values = CHECK.ssg_model(self.cases["ssg_envelope_repeat_and_hold"], "envelope")
        self.assertEqual(values[:12], [0] * 12)
        self.assertEqual(values[12:28], [32] * 16)
        self.assertEqual(values[28:44], [78] * 16)
        self.assertEqual(values[6160 // 4:], [0] * (len(values) - 6160 // 4))


class TimerLogTests(unittest.TestCase):
    def setUp(self):
        self.case = {"duration_clocks": 800, "events": [
            {"t": 0, "op": "write_register", "register": 39, "value": 5},
            {"t": 188, "op": "read_status", "mask": 128, "expected": 128},
            {"t": 192, "op": "read_status", "mask": 128, "expected": 0},
            {"t": 288, "op": "read_status", "mask": 3, "expected": 1},
            {"t": 400, "op": "write_register", "register": 39, "value": 16},
            {"t": 400, "op": "read_status", "mask": 3, "expected": 0},
        ], "expect": {"timer_a_period_clocks": 288, "irq_initial": False,
                      "irq_edges": [{"t": 288, "asserted": True}, {"t": 400, "asserted": False}]}}
        self.logs = [
            {"type": "write_register", "t": 0, "register": 39, "value": 5},
            {"type": "timer_set", "t": 0, "timer": 0, "deadline": 288},
            {"type": "busy_end", "t": 0, "deadline": 192},
            {"type": "read_status", "t": 188, "value": 128, "mask": 128, "expected": 128},
            {"type": "read_status", "t": 192, "value": 0, "mask": 128, "expected": 0},
            {"type": "timer_expire", "t": 288, "timer": 0},
            {"type": "irq", "t": 288, "asserted": True},
            {"type": "timer_set", "t": 288, "timer": 0, "deadline": 576},
            {"type": "read_status", "t": 288, "value": 1, "mask": 3, "expected": 1},
            {"type": "write_register", "t": 400, "register": 39, "value": 16},
            {"type": "irq", "t": 400, "asserted": False},
            {"type": "timer_cancel", "t": 400, "timer": 0},
            {"type": "busy_end", "t": 400, "deadline": 592},
            {"type": "read_status", "t": 400, "value": 128, "mask": 3, "expected": 0},
        ]

    def test_expiry_reschedules_then_cancel_stops(self):
        CHECK.check_logs(self.case, self.logs)

    def test_cancelled_timer_cannot_expire(self):
        self.logs.append({"type": "timer_expire", "t": 576, "timer": 0})
        with self.assertRaisesRegex(ValueError, "unscheduled/cancelled"):
            CHECK.check_logs(self.case, self.logs)

    def test_extra_irq_edge_is_rejected(self):
        self.logs.append({"type": "irq", "t": 576, "asserted": True})
        with self.assertRaisesRegex(ValueError, "IRQ edge"):
            CHECK.check_logs(self.case, self.logs)

    def test_status_mask_does_not_hide_wrong_busy(self):
        self.logs[-1]["value"] = 0
        with self.assertRaisesRegex(ValueError, "BUSY state"):
            CHECK.check_logs(self.case, self.logs)


class ArtifactIntegrityTests(unittest.TestCase):
    def setUp(self):
        base = ROOT / ".work" / "audio-reference-unit-tests"
        base.mkdir(parents=True, exist_ok=True)
        self.temp = tempfile.TemporaryDirectory(dir=base)
        self.directory = Path(self.temp.name).resolve()
        self.assertTrue(self.directory.is_relative_to(base.resolve()))
        self.addCleanup(self.temp.cleanup)
        self.case = {"id": "unit", "duration_clocks": 16, "sources": [], "events": [], "expect": {}}
        self.suite = {"format_version": 1, "device": "ym2203", "reference_revision": CHECK.REVISION,
                      "clock_hz": 3993600, "time_unit": "input_clock", "fidelity": "OPN_FIDELITY_MAX",
                      "sample_step_clocks": 4, "initial_prescale": 6, "reset_each_case": True, "cases": [self.case]}
        self.suite_path = self.directory / "suite.json"
        self.suite_path.write_text(json.dumps(self.suite))
        self.case_dir = self.directory / "unit"
        self.case_dir.mkdir()
        self.metadata_path = self.case_dir / "metadata.json"
        self.metadata = {
            "reference_revision": CHECK.REVISION, "case_id": "unit", "clock_hz": 3993600,
            "time_unit": "input_clock", "fidelity": "OPN_FIDELITY_MAX", "initial_prescale": 6,
            "sample_step_clocks": 4, "first_sample_clock": 0, "duration_clocks": 16,
            "frames": 4, "channels": CHECK.OUTPUTS, "sample_format": "s32le-interleaved",
            "status": "rendered; expectations not yet checked", "suite": str(self.suite_path),
            "suite_sha256": CHECK.digest(self.suite_path.read_bytes()), "log_records": 0,
            "compiler": "synthetic-unit-test", "compiler_version": "test", "platform": "test", "machine": "test",
            "artifacts": {},
        }
        for key, path in {
            "vendor_manifest_sha256": ROOT / "vendor/ymfm/manifest.json",
            "renderer_source_sha256": ROOT / "tests/audio/reference/render.cpp",
            "controller_source_sha256": ROOT / "scripts/render-ymfm.py",
        }.items():
            self.metadata[key] = CHECK.digest(path.read_bytes())
        executable = self.directory / "synthetic-executable.bin"
        executable.write_bytes(b"unit-test integrity fixture, not executable")
        self.metadata["compile_command"] = ["synthetic-unit-test", "-o", str(executable)]
        self.metadata["executable_sha256"] = CHECK.digest(executable.read_bytes())
        for key, name, data in (
            ("pcm", "samples.s32le", struct.pack("<4i", 0, 0, 0, 0) * 4),
            ("events", "events.jsonl", b""), ("input", "input.txt", CHECK.case_input(self.case)),
        ):
            path = self.case_dir / name
            path.write_bytes(data)
            self.metadata["artifacts"][key] = {"path": str(path.relative_to(ROOT)), "bytes": len(data), "sha256": CHECK.digest(data)}
        self.save_metadata()

    def save_metadata(self):
        self.metadata_path.write_text(json.dumps(self.metadata))
        self.entry = {"case_id": "unit", "metadata": str(self.metadata_path.relative_to(ROOT)),
                      "metadata_sha256": CHECK.digest(self.metadata_path.read_bytes())}
        (self.directory / "render-manifest.json").write_text(json.dumps({"reference_revision": CHECK.REVISION, "cases": [self.entry]}))

    def verify(self):
        return CHECK.verify_case(self.directory, self.entry, self.suite_path, self.suite, self.case)

    def test_valid_shape_and_hash_chain(self):
        samples, logs = self.verify()
        self.assertEqual(samples, [(0, 0, 0, 0)] * 4)
        self.assertEqual(logs, [])
        self.assertEqual(len(CHECK.check_reference(self.directory, self.suite_path)), 1)

    def test_wrong_render_manifest_header_rejected(self):
        (self.directory / "render-manifest.json").write_text(json.dumps({"cases": [self.entry]}))
        with self.assertRaisesRegex(ValueError, "render manifest header"):
            CHECK.check_reference(self.directory, self.suite_path)

    def test_changed_pcm_rejected(self):
        (self.case_dir / "samples.s32le").write_bytes(b"corrupted")
        with self.assertRaisesRegex(ValueError, "SHA-256"):
            self.verify()

    def test_missing_metadata_file_rejected(self):
        self.metadata_path.unlink()
        with self.assertRaises(OSError):
            self.verify()

    def test_missing_header_rejected_even_with_new_metadata_hash(self):
        del self.metadata["channels"]
        self.save_metadata()
        with self.assertRaisesRegex(ValueError, "metadata header channels"):
            self.verify()

    def test_wrong_header_rejected_even_with_new_metadata_hash(self):
        self.metadata["sample_format"] = "s16le"
        self.save_metadata()
        with self.assertRaisesRegex(ValueError, "sample_format"):
            self.verify()

    def test_missing_artifact_record_rejected(self):
        del self.metadata["artifacts"]["input"]
        self.save_metadata()
        with self.assertRaisesRegex(ValueError, "Missing artifacts"):
            self.verify()

    def test_missing_digest_rejected(self):
        del self.metadata["artifacts"]["pcm"]["sha256"]
        self.save_metadata()
        with self.assertRaisesRegex(ValueError, "Missing/invalid SHA-256"):
            self.verify()

    def test_changed_renderer_provenance_rejected(self):
        self.metadata["renderer_source_sha256"] = "0" * 64
        self.save_metadata()
        with self.assertRaisesRegex(ValueError, "SHA-256"):
            self.verify()

    def test_changed_input_rejected_even_with_rebased_artifact_hash(self):
        data = b"YMFM_RENDER_V1 3993600 16 4 1\n0 W 7 63\n"
        path = self.case_dir / "input.txt"
        path.write_bytes(data)
        self.metadata["artifacts"]["input"].update(bytes=len(data), sha256=CHECK.digest(data))
        self.save_metadata()
        with self.assertRaisesRegex(ValueError, "input does not match"):
            self.verify()


class BeepTests(unittest.TestCase):
    def test_derived_gate_and_period(self):
        directory = ROOT / ".work" / "audio-reference-unit-tests" / "beep"
        results = CHECK.check_beep(ROOT / "tests/audio/beep-cases.json", directory)
        self.assertEqual(len(results), 1)
        self.assertEqual(results[0]["period_clocks"], 1664)
        self.assertIn("not Forth or hardware", results[0]["kind"])

    def test_wrong_expected_divider_does_not_change_generator(self):
        directory = ROOT / ".work" / "audio-reference-unit-tests" / "wrong-beep"
        directory.mkdir(parents=True, exist_ok=True)
        suite = json.loads((ROOT / "tests/audio/beep-cases.json").read_text())
        suite["cases"][0]["expect"]["period_clocks"] = 1668
        path = directory / "suite.json"
        path.write_text(json.dumps(suite))
        with self.assertRaisesRegex(ValueError, "divider expectation"):
            CHECK.check_beep(path, directory)


if __name__ == "__main__":
    unittest.main()
