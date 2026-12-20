import json
from pathlib import Path
import tempfile
import unittest

from analyze_trace import summarize


class AnalysisTests(unittest.TestCase):
    def summarize(self, events, tail=""):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "test.jsonl"
            rows = [dict(schema=1, session="test", sequence=i + 1, **e) for i, e in enumerate(events)]
            for row in rows:
                if "after" in row:
                    row["afterAvailable"] = True
            path.write_text("".join(json.dumps(row) + "\n" for row in rows) + tail, encoding="utf-8")
            return summarize(path)

    def test_averages_angles_separately_from_legacy_scores_and_launchers(self):
        result = self.summarize([
            dict(kind="session_start"),
            dict(kind="shot_begin", shot=1, role="player", shooter=1, weapon="a", spreadHalfAngleDegrees=.88),
            dict(kind="shot_end", shot=1, hitPellets=0),
            dict(kind="shot_begin", shot=2, role="player", shooter=1, weapon="a", spreadHalfAngleDegrees=3.52),
            dict(kind="shot_end", shot=2, hitPellets=0),
            dict(kind="shot_begin", shot=3, role="player", shooter=1, weapon="a", accuracy=.96),
            dict(kind="shot_end", shot=3, hitPellets=0),
            dict(kind="shot_begin", shot=4, role="player", shooter=1, weapon="b",
                 spreadModel="projectile_launch", spreadHalfAngleDegrees=0),
            dict(kind="shot_end", shot=4, hitPellets=0, reason="projectile_launched"),
            dict(kind="session_end"),
        ])
        self.assertAlmostEqual(result["groups"][0]["meanSpreadHalfAngleDegrees"], 2.2)
        self.assertEqual(result["groups"][0]["meanAccuracy"], .96)
        self.assertIsNone(result["groups"][1]["meanSpreadHalfAngleDegrees"])

    def test_excludes_ai_and_projectiles_from_bullet_hit_denominator(self):
        result = self.summarize([
            dict(kind="session_start"),
            dict(kind="shot_begin", shot=1, role="player", shooter=1, weapon="rifle", shooterName="P"),
            dict(kind="pellet", shot=1, outcome="hit", target=dict(instance=2, life=1), zone="Head"),
            dict(kind="shot_end", shot=1, hitPellets=1, reason="resolved"),
            dict(kind="shot_begin", shot=2, role="actor", shooter=2, weapon="rifle"),
            dict(kind="shot_end", shot=2, hitPellets=0),
            dict(kind="shot_begin", shot=3, role="player", shooter=1, weapon="rocket", shooterName="P"),
            dict(kind="shot_end", shot=3, hitPellets=0, reason="projectile_launched"),
            dict(kind="session_end"),
        ])
        self.assertEqual(len(result["groups"]), 2)
        self.assertEqual(result["groups"][0]["shellHitRate"], 1)
        self.assertIsNone(result["groups"][1]["shellHitRate"])

    def test_counts_authoritative_damage_once_and_distinguishes_new_lives(self):
        actor = dict(instance=2, life=1, name="target")
        result = self.summarize([
            dict(kind="session_start"),
            dict(kind="shot_begin", shot=1, role="player", shooter=1, weapon="rifle"),
            dict(kind="damage", shot=1, target=actor, healthLost=7, armorDamage=3, time=1, after=dict(health=3)),
            dict(kind="pellet", shot=1, target=actor, healthLost=7, armorDamage=3),
            dict(kind="shot_end", shot=1, healthLost=7, armorDamage=3, hitPellets=1),
            dict(kind="health_tick", shot=0, target=actor, restoredHealth=2, time=2, after=dict(health=5)),
            dict(kind="health_tick", shot=0, target=actor, healthLost=5, killed=True, time=3, after=dict(health=0)),
            dict(kind="target_state", target=dict(actor, life=2), after=dict(health=100)),
            dict(kind="session_end"),
        ])
        self.assertEqual(result["groups"][0]["healthLost"], 7)
        self.assertEqual(result["targets"][0]["latest"]["health"], 0)
        self.assertEqual(result["targets"][0]["firstDamageToDeathSeconds"], 2)
        self.assertEqual(result["targets"][0]["restoredHealth"], 2)
        self.assertEqual(result["targets"][0]["otherHealthLost"], 5)

    def test_truncated_session_is_explicit(self):
        result = self.summarize([dict(kind="session_start")], '{"kind":')
        self.assertTrue(any("truncated" in text for text in result["warnings"]))
        self.assertTrue(any("session_end" in text for text in result["warnings"]))

    def test_unity_zero_objects_are_not_mistaken_for_hits_or_initial_vitals(self):
        result = self.summarize([
            dict(kind="session_start"),
            dict(kind="target_state", target=dict(instance=2, life=1), before=dict(maxHealth=0, health=0),
                 beforeAvailable=False, after=dict(maxHealth=100, health=100)),
            dict(kind="shot_begin", shot=1, role="player", shooter=1, weapon="rifle"),
            dict(kind="pellet", shot=1, target=dict(instance=0, life=0), hasTarget=False, outcome="no_candidate"),
            dict(kind="damage", shot=1, target=dict(instance=2, life=1), healthLost=10, after=dict(maxHealth=100, health=90)),
            dict(kind="shot_end", shot=1, hitPellets=0),
            dict(kind="session_end"),
        ])
        self.assertEqual(result["groups"][0]["landedPellets"], 0)
        self.assertEqual(result["targets"][0]["initial"]["health"], 100)


if __name__ == "__main__":
    unittest.main()
