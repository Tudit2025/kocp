using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
namespace Kocp.Appearance.Editor
{
    // Equips the current body with gameplay components. Clothing geometry is authored by Body05AppearanceBuilder.
    public static class AppearanceBuilder
    {
        public const string Art = Body05AppearanceBuilder.Art;
        public const string Game = Prototype03AppearanceBuilder.Game;
        public const string CatalogPath = Body05AppearanceBuilder.CatalogPath;
        public const string PlayerPath = Game + "/Player_Appearance.prefab";
        public const string ScenePath = "Assets/Scenes/CharacterDemo.unity";
        const string Source = "Assets/Game/Weapons/Player_Weapons.prefab";
        public static void BuildBatch()
        {
            try { Build(); Debug.Log("APPEARANCE_BUILD_OK"); EditorApplication.Exit(0); }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        }
        [MenuItem("Tools/KOCP/Appearance/Build Gameplay Character")]
        public static void Build() => CharacterDemoBuilder.Build();
        public static void BuildAssets()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<AppearanceCatalog>(CatalogPath);
            if (!catalog) throw new InvalidOperationException("Build Body05 wardrobe assets first.");
            catalog.Validate(); Directory.CreateDirectory(Art + "/Meshes");
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            if (!source) throw new InvalidOperationException("Build the current weapon player first.");
            CreatePlayer(source, catalog); AssetDatabase.SaveAssets();
        }
        static void CreatePlayer(GameObject source,AppearanceCatalog catalog)
        {
            var actor=(GameObject)PrefabUtility.InstantiatePrefab(source);
            try
            {
                actor.name="Player_Appearance";
                var appearance=actor.AddComponent<CharacterAppearance>();appearance.Catalog=catalog;appearance.Target=actor.GetComponentInChildren<SkinnedMeshRenderer>();
                CurrentCharacterBody.Apply(actor,catalog.defaults,true);
                var outline=actor.AddComponent<CharacterOutline>();outline.Target=appearance.Target;
                appearance.SetInitialSelection(catalog.defaults);appearance.Apply(catalog.defaults);
                var baked=Object.Instantiate(appearance.Target.sharedMesh);baked.name="DefaultOutfit";baked.hideFlags=HideFlags.None;
                var materials=appearance.Target.sharedMaterials;appearance.Restore();
                appearance.Target.sharedMesh=SaveMesh(baked);appearance.Target.sharedMaterials=materials;
                appearance.Target.localBounds=catalog.bounds;
                PrefabUtility.SaveAsPrefabAsset(actor,PlayerPath);
            }
            finally{Object.DestroyImmediate(actor);}
        }

        public static Mesh SaveMesh(Mesh mesh, string art = Art)
        {
            Directory.CreateDirectory(art+"/Meshes");
            string path=art+"/Meshes/"+mesh.name+".asset";var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existing)
            {
                // Native Mesh vertex buffers must be replaced explicitly when topology grows.
                // CopySerialized can leave the old vertex buffer beside the new index buffer.
                existing.Clear(false);existing.indexFormat=mesh.indexFormat;
                existing.vertices=mesh.vertices;existing.normals=mesh.normals;existing.uv=mesh.uv;existing.tangents=mesh.tangents;
                for(int ch=1;ch<=3;ch++){var values=new System.Collections.Generic.List<Vector3>();mesh.GetUVs(ch,values);if(values.Count>0)existing.SetUVs(ch,values);}
                existing.boneWeights=mesh.boneWeights;existing.bindposes=mesh.bindposes;
                existing.subMeshCount=mesh.subMeshCount;
                for(int i=0;i<mesh.subMeshCount;i++)existing.SetTriangles(mesh.GetTriangles(i),i,false);
                AppearanceBlendShapes.Copy(mesh,existing);
                existing.bounds=mesh.bounds;
                Object.DestroyImmediate(mesh);EditorUtility.SetDirty(existing);return existing;
            }
            AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
    }
}
