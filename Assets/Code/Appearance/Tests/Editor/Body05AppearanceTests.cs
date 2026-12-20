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
    public sealed class Body05AppearanceTests
    {
        const string Root = "Assets/Game/Appearance05/";
        AppearanceCatalog catalog;
        readonly List<GameObject> actors = new List<GameObject>();
        int cacheCount;
        [SetUp] public void Setup()
        {
            catalog = AssetDatabase.LoadAssetAtPath<AppearanceCatalog>(Root + "AppearanceCatalog05.asset");
            Assert.That(catalog, Is.Not.Null); cacheCount = AppearanceMeshCache.Count;
        }
        [TearDown] public void Cleanup()
        {
            foreach (var actor in actors) if (actor) Object.DestroyImmediate(actor);
            actors.Clear(); Assert.That(AppearanceMeshCache.Count, Is.EqualTo(cacheCount));
        }
        CharacterAppearance Spawn()
        {
            var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Character05_Appearance.prefab"));
            actors.Add(actor); return actor.GetComponent<CharacterAppearance>();
        }

        [Test] public void EveryGarmentAndFitVariantUsesBody05BindingMetricUvAndThreeWeights()
        {
            catalog.Validate(); Assert.That(catalog.bodyProfile.bodyId, Is.EqualTo("Body05"));
            Assert.That(catalog.bodyProfile.referenceBody.triangles.Length / 3, Is.EqualTo(3562));
            Assert.That(catalog.boneNames.Length, Is.EqualTo(22)); Assert.That(catalog.items.Length, Is.EqualTo(13));
            var meshes = catalog.items.SelectMany(i => new[] { i.mesh, i.footwearMesh }.Concat(i.fitVariants.Select(v => v.mesh)))
                .Where(m => m).Distinct().Concat(new[] { catalog.body });
            foreach (var mesh in meshes)
            {
                catalog.bodyProfile.CheckMesh(mesh);
                var p = mesh.vertices; var uv = mesh.uv; var triangles = mesh.triangles;
                foreach (var w in mesh.boneWeights)
                {
                    Assert.That(w.weight0 + w.weight1 + w.weight2, Is.EqualTo(1).Within(.00001f), mesh.name);
                    Assert.That(w.weight3, Is.Zero, mesh.name);
                    Assert.That(w.weight0 >= 0 && w.weight1 >= 0 && w.weight2 >= 0, Is.True);
                    foreach (int bone in new[] { w.boneIndex0, w.boneIndex1, w.boneIndex2 }) Assert.That(bone, Is.InRange(0, 21));
                }
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    Assert.That(Vector3.Cross(p[b] - p[a], p[c] - p[a]).magnitude, Is.GreaterThan(1e-10f), mesh.name);
                    for (int j = 0; j < 3; j++)
                    {
                        a = triangles[i + j]; b = triangles[i + (j + 1) % 3];
                        Assert.That(Vector2.Distance(uv[a], uv[b]), Is.EqualTo(Vector3.Distance(p[a], p[b])).Within(.00001f), mesh.name);
                    }
                }
            }
            foreach (var item in catalog.items)
                foreach (var material in item.materials.Concat(item.footwearMaterials).Concat(item.detailMaterials).Concat(item.footwearDetailMaterials))
                    Assert.That(AssetDatabase.GetAssetPath(material), Does.StartWith("Assets/Art/PixelMaterials/Materials/"));
        }

        [Test] public void SupportedOldStyleSavesMigrateAndInvalidSelectionsLeaveTheActorUntouched()
        {
            var old = AssetDatabase.LoadAssetAtPath<AppearanceCatalog>("Assets/Game/Appearance03/AppearanceCatalog03.asset");
            var actor = Spawn(); var saved = old.presets[2].Copy(); saved.skin = 2; saved.hair = 1;
            saved.upper.color = 2; saved.lower.footwearColor = 1;
            Assert.That(actor.TryLoadJson(JsonUtility.ToJson(saved), out string error), Is.True, error);
            var expected = saved.Copy(); expected.bodyId = "Body05";
            Assert.That(actor.SaveJson(), Is.EqualTo(JsonUtility.ToJson(expected)));
            var mesh = actor.Target.sharedMesh; string json = actor.SaveJson();
            foreach (Action<AppearanceSelection> corrupt in new Action<AppearanceSelection>[] {
                s => s.bodyId = "UnknownBody", s => s.upper.id = "unknown", s => s.lower.footwearColor = 99, s => s.upper.surface = "unknown",
                s => s.additions = new[] { new ItemSelection { id = "torso_vest" }, new ItemSelection { id = "torso_vest_heavy" } } })
            {
                var invalid = expected.Copy(); corrupt(invalid);
                Assert.That(actor.TryLoadJson(JsonUtility.ToJson(invalid), out error), Is.False);
                Assert.That(actor.Target.sharedMesh, Is.SameAs(mesh)); Assert.That(actor.SaveJson(), Is.EqualTo(json));
            }
            expected.version = 1; expected.bodyId = "";
            Assert.That(actor.TryLoadJson(JsonUtility.ToJson(expected), out error), Is.True, error);
            var incompatible = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/Characters/Prototype03/Prototype03_Mesh.asset");
            Assert.Throws<InvalidOperationException>(() => catalog.bodyProfile.CheckMesh(incompatible));
        }

        [Test] public void All216OutfitsHaveExactCoverageOneRendererAndStayInsideBudgetWithDifferentColors()
        {
            var actor = Spawn(); int count = 0;
            foreach (var upper in catalog.items.Where(i => i.category == AppearanceCategory.UpperFitted))
            foreach (var lower in catalog.items.Where(i => i.category == AppearanceCategory.LowerBody))
            foreach (var head in catalog.items.Where(i => i.category == AppearanceCategory.Headwear))
            foreach (string armor in new[] { "", "torso_vest_light", "torso_vest", "torso_vest_heavy" })
            for (int pack = 0; pack < 2; pack++)
            {
                var choice = catalog.defaults.Copy(); choice.upper.id = upper.id; choice.lower.id = lower.id; choice.head.id = head.id;
                choice.upper.color = 1; choice.lower.color = 1; choice.head.color = 2; choice.lower.footwearColor = 1;
                choice.additions = new[] { armor, pack == 1 ? "torso_pack" : "" }.Where(id => id.Length > 0)
                    .Select(id => new ItemSelection { id = id, color = id == "torso_pack" ? 1 : 0 }).ToArray();
                actor.Apply(choice); count++;
                var selected = new[] { choice.upper, choice.lower, choice.head }.Concat(choice.additions).Select(p => catalog.Find(p.id)).ToArray();
                int hidden = selected.Aggregate(0, (m, i) => m | i.hiddenRegions), expected = 0;
                for (int region = 0; region < catalog.body.subMeshCount; region++)
                    if ((hidden & 1 << region) == 0) expected += (int)catalog.body.GetIndexCount(region) / 3;
                foreach (var item in selected)
                {
                    var mesh = item.ResolveMesh(choice); if (mesh) expected += mesh.triangles.Length / 3;
                    if (item.footwearMesh) expected += item.footwearMesh.triangles.Length / 3;
                }
                Assert.That(actor.Target.sharedMesh.triangles.Length / 3, Is.EqualTo(expected));
                Assert.That(expected, Is.LessThanOrEqualTo(6000)); Assert.That(actor.Target.sharedMaterials.Length, Is.EqualTo(1));
                Assert.That(actor.GetComponentsInChildren<SkinnedMeshRenderer>().Length, Is.EqualTo(1));
            }
            Assert.That(count, Is.EqualTo(216));
        }

        [Test] public void BackpackSelectsTheDeclaredLayerFitAndCachingAndAllGripFramesSurvive()
        {
            var a = Spawn(); var b = Spawn(); var item = catalog.Find("torso_pack");
            Assert.That(item.fitVariants.Length, Is.EqualTo(3));
            foreach (var variant in item.fitVariants)
            {
                var choice = catalog.presets[2].Copy(); choice.additions[0].id = variant.withItem;
                Assert.That(item.ResolveMesh(choice), Is.SameAs(variant.mesh));
                a.Apply(choice); b.Apply(choice); Assert.That(a.Target.sharedMesh, Is.SameAs(b.Target.sharedMesh));
                int builds = a.RebuildCount; a.Apply(choice); Assert.That(a.RebuildCount, Is.EqualTo(builds));
                var output = a.Target.sharedMesh; Assert.That(output.blendShapeCount, Is.EqualTo(2));
                for (int shape = 0; shape < 2; shape++) for (int frame = 0; frame < 4; frame++)
                {
                    Assert.That(output.GetBlendShapeFrameCount(shape), Is.EqualTo(4));
                    var sourceDelta = new Vector3[catalog.body.vertexCount]; var actualDelta = new Vector3[output.vertexCount];
                    catalog.body.GetBlendShapeFrameVertices(shape, frame, sourceDelta, null, null);
                    output.GetBlendShapeFrameVertices(shape, frame, actualDelta, null, null);
                    Assert.That(actualDelta.Sum(v => v.magnitude), Is.EqualTo(sourceDelta.Sum(v => v.magnitude)).Within(.001f));
                    Assert.That(actualDelta.Count(v => v.sqrMagnitude > 1e-12f), Is.EqualTo(sourceDelta.Count(v => v.sqrMagnitude > 1e-12f)));
                }
            }
            var visible = a.Target.sharedMesh; a.enabled = false;
            Assert.That(a.Target.sharedMesh, Is.Not.SameAs(visible)); Assert.That(a.Target.sharedMesh, Is.Not.Null);
            a.enabled = true; a.Apply(a.Selection); Assert.That(a.Target.sharedMesh, Is.SameAs(b.Target.sharedMesh));
        }

        [Test] public void FeetAndFootwearRetainCompactWidthToeVolumeAndGroundContact()
        {
            var foot=catalog.bodyProfile.referenceBody.vertices.Where(p=>p.x>0&&p.y<.13f).ToArray();
            float width=foot.Max(p=>p.x)-foot.Min(p=>p.x),length=foot.Max(p=>p.z)-foot.Min(p=>p.z);
            Assert.That(width,Is.InRange(.09f,.10f));Assert.That(length,Is.InRange(.245f,.26f));
            Assert.That(foot.Min(p=>p.y),Is.EqualTo(0).Within(.00001f));
            foreach(var id in new[]{"lower_jeans","lower_cargo"})
            {
                var p=catalog.Find(id).footwearMesh.vertices.Where(v=>v.x>0).ToArray();
                Assert.That(p.Max(v=>v.x)-p.Min(v=>v.x),Is.LessThan(width+.014f),"Sole must not flare beyond the foot envelope.");
                Assert.That(p.Max(v=>v.z)-p.Min(v=>v.z),Is.LessThan(length+.014f));
                var toe=p.Where(v=>v.z>foot.Max(q=>q.z)-.025f).ToArray();
                Assert.That(toe.Max(v=>v.y),Is.GreaterThan(.048f),"Toe box needs volume above the outsole.");
                Assert.That(p.Min(v=>v.y),Is.InRange(0,.004f));
            }
        }

        sealed class Ground : IGroundProbe
        { public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact) { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; } }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void FittedOutfitsAnimateAndRaiseArmsWithoutMeshRebuild(int armor)
        {
            var actor = Spawn(); var choice = catalog.presets[2].Copy();
            choice.additions[0].id = new[] { "torso_vest_light", "torso_vest", "torso_vest_heavy" }[armor]; actor.Apply(choice);
            var animation = actor.GetComponent<ProceduralAnimator>(); animation.AutomaticEvaluation = false; animation.Initialize(new Ground());
            var original = actor.Target.sharedMesh; int builds = actor.RebuildCount; var baked = new Mesh();
            try
            {
                for (int pose = 0; pose < 4; pose++)
                {
                    animation.ResetSimulation();
                    for (int frame = 0; frame < 90; frame++)
                        animation.Evaluate(new AnimationInput { Grounded = true, Weapon = 0, Crouch = pose == 3 ? 1 : 0,
                            Velocity = Vector3.forward * (pose == 1 ? 1.2f : pose == 2 ? 2.8f : 0), Sprint = pose == 2 ? 1 : 0,
                            AimPoint = new Vector3(0, 1.3f, 10) }, 1f / 60);
                    actor.Target.BakeMesh(baked); Check(baked);
                }
                foreach (var bone in actor.Target.bones) bone.localRotation = Quaternion.identity;
                foreach (var bone in actor.Target.bones)
                    if (bone.name == "UpperArm_L" || bone.name == "UpperArm_R") bone.localRotation = Quaternion.Euler(0, 0, bone.name.EndsWith("L") ? 35 : -35);
                actor.Target.BakeMesh(baked); Check(baked);
                Assert.That(actor.Target.sharedMesh, Is.SameAs(original)); Assert.That(actor.RebuildCount, Is.EqualTo(builds));
            }
            finally { Object.DestroyImmediate(baked); }
            void Check(Mesh mesh)
            {
                Assert.That(mesh.vertices.All(v => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z)), Is.True);
                Assert.That(mesh.bounds.size.magnitude, Is.InRange(.8f, 4f));
            }
        }
    }

    public sealed class Body05WardrobePlayTests
    {
        [UnityTest] public IEnumerator CurrentWardrobeSceneRunsBody05AndRestoresSelectionsAcrossEnableDisable()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/AppearanceWardrobe.unity");
            yield return new EnterPlayMode();
            var wardrobe = Object.FindFirstObjectByType<Prototype03Wardrobe>();
            Assert.That(wardrobe, Is.Not.Null); Assert.That(wardrobe.Appearance.Catalog.bodyProfile.bodyId, Is.EqualTo("Body05"));
            for (int frame = 0; frame < 10; frame++) yield return null;
            foreach (var preset in wardrobe.Appearance.Catalog.presets)
            {
                wardrobe.Appearance.Apply(preset); wardrobe.SetPose(3);
                for (int frame = 0; frame < 10; frame++) yield return null;
                Assert.That(wardrobe.Animation.CurrentPose, Is.Not.Null);
            }
            string saved = wardrobe.Appearance.SaveJson(); var composed = wardrobe.Appearance.Target.sharedMesh;
            wardrobe.Appearance.enabled = false; yield return null;
            Assert.That(wardrobe.Appearance.Target.sharedMesh, Is.Not.Null);
            Assert.That(wardrobe.Appearance.Target.sharedMesh, Is.Not.SameAs(composed));
            wardrobe.Appearance.enabled = true; yield return null;
            Assert.That(wardrobe.Appearance.SaveJson(), Is.EqualTo(saved));
            Assert.That(wardrobe.Appearance.Target.sharedMesh.triangles.Length / 3, Is.LessThanOrEqualTo(6000));
            LogAssert.NoUnexpectedReceived();
            yield return new ExitPlayMode();
            Assert.That(AppearanceMeshCache.Count, Is.Zero);
        }
    }

}
