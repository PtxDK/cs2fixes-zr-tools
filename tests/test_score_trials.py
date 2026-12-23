'''Run from the repo root with python -m unittest discover -s tests -p test_score_trials.py.'''
import json
import math
import tempfile
import unittest
from pathlib import Path

from tools.score_trials import continuous, score, transfer_groups


class TrialScoringTests(unittest.TestCase):
    def test_isolated_jump_needs_two_distinct_reference_passes(self):
        jumps = {10: {"1": (0, 0, 0)}}
        refs = [(1, 10, (0, 0, 0)), (1, 10.1, (0, 0, 1)), (2, 20, (0, 0, 0))]
        self.assertEqual(list(transfer_groups(jumps, math.inf, refs)), [])
        refs.append((3, 11, (10, 0, 0)))
        self.assertEqual(list(transfer_groups(jumps, math.inf, refs)), [(10, {"1"})])

    def test_avoidance_requires_continuity_across_event(self):
        flat = [(t, (5, 0, 0)) for t in (9, 9.5, 10, 10.5)]
        self.assertTrue(continuous(flat, 10))
        self.assertFalse(continuous(flat[:-1], 10))
        self.assertFalse(continuous(flat[:2] + flat[-1:], 10))
        self.assertFalse(continuous(flat[:3] + [(10.5, (510, 0, 0))], 10))

    def test_attribution_and_cutoff(self):
        with tempfile.TemporaryDirectory() as root:
            folder = Path(root) / "1" / "example"
            folder.mkdir(parents=True)
            lines = []
            for tick in range(10, 25):
                t = tick / 2
                for bot in range(30):
                    # Some bots move twice, some only once, one has missing data.
                    if bot == 29 and t in (7, 10):
                        continue
                    x = (1000 if bot < 10 and t >= 7 else 0)
                    if bot < 5 and t >= 10:
                        x = 2000
                    lines.append(f"[ZRCT] Z {t} {bot} {x} 0 0 0")
            for bot, t in [(2, 8), (2, 8.5), (21, 9), (22, 10), (23, 11)]:
                lines.append(f"[ZRCT] WIN zombie={bot} elapsed={t} count=1")
            (folder / "observations.log").write_text("\n".join(lines))
            (folder / "summary.json").write_text(json.dumps({"bots": 30, "wins": 4, "seconds": 12}))
            (folder / "build.json").write_text(json.dumps(["core", "nav"]))
            result, bots = score(folder, zone=(2000, 0, 0, 10))
        self.assertEqual(result["wins"], 2)
        self.assertEqual(result["mean"], 8.5)
        self.assertEqual(result["clean"], 1)
        self.assertEqual(result["clean_mean"], 9)
        self.assertEqual(result["positive"], 24)
        self.assertEqual(result["credits"], 43)
        self.assertEqual(bots[0]["category"], "all_carried")
        self.assertEqual(bots[5]["category"], "some_avoided")
        self.assertEqual(bots[10]["category"], "all_avoided")
        self.assertEqual(bots[29]["category"], "unknown")
        self.assertIsNone(bots[22]["win"])
