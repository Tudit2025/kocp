using Kocp.Combat.ProceduralAnimation;
using Kocp.CharacterMotion;
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;
using Kocp.WeaponGameplay.Samples;

namespace Kocp.Weapons.Editor
{
    public static class CharacterRagdollSetup
    {
        public static void Configure(GameWeaponController weapons)
        {
            var actor = weapons.gameObject;
            var ragdoll = actor.GetComponent<HumanoidRagdoll>(); if (!ragdoll) ragdoll = actor.AddComponent<HumanoidRagdoll>();
            ragdoll.Animation = weapons.Animation;
            ragdoll.SuspendBehaviours = actor.GetComponents<Behaviour>().Where(b => b is CharacterMotor).ToArray();
            var adapter = actor.GetComponent<RagdollDamageAdapter>(); if (!adapter) adapter = actor.AddComponent<RagdollDamageAdapter>();
            adapter.Target = weapons.Combatant; adapter.Ragdoll = ragdoll;
            EditorUtility.SetDirty(ragdoll); EditorUtility.SetDirty(adapter);
            PrefabUtility.RecordPrefabInstancePropertyModifications(ragdoll); PrefabUtility.RecordPrefabInstancePropertyModifications(adapter);
        }
        public static void ConfigureControls(WeaponInteractionDemo demo)
        {
            var controls = demo.GetComponent<RagdollDemoControls>(); if (!controls) controls = demo.gameObject.AddComponent<RagdollDemoControls>();
            controls.Demo = demo; EditorUtility.SetDirty(controls);
        }
        // Small migration: preserves authored scene contents and all existing outfit/weapon assets.
        public static void UpgradeBatch()
        {
            try
            {
                foreach (string path in new[] { WeaponGameBuilder.PlayerPath, Kocp.Appearance.Editor.AppearanceBuilder.PlayerPath })
                {
                    var actor = PrefabUtility.LoadPrefabContents(path);
                    try { Configure(actor.GetComponent<GameWeaponController>()); PrefabUtility.SaveAsPrefabAsset(actor,path); }
                    finally { PrefabUtility.UnloadPrefabContents(actor); }
                }
                foreach (string path in new[] { "Assets/Scenes/CharacterDemo.unity" })
                {
                    if (!System.IO.File.Exists(path)) continue;
                    var scene = EditorSceneManager.OpenScene(path);
                    foreach (var weapons in UnityEngine.Object.FindObjectsByType<GameWeaponController>(FindObjectsSortMode.None)) Configure(weapons);
                    foreach (var demo in UnityEngine.Object.FindObjectsByType<WeaponInteractionDemo>(FindObjectsSortMode.None)) ConfigureControls(demo);
                    EditorSceneManager.SaveScene(scene);
                }
                AssetDatabase.SaveAssets(); Debug.Log("RAGDOLL_UPGRADE_OK"); EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
