"""Exercise boundary-check failures in a disposable miniature project, never mutate live Assets."""
import json
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]


class BoundaryPolicyTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        temp_root = ROOT / 'Temp'
        temp_root.mkdir(exist_ok=True)
        cls.temporary = tempfile.TemporaryDirectory(prefix='BoundaryPolicy-', dir=temp_root)
        cls.project = Path(cls.temporary.name).resolve()
        assert cls.project.is_relative_to(temp_root.resolve())
        shutil.copytree(ROOT / 'Assets/Code', cls.project / 'Assets/Code')
        shutil.copytree(ROOT / 'Assets/Editor/SceneManagement', cls.project / 'Assets/Editor/SceneManagement')
        scripts = cls.project / 'Tools/Architecture'
        scripts.mkdir(parents=True)
        shutil.copy2(Path(__file__).with_name('verify_boundaries.py'), scripts)
        settings = cls.project / 'ProjectSettings'
        settings.mkdir()
        for name in ('KocpSceneInventory.json', 'EditorBuildSettings.asset'):
            shutil.copy2(ROOT / 'ProjectSettings' / name, settings)
        inventory = json.loads((settings / 'KocpSceneInventory.json').read_text(encoding='utf-8-sig'))
        for scene in inventory['scenes']:
            path = cls.project / scene['path']
            path.parent.mkdir(parents=True, exist_ok=True)
            path.touch()

    @classmethod
    def tearDownClass(cls):
        # The only recursively removed tree is the verified temporary project created above.
        assert cls.project.is_relative_to((ROOT / 'Temp').resolve())
        cls.temporary.cleanup()

    def check(self, expected=None):
        result = subprocess.run([sys.executable, str(self.project / 'Tools/Architecture/verify_boundaries.py')],
                                capture_output=True, text=True, encoding='utf-8')
        self.assertEqual(result.returncode, 0 if expected is None else 1, result.stdout + result.stderr)
        if expected:
            self.assertIn(expected, result.stdout)

    def change(self, relative, transform, expected):
        path = self.project / relative
        original = path.read_text(encoding='utf-8-sig')
        try:
            path.write_text(transform(original), encoding='utf-8')
            self.check(expected)
        finally:
            path.write_text(original, encoding='utf-8')

    def test_current_project(self):
        self.check()

    def test_match_flow_cannot_acquire_engine_references(self):
        self.change('Assets/Code/MatchFlow/Runtime/Kocp.MatchFlow.asmdef',
                    lambda text: text.replace('"noEngineReferences": true', '"noEngineReferences": false'),
                    'MatchFlow must remain engine-independent')

    def test_unregistered_scene_is_rejected(self):
        path = self.project / 'Assets/Scenes/Unregistered.unity'
        try:
            path.touch()
            self.check('Scene inventory differs:')
        finally:
            path.unlink()

    def test_missing_maintained_scene_is_rejected(self):
        path = self.project / 'Assets/Scenes/CharacterDemo.unity'
        try:
            path.unlink()
            self.check('Scene inventory differs:')
        finally:
            path.touch()

    def test_build_role_drift_is_rejected(self):
        self.change('ProjectSettings/EditorBuildSettings.asset',
                    lambda source: source.replace('enabled: 1', 'enabled: 0', 1),
                    'Build scenes differ from scene inventory:')

    def test_runtime_code_cannot_escape_into_default_assembly(self):
        path = self.project / 'Assets/LooseRuntime.cs'
        try:
            path.write_text('class LooseRuntime {}', encoding='utf-8')
            self.check('Runtime code outside audited modules:')
        finally:
            path.unlink()

    def test_guid_reference_cannot_bypass_input_boundary(self):
        metadata = (self.project / 'Assets/Code/PlayerControl/Runtime/Kocp.PlayerControl.asmdef.meta').read_text()
        guid = re.search(r'^guid: (\w+)', metadata, re.M).group(1)
        def add_reference(source):
            definition = json.loads(source)
            definition['references'].append('GUID:' + guid)
            return json.dumps(definition)
        self.change('Assets/Code/AI/Characters/Kocp.AI.Characters.asmdef', add_reference,
                    "Kocp.AI.Characters: forbidden dependencies ['Kocp.PlayerControl']")

    def test_new_runtime_assembly_requires_policy(self):
        self.change('Assets/Code/Audio/Runtime/Kocp.Audio.asmdef',
                    lambda source: source.replace('"Kocp.Audio"', '"Kocp.UnreviewedAudio"'),
                    'Runtime assembly has no boundary policy: Kocp.UnreviewedAudio')

    def test_scene_composition_cannot_leak_into_core(self):
        def add_reference(source):
            definition = json.loads(source)
            definition['references'].append('Kocp.AI.ParkDemo')
            return json.dumps(definition)
        self.change('Assets/Code/CharacterMotion/Runtime/Kocp.CharacterMotion.asmdef', add_reference,
                    'Runtime depends on scene composition: Kocp.CharacterMotion -> Kocp.AI.ParkDemo')

    def test_second_audio_allocator_is_rejected_even_in_samples(self):
        self.change('Assets/Code/Throwables/Samples/ThrowableSampleTarget.cs',
                    lambda source: source + '\nclass SecondPool { void Create() { gameObject.AddComponent<AudioSource>(); } }',
                    'Duplicate AudioSource allocation:')

    def test_second_health_store_is_rejected_even_with_different_type_name(self):
        self.change('Assets/Code/Throwables/Samples/ThrowableSampleTarget.cs',
                    lambda source: source + '\nclass AnotherTarget { public float Health { get; private set; } }',
                    'Duplicate mutable health:')

    def test_assembly_redirect_cannot_hide_a_runtime_source(self):
        path = self.project / 'Assets/Code/AI/Runtime/Redirect.asmref'
        try:
            path.write_text(json.dumps({'reference': 'Kocp.PlayerControl'}), encoding='utf-8')
            self.check('Assembly redirect bypasses module boundary:')
        finally:
            path.unlink()

    def test_health_cannot_implicitly_acquire_engine_references(self):
        def add_engine(source):
            definition = json.loads(source)
            definition['noEngineReferences'] = False
            return json.dumps(definition)
        self.change('Assets/Code/Health/Runtime/Kocp.Health.asmdef', add_engine,
                    'Health must remain engine-independent:')

    def test_skills_cannot_implicitly_acquire_engine_references(self):
        def add_engine(source):
            definition = json.loads(source)
            definition['noEngineReferences'] = False
            return json.dumps(definition)
        self.change('Assets/Code/Skills/Runtime/Kocp.Skills.asmdef', add_engine,
                    'Skills must remain engine-independent:')

    def test_action_block_cannot_return_to_a_global_boolean(self):
        self.change('Assets/Code/Consumables/Samples/ConsumablePlayerInput.cs',
                    lambda source: source + '\nclass GlobalLock { void Clear() { Player.ExternalActionActive = false; } }',
                    'Action block bypasses owner registration:')

    def test_vitals_cannot_read_next_life_configuration(self):
        self.change('Assets/Code/PlayerVisualHints/Combat/CombatPlayerVisualSource.cs',
                    lambda source: source.replace('Combatant.TemporaryArmorLimit', 'Combatant.HealthConfiguration.TemporaryArmorLimit'),
                    'Vitals presentation reads authoring configuration instead of current-life state')

    def test_preview_cannot_reimplement_projectile_configuration(self):
        self.change('Assets/Code/PlayerVisualHints/Throwables/ThrowablePlayerVisualSource.cs',
                    lambda source: source + '\nclass Duplicate { void Read() { GetComponent<SphereCollider>(); } }',
                    'Throw preview bypasses launch contract:')

    def test_preview_cannot_bypass_periodic_space(self):
        self.change('Assets/Code/PlayerVisualHints/Trajectory/PhysicsThrowPreviewCollision.cs',
                    lambda source: source + '\nclass Duplicate { void Query() { Physics.SphereCastAll(); } }',
                    'Throw preview bypasses spatial queries:')

    def test_malformed_guid_cannot_silently_remove_a_test_from_unity(self):
        self.change('Assets/Code/WeaponGameplay/Tests/Editor/WeaponAimMotionIntegrationTests.cs.meta',
                    lambda source: re.sub(r'(guid: [0-9a-f]{32})', r'\g<1>0', source),
                    'Invalid Unity asset GUID:')


if __name__ == '__main__':
    unittest.main(verbosity=2)
