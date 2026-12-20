using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.Appearance.Tests
{
    public sealed class ClothingMaterialTests
    {
        const string Root = "Assets/Art/PixelMaterials/Materials/Character/M_";
        AppearanceCatalog Catalog => AssetDatabase.LoadAssetAtPath<AppearanceCatalog>("Assets/Game/Appearance03/AppearanceCatalog03.asset");
        Material Shared(string id) => AssetDatabase.LoadAssetAtPath<Material>(Root + id + ".mat");

        [Test] public void PaletteChangesKeepTrimHardwareAndSolesIndependent()
        {
            var catalog = Catalog; catalog.Validate();
            foreach (var item in catalog.items.Where(i => i.mesh))
            {
                Assert.That(item.mesh.subMeshCount, Is.EqualTo(3), item.id);
                for (int color = 0; color < item.materials.Length; color++)
                {
                    Assert.That(item.ResolveMaterial(0, color), Is.SameAs(item.materials[color]));
                    Assert.That(item.ResolveMaterial(1, color), Is.SameAs(Shared("Webbing_Black")));
                    Assert.That(item.ResolveMaterial(2, color), Is.SameAs(Shared("Rubber_HardBlack")));
                }
                if (!item.footwearMesh) continue;
                Assert.That(item.footwearMesh.GetIndexCount(1), Is.GreaterThan(0));
                Assert.That(item.ResolveMaterial(1, 1, true), Is.SameAs(Shared("Rubber_HardBlack")));
            }
            var pick = catalog.presets[2].Copy(); pick.lower.footwearColor = 1;
            var entry = AppearanceMeshCache.Acquire(catalog, pick);
            try
            {
                Assert.That(entry.Materials.Count(m => m == Shared("Webbing_Black")), Is.EqualTo(1));
                Assert.That(entry.Materials.Count(m => m == Shared("Rubber_HardBlack")), Is.EqualTo(1));
                Assert.That(entry.Materials.Contains(Shared("Leather_Brown")), Is.True);
            }
            finally { AppearanceMeshCache.Release(entry); }
        }

        [Test] public void MissingDetailMaterialRejectsAcquisitionWithoutLeakingCache()
        {
            var clone = Object.Instantiate(Catalog);
            int count = AppearanceMeshCache.Count;
            try
            {
                clone.Find(clone.defaults.upper.id).detailMaterials[0] = null;
                Assert.Throws<InvalidOperationException>(() => clone.Validate());
                Assert.Throws<InvalidOperationException>(() => AppearanceMeshCache.Acquire(clone, clone.defaults));
                Assert.That(AppearanceMeshCache.Count, Is.EqualTo(count));
            }
            finally { Object.DestroyImmediate(clone); }
        }

        [Test] public void IndependentAddonColorsStayWithinNineSharedGroups()
        {
            var catalog = Catalog;
            foreach (bool helmet in new[] { false, true })
            {
                var pick = catalog.defaults.Copy();
                pick.head.id = helmet ? "head_helmet" : "head_none";
                pick.head.color = 0;
                pick.lower.footwearColor = 1;
                pick.additions = new[] { new ItemSelection { id = "torso_vest_heavy", color = 1 }, new ItemSelection { id = "torso_pack", color = 2 } };
                var entry = AppearanceMeshCache.Acquire(catalog, pick);
                try
                {
                    Assert.That(entry.Materials.Length, Is.EqualTo(9));
                    Assert.That(entry.Mesh.triangles.Length / 3, Is.LessThanOrEqualTo(6000));
                    Assert.That(entry.Materials.Distinct().Count(), Is.EqualTo(entry.Materials.Length));
                }
                finally { AppearanceMeshCache.Release(entry); }
            }
        }

        [Test] public void ClothingSurfacesKeepMetricTexturesAndDistinctResponses()
        {
            foreach (var material in Catalog.items.SelectMany(i => i.materials.Concat(i.footwearMaterials).Concat(i.detailMaterials).Concat(i.footwearDetailMaterials)).Distinct())
            {
                Assert.That(material.shader.name, Is.EqualTo("KOCP/Character Pixel Surface"));
                Assert.That(material.GetTextureScale("_BaseMap").x, Is.InRange(2,4));
                Assert.That(material.GetTexture("_BaseMap").width, Is.EqualTo(32));
                Assert.That(material.GetTexture("_BumpMap").width, Is.EqualTo(32));
            }
            var profiles=AssetDatabase.LoadAssetAtPath<AppearanceSurfaceLibrary>("Assets/Art/PixelMaterials/CharacterSurfaces/CharacterSurfaceLibrary.asset").profiles;
            Assert.That(profiles.First(p=>p.id=="Leather").roughness,Is.LessThan(profiles.First(p=>p.id=="Tactical").roughness));
            Assert.That(profiles.First(p=>p.id=="Tactical").roughness,Is.LessThan(profiles.First(p=>p.id=="Canvas").roughness));
        }

        [Test] public void SavedParkPreviewsMatchLiveOutfitMaterialOrder()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/ParkPrototype03.unity");
            try
            {
                var previews = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(true))
                    .Where(r => r.name == "Dressed body" && r.enabled && r.gameObject.activeInHierarchy && r.GetComponentInParent<CharacterAppearance>()).ToArray();
                Assert.That(previews.Length, Is.EqualTo(4));
                foreach (var preview in previews)
                {
                    var appearance = preview.GetComponentInParent<CharacterAppearance>();
                    Assert.That(appearance, Is.Not.Null);
                    var entry = AppearanceMeshCache.Acquire(appearance.Catalog, appearance.Selection);
                    try
                    {
                        var mesh = preview.GetComponent<MeshFilter>().sharedMesh;
                        Assert.That(preview.sharedMaterials, Is.EqualTo(entry.Materials));
                        Assert.That(mesh.subMeshCount, Is.EqualTo(entry.Materials.Length));
                        for (int i = 0; i < mesh.subMeshCount; i++) Assert.That(mesh.GetIndexCount(i), Is.EqualTo(entry.Mesh.GetIndexCount(i)));
                    }
                    finally { AppearanceMeshCache.Release(entry); }
                }
            }
            finally { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); }
        }
    }
}
