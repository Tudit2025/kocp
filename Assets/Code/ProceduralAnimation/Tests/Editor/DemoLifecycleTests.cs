using Kocp.CharacterMotion;
using System.Collections;
using Kocp.ProceduralAnimation.Samples;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kocp.ProceduralAnimation.Tests
{
    public sealed class DemoLifecycleTests
    {
        [UnityTest]
        public IEnumerator DemoRunsAllActionsAndMotorUsesActualDisplacement()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var fixture = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/ProceduralAnimation/Prefabs/Prototype03_Tactical.prefab"));
            fixture.name = "Player";
            if (!fixture.GetComponent<CharacterMotor>()) fixture.AddComponent<CharacterMotor>();
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = Vector3.down * .1f; floor.transform.localScale = new Vector3(30, .2f, 30);
            yield return new EnterPlayMode();
            Time.captureDeltaTime = 1f / 60;
            yield return null;
            var player = GameObject.Find("Player");
            var input = player.GetComponent<TacticalDemoInput>(); if (input) input.enabled = false;
            var animation = player.GetComponent<ProceduralAnimator>(); animation.StateSource = null;
            var motor = player.GetComponent<CharacterMotor>();
            Vector3 previous = player.transform.position;
            motor.SetCommand(Vector3.left, Vector3.forward, false, false);
            for (int i = 0; i < 45; i++)
            {
                animation.SetInput(new AnimationInput { Velocity = motor.Velocity, Grounded = motor.Grounded, Weapon = 1,
                    AimPoint = player.transform.position + new Vector3(0, 1.3f, 10) });
                yield return null;
            }
            Assert.That(Vector3.Distance(player.transform.position, previous), Is.GreaterThan(.4));
            Assert.That(motor.Velocity.x, Is.LessThan(-.5));
            Assert.That(motor.Grounded);
            motor.SetCommand(Vector3.zero, Vector3.forward, false, true);
            for (int i = 0; i < 60; i++)
            {
                animation.SetInput(new AnimationInput { Grounded = motor.Grounded, Crouch = motor.Crouch, AimPoint = Vector3.forward * 10 });
                yield return null;
            }
            Assert.That(motor.Crouch, Is.GreaterThan(.99));
            Assert.That(animation.CurrentPose.Crouch, Is.GreaterThan(.99));
            foreach (var showcase in Object.FindObjectsByType<ActionShowcase>(FindObjectsSortMode.None))
                Assert.That(showcase.Animation.CurrentPose, Is.Not.Null);
            // Disable/re-enable must relinquish and reacquire pose ownership without recapturing a posed rig.
            animation.enabled = false;
            Assert.That(animation.Rig.Animator.enabled);
            animation.enabled = true;
            yield return null;
            Assert.That(animation.Rig.Animator.enabled, Is.False);
            Time.captureDeltaTime = 0;
            yield return new ExitPlayMode();
        }
    }
}
