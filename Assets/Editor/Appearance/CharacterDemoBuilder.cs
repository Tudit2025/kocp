using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Kocp.Appearance.Samples;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay.Samples;
using Kocp.Weapons.Editor;

namespace Kocp.Appearance.Editor
{
    public static class CharacterDemoBuilder
    {
        public const string ScenePath="Assets/Scenes/CharacterDemo.unity";
        public static readonly string[] LegacyScenes={"Assets/Scenes/AppearanceWardrobe.unity","Assets/Scenes/WeaponsGameplay.unity","Assets/Scenes/WeaponInteractionDemo.unity"};
        [MenuItem("Tools/KOCP/Character Demo/Build Unified Demo")]
        public static void BuildFromMenu()=>AppearanceBuilder.Build();
        public static void Build()
        {
            CharacterRenderingBuilder.Configure();
            AppearanceBuilder.BuildAssets();
            WeaponInteractionDemoBuilder.BuildLayout();
            UpgradeLegacyScenes();
            var scenes=EditorBuildSettings.scenes.Where(s=>s.path!=ScenePath).ToList();
            foreach(var scene in scenes)if(LegacyScenes.Contains(scene.path))scene.enabled=false;
            scenes.Insert(0,new EditorBuildSettingsScene(ScenePath,true));EditorBuildSettings.scenes=scenes.ToArray();
            EditorSceneManager.OpenScene(ScenePath);AssetDatabase.SaveAssets();AssetDatabase.Refresh();
        }
        [MenuItem("Tools/KOCP/Character Demo/Open Unified Demo")]
        public static void Open(){if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath);}
        public static void ConfigureScene(WeaponInteractionDemo demo)
        {
            CharacterRagdollSetup.ConfigureControls(demo);
            var catalog=AssetDatabase.LoadAssetAtPath<AppearanceCatalog>(AppearanceBuilder.CatalogPath);
            var actors=UnityEngine.Object.FindObjectsByType<ProceduralAnimator>(FindObjectsSortMode.InstanceID);
            int index=0;
            foreach(var animation in actors)
            {
                var appearance=animation.GetComponent<CharacterAppearance>();
                if(!appearance)throw new InvalidOperationException("Every demo actor must come from the dressed player prefab.");
                var selected=catalog.presets[index%catalog.presets.Length].Copy();
                if(index==2)selected.additions=new[]{new ItemSelection{id="torso_vest_light"}};
                if(index==5)selected.additions=new[]{new ItemSelection{id="torso_vest_heavy"},new ItemSelection{id="torso_pack"}};
                appearance.SetInitialSelection(selected);appearance.Apply(selected);
                var mesh=UnityEngine.Object.Instantiate(appearance.Target.sharedMesh);mesh.name="DemoOutfit_"+index;mesh.hideFlags=HideFlags.None;
                var materials=appearance.Target.sharedMaterials;appearance.Restore();
                appearance.Target.sharedMesh=AppearanceBuilder.SaveMesh(mesh);appearance.Target.sharedMaterials=materials;
                EditorUtility.SetDirty(appearance);PrefabUtility.RecordPrefabInstancePropertyModifications(appearance);
                PrefabUtility.RecordPrefabInstancePropertyModifications(appearance.Target);index++;
            }
            var wardrobe=demo.Player.gameObject.AddComponent<AppearanceWardrobe>();wardrobe.enabled=false;wardrobe.Embedded=true;
            wardrobe.Appearance=demo.Player.GetComponent<CharacterAppearance>();wardrobe.Animation=demo.Player.Weapons.Animation;
            wardrobe.Weapons=demo.Player.Weapons;wardrobe.Input=demo.Player;wardrobe.Motor=demo.Player.Motor;wardrobe.Camera=demo.Camera;
            var controls=demo.gameObject.AddComponent<CharacterDemoControls>();controls.Demo=demo;controls.Wardrobe=wardrobe;
            controls.Characters=actors.Select(a=>a.GetComponent<CharacterOutline>()).ToArray();
        }
        static void UpgradeLegacyScenes()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(AppearanceBuilder.PlayerPath);
            var dressed=prefab.GetComponent<CharacterAppearance>();
            var paths=LegacyScenes.Concat(new[]{"Assets/Game/ProceduralAnimation/Preview/TacticalAnimation_Demo.unity","Assets/Game/Vegetation/Preview/DynamicGrassDemo.unity"});
            foreach(string path in paths)
            {
                if(!File.Exists(path))continue;
                var scene=EditorSceneManager.OpenScene(path);
                foreach(var animation in UnityEngine.Object.FindObjectsByType<ProceduralAnimator>(FindObjectsSortMode.None))
                {
                    if(animation.GetComponent<CharacterAppearance>())continue;
                    var appearance=animation.gameObject.AddComponent<CharacterAppearance>();appearance.Catalog=dressed.Catalog;
                    appearance.Target=animation.GetComponentInChildren<SkinnedMeshRenderer>();appearance.SetInitialSelection(dressed.Catalog.defaults);
                    appearance.Target.sharedMesh=dressed.Target.sharedMesh;appearance.Target.sharedMaterials=dressed.Target.sharedMaterials;
                    var outline=animation.gameObject.AddComponent<CharacterOutline>();outline.Target=appearance.Target;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(appearance.Target);
                }
                if(LegacyScenes.Contains(path)&&!UnityEngine.Object.FindFirstObjectByType<LegacyDemoRedirect>())
                    new GameObject("Open Unified Character Demo").AddComponent<LegacyDemoRedirect>();
                EditorSceneManager.SaveScene(scene);
            }
        }
    }
}
