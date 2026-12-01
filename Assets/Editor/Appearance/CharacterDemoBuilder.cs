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
        [MenuItem("Tools/KOCP/Character Demo/Build Unified Demo")]
        public static void BuildFromMenu()=>AppearanceBuilder.Build();
        public static void Build()
        {
            CharacterRenderingBuilder.Configure();
            AppearanceBuilder.BuildAssets();
            WeaponInteractionDemoBuilder.BuildLayout();
            Kocp.SceneManagement.Editor.DemoSceneCatalog.ConfigureBuildSettings();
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
    }
}
