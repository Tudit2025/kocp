using Kocp.CharacterMotion;
using Kocp.Combat;
using System.Collections;
using Kocp.ProceduralAnimation;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class RagdollLifecycleTests
    {
        [UnityTest] public IEnumerator InitializedPlayerCloneRetainsOneIndependentPhysicsRig()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
            yield return new EnterPlayMode();
            yield return null; yield return null;
            var source = GameObject.Find("Player"); source.SetActive(false);
            var clone = Object.Instantiate(source); clone.SetActive(true);
            yield return null;
            var rig = clone.GetComponent<HumanoidRagdoll>();
            Assert.That(rig.Bodies.Count, Is.EqualTo(15));
            Assert.That(clone.GetComponentsInChildren<Rigidbody>(true).Length, Is.EqualTo(15));
            Assert.That(rig.Bodies[0], Is.Not.SameAs(source.GetComponent<HumanoidRagdoll>().Bodies[0]));
            Assert.That(clone.GetComponentsInChildren<Kocp.WeaponAssets.WeaponAssetBinding>(true).Length,
                Is.EqualTo(source.GetComponentsInChildren<Kocp.WeaponAssets.WeaponAssetBinding>(true).Length), "Cloning must not duplicate initialized weapon visuals.");
            Assert.That(rig.Activate(), Is.True); rig.ResetToAnimation();
            Assert.That(rig.IsRagdoll, Is.False);
            Object.Destroy(clone); source.SetActive(true);
            yield return new ExitPlayMode();
        }
        [UnityTest] public IEnumerator ParkPlayerInheritsRagdollFromSharedPrefab()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ParkPrototype03.unity");
            yield return new EnterPlayMode();
            Time.captureDeltaTime=1f/60; yield return null; yield return null;
            var weapons=Object.FindFirstObjectByType<GameWeaponController>(); Assert.That(weapons,Is.Not.Null);
            var ragdoll=weapons.GetComponent<HumanoidRagdoll>(); Assert.That(ragdoll,Is.Not.Null);
            var target=weapons.Combatant; float initial=weapons.Animation.Rig[BoneId.Chest].Transform.position.y;
            target.ApplyHit(HitZone.UpperChest,target.Health+target.Armor+1,5,-weapons.transform.forward);
            for(int i=0;i<150;i++)yield return null;
            Assert.That(ragdoll.IsRagdoll,Is.True); Assert.That(weapons.enabled,Is.False);
            Assert.That(weapons.Animation.Rig[BoneId.Chest].Transform.position.y,Is.LessThan(initial-.15f));
            target.ResetTarget(); yield return null;
            Assert.That(ragdoll.IsRagdoll,Is.False); Assert.That(weapons.enabled,Is.True);
            Time.captureDeltaTime=0; yield return new ExitPlayMode();
        }
        [UnityTest] public IEnumerator LiveCharacterFallsAndPoolReuseRestoresControl()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
            yield return new EnterPlayMode();
            Time.captureDeltaTime=1f/60;
            yield return null; yield return null;
            var actor=GameObject.Find("Player"); var animation=actor.GetComponent<ProceduralAnimator>();
            var ragdoll=actor.GetComponent<HumanoidRagdoll>(); var weapons=actor.GetComponent<GameWeaponController>();
            var motor=actor.GetComponent<CharacterMotor>(); var target=weapons.Combatant;
            Assert.That(ragdoll.Bodies.Count,Is.EqualTo(15));
            Vector3 root=actor.transform.position; int shots=weapons.State.ShotCount;
            Assert.That(weapons.State.TryFire(200,true),Is.True); shots=weapons.State.ShotCount;
            Assert.That(weapons.RequestReload(),Is.True);
            target.ApplyHit(HitZone.UpperChest,target.Health+target.Armor+1,5,Vector3.back);
            Assert.That(weapons.IsReloading,Is.False,"Real OnDisable must interrupt reload");
            animation.enabled=false;
            Assert.That(animation.Rig.Animator.enabled,Is.False,"Native Animator must not reactivate during physics ownership");
            animation.enabled=true;
            for(int i=0;i<150;i++)yield return null;
            Assert.That(ragdoll.IsRagdoll,Is.True); Assert.That(animation.Rig[BoneId.Chest].Transform.position.y,Is.LessThan(.65f));
            Assert.That(Vector3.Distance(root,actor.transform.position),Is.LessThan(.01f));
            Assert.That(weapons.State.ShotCount,Is.EqualTo(shots)); Assert.That(motor.enabled,Is.False);
            bool leftSlotIsAnatomicalLeft=animation.Rig[BoneId.LeftUpperArm].ModelPosition.x<animation.Rig[BoneId.RightUpperArm].ModelPosition.x;
            Assert.That(Vector3.Distance(weapons.Equipped.PrimaryGrip.position,animation.Rig[leftSlotIsAnatomicalLeft?BoneId.RightHand:BoneId.LeftHand].Transform.position),Is.LessThan(.05f));
            actor.SetActive(false); target.ResetTarget(); actor.SetActive(true);
            yield return null; yield return null;
            Assert.That(target.Alive,Is.True); Assert.That(ragdoll.IsRagdoll,Is.False); Assert.That(animation.PhysicsOwnsPose,Is.False);
            Assert.That(motor.enabled,Is.True); Assert.That(weapons.enabled,Is.True);
            Assert.That(animation.Rig[BoneId.Chest].Transform.position.y,Is.GreaterThan(.9f));
            Assert.That(actor.GetComponentsInChildren<Rigidbody>().Length,Is.EqualTo(15));
            Time.captureDeltaTime=0;
            yield return new ExitPlayMode();
        }
    }
}
