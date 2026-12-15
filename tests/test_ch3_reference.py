"""Reject special-frequency swaps independently of artifact/header hashes."""

import itertools
import json
from pathlib import Path
import runpy
import types
import unittest

ROOT = Path(__file__).resolve().parents[1]
CH3 = types.SimpleNamespace(**runpy.run_path(str(ROOT / "scripts/check-ch3-reference.py")))


class ConfigurationTests(unittest.TestCase):
    def setUp(self):
        self.suite = json.loads((ROOT / "tests/audio/fm-ch3-cases.json").read_text())

    def test_four_distinct_inputs_and_isolated_operators(self):
        CH3.verify_configuration(self.suite)
        self.assertEqual(len({item[2] for item in CH3.MAPPING.values()}), 4)

    def test_wrong_special_frequency_value_rejected(self):
        event = next(event for event in self.suite["cases"][0]["events"] if event["register"] == 0xa9)
        event["value"] = 0xfd
        with self.assertRaisesRegex(ValueError, "frequency input"):
            CH3.verify_configuration(self.suite)

    def test_wrong_key_bit_rejected(self):
        event = next(event for event in self.suite["cases"][1]["events"] if event["t"] == 1024)
        event["value"] = 0x42
        with self.assertRaisesRegex(ValueError, "KEY ON/OFF"):
            CH3.verify_configuration(self.suite)

    def test_other_operator_cannot_remain_audible(self):
        event = next(event for event in self.suite["cases"][0]["events"] if event["register"] == 0x4a)
        event["value"] = 0
        with self.assertRaisesRegex(ValueError, "configuration/TL"):
            CH3.verify_configuration(self.suite)

    def test_low_before_high_rejected(self):
        events = self.suite["cases"][0]["events"]
        index = next(n for n, event in enumerate(events) if event["register"] == 0xad)
        events[index], events[index + 1] = events[index + 1], events[index]
        with self.assertRaisesRegex(ValueError, "latch order"):
            CH3.verify_configuration(self.suite)

    def test_normal_mode_does_not_prove_special_mapping(self):
        event = next(event for event in self.suite["cases"][0]["events"] if event["register"] == 0x27)
        event["value"] = 0
        with self.assertRaisesRegex(ValueError, "mode/algorithm"):
            CH3.verify_configuration(self.suite)


class IndependentPeriodTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.signals = {}
        for operator, (_, _, fnum) in CH3.MAPPING.items():
            phase = 0
            signal = []
            for sample in range(65536):
                if sample % 18 == 0:
                    phase = (phase + 8 * fnum) % (1 << 20)
                signal.append(1024 if phase < (1 << 19) else -1024)
            cls.signals[CH3.case_id(operator)] = signal

    def test_correct_period_assignment(self):
        metrics = CH3.check_mapping(self.signals)
        self.assertEqual(len(metrics), 4)
        self.assertEqual([metrics[CH3.case_id(n)]["carrier"]["phase_step"] for n in range(1, 5)],
                         [4936, 6472, 8168, 3032])

    def test_every_nonidentity_special_permutation_rejected(self):
        for permutation in itertools.permutations((1, 2, 3)):
            if permutation == (1, 2, 3):
                continue
            with self.subTest(permutation=permutation):
                wrong = dict(self.signals)
                for target, source in zip((1, 2, 3), permutation):
                    wrong[CH3.case_id(target)] = self.signals[CH3.case_id(source)]
                with self.assertRaisesRegex(ValueError, "Carrier period differs"):
                    CH3.check_mapping(wrong)

    def test_special_and_normal_slot_swap_rejected(self):
        wrong = dict(self.signals)
        wrong[CH3.case_id(1)], wrong[CH3.case_id(4)] = wrong[CH3.case_id(4)], wrong[CH3.case_id(1)]
        with self.assertRaisesRegex(ValueError, "Carrier period differs"):
            CH3.check_mapping(wrong)

    def test_swap_negative_runner_rejects_all_three_pairs(self):
        self.assertEqual(CH3.reject_special_swaps(self.signals), [[1, 2], [1, 3], [2, 3]])


if __name__ == "__main__":
    unittest.main()
