"""Meaningful negative tests for exact native FM comparison and bounded metrics."""

from fractions import Fraction
from pathlib import Path
import runpy
import struct
import types
import unittest

ROOT = Path(__file__).resolve().parents[1]
FM = types.SimpleNamespace(**runpy.run_path(str(ROOT / "scripts/check-fm-reference.py")))


def pcm(frames):
    return b"".join(struct.pack("<4i", *frame) for frame in frames)


class ExactComparisonTests(unittest.TestCase):
    def setUp(self):
        self.frames = [(0, 1, 2, 3), (1024, 4, 5, 6), (-1024, 7, 8, 9)]

    def test_identical_is_exact(self):
        data = pcm(self.frames)
        FM.compare_pcm(data, bytes(data), "same")

    def test_one_integer_lsb_is_not_tolerated(self):
        changed = list(self.frames)
        changed[1] = (1025, 4, 5, 6)
        with self.assertRaisesRegex(ValueError, "sample 1, clock 4, output fm"):
            FM.compare_pcm(pcm(self.frames), pcm(changed), "one LSB")

    def test_one_frame_lag_is_not_searched_away(self):
        shifted = self.frames[1:] + self.frames[:1]
        with self.assertRaisesRegex(ValueError, "PCM differs"):
            FM.compare_pcm(pcm(self.frames), pcm(shifted), "lag")

    def test_channel_order_is_not_interchangeable(self):
        changed = [(b, a, c, d) for a, b, c, d in self.frames]
        with self.assertRaisesRegex(ValueError, "PCM differs"):
            FM.compare_pcm(pcm(self.frames), pcm(changed), "channel order")

    def test_truncation_is_not_zero_padded(self):
        data = pcm(self.frames)
        with self.assertRaisesRegex(ValueError, "shape"):
            FM.compare_pcm(data, data[:-16], "short")


class NativeQuantizationTests(unittest.TestCase):
    def test_representable_values_and_saturation(self):
        for value in (0, 1, -1, 511, -512, 512, -8192, 8160, 32704, -32768, 32767):
            self.assertTrue(FM.dac_representable(value), value)

    def test_lost_mantissa_bits_rejected(self):
        for value in (513, -513, 8191, -8191, 32705):
            self.assertFalse(FM.dac_representable(value), value)

    def test_out_of_dac_range_rejected(self):
        self.assertFalse(FM.dac_representable(32768))
        self.assertFalse(FM.dac_representable(-32769))

    def test_change_at_fm_update_is_allowed(self):
        FM.check_hold([0] * 18 + [1024] * 18)

    def test_change_between_fm_updates_rejected(self):
        with self.assertRaisesRegex(ValueError, "72-clock"):
            FM.check_hold([0] * 19 + [1024] * 17)


class BoundedMetricTests(unittest.TestCase):
    def test_quantized_zeros_do_not_double_count_crossings(self):
        self.assertEqual(FM.crossings([-1, 0, 0, 1, 0, -1, 0, 1], 0, 32), [12, 28])

    def test_period_matches_phase_accumulator_formula(self):
        values = ([100] * 1152 + [-100] * 1152) * 6
        metric = FM.carrier_period(values, 0, len(values) * 4, 8192)
        self.assertEqual(metric["observed_period_clocks"], "9216")
        self.assertEqual(metric["ideal_period_clocks"], "9216")

    def test_wrong_frequency_rejected(self):
        values = ([100] * 1152 + [-100] * 1152) * 6
        with self.assertRaisesRegex(ValueError, "period differs"):
            FM.carrier_period(values, 0, len(values) * 4, 16384)

    def test_missing_cycles_rejected(self):
        with self.assertRaisesRegex(ValueError, "Insufficient carrier"):
            FM.carrier_period([0] * 100, 0, 400, 8192)

    def test_multiple_zero_is_half_not_mute(self):
        case = {"events": [{"t": 0, "op": "write_register", "register": r, "value": v}
                           for r, v in ((0x30, 0), (0xa4, 0x2a), (0xa0, 0x69))]}
        self.assertEqual(FM.configured_phase(case, 0), 4936)

    def test_fixed_case_detune_is_signed_and_keycode_dependent(self):
        def configured(value):
            return {"events": [{"t": 0, "op": "write_register", "register": r, "value": v}
                                for r, v in ((0x30, value), (0xa4, 0x22), (0xa0, 0x69))]}
        self.assertEqual(FM.configured_phase(configured(0x21), 0), 4941)
        self.assertEqual(FM.configured_phase(configured(0x61), 0), 4931)
        unsupported = configured(0x21)
        unsupported["events"][1]["value"] = 0x1a
        with self.assertRaisesRegex(ValueError, "specified fixed case"):
            FM.configured_phase(unsupported, 0)

    def test_silent_feedback_metric_is_not_accepted(self):
        with self.assertRaisesRegex(ValueError, "nonzero feedback"):
            FM.roughness([0] * 100)


if __name__ == "__main__":
    unittest.main()
