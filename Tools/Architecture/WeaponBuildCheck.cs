// Copied into the disposable validation project's Editor folder by verify-builds.ps1.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Kocp.WeaponAssets;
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
                const string root = "Assets/Art/Weapons";
                var profiles = Directory.GetFiles(root + "/Profiles", "*.asset")
                    .ToDictionary(path => path, path => AssetDatabase.LoadAssetAtPath<WeaponAssetProfile>(path));
                if (profiles.Count != 12 || profiles.Values.Any(profile => !profile))
                    throw new InvalidOperationException("Expected the 12 authored weapon profiles.");

                // Deliberate tuning catches generators that silently reapply defaults.
                foreach (var profile in profiles.Values)
                {
                    profile.poses.Single(pose => pose.name == "Aim").transitionSeconds += .017f;
                    profile.reloadStages[0].seconds += .019f;
                    profile.recoil.recoverySpeed += .13f;
                    EditorUtility.SetDirty(profile);
                }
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
                var afterGameplay = HashFiles(root + "/Prefabs", "*.prefab");
                if (prefabData.Count != afterGameplay.Count || prefabData.Any(pair =>
                    !afterGameplay.TryGetValue(pair.Key, out var hash) || hash != pair.Value))
                    throw new InvalidOperationException("Gameplay builder changed authored weapon geometry.");
                Debug.Log("WEAPON_GAME_OWNERSHIP_OK profiles=12 prefabs=" + prefabData.Count);

                WeaponLibraryBuilder.Build();
                RequireProfilesUnchanged(profileData, "Library builder");
                Debug.Log("WEAPON_BUILD_BOUNDARIES_OK profiles=12 gameplayGeometryPreserved=true libraryTuningPreserved=true");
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
