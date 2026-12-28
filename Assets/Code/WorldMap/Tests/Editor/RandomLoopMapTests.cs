using System.Collections;
using System.Linq;
using Kocp.WorldMap.Editor;
using Kocp.SceneReview;
using Kocp.AI.ParkDemo;
using Kocp.Skills.Characters;
using Kocp.Skills.Samples;
using Kocp.WorldMap.Gameplay;
using UnityEngine.AI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kocp.WorldMap.Tests
{
    public sealed class RandomLoopMapTests
    {
        [Test]
        public void RebuildingPreservesGeneratedAssetIdentitiesAndTheSeededLayout()
        {
            var identities = AssetDatabase.FindAssets("", new[] { RandomLoopMapBuilder.Folder })
                .ToDictionary(AssetDatabase.GUIDToAssetPath, guid => guid);
            RandomLoopMapBuilder.Build(RandomLoopMapBuilder.DefaultSeed);
            foreach (var pair in identities)
                Assert.That(AssetDatabase.AssetPathToGUID(pair.Key), Is.EqualTo(pair.Value), pair.Key);
            var layout = AssetDatabase.LoadAssetAtPath<MapLayout>(RandomLoopMapBuilder.Folder + "/Layout.asset");
            var expected = RandomLoopMapBuilder.TileOrder(RandomLoopMapBuilder.DefaultSeed)
                .Select(i => ExampleTileBuilder.Ids[i]).ToArray();
            Assert.That(layout.Tiles.Select(t => t.Id).ToArray(), Is.EqualTo(expected));
        }

        [Test]
        public void SeededShuffleIsReproducibleAndUsesFourOfEachTile()
        {
            var order = RandomLoopMapBuilder.TileOrder(RandomLoopMapBuilder.DefaultSeed);
            Assert.That(RandomLoopMapBuilder.TileOrder(RandomLoopMapBuilder.DefaultSeed), Is.EqualTo(order));
            Assert.That(RandomLoopMapBuilder.TileOrder(RandomLoopMapBuilder.DefaultSeed+1), Is.Not.EqualTo(order));
            for (int i = 0; i < 4; i++) Assert.That(order.Count(v => v == i), Is.EqualTo(4));
        }

        [Test]
        public void SavedSceneHasSixteenEditableTilesAndMatchingPeriodicTerrainEdges()
        {
            EditorSceneManager.OpenScene(RandomLoopMapBuilder.ScenePath);
            var setup = Object.FindFirstObjectByType<MapScene>();
            Assert.That(setup.StaticContent.Length, Is.GreaterThanOrEqualTo(16));
            Assert.That(setup.World.UseSceneBounds, Is.True);
            Assert.That(setup.World.SceneSize, Is.EqualTo(new Vector2(800,800)));
            Assert.That(setup.World.Layout.Dimensions, Is.EqualTo(new Vector2Int(4,4)));
            setup.World.Layout.Validate();
            for (int i = 0; i < 16; i++)
            {
                var tile = setup.StaticContent[i];
                Assert.That(tile.transform.position, Is.EqualTo(setup.World.Layout.CreateTopology().TileOrigin(new Vector2Int(i%4,i/4))));
                Assert.That(tile.WrapPosition, Is.False); Assert.That(tile.DynamicPresentation, Is.False);
            }
            foreach (var definition in setup.World.Layout.Tiles.Distinct())
            {
                var terrain = definition.Prefab.GetComponentInChildren<Terrain>();
                var data = terrain.terrainData;
                float elevation = terrain.transform.position.y;
                int n = data.heightmapResolution;
                var heights = data.GetHeights(0,0,n,n);
                for (int i = 0; i < n; i++)
                    foreach (float height in new[] { heights[0,i],heights[n-1,i],heights[i,0],heights[i,n-1] })
                        Assert.That(height * data.size.y + elevation, Is.EqualTo(0).Within(.002f));
                int a = data.alphamapResolution; var weights = data.GetAlphamaps(0,0,a,a);
                var source = AssetDatabase.LoadAssetAtPath<MapTileDefinition>(ExampleTileBuilder.Folder + "/" + definition.Id + ".asset");
                var original = source.Prefab.GetComponentInChildren<Terrain>().terrainData;
                var sourceWeights = original.GetAlphamaps(0,0,a,a);
                var controlTextures = data.alphamapTextures;
                foreach (var control in controlTextures)
                    Assert.That(AssetDatabase.GetAssetPath(control), Is.EqualTo(AssetDatabase.GetAssetPath(data)),
                        "Terrain control textures must persist inside the derived TerrainData asset.");
                // Material replacement must not erase the authored roads and soil in the interior.
                for (int z = 12; z < a-12; z += 3) for (int x = 12; x < a-12; x += 3)
                    for (int layer = 0; layer < weights.GetLength(2); layer++)
                    {
                        Assert.That(weights[z,x,layer], Is.EqualTo(sourceWeights[z,x,layer]).Within(.008f));
                        Assert.That(controlTextures[layer/4].GetPixel(x,z)[layer%4],
                            Is.EqualTo(sourceWeights[z,x,layer]).Within(.008f), "Rendered control texture differs from terrain weights.");
                    }
                for (int i = 0; i < a; i++)
                    foreach (float grass in new[] { weights[0,i,0],weights[a-1,i,0],weights[i,0,0],weights[i,a-1,0] })
                        Assert.That(grass, Is.GreaterThan(.999f));
                foreach (var layer in data.terrainLayers)
                    Assert.That(100/layer.tileSize.x, Is.EqualTo(Mathf.Round(100/layer.tileSize.x)).Within(.0001f));
                Assert.That(terrain.GetComponent<TerrainCollider>().terrainData, Is.SameAs(data));
            }
        }

        [Test] public void StaggeredHalfTilesHaveGroundNavigationAndPeriodicSurfaceSamples()
        {
            EditorSceneManager.OpenScene(RandomLoopMapBuilder.ScenePath);
            var setup=Object.FindFirstObjectByType<MapScene>(); setup.Initialize(); Physics.SyncTransforms();
            var topology=setup.World.Topology; Assert.That(topology.StaggeredColumns, Is.True);
            foreach(float x in new[]{250f,650f}) foreach(float z in new[]{20f,70f,820f,870f})
            {
                var point=new Vector3(x,20,z); var tile=topology.TileAt(point);
                var floor=setup.World.RaycastAll(point,Vector3.down,50,~0,QueryTriggerInteraction.Ignore)
                    .First(hit=>hit.collider is TerrainCollider);
                Assert.That(floor.collider.GetComponentInParent<MapEntity>(), Is.SameAs(setup.StaticContent[tile.x+tile.y*4]));
            }
            var surfaces=setup.StaticContent[0].GetComponentInChildren<Kocp.Audio.Footsteps.FootstepSurface>().Map;
            Assert.That(surfaces.Periodic, Is.True);
            for(int x=19;x<800;x+=53) for(int z=17;z<800;z+=47)
            {
                var point=new Vector3(x,0,z); var tile=topology.TileAt(point); var local=topology.TileLocalPoint(point);
                var data=setup.StaticContent[tile.x+tile.y*4].GetComponentInChildren<Terrain>().terrainData;
                bool grass=data.GetAlphamaps((int)(local.x*data.alphamapWidth/200),(int)(local.z*data.alphamapHeight/200),1,1)[0,0,0]>.5f;
                Assert.That(surfaces.TrySample(point,out var kind), Is.True);
                Assert.That(kind, Is.EqualTo(grass?Kocp.Audio.Footsteps.FootstepSurfaceKind.Grass:Kocp.Audio.Footsteps.FootstepSurfaceKind.Concrete));
                Assert.That(surfaces.TrySample(point+new Vector3(-800,0,800),out var repeated), Is.True);
                Assert.That(repeated, Is.EqualTo(kind));
            }
            foreach(float x in new[]{200f,400f,600f,800f}) foreach(float z in new[]{50f,150f})
            {
                Assert.That(NavMesh.SamplePosition(new Vector3(x-1,0,z),out var a,3,NavMesh.AllAreas), Is.True);
                Assert.That(NavMesh.SamplePosition(new Vector3(x+1,0,z),out var b,3,NavMesh.AllAreas), Is.True);
                var path=new NavMeshPath(); Assert.That(NavMesh.CalculatePath(a.position,b.position,NavMesh.AllAreas,path), Is.True);
                Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete));
            }
        }

        [Test]
        public void GameplayCompositionAndNavigationCoverEverySeam()
        {
            EditorSceneManager.OpenScene(RandomLoopMapBuilder.ScenePath);
            var review=Object.FindFirstObjectByType<ParkVisualReview>();
            var setup=Object.FindFirstObjectByType<MapScene>();
            Assert.That(review.ScenePlayer,Is.Not.Null);
            Assert.That(review.ScenePlayer.transform.position.x,Is.InRange(787,793));
            Assert.That(review.ScenePlayer.transform.position.z,Is.InRange(197,203));
            Assert.That(setup.Actors.Length,Is.EqualTo(20));
            Assert.That(setup.CameraTarget.gameObject,Is.SameAs(review.ScenePlayer.gameObject));
            Assert.That(review.ScenePlayer.GetComponent<SkillActor>().Definitions.Length,Is.EqualTo(6));
            Assert.That(review.ScenePlayer.GetComponent<SkillPlayerInput>().TrainingSupply,Is.False);
            Assert.That(review.ScenePlayer.GetComponent<MapSkillBinding>(),Is.Not.Null);
            Assert.That(review.GrassField.World,Is.SameAs(setup.World));
            Assert.That(review.GrassField.TuftCount,Is.GreaterThan(1000));
            foreach(var tile in setup.StaticContent.Take(16))
            {
                var surface=tile.GetComponentInChildren<Kocp.Audio.Footsteps.FootstepSurface>();
                Assert.That(surface,Is.Not.Null);
                Assert.That(surface.Map.TrySample(tile.transform.position+Vector3.one,out var kind),Is.True);
                Assert.That(kind,Is.EqualTo(Kocp.Audio.Footsteps.FootstepSurfaceKind.Grass));
            }
            foreach(var pair in new[]{new[]{new Vector3(798,0,200),new Vector3(802,0,200)},
                new[]{new Vector3(2,0,200),new Vector3(-2,0,200)},
                new[]{new Vector3(200,0,798),new Vector3(200,0,802)},
                new[]{new Vector3(200,0,2),new Vector3(200,0,-2)},
                new[]{new Vector3(798,0,798),new Vector3(802,0,802)}})
            {
                Assert.That(NavMesh.SamplePosition(pair[0],out var start,2,NavMesh.AllAreas),Is.True);
                Assert.That(NavMesh.SamplePosition(pair[1],out var end,2,NavMesh.AllAreas),Is.True);
                var path=new NavMeshPath();
                Assert.That(NavMesh.CalculatePath(start.position,end.position,NavMesh.AllAreas,path),Is.True);
                Assert.That(path.status,Is.EqualTo(NavMeshPathStatus.PathComplete));
                Assert.That(path.corners.Zip(path.corners.Skip(1),(a,b)=>Vector3.Distance(a,b)).Sum(),Is.LessThan(12));
            }
        }

        [TestCase(65f)]
        [TestCase(30f)]
        public void VisibleMapObjectsKeepTheirCameraRelativePositionsAcrossAllSeams(float pitch)
        {
            EditorSceneManager.OpenScene(RandomLoopMapBuilder.ScenePath);
            var setup = Object.FindFirstObjectByType<MapScene>(); setup.Initialize();
            setup.Replicas.PreloadStatic(setup.StaticContent);
            var camera = setup.View; camera.aspect = 16f / 9;
            var player = setup.CameraTarget; var rotation = Quaternion.Euler(pitch, 30, 0);
            var points = new System.Collections.Generic.List<Vector3>();
            foreach (float v in new[] { 100f, 300, 500, 700 })
            {
                points.Add(new Vector3(-.1f, .1f, v)); points.Add(new Vector3(800.1f, .1f, v));
                points.Add(new Vector3(v, .1f, -.1f)); points.Add(new Vector3(v, .1f, 800.1f));
            }
            points.Add(new Vector3(800.1f, .1f, 800.1f));
            foreach (var point in points)
            {
                player.Translate(point - player.transform.position);
                camera.transform.SetPositionAndRotation(point + Vector3.up * .9f - rotation * Vector3.forward * 15, rotation);
                for (int i = 0; i < 120; i++) setup.Replicas.Refresh();
                var before = Visible(true); player.WrapNow(); setup.Replicas.Refresh();
                var after = Visible(false);
                foreach (var entry in before)
                    Assert.That(after.Any(v => v.source == entry.source && Vector3.Distance(v.relative, entry.relative) < .02f),
                        Is.True, $"{entry.source.name} disappeared/shifted at {point}, pitch {pitch}");
                Assert.That(setup.Replicas.CachedCount, Is.LessThanOrEqualTo(setup.Replicas.CacheCapacity));
            }
            System.Collections.Generic.List<(Renderer source, Vector3 relative)> Visible(bool frustum)
            {
                var result = new System.Collections.Generic.List<(Renderer, Vector3)>();
                var planes = GeometryUtility.CalculateFrustumPlanes(camera);
                foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    if (!renderer.enabled || renderer.forceRenderingOff || (frustum && !GeometryUtility.TestPlanesAABB(planes, renderer.bounds))) continue;
                    var original = Kocp.Spatial.WorldSpace.Source(renderer.transform).GetComponent<MeshRenderer>();
                    var owner = original ? original.GetComponentInParent<MapEntity>() : null;
                    // Scene actors and static roots are registered explicitly in EditMode. Runtime pickup
                    // registration and gameplay are exercised by the PlayMode integration tests below.
                    if (!owner || !setup.World.Entities.Contains(owner)) continue;
                    result.Add((original, renderer.bounds.center - camera.transform.position));
                }
                return result;
            }
        }

        [UnityTest]
        public IEnumerator DenseSeamCrossingsReusePreparedSnapshotsDuringRealMovement()
        {
            EditorSceneManager.OpenScene(RandomLoopMapBuilder.ScenePath);
            yield return new EnterPlayMode();
            Time.captureDeltaTime = 1f / 60; Time.timeScale = 1;
            yield return null;
            var setup = Object.FindFirstObjectByType<MapScene>();
            var review = Object.FindFirstObjectByType<ParkVisualReview>();
            foreach (var brain in Object.FindFirstObjectByType<ParkAiEncounter>().Guards) brain.gameObject.SetActive(false);
            var player = review.Player; player.ControlsEnabled = false;
            player.GetComponent<SkillPlayerInput>().enabled = false;
            var entity = player.GetComponent<MapEntity>();
            var starts = new[] { new Vector3(799, .1f, 700), new Vector3(1, .1f, 700),
                new Vector3(500, .1f, 799), new Vector3(500, .1f, 1), new Vector3(799, .1f, 799) };
            var directions = new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, new Vector3(1, 0, 1).normalized };
            for (int edge = 0; edge < starts.Length; edge++)
            {
                player.Motor.Stop(); entity.Translate(starts[edge] - player.transform.position); Physics.SyncTransforms();
                for (int i = 0; i < 120; i++) yield return null;
                int wraps = entity.WrapCount; bool checkedCrossing = false;
                player.Motor.SetCommand(directions[edge], directions[edge], true, false);
                for (int frame = 0; frame < 80; frame++)
                {
                    int created = setup.Replicas.CreatedCount;
                    yield return null;
                    if (entity.WrapCount <= wraps || checkedCrossing) continue;
                    checkedCrossing = true;
                    Assert.That(setup.Replicas.CreatedCount, Is.EqualTo(created), $"Crossing {edge} constructed a snapshot on the movement frame");
                    Assert.That(player.transform.position.y, Is.GreaterThan(-1));
                    Assert.That(setup.Replicas.CachedCount, Is.LessThanOrEqualTo(setup.Replicas.CacheCapacity));
                }
                Assert.That(checkedCrossing, Is.True, $"Player did not cross dense seam {edge}");
            }
            player.Motor.Stop(); Time.captureDeltaTime = 0;
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator RealPlayerCrossesEveryEdgeWithShieldAndProductionCamera()
        {
            EditorSceneManager.OpenScene(RandomLoopMapBuilder.ScenePath);
            yield return new EnterPlayMode();
            Time.captureDeltaTime=1f/60; Time.timeScale=1;
            yield return null; yield return null;
            var review=Object.FindFirstObjectByType<ParkVisualReview>();
            var setup=Object.FindFirstObjectByType<MapScene>();
            var player=review.Player; player.ControlsEnabled=false;
            var encounter=Object.FindFirstObjectByType<ParkAiEncounter>();
            foreach(var brain in encounter.Guards) brain.gameObject.SetActive(false);
            var entity=player.GetComponent<MapEntity>();
            var skill=player.GetComponent<SkillActor>(); player.GetComponent<SkillPlayerInput>().enabled=false;
            Assert.That(skill.Select(0)&&skill.Prepare()&&skill.Use(false),Is.True);
            var device=skill.Device; float battery=skill.Session.Battery;
            Assert.That(device.GetComponent<MapEntity>().World,Is.SameAs(setup.World));
            Assert.That(review.CombatHud,Is.Not.Null); Assert.That(review.VisualHints,Is.Not.Null);
            Assert.That(review.Sounds,Is.Not.Null); Assert.That(setup.World.Chunks.Count,Is.Zero);
            var directions=new[]{Vector3.right,Vector3.left,Vector3.forward,Vector3.back,new Vector3(1,0,1).normalized};
            var starts=new[]{new Vector3(799, .1f,200),new Vector3(1,.1f,200),new Vector3(200,.1f,799),new Vector3(200,.1f,1),new Vector3(799,.1f,799)};
            for(int edge=0;edge<directions.Length;edge++)
            {
                player.Motor.Stop(); entity.Translate(starts[edge]-player.transform.position); Physics.SyncTransforms();
                yield return null; yield return null;
                int before=entity.WrapCount;
                player.Motor.SetCommand(directions[edge],directions[edge],true,false);
                for(int frame=0;frame<70;frame++) yield return null;
                var p=player.transform.position;
                Assert.That(entity.WrapCount,Is.GreaterThan(before),"Crossing "+edge);
                Assert.That(p.x,Is.InRange(0,800)); Assert.That(p.z,Is.InRange(0,800));
                Assert.That(p.y,Is.GreaterThan(-1));
                Assert.That(Vector3.Distance(review.View.transform.position,p),Is.LessThan(25));
                Assert.That(skill.Device,Is.SameAs(device)); Assert.That(skill.Session.Battery,Is.EqualTo(battery));
                Assert.That(Vector3.Distance(setup.World.Nearest(p,device.transform.position),p),Is.LessThan(2));
                player.Motor.Stop();
            }
            skill.Recall(); Assert.That(skill.Device,Is.Null);
            encounter.ResetEncounter(); yield return null;
            Assert.That(player.Weapons.Combatant.Alive,Is.True);
            yield return new ExitPlayMode();
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.captureDeltaTime = 0; Time.timeScale = 1;
            if (Application.isPlaying) yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }
    }
}
