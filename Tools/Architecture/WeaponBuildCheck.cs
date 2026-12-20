// Copied into the disposable validation project's Editor folder by verify-builds.ps1.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Kocp.WeaponAssets;
using Kocp.WeaponGameplay;
using Kocp.Combat;
using Kocp.Combat.CharacterMotion;
using Kocp.Weapons.Editor;
using UnityEditor;
using UnityEngine;

namespace Kocp.Architecture.Editor
{
    public static class WeaponBuildCheck
    {
        public static void Run()
        {
            try
            {
                var palette = JsonUtility.FromJson<Kocp.PixelMaterials.Editor.PixelMaterialLibraryBuilder.BuildReport>(
                    File.ReadAllText("Assets/Art/PixelMaterials/BuildReport.json"));
                var pixelMaterials = Kocp.MapProps.Editor.MapSurfaceLibrary.LoadPixelPalette();
                var mapMaterials = Kocp.MapProps.Editor.MapSurfaceLibrary.Load();
                if (pixelMaterials.Count != palette.materialCount || !pixelMaterials.Keys.ToHashSet().SetEquals(palette.materialIds) ||
                    !mapMaterials.Keys.ToHashSet().SetEquals(palette.materialIds))
                    throw new InvalidOperationException("Character surface variants leaked into the canonical map palette.");
                Debug.Log("MAP_PALETTE_BOUNDARIES_OK materials=" + pixelMaterials.Count);
                const string root = "Assets/Art/Weapons";
                var profiles = Directory.GetFiles(root + "/Profiles", "*.asset").Select(path => path.Replace('\\', '/'))
                    .ToDictionary(path => path, path => AssetDatabase.LoadAssetAtPath<WeaponAssetProfile>(path));
                if (profiles.Count == 0 || profiles.Values.Any(profile => !profile))
                    throw new InvalidOperationException("Expected valid authored weapon profiles.");

                // Deliberate tuning catches generators that silently reapply defaults.
                foreach (var profile in profiles.Values)
                {
                    profile.poses.Single(pose => pose.name == "Aim").transitionSeconds += .017f;
                    profile.reloadStages[0].seconds += .019f;
                    profile.recoil.recoverySpeed += .13f;
                    EditorUtility.SetDirty(profile);
                }
                var definitions = AssetDatabase.LoadAssetAtPath<WeaponGameCatalog>(WeaponGameBuilder.CatalogPath).weapons;
                if (definitions.Length == 0 || definitions.Any(definition => !definition || !definition.animationProfile ||
                    !profiles.ContainsKey(AssetDatabase.GetAssetPath(definition.animationProfile))))
                    throw new InvalidOperationException("Every catalog weapon must use an authored animation profile.");
                foreach (var definition in definitions)
                {
                    definition.damage += .123f;
                    EditorUtility.SetDirty(definition);
                }
                var damageTuning = definitions.ToDictionary(AssetDatabase.GetAssetPath, definition => definition.damage);
                const string prefabPath = root + "/Prefabs/W_bcar.prefab";
                var prefab = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    prefab.GetComponent<WeaponAssetBinding>().SupportGrip.localPosition += Vector3.up * .0007f;
                    PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(prefab); }
                AssetDatabase.SaveAssets();

                var profileData = profiles.ToDictionary(pair => pair.Key, pair => EditorJsonUtility.ToJson(pair.Value));
                var prefabData = HashFiles(root + "/Prefabs", "*.prefab");
                WeaponGameBuilder.Build();
                RequireProfilesUnchanged(profileData, "Gameplay builder");
                foreach (var pair in damageTuning)
                    if (AssetDatabase.LoadAssetAtPath<WeaponDefinition>(pair.Key).damage != pair.Value)
                        throw new InvalidOperationException("Gameplay builder overwrote authored damage: " + pair.Key);
                var player = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponGameBuilder.PlayerPath);
                var health = player.GetComponent<DamageableTarget>();
                if (!health || health.HealthConfiguration.MaximumHealth != 100 || health.HealthConfiguration.MaximumArmor != 90 ||
                    health.HealthConfiguration.ArmorGrade != 3 || player.GetComponents<HealthMovementAdapter>().Length != 1)
                    throw new InvalidOperationException("Gameplay builder did not preserve the single new health configuration and movement adapter.");
                Debug.Log("HEALTH_BUILD_OK authoredDamagePreserved=true playerHealth=100 armor=90 grade=3 movementAdapters=1");
                var afterGameplay = HashFiles(root + "/Prefabs", "*.prefab");
                if (prefabData.Count != afterGameplay.Count || prefabData.Any(pair =>
                    !afterGameplay.TryGetValue(pair.Key, out var hash) || hash != pair.Value))
                    throw new InvalidOperationException("Gameplay builder changed authored weapon geometry.");
                Debug.Log("WEAPON_GAME_OWNERSHIP_OK profiles=" + profiles.Count + " prefabs=" + prefabData.Count);

                WeaponLibraryBuilder.Build();
                RequireProfilesUnchanged(profileData, "Library builder");
                Debug.Log("WEAPON_BUILD_BOUNDARIES_OK profiles=" + profiles.Count + " gameplayGeometryPreserved=true libraryTuningPreserved=true");
                EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.Exit(1);
            }
        }

        static void RequireProfilesUnchanged(Dictionary<string, string> expected, string generator)
        {
            foreach (var pair in expected)
                if (EditorJsonUtility.ToJson(AssetDatabase.LoadAssetAtPath<WeaponAssetProfile>(pair.Key)) != pair.Value)
                    throw new InvalidOperationException(generator + " changed authored tuning: " + pair.Key);
        }

        static Dictionary<string, string> HashFiles(string root, string pattern)
        {
            using (var hash = SHA256.Create())
                return Directory.GetFiles(root, pattern).ToDictionary(path => path,
                    path => Convert.ToBase64String(hash.ComputeHash(File.ReadAllBytes(path))));
        }
    }
}
