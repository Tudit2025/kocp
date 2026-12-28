using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.ProceduralAnimation.Tests
{
    public sealed class PoseWriterTests
    {
        sealed class Ground : IGroundProbe
        {
            public bool Sample(Vector3 p, Vector3 up, float above, float below, out GroundContact contact)
            { contact = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; }
        }

        sealed class RecordingSolver : ITwoBoneSolver
        {
            readonly TwoBoneIKSolver solver = new TwoBoneIKSolver();
            public readonly TwoBoneSolution[] Results = new TwoBoneSolution[4];
            public int Calls;
            public TwoBoneSolution Solve(Vector3 origin, float first, float second, Vector3 target, Vector3 hint, Vector3 fallback)
            {
                var result = solver.Solve(origin, first, second, target, hint, fallback);
                Results[Calls++] = result;
                return result;
            }
        }

        [TestCase(30)] [TestCase(60)] [TestCase(120)]
        public void FourSolvesWriteActualJointsAndEndpointsAcrossMotionAndScaleChanges(int fps)
        {
            var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Game/ProceduralAnimation/Prefabs/Prototype03_Tactical.prefab"));
            try
            {
                var rig = actor.GetComponent<HumanoidRigBinding>();
                var controller = new ProceduralAnimationController(rig.CreateMetrics(), new AnimationSettings(), new Ground(), WeaponGripData.Rifle);
                var solver = new RecordingSolver();
                var writer = new TransformPoseWriter(rig, solver);
                var joints = new[] { BoneId.LeftLowerLeg, BoneId.RightLowerLeg, BoneId.LeftLowerArm, BoneId.RightLowerArm };
                var tips = new[] { BoneId.LeftFoot, BoneId.RightFoot, BoneId.LeftHand, BoneId.RightHand };
                var targets = new LimbTarget[4];
                for (int i = 0; i < fps * 4; i++)
                {
                    int phase = i / fps;
                    actor.transform.localScale = Vector3.one * (phase < 2 ? 1 : .7f);
                    actor.transform.SetPositionAndRotation(new Vector3(2, 0, -3), Quaternion.Euler(0, i * 30f / fps, 0));
                    var frame = rig.Frame;
                    var input = new AnimationInput
                    {
                        Grounded = true, Weapon = phase == 0 ? 0 : 1,
                        Sprint = phase == 1 ? 1 : 0, Crouch = phase == 3 ? 1 : 0,
                        Aim = phase == 2 ? 1 : 0,
                        Velocity = phase < 2 ? frame.Forward * (phase == 0 ? 1.25f : 4.2f) : Vector3.zero,
                        AimPoint = frame.Point(new Vector3(0, 1.35f, 10))
                    };
                    if (phase == 2 && i % (fps / 5) == 0) controller.Fire();
                    var pose = controller.Evaluate(frame, input, 1f / fps);
                    targets[0] = pose.LeftFoot; targets[1] = pose.RightFoot;
                    targets[2] = pose.LeftHand; targets[3] = pose.RightHand;
                    solver.Calls = 0;
                    writer.ApplyPose(frame, pose);
                    Assert.That(solver.Calls, Is.EqualTo(4), "One analytic solve per limb");
                    float error = 0;
                    for (int limb = 0; limb < 4; limb++)
                    {
                        Assert.That(Vector3.Distance(rig[joints[limb]].Transform.position, solver.Results[limb].Joint), Is.LessThan(.0001f));
                        Assert.That(Vector3.Distance(rig[tips[limb]].Transform.position, solver.Results[limb].Tip), Is.LessThan(.0001f), "Wrist orientation must preserve the solved endpoint");
                        error = Mathf.Max(error, Vector3.Distance(rig[tips[limb]].Transform.position, targets[limb].Position));
                    }
                    Assert.That(writer.MaximumLimbError, Is.EqualTo(error).Within(.000001f));
                }
                writer.RestorePose();
                foreach (var bone in rig.Bones)
                {
                    if (bone == null || !bone.Transform) continue;
                    Assert.That(Vector3.Distance(bone.Transform.localPosition, bone.LocalPosition), Is.LessThan(.000001f));
                    Assert.That(Quaternion.Angle(bone.Transform.localRotation, bone.LocalRotation), Is.LessThan(.05f));
                }
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
