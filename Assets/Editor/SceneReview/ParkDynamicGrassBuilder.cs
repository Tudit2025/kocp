using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kocp.Vegetation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.SceneReview.Editor
{
    public static partial class ParkReferenceSceneBuilder
    {
        const string GrassPrefabPath = "Assets/Game/Vegetation/Prefabs/P_WeedShortDynamic.prefab";
        const string GrassMaterialPath = "Assets/Game/Vegetation/Materials/M_GrassDynamic.mat";
        const string GrassGroupName = "Dynamic lawn grass";

        [MenuItem("Tools/KOCP/Scene Review/Apply Dynamic Lawn Grass")]
        public static void ApplyGrassFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) UpdateDynamicGrass(false);
        }

        public static void GrassBatch()
        {
            try { UpdateDynamicGrass(true); Debug.Log("PARK_DYNAMIC_GRASS_OK"); EditorApplication.Exit(0); }
            catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
        }

        static void UpdateDynamicGrass(bool captureMotion)
        {
            var originals = HashInputs();
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var review = Object.FindFirstObjectByType<ParkVisualReview>();
            if (!review || !review.View) throw new InvalidOperationException("Missing park review scene.");
            ConfigurePlayerReview(review);
            ConfigurePlayableScene();
            review.SetView(0);
            BuildDynamicGrass(review);
            EditorUtility.SetDirty(review);
            AssetDatabase.SaveAssets();
            CapturePreviews(review);
            CaptureGrassDetail(review, captureMotion);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            UpdateReviewReport(originals.Count);
            AssetDatabase.Refresh();
            foreach (var entry in originals)
                if (Hash(entry.Key) != entry.Value) throw new InvalidOperationException("Source asset changed: " + entry.Key);
            Debug.Log("PARK_GRASS tufts=" + CountDynamicGrass() + " shared source files unchanged=" + originals.Count);
        }

        static void BuildDynamicGrass(ParkVisualReview review)
        {
            var planting = GameObject.Find("03 Trees and planting").transform;
            var furniture = GameObject.Find("02 Park furniture and landmarks").transform;
            var previous = planting.Find(GrassGroupName);
            if (previous) Object.DestroyImmediate(previous.gameObject);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GrassPrefabPath);
            if (!prefab) throw new InvalidOperationException("Existing dynamic grass prefab is missing.");
            var meshes = new[] {
                MakeGrassVariant("Grass_FineLawn",8101,14,2,new Vector2(.13f,.24f),new Vector2(.018f,.027f),new Vector2(.07f,.14f)),
                prefab.GetComponent<MeshFilter>().sharedMesh,
                MakeGrassVariant("Grass_BroadLeaf",8102,10,3,new Vector2(.17f,.34f),new Vector2(.04f,.06f),new Vector2(.15f,.25f)),
                MakeGrassVariant("Grass_WildTuft",8103,14,3,new Vector2(.27f,.49f),new Vector2(.026f,.042f),new Vector2(.15f,.26f)),
                MakeGrassVariant("Grass_TallEdge",8104,12,3,new Vector2(.40f,.66f),new Vector2(.02f,.032f),new Vector2(.1f,.19f)) };
            var clearances = meshes.Select(m => m.vertices.Max(v => new Vector2(v.x,v.z).magnitude)+.14f).ToArray();
            var blocked = new List<Bounds>();
            foreach (Transform item in furniture) AddFootprint(item, blocked);
            foreach (Transform item in planting)
            {
                if (item.name.StartsWith("P_tree_", StringComparison.Ordinal))
                    blocked.Add(new Bounds(item.position, new Vector3(.95f, 1, .95f)));
                else AddFootprint(item, blocked);
            }
            var root = new GameObject(GrassGroupName);
            root.transform.SetParent(planting, false);
            var controller = root.AddComponent<DynamicGrassController>();
            var field = root.AddComponent<ParkGrassField>();
            var sections = new Dictionary<Vector3Int,List<(Vector3 position,float yaw)>>();
            var trees = planting.Cast<Transform>().Where(t=>t.name.StartsWith("P_tree_",StringComparison.Ordinal)).Select(t=>new Vector2(t.position.x,t.position.z)).ToArray();
            var rng = new System.Random(1204830);
            const float spacing = .26f;
            for (float z = -24; z < 25; z += spacing)
                for (float x = -26; x < 28; x += spacing)
                {
                    var p = new Vector2(x, z) + new Vector2((float)rng.NextDouble()-.5f, (float)rng.NextDouble()-.5f)*spacing*.8f;
                    float choice=(float)rng.NextDouble();
                    bool nearTree=trees.Any(t=>(t-p).sqrMagnitude<8);
                    int type=choice<.44f?0:choice<.63f?1:choice<.84f?2:choice<.98f?3:nearTree?4:3;
                    float clearance=clearances[type];
                    float edge = Road(p);
                    if (edge < clearance || InHole(p, .9f) || (p.x > 17.15f && p.y < 4.4f)) continue;
                    if ((p-new Vector2(5.8f,-3.8f)).magnitude < 1.3f) continue;
                    if (blocked.Any(b => RectangleDistance(p, new Vector2(b.center.x,b.center.z), new Vector2(b.extents.x,b.extents.z)) < clearance)) continue;
                    float patch = Mathf.PerlinNoise(p.x*.19f+31.2f, p.y*.19f+16.7f);
                    float coverage = Mathf.Lerp(.78f, .99f, patch);
                    coverage *= Mathf.Lerp(.7f,1,Mathf.InverseLerp(clearance,.85f,edge));
                    if (rng.NextDouble() > coverage) continue;
                    var section = new Vector3Int(Mathf.FloorToInt(p.x/4), Mathf.FloorToInt(p.y/4),type);
                    if (!sections.TryGetValue(section, out var instances))
                    {
                        instances=new List<(Vector3,float)>(); sections.Add(section,instances);
                    }
                    instances.Add((At(p,-.025f),(float)rng.NextDouble()*360));
                }
            field.Controller=controller;
            field.Patches=sections.Select(entry => {
                var positions=entry.Value.Select(v=>v.position).ToArray();
                Bounds bounds=new Bounds(positions[0],Vector3.zero);
                foreach(var position in positions) bounds.Encapsulate(position);
                bounds.Expand(new Vector3(1.4f,2,1.4f));
                return new ParkGrassField.Patch {Mesh=meshes[entry.Key.z],Positions=positions,Yaws=entry.Value.Select(v=>v.yaw).ToArray(),Bounds=bounds};
            }).ToArray();
            controller.Configure(AssetDatabase.LoadAssetAtPath<Material>(GrassMaterialPath), Array.Empty<MeshRenderer>());
            controller.SetWind(GrassWindState.Default);
            review.Grass = controller;
            review.GrassField = field;
            prefabSources.Add(GrassPrefabPath);
            if (field.TuftCount < 12000 || field.TuftCount > 30000) throw new InvalidOperationException("Unexpected lawn density: " + field.TuftCount);
            if (field.Patches.Any(p=>p.Positions.Length>1023)) throw new InvalidOperationException("Grass draw batch exceeds the GPU instance limit.");
            if (root.GetComponentsInChildren<Collider>().Length != 0) throw new InvalidOperationException("Grass should not create collision obstacles.");
        }

        static void AddFootprint(Transform item, List<Bounds> result)
        {
            var renderers = item.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0) return;
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            result.Add(bounds);
        }

        static int CountDynamicGrass()
        {
            var review = Object.FindFirstObjectByType<ParkVisualReview>();
            return review && review.GrassField ? review.GrassField.TuftCount : 0;
        }

        static void CaptureGrassDetail(ParkVisualReview review, bool motion)
        {
            var camera = review.View;
            Vector3 position = camera.transform.position;
            float size = camera.orthographicSize, aspect = camera.aspect;
            bool markersVisible = review.Markers.activeSelf;
            bool animate=review.GrassField && review.GrassField.AnimateInEditor;
            try
            {
                if(review.GrassField) review.GrassField.AnimateInEditor=false;
                camera.orthographicSize = 2.15f;
                camera.transform.position = new Vector3(8,-.02f,-7) - camera.transform.forward*34;
                review.Markers.SetActive(false);
                review.Grass.Tick(1.25f);
                Render(camera, Output + "/Preview/ParkReference_Grass.png");
                if (ShaderUtil.ShaderHasError(review.Grass.RuntimeMaterial.shader)) throw new InvalidOperationException("Dynamic grass shader failed to compile.");
                if (!motion) return;
                const string frames = "Logs/ParkGrassReview/Frames";
                Directory.CreateDirectory(frames);
                for (int i = 0; i < 36; i++)
                {
                    review.Grass.Tick(1f/12);
                    Render(camera, frames + "/" + i.ToString("D3") + ".png", 960, 540);
                }
            }
            finally
            {
                review.Grass.ReleaseResources();
                if(review.GrassField) review.GrassField.AnimateInEditor=animate;
                camera.transform.position = position; camera.orthographicSize = size; camera.aspect = aspect;
                review.Markers.SetActive(markersVisible);
            }
        }
    }
}
