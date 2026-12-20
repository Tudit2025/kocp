using System;
using System.Collections;
using System.Collections.Generic;
using Kocp.Combat;
using Kocp.WeaponAssets;
using Kocp.WeaponGameplay.Samples;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class WeaponParticleTests
    {
        readonly List<Object> cleanup = new List<Object>();
        readonly Vector3 origin = new Vector3(3000, 100, 3000);
        GameObject Make(string name) { var obj = new GameObject(name); cleanup.Add(obj); return obj; }
        WeaponDefinition Definition()
        {
            var d = ScriptableObject.CreateInstance<WeaponDefinition>(); cleanup.Add(d);
            d.range = 20; d.pellets = 1; return d;
        }
        GameObject Wall(Vector3 offset)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); cleanup.Add(wall);
            wall.layer = 31; wall.transform.position = origin + offset; wall.transform.localScale = new Vector3(4, 4, .2f);
            Physics.SyncTransforms(); return wall;
        }
        GunplayShot Resolve(WeaponDefinition d, Vector3 aimOrigin)
            => new PhysicsWeaponShotWorld { HitMask = 1 << 31, Targets = Array.Empty<DamageableTarget>() }.Resolve(
                new WeaponFireContext(d, origin, aimOrigin, origin + Vector3.forward * 10, 0, 1, 19,
                    spreadRandom: () => 0));

        [Test]
        public void EnvironmentContactKeepsEndpointNormalAndColliderWhileAirHasNoImpact()
        {
            var d = Definition();
            Assert.That(Resolve(d, origin).Pellets[0].HasSurfaceHit, Is.False);
            var wall = Wall(Vector3.forward * 5);
            var pellet = Resolve(d, origin).Pellets[0];
            Assert.That(pellet.HasSurfaceHit, Is.True);
            Assert.That(pellet.SurfaceHit.collider, Is.SameAs(wall.GetComponent<Collider>()));
            Assert.That(Vector3.Distance(pellet.End, origin + Vector3.forward * 4.9f), Is.LessThan(.002f));
            Assert.That(Vector3.Dot(pellet.SurfaceHit.normal, Vector3.back), Is.GreaterThan(.999f));
            Assert.That(pellet.Target, Is.Null);
        }

        [Test]
        public void LethalDamageDisablingTheColliderDoesNotEraseItsSurfaceContact()
        {
            var obj = Wall(Vector3.forward * 5);
            var target = obj.AddComponent<DamageableTarget>(); target.MaximumHealth = 1;
            foreach (var zone in target.Zones) { zone.LocalCenter = Vector3.zero; zone.InnerRadius = 1; zone.OuterRadius = 2; }
            target.ResetTarget(); var collider = obj.GetComponent<Collider>();
            target.Incapacitated += _ => collider.enabled = false;
            var world = new PhysicsWeaponShotWorld { HitMask = 1 << 31, Targets = new[] { target } };
            var shot = world.Resolve(new WeaponFireContext(Definition(), origin, origin, obj.transform.position, 0, 1, 19,
                spreadRandom: () => 0));
            Assert.That(target.Alive, Is.False);
            Assert.That(collider.enabled, Is.False);
            Assert.That(shot.Pellets[0].SurfaceHit.collider, Is.SameAs(collider));
            Assert.That(Vector3.Distance(shot.Pellets[0].End, origin + Vector3.forward * 4.9f), Is.LessThan(.002f));
        }

        [Test]
        public void NearMuzzleObstructionKeepsTheActualContactForEveryPellet()
        {
            var d = Definition(); d.pellets = 7;
            var wall = Wall(Vector3.back * .5f);
            var shot = Resolve(d, origin + Vector3.back);
            Assert.That(shot.Blocked, Is.True);
            foreach (var p in shot.Pellets)
            {
                Assert.That(p.SurfaceHit.collider, Is.SameAs(wall.GetComponent<Collider>()));
                Assert.That(p.End, Is.EqualTo(p.SurfaceHit.point));
            }
        }

        [Test]
        public void MaterialTintAndPropertyBlockAreReadWithoutInstantiatingMaterials()
        {
            var wall = Wall(Vector3.forward * 5);
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")); cleanup.Add(material);
            material.SetColor("_BaseColor", new Color(.18f, .55f, .28f));
            var renderer = wall.GetComponent<Renderer>(); renderer.sharedMaterial = material;
            var hit = Resolve(Definition(), origin).Pellets[0].SurfaceHit;
            using (var sampler = new WeaponSurfaceColors())
            {
                AssertColor(sampler.Resolve(hit), new Color(.18f, .55f, .28f));
                var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", new Color(.8f, .2f, .1f)); renderer.SetPropertyBlock(block);
                AssertColor(sampler.Resolve(hit), new Color(.8f, .2f, .1f));
                Assert.That(renderer.sharedMaterial, Is.SameAs(material));
                Assert.That(sampler.CachedTextures, Is.LessThanOrEqualTo(1));
            }
        }

        [Test]
        public void SeparateCollisionChildFindsTheNearestSiblingSurface()
        {
            var parent = Make("Map prop group");
            var wall = Wall(Vector3.forward * 5); wall.transform.SetParent(parent.transform, true);
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")); cleanup.Add(material);
            material.SetColor("_BaseColor", new Color(.7f, .3f, .1f)); wall.GetComponent<Renderer>().sharedMaterial = material;
            var colliderObject = Make("StaticCollision"); colliderObject.layer = 31; colliderObject.transform.SetParent(parent.transform);
            colliderObject.transform.position = wall.transform.position;
            var collider = colliderObject.AddComponent<BoxCollider>(); collider.size = wall.transform.localScale;
            wall.GetComponent<Collider>().enabled = false; Physics.SyncTransforms();
            Assert.That(collider.Raycast(new Ray(origin, Vector3.forward), out var hit, 10), Is.True);
            using (var sampler = new WeaponSurfaceColors()) AssertColor(sampler.Resolve(hit), new Color(.7f, .3f, .1f));
        }

        [Test]
        public void UnreadableTextureUsesHitUVSubmeshAndTextureScaleOffset()
        {
            var obj = Make("Two color UV surface"); obj.layer = 31; obj.transform.position = origin + Vector3.forward * 5;
            var mesh = new Mesh(); cleanup.Add(mesh);
            mesh.vertices = new[] { new Vector3(-2, -2, 0), new Vector3(-2, 2, 0), new Vector3(2, -2, 0), new Vector3(2, 2, 0) };
            mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.right, Vector2.one };
            mesh.subMeshCount = 2; mesh.SetTriangles(new[] { 0, 1, 2 }, 0); mesh.SetTriangles(new[] { 2, 1, 3 }, 1); mesh.RecalculateBounds();
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var collider = obj.AddComponent<MeshCollider>(); collider.sharedMesh = mesh;
            var a = new Material(Shader.Find("Universal Render Pipeline/Lit")); cleanup.Add(a); a.SetColor("_BaseColor", Color.blue);
            var b = new Material(a); cleanup.Add(b); b.SetColor("_BaseColor", Color.white);
            var texture = new Texture2D(8, 8, TextureFormat.RGBA32, false); cleanup.Add(texture); texture.filterMode = FilterMode.Point;
            var pixels = new Color[64]; for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) pixels[y * 8 + x] = x < 4 ? Color.red : Color.green;
            texture.SetPixels(pixels); texture.Apply(false, true); Assert.That(texture.isReadable, Is.False);
            b.SetTexture("_BaseMap", texture);
            obj.AddComponent<MeshRenderer>().sharedMaterials = new[] { a, b }; Physics.SyncTransforms();
            Assert.That(collider.Raycast(new Ray(origin + new Vector3(1, 1, 0), Vector3.forward), out var hit, 10), Is.True);
            using (var sampler = new WeaponSurfaceColors())
            {
                AssertColor(sampler.Resolve(hit), Color.green);
                b.SetTextureScale("_BaseMap", new Vector2(.1f, 1)); b.SetTextureOffset("_BaseMap", new Vector2(.05f, 0));
                AssertColor(sampler.Resolve(hit), Color.red);
                Assert.That(sampler.CachedTextures, Is.EqualTo(1));
                Assert.That(texture.isReadable, Is.False);
            }
        }

        [Test]
        public void AllWeaponPrefabsHaveOutwardPortsAndParticleAssetsAreReadyForUrp()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<WeaponGameCatalog>("Assets/Game/Weapons/WeaponCatalog.asset");
            foreach (var definition in catalog.weapons)
            {
                var binding = definition.visualPrefab.GetComponent<WeaponAssetBinding>();
                if(!binding.EjectsCasings)
                {
                    Assert.That(binding.EjectionPort,Is.Null,definition.id+" retains cases or has no cartridge");
                    continue;
                }
                Assert.That(binding.EjectionPort, Is.Not.Null, definition.id);
                Assert.That(Vector3.Dot(binding.EjectionPort.forward, binding.transform.right), Is.GreaterThan(.99f), definition.id);
                // Compact pistol ports are closer to the muzzle than rifle ports.
                float minimumSeparation=definition.slot==WeaponSlot.Secondary?.04f:.1f;
                Assert.That(Vector3.Dot(binding.Muzzle.position-binding.EjectionPort.position,binding.transform.forward),
                    Is.GreaterThan(minimumSeparation),definition.id+" port must sit behind the muzzle");
            }
            var library = Resources.Load<WeaponParticleLibrary>(WeaponParticleWorld.ResourcePath);
            Assert.That(library, Is.Not.Null);
            foreach (var ps in new[] { library.MuzzleFlash, library.Casing, library.SurfaceImpact })
            {
                Assert.That(ps.main.playOnAwake, Is.False);
                Assert.That(ps.main.simulationSpace, Is.EqualTo(ParticleSystemSimulationSpace.World));
                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                Assert.That(renderer.mesh, Is.Not.Null); Assert.That(renderer.sharedMaterial, Is.Not.Null);
                Assert.That(ShaderUtil.ShaderHasError(renderer.sharedMaterial.shader), Is.False);
            }
        }

        [Test]
        public void ImpactParticlesLeaveSurfaceInItsColorAndWorldPoolsStayBounded()
        {
            var wall = Wall(Vector3.forward * 5);
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")); cleanup.Add(material);
            material.SetColor("_BaseColor", new Color(.1f, .8f, .2f)); wall.GetComponent<Renderer>().sharedMaterial = material;
            var hit = Resolve(Definition(), origin).Pellets[0].SurfaceHit;
            var world = WeaponParticleWorld.Ensure(); cleanup.Add(world.gameObject); world.Clear();
            var randomState = UnityEngine.Random.state;
            world.PlayImpact(hit, 7);
            Assert.That(UnityEngine.Random.state, Is.EqualTo(randomState), "VFX must not consume global gameplay random state");
            var particles = new ParticleSystem.Particle[world.Impacts.main.maxParticles];
            int count = world.Impacts.GetParticles(particles);
            Assert.That(count, Is.EqualTo(world.Library.ImpactParticles));
            for (int i = 0; i < count; i++)
            {
                Assert.That(Vector3.Dot(particles[i].velocity, hit.normal), Is.GreaterThan(0));
                Assert.That(Vector3.Dot(particles[i].position - hit.point, hit.normal), Is.GreaterThan(0));
                Assert.That(particles[i].startColor.g, Is.GreaterThan(particles[i].startColor.r * 4));
            }
            var shot = new WeaponShot("test", origin, origin + Vector3.forward, false);
            for (uint i = 0; i < 400; i++) world.PlayShot(shot, null, null, i);
            Assert.That(world.GetComponentsInChildren<ParticleSystem>().Length, Is.EqualTo(3));
            Assert.That(world.Casings.particleCount, Is.LessThanOrEqualTo(world.Casings.main.maxParticles));
            Assert.That(world.MuzzleFlash.particleCount, Is.LessThanOrEqualTo(world.MuzzleFlash.main.maxParticles));
            world.transform.position = Vector3.one * 50;
            world.Impacts.GetParticles(particles);
            Assert.That(Vector3.Distance(particles[0].position, hit.point), Is.LessThan(.02f));
            // EditMode does not dispatch MonoBehaviour lifecycle callbacks; exercise Clear directly here.
            world.Clear();
            Assert.That(world.Casings.particleCount + world.Impacts.particleCount + world.MuzzleFlash.particleCount, Is.Zero);
            world.PlayShot(shot, null, null, 9);
            Assert.That(world.Casings.particleCount, Is.EqualTo(1));
            world.Casings.Simulate(3, true, false); Assert.That(world.Casings.particleCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ShotgunPlaysOneFlashAndCasingAndRejectedFirePlaysNothing()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
            yield return new EnterPlayMode(); Time.captureDeltaTime = 1f / 60; yield return null;
            var demo = Object.FindFirstObjectByType<WeaponInteractionDemo>(); demo.KeyboardControls = false; demo.Player.SetControlsEnabled(false);
            foreach (var station in demo.Stations) { station.Automatic = false; station.Weapons.ClearCommand(); }
            var weapons = demo.Player.Weapons;
            weapons.RequestEquip(Array.FindIndex(weapons.Catalog.weapons, d => d.id == "bm4"));
            for (int i = 0; i < 45; i++) yield return null;
            var world = WeaponParticleWorld.Ensure(); world.Clear();
            int before = world.ShotsPlayed;
            weapons.SetCommand(true, true, false, demo.PracticeTargets[1].ZoneCenter(1));
            weapons.Tick(.01f); // Semi-auto presses are latched by Update before LateUpdate fires.
            Assert.That(weapons.ProcessFire(), Is.True);
            weapons.ClearCommand();
            Assert.That(weapons.LastShot.Pellets.Length, Is.EqualTo(7));
            Assert.That(world.ShotsPlayed, Is.EqualTo(before + 1));
            Assert.That(world.MuzzleFlash.particleCount, Is.EqualTo(1));
            Assert.That(world.Casings.particleCount, Is.EqualTo(1));
            Assert.That(weapons.ProcessFire(), Is.False);
            weapons.ToggleHolster(); weapons.Tick(1);
            weapons.SetCommand(true, true, false, weapons.InputAimPoint); weapons.Tick(.01f);
            Assert.That(weapons.Holstered, Is.True);
            Assert.That(weapons.ProcessFire(), Is.False);
            Assert.That(world.ShotsPlayed, Is.EqualTo(before + 1));
            world.enabled = false;
            Assert.That(world.Casings.particleCount + world.Impacts.particleCount + world.MuzzleFlash.particleCount, Is.Zero);
            world.enabled = true;
            world.gameObject.SetActive(false); world.gameObject.SetActive(true);
            world.PlayShot(new WeaponShot("lifecycle", Vector3.up, Vector3.forward, false), null, null, 9);
            Assert.That(world.Casings.particleCount, Is.EqualTo(1));
            world.Casings.Simulate(3, true, false); Assert.That(world.Casings.particleCount, Is.Zero);
            weapons.ClearCommand(); Time.captureDeltaTime = 0;
            yield return new ExitPlayMode();
        }

        static void AssertColor(Color actual, Color expected)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(.035f));
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(.035f));
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(.035f));
        }
        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.captureDeltaTime = 0; Time.timeScale = 1;
            if (Application.isPlaying) yield return new ExitPlayMode();
            foreach (var obj in cleanup) if (obj) Object.DestroyImmediate(obj); cleanup.Clear();
            if (WeaponParticleWorld.Current) Object.DestroyImmediate(WeaponParticleWorld.Current.gameObject);
        }
    }
}
