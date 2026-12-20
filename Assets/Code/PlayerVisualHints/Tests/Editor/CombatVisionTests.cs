using System.Collections.Generic;
using System.Reflection;
using Kocp.Combat;
using Kocp.PlayerVisualHints.Combat;
using Kocp.PlayerVisualHints.Vision;
using NUnit.Framework;
using UnityEngine;

namespace Kocp.PlayerVisualHints.Tests
{
    public sealed class CombatVisionTests
    {
        readonly List<GameObject> objects = new List<GameObject>();
        readonly Vector3 feet = new Vector3(2000, 0, 2000);
        ScreenSpaceVisionHint vision;
        CombatVisionPresentation characters;
        DamageableTarget target;
        Renderer body;
        static void Lifecycle(MonoBehaviour component, string method) => component.GetType()
            .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(component, null);
        GameObject Make(string name)
        {
            var obj = new GameObject(name); objects.Add(obj); obj.layer = 30; return obj;
        }
        [SetUp] public void Setup()
        {
            var player = Make("Observer"); player.transform.position = feet;
            player.AddComponent<CombatAffiliation>().Team = 0;
            var camera = Make("Camera").AddComponent<Camera>(); camera.orthographic = true;
            camera.transform.SetPositionAndRotation(feet + Vector3.up * 15, Quaternion.Euler(90, 0, 0));
            vision = Make("Vision").AddComponent<ScreenSpaceVisionHint>();
            vision.ViewCamera = camera; vision.IgnoreRoot = player.transform; vision.OccluderLayers = 1 << 30;
            characters = vision.gameObject.AddComponent<CombatVisionPresentation>(); characters.Bind(vision);
            var actor = Make("Target"); actor.transform.position = feet + Vector3.forward * 6;
            actor.AddComponent<CombatAffiliation>().Team = 1;
            target = actor.AddComponent<DamageableTarget>();
            // Plain EditMode tests do not invoke the runtime registration callbacks.
            Lifecycle(target, "OnEnable");
            var mesh = GameObject.CreatePrimitive(PrimitiveType.Cube); mesh.layer = 30;
            mesh.transform.SetParent(actor.transform, false); mesh.transform.localPosition = Vector3.up;
            mesh.transform.localScale = new Vector3(.4f, 2, .4f); body = mesh.GetComponent<Renderer>();
        }
        void Present() => vision.Present(new PlayerVisualState(feet));
        GameObject Wall(float x = 0, float width = 4)
        {
            var wall = Make("Wall"); wall.transform.position = feet + new Vector3(x, 1.5f, 3);
            wall.AddComponent<BoxCollider>().size = new Vector3(width, 3, .5f); return wall;
        }
        [TearDown] public void Cleanup()
        {
            if (vision) vision.ReleaseResources();
            if (target) Lifecycle(target, "OnDisable");
            for (int i = objects.Count - 1; i >= 0; i--) if (objects[i]) Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }
        [Test] public void RangeConeAndMovingWallsSuppressBodyAndHighlightsImmediately()
        {
            Present(); Assert.That(body.forceRenderingOff, Is.False, "Own colliders do not hide the actor");
            target.transform.position = feet + Vector3.forward * 15; Present(); Assert.That(characters.IsVisible(target), Is.True);
            target.transform.position += Vector3.forward * .01f; Present(); Assert.That(body.forceRenderingOff, Is.True);
            Assert.That(vision.Highlights, Is.Empty);
            target.transform.position = feet - Vector3.forward * 6; Present(); Assert.That(body.forceRenderingOff, Is.True);
            target.transform.position = feet + Vector3.forward * 6;
            var wall = Wall(); Present(); Assert.That(body.forceRenderingOff, Is.True);
            wall.transform.position += Vector3.right * 5; Present(); Assert.That(body.forceRenderingOff, Is.False);
            wall.transform.position -= Vector3.right * 5;
            Assert.That(characters.CanSeeNow(target), Is.False, "Crosshair checks current walls before the next presentation tick");
            Present(); Assert.That(body.forceRenderingOff, Is.True);
            Assert.That(target.enabled && target.gameObject.activeInHierarchy, Is.True, "Gameplay remains active");
        }
        [Test] public void PartialExposureGetsFactionHighlightButFullyHiddenActorNeverDoes()
        {
            var wall = Wall(.55f, 1); Present();
            Assert.That(body.forceRenderingOff, Is.False);
            Assert.That(vision.Highlights.Count, Is.EqualTo(1)); Assert.That(vision.Highlights[0].Friendly, Is.False);
            target.GetComponent<CombatAffiliation>().Team = 0; Present();
            Assert.That(vision.Highlights[0].Friendly, Is.True);
            wall.GetComponent<BoxCollider>().size = new Vector3(4, 3, .5f); Present();
            Assert.That(vision.Highlights, Is.Empty); Assert.That(body.forceRenderingOff, Is.True);
        }
        [Test] public void RearEnemiesAppearOnlyInsideTheUnobstructedRearArc()
        {
            target.transform.position = feet + Vector3.back * 1.9f; Present();
            Assert.That(body.forceRenderingOff, Is.False); Assert.That(characters.CanSeeNow(target), Is.True);
            target.transform.position = feet + Vector3.back * 2.1f; Present();
            Assert.That(body.forceRenderingOff, Is.True); Assert.That(vision.Highlights, Is.Empty);
            vision.RearViewDistance = 3; Present(); Assert.That(body.forceRenderingOff, Is.False);
            var wall = Wall(); wall.transform.position = feet + new Vector3(0, 1.5f, -.9f);
            Assert.That(characters.CanSeeNow(target), Is.False, "The crosshair must not identify the enemy through rear cover");
            Present(); Assert.That(body.forceRenderingOff, Is.True); Assert.That(vision.Highlights, Is.Empty);
            wall.SetActive(false); Present(); Assert.That(body.forceRenderingOff, Is.False);
            vision.RearViewDistance = 0; Present(); Assert.That(body.forceRenderingOff, Is.True);
        }
        [Test] public void HidingOrDisablingRestoresOriginalRendererStateAndLateEquipmentIsSuppressed()
        {
            body.enabled = false; body.forceRenderingOff = true;
            target.transform.position = feet + Vector3.forward * 20; Present(); vision.Hide();
            Assert.That(body.forceRenderingOff, Is.True); Assert.That(body.enabled, Is.False);
            body.enabled = true; body.forceRenderingOff = false; Present();
            var weapon = GameObject.CreatePrimitive(PrimitiveType.Cube); weapon.transform.SetParent(target.transform, false);
            Present(); Assert.That(weapon.GetComponent<Renderer>().forceRenderingOff, Is.True);
            characters.enabled = false; Lifecycle(characters, "OnDisable");
            Assert.That(body.forceRenderingOff, Is.False); Assert.That(weapon.GetComponent<Renderer>().forceRenderingOff, Is.False);
            characters.enabled = true; Lifecycle(characters, "OnEnable"); Present(); Assert.That(body.forceRenderingOff, Is.True);
            target.enabled = false; Lifecycle(target, "OnDisable"); Present(); Assert.That(body.forceRenderingOff, Is.False);
        }
    }
}
