using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.ProceduralAnimation.Tests
{
    public sealed class RifleRunTests
    {
        sealed class Ground : IGroundProbe
        {
            public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact)
            { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; }
        }
        // These are normalized observations of the supplied FBX, measured on the output
        // skeleton, not snapshots of the implementation's individual curve coefficients.
        [TestCase(30)] [TestCase(60)] [TestCase(120)]
        public void RunningRetainsReferenceCadencePelvisBounceAndFoldedHeelRecovery(int fps)
        {
            var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/ProceduralAnimation/Prefabs/Prototype03_Tactical.prefab"));
            try
            {
                var animation = actor.GetComponent<ProceduralAnimator>();
                animation.AutomaticEvaluation = false; animation.Initialize(new Ground());
                var m = animation.Rig.CreateMetrics();
                float low = 99, high = -99, maxHeel = 0, maxTrail = 0, maxKnee = 0;
                int contacts = 0;
                int toeFrames = 0;
                Vector3 lastLeftToe = default, lastRightToe = default;
                bool leftToeSupport = false, rightToeSupport = false;
                for (int i = 0; i < fps * 6; i++)
                {
                    actor.transform.position += Vector3.forward * (4.2f / fps);
                    var input = new AnimationInput { Grounded = true, Sprint = 1, Weapon = 1,
                        Velocity = Vector3.forward * 4.2f, AimPoint = actor.transform.position + new Vector3(0, 1.35f, 10) };
                    var pose = animation.Evaluate(input, 1f / fps);
                    if (i < fps * 2) continue;
                    var grips=animation.Weapon.ReadGrips();
                    Vector3 stock=pose.WeaponPose.position+pose.WeaponPose.rotation*(grips.StockPosition*m.Size*animation.Rig.Frame.Scale);
                    Assert.That(Vector3.Distance(stock,WeaponPoseModel.ShoulderContact(animation.Rig.Frame,m,pose)),Is.LessThan(.001f),"Standalone sprint retains the right stock pivot");
                    Assert.That(Vector3.Distance(animation.Rig[BoneId.LeftHand].Transform.position,pose.LeftHand.Position),Is.LessThan(.015f),"Standalone right wrist remains on the trigger grip");
                    Assert.That(Vector3.Distance(animation.Rig[BoneId.RightHand].Transform.position,pose.RightHand.Position),Is.LessThan(.015f),"Standalone left wrist remains on the fore-end");
                    if (animation.Controller.LeftFootLanded) contacts++;
                    if (animation.Controller.RightFootLanded) contacts++;
                    low = Mathf.Min(low, pose.HipsOffset.y); high = Mathf.Max(high, pose.HipsOffset.y);
                    Vector3 pelvisAxis = pose.HipsRotation * Vector3.up;
                    Assert.That(Mathf.Atan2(pelvisAxis.z, pelvisAxis.y) * Mathf.Rad2Deg, Is.InRange(20, 27));
                    foreach (bool left in new[] { true, false })
                    {
                        var rig = animation.Rig;
                        Vector3 hip = rig[left ? BoneId.LeftUpperLeg : BoneId.RightUpperLeg].Transform.position;
                        Vector3 knee = rig[left ? BoneId.LeftLowerLeg : BoneId.RightLowerLeg].Transform.position;
                        Vector3 ankle = rig[left ? BoneId.LeftFoot : BoneId.RightFoot].Transform.position;
                        float flex = 180 - Vector3.Angle(hip - knee, ankle - knee);
                        bool toeSupport = left ? pose.LeftSupport > 0 && !pose.LeftFoot.Planted : pose.RightSupport > 0 && !pose.RightFoot.Planted;
                        Vector3 toe = rig[left ? BoneId.LeftToes : BoneId.RightToes].Transform.position;
                        if (toeSupport)
                        {
                            toeFrames++;
                            if (left ? leftToeSupport : rightToeSupport)
                                Assert.That(Vector3.Distance(toe, left ? lastLeftToe : lastRightToe), Is.LessThan(.001f), "Forefoot stays fixed while the heel rises");
                        }
                        if (left) { lastLeftToe = toe; leftToeSupport = toeSupport; }
                        else { lastRightToe = toe; rightToeSupport = toeSupport; }
                        maxKnee = Mathf.Max(maxKnee, flex);
                        maxTrail = Mathf.Max(maxTrail, (hip.z - ankle.z) / m.LegLength);
                        // A high foot in front is a marching pose. Measure folding behind the hip.
                        if (ankle.z < hip.z) maxHeel = Mathf.Max(maxHeel, (ankle.y - m.LeftAnkle.y) / m.LegLength);
                    }
                }
                TestContext.WriteLine($"{fps}fps contacts/s={contacts / 4f:F2} bounce={(high - low) / m.LegLength:F3} heel={maxHeel:F3} trail={maxTrail:F3} knee={maxKnee:F1}");
                Assert.That(contacts / 4f, Is.EqualTo(3).Within(.25f));
                Assert.That(toeFrames, Is.GreaterThan(fps / 4), "Each stride needs visible forefoot push-off");
                Assert.That((high - low) / m.LegLength, Is.InRange(.055f, .095f));
                Assert.That(maxHeel, Is.InRange(.30f, .44f));
                Assert.That(maxTrail, Is.InRange(.43f, .70f));
                Assert.That(maxKnee, Is.InRange(100, 135));
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
