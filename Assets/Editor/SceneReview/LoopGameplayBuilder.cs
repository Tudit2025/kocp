using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kocp.AI;
using Kocp.AI.ParkDemo;
using Kocp.Audio.Footsteps;
using Kocp.Consumables.Characters;
using Kocp.Skills;
using Kocp.Skills.Characters;
using Kocp.Skills.Samples;
using Kocp.WeaponGameplay;
using Kocp.WorldMap;
using Kocp.WorldMap.Editor;
using Kocp.WorldMap.Gameplay;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace Kocp.SceneReview.Editor
{
    // Compose the maintained gameplay scene with a new environment. Keep its character and module tuning.
    public static class LoopGameplayBuilder
    {
        const string Output = RandomLoopMapBuilder.Folder + "/Gameplay";
        [MenuItem("Tools/KOCP/World Map/Build Random 4x4 Loop")]
        public static void BuildMenu()
        { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(RandomLoopMapBuilder.DefaultSeed); }
        [MenuItem("Tools/KOCP/World Map/Reshuffle Random 4x4 Loop")]
        public static void ReshuffleMenu()
        { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(unchecked((int)DateTime.UtcNow.Ticks)); }
        public static void BuildBatch()
        { try { Build(RandomLoopMapBuilder.DefaultSeed); EditorApplication.Exit(0); } catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); } }

        public static void Build(int seed)
        {
            var layout = RandomLoopMapBuilder.Build(seed);
            Directory.CreateDirectory(Output); AssetDatabase.Refresh();
            var scene = EditorSceneManager.OpenScene(ParkWorldMapBuilder.ScenePath);
            // Scene loading can unload assets held only by a managed local reference. Reacquire the recipe.
            layout = AssetDatabase.LoadAssetAtPath<MapLayout>(RandomLoopMapBuilder.Folder + "/Layout.asset");
            if (!layout || !layout.MatchesSize(new Vector2(800,800))) throw new InvalidOperationException("Missing 4x4 map recipe after scene load.");
            var review = Object.FindFirstObjectByType<ParkVisualReview>();
            var encounter = Object.FindFirstObjectByType<ParkAiEncounter>();
            if (!review || !review.ScenePlayer || !encounter) throw new InvalidOperationException("Integrated gameplay source is incomplete.");
            var world = Object.FindFirstObjectByType<MapWorld>();
            var setup = world.GetComponent<MapScene>();
            var nav = encounter.GetComponentInChildren<NavMeshSurface>(); nav.RemoveData();
            nav.transform.SetParent(world.transform, false); nav.transform.localPosition = Vector3.zero;
            nav.navMeshData = null;
            // Detach the shared grass renderer/controller before removing the old environment.
            var grass = review.GrassField;
            if (review.Grass) review.Grass.transform.SetParent(null, true);
            if (grass) grass.transform.SetParent(null, true);
            foreach (string name in new[] { "01 Ground and paving", "02 Park furniture and landmarks", "03 Trees and planting", "11 Surface dressing", "08 Play area bounds" })
            { var old = GameObject.Find(name); if (old) Object.DestroyImmediate(old); }
            Vector3 delta = new Vector3(790, .05f, 200) - review.ScenePlayer.transform.position;
            foreach (var root in scene.GetRootGameObjects())
                if (root != world.gameObject && (!grass || root != grass.gameObject) && (!review.Grass || root != review.Grass.gameObject)) root.transform.position += delta;
            if (review.ViewTargets != null) for (int i = 0; i < review.ViewTargets.Length; i++) review.ViewTargets[i] += delta;
            world.transform.position = Vector3.zero; world.Layout = layout;
            world.UseSceneBounds = true; world.SceneSize = new Vector2(800,800); world.BuildOnStart = false;
            world.Build();
            if (!world.Topology.StaggeredColumns || world.Topology.Dimensions != layout.Dimensions)
                throw new InvalidOperationException($"Layout/topology mismatch: recipe={layout.Dimensions}, scene={world.SceneSize}, matches={layout.MatchesSize(world.SceneSize)}, topology={world.Topology.Dimensions}, cell={world.Topology.CellSize}");
            var tileRoot = new GameObject("01 Authored landscape - seed " + seed).transform;
            var statics = new List<MapEntity>(); var terrains = new Terrain[16];
            for (int z = 0; z < 4; z++) for (int x = 0; x < 4; x++)
            {
                int i = x + z * 4;
                var tile = (GameObject)PrefabUtility.InstantiatePrefab(layout.Tiles[i].Prefab, tileRoot);
                tile.name = $"Tile {x},{z} - {layout.Tiles[i].Id}";
                tile.transform.position = world.Topology.TileOrigin(new Vector2Int(x,z));
                AddStatic(tile.transform); terrains[i] = tile.GetComponentInChildren<Terrain>();
            }
            for (int z = 0; z < 4; z++) for (int x = 0; x < 4; x++)
                // Unity Terrain has one neighbor slot per side; staggered columns have two half-side
                // neighbors, so horizontal slots must remain unset rather than stitching the wrong heights.
                terrains[x+z*4].SetNeighbors(null,z<3?terrains[x+(z+1)*4]:null,
                    null,z>0?terrains[x+(z-1)*4]:null);
            Vector3 Ground(Vector3 p, bool preserveHeight = false)
            {
                p.x = Mathf.Repeat(p.x,800); p.z = Mathf.Repeat(p.z,800);
                var cell = world.Topology.TileAt(p); var local = world.Topology.TileLocalPoint(p);
                var t = terrains[cell.x + cell.y*4];
                p.y = t.SampleHeight(t.transform.position + local)+t.transform.position.y+(preserveHeight?p.y:.05f); return p;
            }
            foreach (string group in new[] { "Obstacles", "Cover points" })
                foreach (Transform child in encounter.transform.Find(group)) { child.position = Ground(child.position,true); AddStatic(child); }
            foreach (var brain in encounter.Guards)
            {
                brain.transform.position = Ground(brain.transform.position);
                foreach (var point in brain.PatrolPoints) point.position = Ground(point.position);
            }
            // Keep the authored three-guard encounter at the seam; distribute patrols through the landscape.
            var guards = encounter.Guards.ToList();
            for (int i = 0; i < 16; i++)
            {
                var guard = Object.Instantiate(encounter.Guards[i%3], encounter.Guards[0].transform.parent);
                guard.name = "Landscape patrol " + i;
                var p = Ground(world.Topology.TileOrigin(new Vector2Int(i%4,i/4)) + new Vector3(4,0,24)); guard.transform.position = p;
                guard.GetComponent<GameWeaponController>().Combatant.StableId = 100+i;
                guard.PatrolPoints = new Vector3[] { p, p+Vector3.forward*12, p+Vector3.back*12 }.Select((v,n) =>
                { var point = new GameObject($"Patrol {i} point {n}").transform; point.SetParent(encounter.transform.Find("Patrol routes")); point.position = Ground(v); return point; }).ToArray();
                guards.Add(guard);
            }
            encounter.Guards = guards.ToArray();
            review.ScenePlayer.transform.position = Ground(review.ScenePlayer.transform.position);
            setup.Actors = new[] { review.ScenePlayer.gameObject }.Concat(guards.Select(g=>g.gameObject)).Select(go =>
            { var entity = Get<MapEntity>(go); entity.Bind(world); entity.RequiresContactReplicas = true; Get<MapCharacterBinding>(go); return entity; }).ToArray();
            foreach (var pickup in Object.FindObjectsByType<ConsumablePickup>(FindObjectsSortMode.None))
            { pickup.transform.position = Ground(pickup.transform.position,true); pickup.SpaceSource = review.ScenePlayer.transform; Get<MapEntity>(pickup.gameObject).Bind(world); }
            foreach (var binding in Object.FindObjectsByType<MapThrowableBinding>(FindObjectsSortMode.None)) binding.World = world;
            setup.StaticContent = statics.ToArray(); setup.CameraTarget = setup.Actors[0]; setup.View = review.View;
            setup.Replicas.World = world; setup.Replicas.Observer = review.View.transform; setup.Replicas.ViewRadius = 45;
            setup.Replicas.IncludeContactObservers = true; setup.Replicas.SimulationRadius = 10;
            Get<MapAudioBinding>(world.gameObject).Observer = review.ScenePlayer.transform;
            Get<MapWeaponPresentation>(world.gameObject).Observer = review.ScenePlayer.transform;
            var skill = Get<SkillActor>(review.ScenePlayer.gameObject);
            skill.Definitions = new[] { "shield","hammer","station","turret","drone","hive" }
                .Select(id=>AssetDatabase.LoadAssetAtPath<SkillDefinition>("Assets/Game/Skills/Definitions/SD_"+id+".asset")).ToArray();
            if (skill.Definitions.Any(d=>!d)) throw new InvalidOperationException("Existing skill catalog is incomplete.");
            skill.Owner = review.ScenePlayer.Weapons.Combatant;
            skill.BeamMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/PixelMaterials/Materials/Props/M_Emissive_Green.mat");
            var input = Get<SkillPlayerInput>(skill.gameObject); input.Actor = skill; input.Player = review.ScenePlayer; input.TrainingSupply = false;
            Get<MapSkillBinding>(skill.gameObject);
            ConfigureSurfaces(terrains, grass, world, seed);
            ParkBoundaryBuilder.Configure(world,review.View);
            Debug.Log("LOOP_GAMEPLAY_BAKING_NAVIGATION");
            BakeNavigation(world,review,nav);
            foreach (var brain in guards)
            {
                brain.transform.position = Navigable(brain.transform.position);
                foreach (var point in brain.PatrolPoints) point.position = Navigable(point.position);
            }
            review.ScenePlayer.transform.position = Navigable(review.ScenePlayer.transform.position);
            foreach (var actor in setup.Actors)
                foreach (var component in actor.GetComponentsInChildren<Component>(true))
                    if (component && PrefabUtility.IsPartOfPrefabInstance(component))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(scene,RandomLoopMapBuilder.ScenePath);
            Kocp.SceneManagement.Editor.DemoSceneCatalog.ConfigureBuildSettings();
            Debug.Log($"LOOP_GAMEPLAY_OK seed={seed}; 16 tiles; {guards.Count} real guards; production player and six skills.");
            void AddStatic(Transform t)
            { var e=Get<MapEntity>(t.gameObject); e.WrapPosition=false; e.DynamicPresentation=false; e.Bind(world); statics.Add(e); }
        }
        static Vector3 Navigable(Vector3 p)
        {
            if (!NavMesh.SamplePosition(p,out var hit,3,NavMesh.AllAreas)) throw new InvalidOperationException("Unreachable spawn/route: "+p);
            return hit.position+Vector3.up*.03f;
        }
        static T Get<T>(GameObject go) where T:Component => go.GetComponent<T>() ?? go.AddComponent<T>();
        static void ConfigureSurfaces(Terrain[] terrains, ParkGrassField field, MapWorld world, int seed)
        {
            string path=Output+"/Footsteps.asset";
            var map=AssetDatabase.LoadAssetAtPath<FootstepSurfaceMap>(path);
            if (!map) { map=ScriptableObject.CreateInstance<FootstepSurfaceMap>(); AssetDatabase.CreateAsset(map,path); }
            map.Origin=Vector2.zero; map.Periodic=true; map.CellSize=1; map.Width=map.Height=800; map.Cells=new byte[800*800];
            var controls=terrains.Select(t=>t.terrainData.GetAlphamaps(0,0,t.terrainData.alphamapWidth,t.terrainData.alphamapHeight)).ToArray();
            bool Grass(int x,int z)
            {
                var point = new Vector3(x,0,z); var cell = world.Topology.TileAt(point); var local = world.Topology.TileLocalPoint(point);
                var a=controls[cell.x+cell.y*4];
                int u=(int)(local.x*a.GetLength(1)/200), v=(int)(local.z*a.GetLength(0)/200);
                if(u<0 || v<0 || u>=a.GetLength(1) || v>=a.GetLength(0))
                    throw new InvalidOperationException($"Invalid surface coordinates: world={point}, tile={cell}, local={local}, cellSize={world.Topology.CellSize}, dimensions={world.Topology.Dimensions}, alpha={a.GetLength(1)}x{a.GetLength(0)}");
                return a[v,u,0]>.5f;
            }
            for(int z=0;z<800;z++)for(int x=0;x<800;x++) map.Cells[x+z*800]=(byte)(Grass(x,z)?FootstepSurfaceKind.Grass:FootstepSurfaceKind.Concrete);
            foreach(var t in terrains) { var surface=Get<FootstepSurface>(t.gameObject); surface.Kind=FootstepSurfaceKind.Grass; surface.Map=map; }
            EditorUtility.SetDirty(map);
            if (!field || field.Patches.Length==0) throw new InvalidOperationException("Production grass renderer is missing.");
            var mesh=field.Patches[0].Mesh; var patches=new List<ParkGrassField.Patch>(); var rng=new System.Random(seed);
            for(int z=0;z<800;z+=40)for(int x=0;x<800;x+=40)
            {
                var positions=new List<Vector3>(); var yaws=new List<float>(); var bounds=new Bounds(new Vector3(x+20,0,z+20),Vector3.zero);
                for(int dz=2;dz<40;dz+=4)for(int dx=2;dx<40;dx+=4)
                {
                    if(!Grass(x+dx,z+dz)) continue;
                    var p=new Vector3(x+dx+(float)rng.NextDouble(),0,z+dz+(float)rng.NextDouble());
                    var cell=world.Topology.TileAt(p); var local=world.Topology.TileLocalPoint(p);
                    var t=terrains[cell.x+cell.y*4]; p.y=t.SampleHeight(t.transform.position+local)+t.transform.position.y;
                    positions.Add(p); yaws.Add((float)rng.NextDouble()*360); bounds.Encapsulate(p);
                }
                if(positions.Count>0) { bounds.Expand(2); patches.Add(new ParkGrassField.Patch{Mesh=mesh,Positions=positions.ToArray(),Yaws=yaws.ToArray(),Bounds=bounds}); }
            }
            field.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity); field.transform.localScale=Vector3.one;
            field.Patches=patches.ToArray(); field.World=world; field.ImageRadius=45; field.SurfaceControl=null; field.SurfaceBounds=new Vector4(0,0,800,800);
        }
        static void BakeNavigation(MapWorld world, ParkVisualReview review, NavMeshSurface surface)
        {
            var capsule=review.ScenePlayer.GetComponent<CharacterController>();
            var settings=NavMesh.GetSettingsByID(surface.agentTypeID);
            settings.agentRadius=capsule.radius+.05f; settings.agentHeight=review.ScenePlayer.Motor.StandingHeight;
            settings.agentClimb=capsule.stepOffset; settings.agentSlope=capsule.slopeLimit;
            settings.overrideVoxelSize=true; settings.voxelSize=.2f; settings.overrideTileSize=true; settings.tileSize=256;
            var markup=Object.FindObjectsByType<GameWeaponController>(FindObjectsSortMode.None)
                .Select(w=>new NavMeshBuildMarkup{root=w.transform,ignoreFromBuild=true}).ToList();
            var sources=new List<NavMeshBuildSource>();
            // Include the authored half-row beyond z=800 before repeating all collision sources.
            var bounds=new Bounds(new Vector3(400,16,450),new Vector3(800,96,900));
            Physics.SyncTransforms(); NavMeshBuilder.CollectSources(bounds,~0,NavMeshCollectGeometry.PhysicsColliders,0,markup,sources);
            var repeated=new List<NavMeshBuildSource>();
            for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)foreach(var original in sources)
            { var copy=original; copy.transform=Matrix4x4.Translate(new Vector3(x*800,0,z*800))*original.transform; repeated.Add(copy); }
            bounds=new Bounds(new Vector3(400,16,400),new Vector3(2400,96,2400));
            var data=NavMeshBuilder.BuildNavMeshData(settings,repeated,bounds,Vector3.zero,Quaternion.identity);
            if(!data)throw new InvalidOperationException("Loop navigation bake failed.");
            string path=Output+"/Navigation.asset"; var existing=AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if(existing) { EditorUtility.CopySerialized(data,existing); Object.DestroyImmediate(data); data=existing; EditorUtility.SetDirty(data); }
            else AssetDatabase.CreateAsset(data,path);
            surface.navMeshData=data; surface.AddData();
        }
    }
}
