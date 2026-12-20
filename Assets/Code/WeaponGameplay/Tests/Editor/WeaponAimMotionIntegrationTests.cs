using Kocp.PlayerVisualHints.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class WeaponAimMotionIntegrationTests
    {
        GameObject actor,viewObject;
        [TearDown] public void Cleanup(){if(actor)Object.DestroyImmediate(actor);if(viewObject)Object.DestroyImmediate(viewObject);}
        [Test]
        public void CharacterSamplesActualWeaponForwardBeforeFireAndSharesAngleWithCrosshair()
        {
            actor=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Weapons/Player_Weapons.prefab"));
            actor.transform.position=new Vector3(2000,0,2000);
            var weapons=actor.GetComponent<GameWeaponController>();weapons.Initialize();
            if(weapons.Combatant)weapons.Combatant.ResetTarget();
            Vector3 aim=actor.transform.position+new Vector3(0,1,10);
            weapons.SetCommand(false,false,false,aim,aiming:true);weapons.Tick(10);
            weapons.Equipped.transform.rotation=Quaternion.identity;weapons.SampleAimMotion(1f/60);
            Assert.That(weapons.State.AimAngularSpeed,Is.Zero);
            weapons.Equipped.transform.rotation=Quaternion.Euler(45,0,0);weapons.SampleAimMotion(1f/60);
            Assert.That(weapons.State.AimAngularSpeed,Is.Zero,"Lowering the barrel does not count as left/right turning");
            Assert.That(weapons.SpreadHalfAngleDegrees,Is.EqualTo(weapons.State.Definition.aimedHalfAngleDegrees).Within(.00001f));
            weapons.Equipped.transform.rotation=Quaternion.Euler(0,3,0);weapons.SampleAimMotion(1f/60);
            Assert.That(weapons.State.AimAngularSpeed,Is.EqualTo(180).Within(.01f));
            Assert.That(weapons.SpreadHalfAngleDegrees,Is.GreaterThan(weapons.State.Definition.aimedHalfAngleDegrees));
            viewObject=new GameObject("Angular precision view");var camera=viewObject.AddComponent<Camera>();
            camera.transform.position=actor.transform.position+new Vector3(0,4,-8);camera.transform.LookAt(aim);
            var source=viewObject.AddComponent<WeaponPlayerVisualSource>();source.Weapons=weapons;source.ViewCamera=camera;
            source.TryGetVisualState(out var state);
            float before=weapons.SpreadHalfAngleDegrees;
            Assert.That(state.Crosshair.Value.SpreadHalfAngleDegrees,Is.EqualTo(before).Within(.00001f));
            weapons.SetCommand(true,true,false,aim,aiming:true);weapons.Tick(0);
            Assert.That(weapons.ProcessFire(),Is.True);
            Assert.That(weapons.LastShot.SpreadHalfAngleDegrees,Is.EqualTo(state.Crosshair.Value.SpreadHalfAngleDegrees).Within(.00001f));
            weapons.ClearCommand();weapons.Tick(10);weapons.SampleAimMotion(1f/60);
            Assert.That(weapons.State.AimAngularSpeed,Is.Zero);float stopped=weapons.SpreadHalfAngleDegrees;
            weapons.Tick(.1f);Assert.That(weapons.SpreadHalfAngleDegrees,Is.LessThan(stopped));
            weapons.RequestEquip((weapons.CurrentIndex+1)%weapons.Runtime.Count);weapons.Tick(3);
            weapons.Equipped.transform.rotation=Quaternion.Euler(0,170,0);weapons.SampleAimMotion(1f/60);
            Assert.That(weapons.State.AimAngularSpeed,Is.Zero,"Switching starts a fresh rotation sample");
            weapons.ToggleHolster();weapons.SampleAimMotion(1f/60);
            weapons.Equipped.transform.rotation=Quaternion.Euler(0,-50,0);weapons.ToggleHolster();weapons.SampleAimMotion(1f/60);
            Assert.That(weapons.State.AimAngularSpeed,Is.Zero,"Re-raising a holstered gun cannot reuse an old pose");
        }
    }
}
