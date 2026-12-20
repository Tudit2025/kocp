using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.ProceduralAnimation.Tests
{
    public sealed class LegReachRegressionTests
    {
        sealed class Ground : IGroundProbe
        {
            readonly float slope;
            public Ground(float slope = 0) { this.slope = slope; }
            public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact)
            { contact = new GroundContact(new Vector3(p.x, p.z * slope, p.z), new Vector3(0, 1, -slope)); return true; }
        }
        GameObject actor;
        ProceduralAnimator animation;
        AnimationProfile profile;
        [TearDown] public void Cleanup() { Object.DestroyImmediate(actor); Object.DestroyImmediate(profile); }
        void Create(float scale = 1, float slope = 0)
        {
            actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/ProceduralAnimation/Prefabs/Prototype03_Tactical.prefab"));
            actor.transform.localScale = Vector3.one * scale;
            animation = actor.GetComponent<ProceduralAnimator>(); animation.AutomaticEvaluation = false;
            profile = Object.Instantiate(animation.Profile); animation.Profile = profile;
            animation.Initialize(new Ground(slope));
        }
        [Test] public void ExhaustedLegReleasesBeforeItsScheduledPhaseWithoutRestartingTheClock()
        {
            Create(); var m = animation.Rig.CreateMetrics(); var settings = new AnimationSettings();
            var gait = new GaitPlanner(m, settings, new Ground());
            var frame = new CharacterFrame(Vector3.zero, Quaternion.identity);
            // The left ankle is laterally beyond this skeleton's workspace, even though it is
            // not trailing. A timer or a fixed rear-distance rule alone cannot detect this.
            gait.AdoptFeet(frame, new LimbTarget(new Vector3(.58f, m.LeftAnkle.y, 0), Quaternion.identity, Vector3.forward, true),
                new LimbTarget(new Vector3(m.RightAnkle.x, m.RightAnkle.y, 0), Quaternion.identity, Vector3.forward, true), false);
            var input = new AnimationInput { Grounded = true, Velocity = Vector3.forward * 1.25f };
            gait.Tick(frame, input, 1f / 60);
            Assert.That(gait.Phase, Is.Zero); Assert.That(gait.Left.Planted, Is.False, "Release must precede the nominal left swing phase");
            gait.Tick(new CharacterFrame(input.Velocity / 60, Quaternion.identity), input, 1f / 60);
            float phase = gait.Phase, progress = gait.LeftSwing;
            Assert.That(phase, Is.InRange(.001f, .04f)); Assert.That(progress, Is.GreaterThan(0));
            gait.Tick(new CharacterFrame(input.Velocity * 2 / 60, Quaternion.identity), input, 1f / 60);
            Assert.That(gait.Phase, Is.GreaterThan(phase)); Assert.That(gait.LeftSwing, Is.GreaterThan(progress), "Early swing must not freeze or restart during the support interval");
        }
        [TestCase("run", 30, 1f)] [TestCase("run", 60, 1f)] [TestCase("run", 120, 1f)]
        [TestCase("walk", 60, 1f)] [TestCase("strafe", 60, 1f)] [TestCase("backward", 60, 1f)]
        [TestCase("reverse", 30, 1f)] [TestCase("turn", 30, 1f)] [TestCase("startstop", 60, 1f)]
        [TestCase("crouch", 60, 1f)] [TestCase("stance", 30, 1f)] [TestCase("slope", 60, 1f)]
        [TestCase("pivot", 60, 1f)] [TestCase("lookturn", 30, 1f)]
        [TestCase("run", 60, .65f)] [TestCase("run", 60, 1.5f)]
        public void FeetRemainReachableThroughMovementChanges(string mode, int fps, float scale)
        {
            float slope = mode == "slope" ? .18f : 0; Create(scale, slope);
            float worstReach = 0, worstTrail = 0, worstPlantSlip = 0, worstJump = 0;
            float worstRecoverySpeed = 0;
            Vector3 previousRoot = actor.transform.position;
            string jumpDetail = "";
            Vector3 lastLeft = default, lastRight = default; bool plantedLeft = false, plantedRight = false;
            for (int i = 0; i < fps * 8; i++)
            {
                float t = (float)i / fps;
                float sprint = mode == "walk" || mode == "strafe" || mode == "backward" || mode == "crouch" ? 0 : 1;
                float crouch = mode == "crouch" || (mode == "stance" && t % 3 < 1.5f) ? 1 : 0;
                Vector3 direction = mode == "strafe" ? Vector3.right : mode == "backward" ? Vector3.back : Vector3.forward;
                if (mode == "reverse" && t % 2 > 1) direction = -direction;
                if (mode == "turn") direction = Quaternion.Euler(0, t * 140, 0) * direction;
                float speed = crouch > 0 ? .65f : sprint > 0 ? 4.2f : 1.25f;
                if (mode == "startstop" && t % 1.6f < .35f) speed = 0;
                if (mode == "pivot") speed = 0;
                Vector3 velocity = direction * speed * scale;
                actor.transform.position += velocity / fps;
                var position = actor.transform.position; position.y = position.z * slope; actor.transform.position = position;
                if (mode == "turn") actor.transform.rotation = Quaternion.LookRotation(direction);
                if (mode == "pivot" || mode == "lookturn") actor.transform.rotation = Quaternion.Euler(0, t * 180, 0);
                var input = new AnimationInput { Grounded = true, Weapon = 1, Velocity = velocity,
                    Sprint = sprint, Crouch = crouch, AimPoint = actor.transform.position + actor.transform.forward * 10 + Vector3.up * 1.35f * scale };
                var pose = animation.Evaluate(input, 1f / fps); var m = animation.Rig.CreateMetrics();
                foreach (bool left in new[] { true, false })
                {
                    var target = left ? pose.LeftFoot : pose.RightFoot;
                    var hip = animation.Rig[left ? BoneId.LeftUpperLeg : BoneId.RightUpperLeg].Transform;
                    var knee = animation.Rig[left ? BoneId.LeftLowerLeg : BoneId.RightLowerLeg].Transform;
                    var ankle = animation.Rig[left ? BoneId.LeftFoot : BoneId.RightFoot].Transform;
                    float length = (left ? m.LeftLegLength : m.RightLegLength) * scale;
                    Assert.That(Vector3.Distance(hip.position, knee.position) + Vector3.Distance(knee.position, ankle.position), Is.EqualTo(length).Within(.0001f * scale));
                    worstReach = Mathf.Max(worstReach, Vector3.Distance(hip.position, target.Position) / length);
                    if (speed > 0 && t > .4f && pose.KneelWeight == 0)
                        worstTrail = Mathf.Max(worstTrail, Vector3.Dot(hip.position - target.Position, direction) / length);
                    if (i > 0)
                    {
                        Vector3 previous = left ? lastLeft : lastRight;
                        float displacement = Vector3.Distance(previous, target.Position) / scale;
                        Vector3 rootTravel = actor.transform.position - previousRoot;
                        if (!target.Planted || !(left ? plantedLeft : plantedRight))
                            worstRecoverySpeed = Mathf.Max(worstRecoverySpeed, (target.Position - previous - rootTravel).magnitude / scale * fps);
                        if (displacement > worstJump)
                        {
                            worstJump = displacement;
                            jumpDetail = $"time={t:F3} left={left} planted={target.Planted} phase={pose.GaitPhase:F3} crouch={pose.Crouch:F3} from={previous:F3} to={target.Position:F3}";
                        }
                        if (target.Planted && (left ? plantedLeft : plantedRight)) worstPlantSlip = Mathf.Max(worstPlantSlip, displacement);
                    }
                }
                lastLeft = pose.LeftFoot.Position; lastRight = pose.RightFoot.Position;
                previousRoot = actor.transform.position;
                plantedLeft = pose.LeftFoot.Planted; plantedRight = pose.RightFoot.Planted;
            }
            TestContext.WriteLine($"{mode}/{fps}/{scale}: reach={worstReach:F4}, trail={worstTrail:F4}, plantedSlip={worstPlantSlip:F4}, frameJump={worstJump:F4}");
            TestContext.WriteLine(jumpDetail);
            Assert.That(worstReach, Is.LessThan(.995f), "Requested ankles must be reachable with knee bend remaining");
            bool running = mode != "walk" && mode != "strafe" && mode != "backward" && mode != "crouch";
            float trailLimit = running ? Mathf.Max(profile.Settings.MaximumFootTrail, profile.Settings.RunMaximumFootTrail) : profile.Settings.MaximumFootTrail;
            Assert.That(worstTrail, Is.LessThan(trailLimit + .05f),
                "Rear recovery must stay within the configured reach allowance");
            Assert.That(worstPlantSlip, Is.LessThan(.001f), "A planted foot must be released before it is repositioned");
            Assert.That(worstRecoverySpeed, Is.LessThan(4.1f * profile.Settings.GaitSpeedMultiplier),
                "Root-relative recovery velocity must stay bounded at the configured animation speed");
        }
    }
}
