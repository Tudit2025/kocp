using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class RecoilFeedbackTests
    {
        readonly List<Object> cleanup = new List<Object>();
        [TearDown] public void Cleanup() { foreach (var item in cleanup) if (item) Object.DestroyImmediate(item); cleanup.Clear(); }
        WeaponDefinition Definition(float recoil = .12f)
        {
            var definition = ScriptableObject.CreateInstance<WeaponDefinition>(); cleanup.Add(definition);
            definition.recoilPerShot = recoil; return definition;
        }
        static WeaponState Aimed(WeaponDefinition definition)
        {
            var state = new WeaponState(definition); state.SetAccuracyState(WeaponAccuracyState.Aimed); state.RecoverGunplay(10); return state;
        }
        [Test]
        public void AimJitterScalesWithRecoilAndPreShotAccuracyAndIsSeeded()
        {
            var definition = Definition(); var accurate = Aimed(definition); var repeat = Aimed(definition);
            var unaimed = new WeaponState(definition); var suppressed = Aimed(definition);
            accurate.AddGunplayImpulse(Vector3.up, 31234); repeat.AddGunplayImpulse(Vector3.up, 31234);
            unaimed.AddGunplayImpulse(Vector3.up, 31234); suppressed.AddGunplayImpulse(Vector3.up, 31234, .3f);
            Assert.That(accurate.RecoilOffset, Is.EqualTo(repeat.RecoilOffset));
            Assert.That(Mathf.Abs(accurate.RecoilOffset.x), Is.GreaterThan(.0001f), "Kick has lateral variation too");
            Assert.That(unaimed.RecoilOffset.magnitude, Is.GreaterThan(accurate.RecoilOffset.magnitude));
            Assert.That(suppressed.RecoilOffset.magnitude, Is.GreaterThan(unaimed.RecoilOffset.magnitude));
            var heavy = Aimed(Definition(.26f)); heavy.AddGunplayImpulse(Vector3.up, 31234);
            Assert.That(heavy.RecoilOffset.magnitude, Is.GreaterThan(accurate.RecoilOffset.magnitude));
            for (uint i = 0; i < 200; i++) { heavy.AddGunplayImpulse(Vector3.up, i + 1); Assert.That(heavy.RecoilOffset.magnitude, Is.LessThanOrEqualTo(.08001f)); }
            heavy.RecoverGunplay(.2f); Assert.That(heavy.RecoilOffset, Is.EqualTo(Vector3.zero));
            Assert.That(WeaponRecoilMath.ClampScreenOffset(new Vector2(500, 500), 900).magnitude, Is.EqualTo(5).Within(.0001f));
        }
        [TestCase(false)][TestCase(true)]
        public void AcceptedShotShakesOnlyRenderedCameraAndRestoresItsProjection(bool orthographic)
        {
            var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Weapons/Player_Weapons.prefab")); cleanup.Add(actor);
            var weapons = actor.GetComponent<GameWeaponController>(); weapons.Initialize();
            if (weapons.Combatant) weapons.Combatant.ResetTarget();
            var cameraObject = new GameObject("Recoil camera"); cleanup.Add(cameraObject);
            var view = cameraObject.AddComponent<Camera>(); view.orthographic = orthographic;
            view.pixelRect = new Rect(0, 0, 1440, 900);
            var feedback = cameraObject.AddComponent<WeaponCameraRecoil>(); feedback.Bind(weapons);
            var target = new Vector3(0, 1, 10);
            weapons.SetCommand(true, true, true, target); weapons.Tick(0);
            Assert.That(weapons.ProcessFire(), Is.False); Assert.That(feedback.OffsetPixels, Is.EqualTo(Vector2.zero));
            weapons.SetCommand(false, false, false, target); weapons.Tick(0);
            weapons.SetCommand(true, true, false, target); weapons.Tick(0);
            Assert.That(weapons.ProcessFire(), Is.True);
            Assert.That(feedback.OffsetPixels.magnitude, Is.GreaterThan(0).And.LessThanOrEqualTo(3));
            feedback.Bind(weapons); // The input adapter refreshes the same binding each frame.
            Matrix4x4 clean = view.projectionMatrix; var ray = view.ScreenPointToRay(new Vector3(800, 420));
            Vector3 before = view.WorldToScreenPoint(target); Vector3 position = view.transform.position;
            feedback.ApplyRenderOffset(); feedback.ApplyRenderOffset();
            Assert.That(Vector2.Distance(view.WorldToScreenPoint(target), before), Is.GreaterThan(0).And.LessThanOrEqualTo(3.001f));
            Assert.That(view.transform.position, Is.EqualTo(position));
            feedback.RestoreProjection();
            Assert.That(view.projectionMatrix, Is.EqualTo(clean));
            Assert.That(view.ScreenPointToRay(new Vector3(800, 420)).direction, Is.EqualTo(ray.direction));
            if (orthographic) view.orthographicSize *= .8f; else view.fieldOfView += 10;
            Assert.That(view.projectionMatrix, Is.Not.EqualTo(clean), "Recoil must not freeze zoom or FOV after the first shot");
            var custom = view.projectionMatrix; custom.m02 += .15f; view.projectionMatrix = custom;
            feedback.ApplyRenderOffset(); feedback.RestoreProjection();
            Assert.That(view.projectionMatrix, Is.EqualTo(custom), "An existing custom frustum is preserved");
            view.ResetProjectionMatrix(); clean = view.projectionMatrix;
            for (int i = 0; i < 120; i++)
            {
                weapons.Tick(.12f); weapons.ProcessFire(); feedback.Tick(1f / 120);
                Assert.That(feedback.OffsetPixels.magnitude, Is.LessThanOrEqualTo(3.00001f));
            }
            feedback.Tick(.2f); Assert.That(feedback.OffsetPixels, Is.EqualTo(Vector2.zero));
            weapons.Tick(1); weapons.ProcessFire(); feedback.ApplyRenderOffset(); feedback.enabled = false;
            // EditMode does not dispatch lifecycle callbacks for ordinary runtime behaviours.
            typeof(WeaponCameraRecoil).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(feedback, null);
            Assert.That(view.projectionMatrix, Is.EqualTo(clean)); Assert.That(feedback.Source, Is.Null);
        }
    }
}
