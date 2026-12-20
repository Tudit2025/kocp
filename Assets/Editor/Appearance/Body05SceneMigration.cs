using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Kocp.SceneReview.Editor;
using Kocp.Weapons.Editor;
using Kocp.WeaponGameplay;

namespace Kocp.Appearance.Editor
{
    public static class Body05SceneMigration
    {
        public static void BuildBatch()
        {
            try
            {
                int count=0;
                foreach(string path in AssetDatabase.FindAssets("t:Prefab",new[]{ParkPrototype03Builder.Output+"/Characters"}).Select(AssetDatabase.GUIDToAssetPath).Concat(new[]{AppearanceBuilder.PlayerPath}))
                {
                    var root=PrefabUtility.LoadPrefabContents(path);
                    try{foreach(var a in root.GetComponentsInChildren<CharacterAppearance>(true)){Upgrade(a);count++;}PrefabUtility.SaveAsPrefabAsset(root,path);}
                    finally{PrefabUtility.UnloadPrefabContents(root);}
                }
                foreach(string path in new[]{AppearanceBuilder.ScenePath,ParkPrototype03Builder.ScenePath})
                {
                    var scene=EditorSceneManager.OpenScene(path);
                    foreach(var root in scene.GetRootGameObjects())foreach(var a in root.GetComponentsInChildren<CharacterAppearance>(true)){Upgrade(a);count++;}
                    if(path==ParkPrototype03Builder.ScenePath)
                    {
                        var review=UnityEngine.Object.FindFirstObjectByType<Kocp.SceneReview.ParkVisualReview>();
                        var appearance=review.ScenePlayer.GetComponent<CharacterAppearance>();
                        review.PlayerOutfit=appearance.Catalog.MigrateSelection(review.PlayerOutfit);
                        EditorUtility.SetDirty(review);
                        ParkPrototype03Builder.RefreshAppearancePreviews();
                    }
                    EditorSceneManager.SaveScene(scene);
                }
                AssetDatabase.SaveAssets();Debug.Log("BODY05_SCENES_OK actors="+count);EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static void Upgrade(CharacterAppearance appearance)
        {
            CurrentCharacterBody.Apply(appearance.gameObject,appearance.Selection,true);
            var weapons=appearance.GetComponent<GameWeaponController>();if(weapons)CharacterRagdollSetup.Configure(weapons);
            appearance.Catalog.Validate();
            if(appearance.Target.sharedMesh.bindposes.Length!=22||appearance.Target.sharedMaterials.Length!=1)throw new InvalidOperationException("Invalid migrated outfit");
        }
    }
}
