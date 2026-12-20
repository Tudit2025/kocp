using System;
using Kocp.WeaponAssets;
using UnityEditor;
using UnityEngine;

namespace Kocp.Weapons.Editor
{
    public static class WeaponGripCalibration
    {
        [MenuItem("Tools/KOCP/Weapons/Calibrate Magazine Wrists")]
        public static void Calibrate()
        {
            int count=0;
            foreach(string guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Art/Weapons"}))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);
                var source=AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<WeaponAssetBinding>();
                if(!source||!source.Magazine||!source.MagazineGrip)continue;
                var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    WeaponLibraryBuilder.ConfigureMagazineGrip(root.GetComponent<WeaponAssetBinding>());
                    PrefabUtility.SaveAsPrefabAsset(root,path);count++;
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            AssetDatabase.SaveAssets();Debug.Log("MAGAZINE_WRISTS_CALIBRATED: "+count);
        }
        public static void CalibrateBatch()
        {
            try{Calibrate();EditorApplication.Exit(0);}
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
