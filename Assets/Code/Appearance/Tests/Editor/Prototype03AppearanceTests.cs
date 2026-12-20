using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Kocp.Appearance.Samples;
using Kocp.ProceduralAnimation;
using Object = UnityEngine.Object;

namespace Kocp.Appearance.Tests
{
    public sealed class Prototype03AppearanceTests
    {
        const string Root = "Assets/Game/Appearance03/";
        AppearanceCatalog catalog;
        readonly List<GameObject> actors = new List<GameObject>();
        int initialEntries;
        [SetUp] public void Setup()
        {
            catalog = AssetDatabase.LoadAssetAtPath<AppearanceCatalog>(Root + "AppearanceCatalog03.asset");
            Assert.That(catalog, Is.Not.Null); initialEntries = AppearanceMeshCache.Count;
        }
        [TearDown] public void Cleanup()
        {
            foreach (var actor in actors) if (actor) Object.DestroyImmediate(actor);
            actors.Clear(); Assert.That(AppearanceMeshCache.Count, Is.EqualTo(initialEntries));
        }
        CharacterAppearance Spawn()
        {
            var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Character03_Appearance.prefab"));
            actors.Add(actor); return actor.GetComponent<CharacterAppearance>();
        }

        [Test] public void NewMeshesHaveMatchingBindPosesMetricUVAndNormalizedWeights()
        {
            catalog.Validate(); Assert.That(catalog.bodyProfile.bodyId, Is.EqualTo("Prototype03"));
            Assert.That(catalog.body.triangles.Length / 3, Is.EqualTo(3284));
            Assert.That(catalog.body.subMeshCount, Is.EqualTo(10));
            var meshes = catalog.items.SelectMany(i => new[] { i.mesh, i.footwearMesh }).Where(m => m).Distinct().Concat(new[] { catalog.body });
            foreach (var mesh in meshes)
            {
                catalog.bodyProfile.CheckMesh(mesh);
                var p = mesh.vertices; var uv = mesh.uv; var t = mesh.triangles;
                Assert.That(t.Min(), Is.GreaterThanOrEqualTo(0), mesh.name);
                Assert.That(t.Max(), Is.LessThan(p.Length), mesh.name);
                for (int i = 0; i < t.Length; i += 3) for (int j = 0; j < 3; j++)
                {
                    int a = t[i + j], b = t[i + (j + 1) % 3];
                    Assert.That(Vector2.Distance(uv[a], uv[b]), Is.EqualTo(Vector3.Distance(p[a], p[b])).Within(.0001f), mesh.name);
                }
                foreach (var w in mesh.boneWeights)
                {
                    Assert.That(w.weight0 + w.weight1 + w.weight2 + w.weight3, Is.EqualTo(1).Within(.0001f), mesh.name);
                    Assert.That(w.weight3, Is.Zero, mesh.name);
                    foreach (int index in new[] { w.boneIndex0, w.boneIndex1, w.boneIndex2 }) Assert.That(index, Is.InRange(0, 21), mesh.name);
                }
            }
            foreach (var item in catalog.items)
                foreach (var material in item.materials.Concat(item.footwearMaterials).Concat(item.detailMaterials).Concat(item.footwearDetailMaterials))
                    Assert.That(AssetDatabase.GetAssetPath(material), Does.StartWith("Assets/Art/PixelMaterials/Materials/"));
        }

        [Test] public void V1MigrationPreservesStylesAndColorsAndRejectsWrongBodyAtomically()
        {
            var legacy = AssetDatabase.LoadAssetAtPath<AppearanceCatalog>("Assets/Game/Appearance03/AppearanceCatalog03.asset");
            var actor = Spawn(); var saved = legacy.presets[2].Copy(); saved.version = 1; saved.bodyId = ""; saved.skin = 2; saved.hair = 1;
            saved.upper.color = 1; saved.lower.footwearColor = 1;
            Assert.That(actor.TryLoadJson(JsonUtility.ToJson(saved), out string error), Is.True, error);
            var migrated = actor.Selection;
            Assert.That(migrated.version, Is.EqualTo(2)); Assert.That(migrated.bodyId, Is.EqualTo("Prototype03"));
            var comparison = migrated.Copy(); comparison.version = 1; comparison.bodyId = saved.bodyId;
            Assert.That(JsonUtility.ToJson(comparison), Is.EqualTo(JsonUtility.ToJson(saved)));
            Mesh mesh = actor.Target.sharedMesh; string json = actor.SaveJson();
            migrated.bodyId = "Prototype02";
            Assert.That(actor.TryLoadJson(JsonUtility.ToJson(migrated), out error), Is.False);
            Assert.That(actor.Target.sharedMesh, Is.SameAs(mesh)); Assert.That(actor.SaveJson(), Is.EqualTo(json));
            Assert.That(actor.TryLoadJson(json, out error), Is.True, error);
            Assert.That(legacy.defaults.version, Is.EqualTo(2)); Assert.That(legacy.bodyProfile, Is.Not.Null);
        }

        [Test] public void LoadingWithoutACatalogReturnsAnErrorInsteadOfThrowing()
        {
            var actor = Spawn(); actor.Catalog = null;
            Assert.That(actor.TryLoadJson("{}", out string error), Is.False);
            Assert.That(error, Does.Contain("catalog"));
        }

        [Test] public void MatchingBoneNamesCannotBypassTheNewBindPoseCheck()
        {
            var actor = Spawn();
            var mismatched = Object.Instantiate(catalog.body);
            try
            {
                var matrices = mismatched.bindposes;
                matrices[0] = Matrix4x4.Translate(Vector3.up * .1f) * matrices[0];
                mismatched.bindposes = matrices;
                actor.Target.sharedMesh = mismatched;
                Assert.Throws<InvalidOperationException>(() => actor.Apply(catalog.defaults));
                Assert.That(actor.Target.sharedMesh, Is.SameAs(mismatched));
            }
            finally { Object.DestroyImmediate(mismatched); }

        }

        [Test] public void All216OutfitsUseOneRendererAndStayInsideBudget()
        {
            var actor = Spawn(); int count = 0;
            foreach (var upper in catalog.items.Where(i => i.category == AppearanceCategory.UpperFitted))
            foreach (var lower in catalog.items.Where(i => i.category == AppearanceCategory.LowerBody))
            foreach (var head in catalog.items.Where(i => i.category == AppearanceCategory.Headwear))
            foreach (string armor in new[] { "", "torso_vest_light", "torso_vest", "torso_vest_heavy" })
            for (int pack = 0; pack < 2; pack++)
            {
                var pick = catalog.defaults.Copy(); pick.upper.id = upper.id; pick.lower.id = lower.id; pick.head.id = head.id;
                pick.additions = new[] { armor, pack == 0 ? "" : "torso_pack" }.Where(id => id.Length > 0).Select(id => new ItemSelection { id = id }).ToArray();
                actor.Apply(pick); count++;
                Assert.That(actor.GetComponentsInChildren<SkinnedMeshRenderer>().Length, Is.EqualTo(1));
                Assert.That(actor.Target.sharedMesh.triangles.Length / 3, Is.LessThanOrEqualTo(6000));
                Assert.That(actor.Target.sharedMaterials.Length, Is.LessThanOrEqualTo(9));
                Assert.That(AppearanceMeshCache.Count, Is.EqualTo(initialEntries + 1));
                foreach (var item in new[] { catalog.Find(upper.id), catalog.Find(lower.id) })
                    Assert.That(item.hiddenRegions & (item.coloredRegions | item.footwearRegions), Is.EqualTo(item.coloredRegions | item.footwearRegions));
            }
            Assert.That(count, Is.EqualTo(216));
        }

        [Test] public void IdenticalOutfitsShareCacheAndPreserveEveryGripFrame()
        {
            var a = Spawn(); var b = Spawn(); a.Apply(catalog.presets[2]); b.Apply(catalog.presets[2]);
            Assert.That(b.Target.sharedMesh, Is.SameAs(a.Target.sharedMesh));
            int count = a.RebuildCount; a.Apply(a.Selection); Assert.That(a.RebuildCount, Is.EqualTo(count));
            var source = catalog.bodyProfile.referenceBody; var output = a.Target.sharedMesh;
            Assert.That(output.blendShapeCount, Is.EqualTo(source.blendShapeCount));
            for (int shape = 0; shape < source.blendShapeCount; shape++)
            {
                Assert.That(output.GetBlendShapeName(shape), Is.EqualTo(source.GetBlendShapeName(shape)));
                Assert.That(output.GetBlendShapeFrameCount(shape), Is.EqualTo(source.GetBlendShapeFrameCount(shape)));
                for (int frame = 0; frame < source.GetBlendShapeFrameCount(shape); frame++)
                {
                    var expected = new Vector3[source.vertexCount]; var actual = new Vector3[output.vertexCount];
                    source.GetBlendShapeFrameVertices(shape, frame, expected, null, null);
                    output.GetBlendShapeFrameVertices(shape, frame, actual, null, null);
                    Assert.That(actual.Count(v => v.sqrMagnitude > 1e-12f), Is.EqualTo(expected.Count(v => v.sqrMagnitude > 1e-12f)));
                    Assert.That(actual.Sum(v => v.magnitude), Is.EqualTo(expected.Sum(v => v.magnitude)).Within(.001f));
                }
            }
        }

        sealed class Ground : IGroundProbe
        { public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact) { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; } }
        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void NewOutfitsFollowAllFourPosesWithoutRebuilding(int preset)
        {
            var actor = Spawn(); actor.Apply(catalog.presets[preset]);
            var animation = actor.GetComponent<ProceduralAnimator>(); animation.AutomaticEvaluation = false; animation.Initialize(new Ground());
            Mesh original = actor.Target.sharedMesh; int builds = actor.RebuildCount; var baked = new Mesh();
            try
            {
                for (int pose = 0; pose < 4; pose++)
                {
                    animation.ResetSimulation();
                    for (int frame = 0; frame < 90; frame++)
                    {
                        var velocity = Vector3.forward * (pose == 1 ? 1.2f : pose == 2 ? 2.8f : 0);
                        actor.transform.position += velocity / 60;
                        animation.Evaluate(new AnimationInput { Grounded = true, Weapon = 0, Velocity = velocity, Sprint = pose == 2 ? 1 : 0, Crouch = pose == 3 ? 1 : 0, AimPoint = actor.transform.position + new Vector3(0, 1.3f, 10) }, 1f / 60);
                    }
                    actor.Target.BakeMesh(baked);
                    foreach (var p in baked.vertices) Assert.That(float.IsNaN(p.sqrMagnitude) || float.IsInfinity(p.sqrMagnitude), Is.False);
                    Assert.That(baked.bounds.size.magnitude, Is.InRange(.8f, 4f));
                }
                Assert.That(actor.Target.sharedMesh, Is.SameAs(original)); Assert.That(actor.RebuildCount, Is.EqualTo(builds));
            }
            finally { Object.DestroyImmediate(baked); }
        }
    }

    public sealed class Prototype03WardrobePlayTests
    {
        [UnityTest] public IEnumerator PreviewSceneRunsWithLiveWardrobeAndMotion()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/AppearanceWardrobe.unity");
            yield return new EnterPlayMode();
            var wardrobe = Object.FindFirstObjectByType<Prototype03Wardrobe>(); Assert.That(wardrobe, Is.Not.Null);
            yield return null;
            for (int pose = 0; pose < 4; pose++)
            {
                wardrobe.SetPose(pose);
                wardrobe.Appearance.Apply(wardrobe.Appearance.Catalog.presets[pose % 3]);
                for (int frame = 0; frame < 12; frame++) yield return null;
                Assert.That(wardrobe.Animation.StateSource, Is.SameAs(wardrobe));
                Assert.That(wardrobe.Appearance.Target.sharedMesh.blendShapeCount, Is.EqualTo(2));
                Assert.That(wardrobe.Camera, Is.Not.Null);
            }
            string saved = wardrobe.Appearance.SaveJson();
            Assert.That(wardrobe.Appearance.TryLoadJson(saved, out string error), Is.True, error);
            LogAssert.NoUnexpectedReceived();
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }
}
