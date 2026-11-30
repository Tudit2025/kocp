using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.ProceduralAnimation.Tests
{
    public sealed class KneelingPoseTests
    {
        sealed class Ground : IGroundProbe
        {
            public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact)
            { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; }
        }
        static AnimationInput Crouch => new AnimationInput { Grounded = true, Crouch = 1, Weapon = 1, AimPoint = new Vector3(0, 1.1f, 10) };
        static GameObject Actor(out ProceduralAnimator animation, bool left = false, float scale = 1)
        {
            var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/ProceduralAnimation/Prefabs/Prototype02_Tactical.prefab"));
            animation = actor.GetComponent<ProceduralAnimator>(); animation.Profile = Object.Instantiate(animation.Profile);
            animation.Profile.Settings.Kneeling.LeftKneeDown = left;
            actor.transform.localScale = Vector3.one * scale;
            animation.Initialize(new Ground()); return actor;
        }
        static void Cleanup(GameObject actor, ProceduralAnimator animation)
        { var profile = animation.Profile; Object.DestroyImmediate(actor); Object.DestroyImmediate(profile); }
        static void Tick(ProceduralAnimator animation, AnimationInput input, int frames)
        { for (int i = 0; i < frames; i++) animation.Evaluate(input, 1f / 60); }

        [TestCase(false, 1f)] [TestCase(true, 1f)] [TestCase(false, 1.5f)]
        public void StationaryCrouchPlacesOneKneeOnGroundAndTheOtherFootForward(bool left, float scale)
        {
            var actor = Actor(out var animation, left, scale); var mesh = new Mesh();
            try
            {
                Tick(animation, Crouch, 150);
                var rig = animation.Rig; var pose = animation.CurrentPose;
                Transform knee = rig[left ? BoneId.LeftLowerLeg : BoneId.RightLowerLeg].Transform;
                Transform otherKnee = rig[left ? BoneId.RightLowerLeg : BoneId.LeftLowerLeg].Transform;
                Transform frontFoot = rig[left ? BoneId.RightFoot : BoneId.LeftFoot].Transform;
                Transform rearFoot = rig[left ? BoneId.LeftFoot : BoneId.RightFoot].Transform;
                Assert.That(pose.KneeContactWeight, Is.EqualTo(1));
                Assert.That(Vector3.Distance(knee.position, pose.KneeContact), Is.LessThan(.004f * scale));
                Assert.That(knee.position.y / scale, Is.InRange(.05f, .085f));
                Assert.That(otherKnee.position.y / scale, Is.GreaterThan(.35f));
                Assert.That(frontFoot.position.z - rearFoot.position.z, Is.GreaterThan(.65f * scale));
                Assert.That(frontFoot.position.y / scale, Is.EqualTo(.105f).Within(.004f));
                actor.GetComponentInChildren<SkinnedMeshRenderer>().BakeMesh(mesh);
                float minimum = float.PositiveInfinity;
                foreach (var vertex in mesh.vertices) { Assert.That(AnimationMath.Finite(vertex)); minimum = Mathf.Min(minimum, vertex.y); }
                Assert.That(minimum, Is.GreaterThan(-.018f), "Knee, toes or foot penetrated the floor.");
            }
            finally { Object.DestroyImmediate(mesh); Cleanup(actor, animation); }
        }
        [Test]
        public void StartingCrouchMovementReleasesKneeAndReturnsToReachableGait()
        {
            var actor = Actor(out var animation);
            try
            {
                var input = Crouch; Tick(animation, input, 150);
                Vector3 lastFoot = animation.Rig[BoneId.RightFoot].Transform.position;
                input.Velocity = Vector3.forward * .65f;
                float largestStep = 0;
                for (int i = 0; i < 150; i++)
                {
                    actor.transform.position += input.Velocity / 60;
                    var pose = animation.Evaluate(input, 1f / 60);
                    Vector3 foot = animation.Rig[BoneId.RightFoot].Transform.position;
                    largestStep = Mathf.Max(largestStep, Vector3.Distance(lastFoot, foot)); lastFoot = foot;
                    Assert.That(pose.KneeContactWeight, Is.Zero);
                    Assert.That(Vector3.Distance(foot, pose.RightFoot.Position), Is.LessThan(.006f));
                }
                Assert.That(largestStep, Is.LessThan(.12f), "A foot snapped when gait regained ownership.");
                Assert.That(animation.CurrentPose.KneelWeight, Is.Zero);
                Assert.That(animation.CurrentPose.Crouch, Is.GreaterThan(.99f));
                input.Velocity = Vector3.zero; Tick(animation, input, 150);
                Assert.That(animation.CurrentPose.KneeContactWeight, Is.EqualTo(1));
            }
            finally { Cleanup(actor, animation); }
        }
        [Test]
        public void StandingOrTeleportingDoesNotRetainOldKneeContact()
        {
            var actor = Actor(out var animation);
            try
            {
                var standing = Crouch; standing.Crouch = 0; Tick(animation, standing, 150);
                float standingHeight = animation.Rig[BoneId.Hips].Transform.position.y;
                Tick(animation, Crouch, 150);
                actor.transform.position = new Vector3(20, 0, 0);
                animation.Evaluate(Crouch, 1f / 60);
                Assert.That(animation.CurrentPose.KneeContactWeight, Is.Zero);
                Assert.That(animation.Rig[BoneId.Hips].Transform.position.x, Is.GreaterThan(19));
                Tick(animation, Crouch, 150);
                Tick(animation, standing, 150);
                Assert.That(animation.CurrentPose.KneelWeight, Is.Zero);
                Assert.That(animation.Rig[BoneId.Hips].Transform.position.y, Is.EqualTo(standingHeight).Within(.015f), "Return to the configured ready stance height");
            }
            finally { Cleanup(actor, animation); }
        }
    }
}
