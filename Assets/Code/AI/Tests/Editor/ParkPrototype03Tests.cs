using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Kocp.AI.Characters;
using Kocp.AI.ParkDemo;
using Kocp.Appearance;
using Kocp.Combat;
using Kocp.ProceduralAnimation;
using Kocp.PlayerVisualHints.Combat;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kocp.AI.Tests
{
    public sealed class ParkPrototype03Tests
    {
        const string Scene = "Assets/Scenes/ParkPrototype03.unity";
        [Test] public void SavedSceneAndAllFourPrefabsUseNewGeometryAndActualNewBindPoses()
        {
            EditorSceneManager.OpenScene(Scene);
            var demo = Object.FindFirstObjectByType<ParkPrototype03Demo>(); Assert.That(demo, Is.Not.Null);
            var appearances = Object.FindObjectsByType<CharacterAppearance>(FindObjectsSortMode.None);
            Assert.That(appearances.Length, Is.EqualTo(4)); Assert.That(demo.EditorPreviews.Length, Is.EqualTo(4));
            foreach (var appearance in appearances)
            {
                Assert.That(appearance.Catalog.bodyProfile.bodyId, Is.EqualTo("Body05"));
                Assert.That(appearance.Selection.version, Is.EqualTo(2));
                appearance.Catalog.bodyProfile.CheckMesh(appearance.Target.sharedMesh);
                var skin = appearance.Target; var bind = skin.sharedMesh.bindposes;
                for (int i = 0; i < bind.Length; i++)
                {
                    var actual = skin.bones[i].worldToLocalMatrix * skin.transform.localToWorldMatrix;
                    for (int k = 0; k < 16; k++) Assert.That(actual[k], Is.EqualTo(bind[i][k]).Within(.0001f), skin.bones[i].name);
                }
                Assert.That(skin.sharedMesh.blendShapeCount, Is.EqualTo(2));
                Assert.That(skin.sharedMesh.triangles.Length / 3, Is.InRange(3284, 6000));
                Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(appearance.gameObject), Does.StartWith("Assets/Game/ParkPrototype03/Characters/"));
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(appearance.gameObject));
                Assert.That(prefab.GetComponent<CharacterAppearance>().Target.enabled, Is.True, "A separately spawned actor must be visible without the preview helper.");
                var target = appearance.GetComponent<DamageableTarget>();
                float headHeight = appearance.transform.InverseTransformPoint(target.ZoneCenter(0)).y;
                Assert.That(headHeight, Is.InRange(1.65f, 1.71f), "The head hit zone must follow the head center, not its chin pivot.");
            }
            var dependencies = AssetDatabase.GetDependencies(Scene, true);
            Assert.That(dependencies, Does.Not.Contain("Assets/Game/Appearance/Player_Appearance.prefab"));
            Assert.That(dependencies, Does.Not.Contain("Assets/Art/Characters/Prototype02/Prototype02_Mesh.asset"));
            Assert.That(demo.Review.PlayerOutfit.bodyId, Is.EqualTo("Body05"));
            foreach (var guard in demo.Encounter.Guards) Assert.That(guard.PatrolPoints.All(p => p), Is.True);
        }

        [UnityTest] public IEnumerator WardrobeChangesKeepCombatBindingsAndSurviveDeathAndReset()
        {
            EditorSceneManager.OpenScene(Scene); yield return new EnterPlayMode(); Time.captureDeltaTime = 1f / 60;
            for (int frame = 0; frame < 12; frame++) yield return null;
            var demo = Object.FindFirstObjectByType<ParkPrototype03Demo>();
            Assert.That(demo, Is.Not.Null, "The park demo must remain in the running scene.");
            Assert.That(demo.Review, Is.Not.Null); var player = demo.Review.Player;
            Assert.That(player, Is.Not.Null); Assert.That(demo.HitZones, Is.Not.Null);
            Assert.That(demo.EditorPreviews.All(p => !p.activeSelf), Is.True);
            var actors = Object.FindObjectsByType<CharacterAppearance>(FindObjectsSortMode.None);
            Assert.That(actors.Length, Is.EqualTo(4)); Assert.That(AiWorld.Actors.Count, Is.EqualTo(4));
            var regions = new List<HitZoneDebugOverlay.Region>();
            demo.SetHitZones(true);
            Assert.That(demo.ShowHitZones, Is.True); Assert.That(demo.HitZones.Observer, Is.SameAs(player.Weapons.Combatant));
            Assert.That(demo.HitZones.ViewCamera, Is.SameAs(demo.Review.View));
            demo.HitZones.CollectRegions(regions); Assert.That(regions.Count, Is.EqualTo(12), "Three enemies, four live bone regions each");
            // Captured locals in iterator display classes do not survive EnterPlayMode's domain reload.
            foreach (var region in regions) Assert.That(region.Target, Is.Not.SameAs(player.Weapons.Combatant));
            demo.SetHitZones(false); demo.HitZones.CollectRegions(regions); Assert.That(regions, Is.Empty);
            demo.SetHitZones(true); demo.HitZones.CollectRegions(regions); Assert.That(regions.Count, Is.EqualTo(12));
            foreach (var appearance in actors)
            {
                Assert.That(appearance.Target.enabled, Is.True);
                var animation = appearance.GetComponent<ProceduralAnimator>(); var rig = animation.Rig;
                var source = animation.StateSource;
                foreach (var preset in appearance.Catalog.presets) appearance.Apply(preset);
                Assert.That(animation.Rig, Is.SameAs(rig)); Assert.That(animation.StateSource, Is.SameAs(source));
            }
            int rounds = player.Weapons.State.Rounds; var input = player.Weapons.Animation.StateSource;
            demo.NextOutfit(); var previous = player.GetComponent<CharacterAppearance>().Selection;
            demo.NextColor(); Assert.That(player.GetComponent<CharacterAppearance>().Selection.upper.color, Is.Not.EqualTo(previous.upper.color));
            Assert.That(player.Weapons.State.Rounds, Is.EqualTo(rounds)); Assert.That(player.Weapons.Animation.StateSource, Is.SameAs(input));
            demo.Review.Markers.SetActive(true);
            float clip = demo.Review.View.nearClipPlane;
            demo.SetInspect(true);
            Assert.That(demo.Review.View.orthographic, Is.False);
            Assert.That(demo.Review.CurrentArmLength, Is.EqualTo(demo.Review.InspectionArmLength));
            Assert.That(Vector3.Distance(demo.Review.View.transform.position, player.transform.position + demo.Review.FollowOffset), Is.EqualTo(demo.Review.InspectionArmLength).Within(.001f));
            demo.SetInspect(false);
            Assert.That(demo.Review.View.nearClipPlane, Is.EqualTo(clip)); Assert.That(demo.Review.Markers.activeSelf, Is.True);
            foreach (var target in new[] { player.Weapons.Combatant, ((CharacterAiAdapter)demo.Encounter.Guards[0].ActorSource).Weapons.Combatant })
                target.ApplyHit(HitZone.UpperChest, target.Health + target.Armor + 100, 5, Vector3.forward);
            for (int frame = 0; frame < 30; frame++) yield return null;
            Assert.That(player.GetComponent<HumanoidRagdoll>().IsRagdoll, Is.True);
            Assert.That(demo.Encounter.Guards[0].GetComponent<HumanoidRagdoll>().IsRagdoll, Is.True);
            demo.SetInspect(true); demo.Encounter.ResetEncounter();
            for (int frame = 0; frame < 20; frame++) yield return null;
            Assert.That(player.Weapons.Combatant.Alive, Is.True); Assert.That(player.GetComponent<HumanoidRagdoll>().IsRagdoll, Is.False);
            Assert.That(player.Weapons.Animation.StateSource, Is.SameAs(player));
            Assert.That(demo.Review.InspectPlayer, Is.True, "Reset retains the character inspection mode.");
            Assert.That(demo.Review.View.orthographic, Is.False);
            demo.SetInspect(false);
            foreach (var appearance in actors)
            {
                var baked = new Mesh();
                try
                {
                    appearance.Target.BakeMesh(baked);
                    Assert.That(baked.bounds.size.magnitude, Is.InRange(.8f, 4f));
                    Assert.That(baked.vertices.All(p => float.IsFinite(p.sqrMagnitude)), Is.True);
                }
                finally { Object.Destroy(baked); }
            }
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTearDown] public IEnumerator Cleanup()
        { Time.captureDeltaTime = 0; if (Application.isPlaying) yield return new ExitPlayMode(); }
    }
}
