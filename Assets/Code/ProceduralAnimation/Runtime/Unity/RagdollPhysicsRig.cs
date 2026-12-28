using System;
using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    // Builds once from semantic bind-pose data. No bone-name searches and no dependency on damage/game input.
    internal sealed class RagdollPhysicsRig
    {
        internal readonly Rigidbody[] Bodies;
        internal readonly Collider[] Colliders;
        internal readonly CharacterJoint[] Joints;
        static readonly BoneId[] ids = { BoneId.Hips, BoneId.Chest, BoneId.Head,
            BoneId.LeftUpperArm, BoneId.LeftLowerArm, BoneId.LeftHand,
            BoneId.RightUpperArm, BoneId.RightLowerArm, BoneId.RightHand,
            BoneId.LeftUpperLeg, BoneId.LeftLowerLeg, BoneId.LeftFoot,
            BoneId.RightUpperLeg, BoneId.RightLowerLeg, BoneId.RightFoot };
        static readonly int[] parents = { -1, 0, 1, 1, 3, 4, 1, 6, 7, 0, 9, 10, 0, 12, 13 };
        static readonly float[] weights = { 12, 22, 5, 2.5f, 1.5f, .6f, 2.5f, 1.5f, .6f, 7, 3, 1.2f, 7, 3, 1.2f };

        internal RagdollPhysicsRig(HumanoidRigBinding rig, Rigidbody[] bodies, Collider[] colliders, CharacterJoint[] joints)
        {
            if (bodies.Length != ids.Length || colliders == null || colliders.Length != ids.Length || joints == null || joints.Length != ids.Length - 1)
                throw new InvalidOperationException("Incomplete cloned ragdoll ownership.");
            for (int i = 0; i < ids.Length; i++)
            {
                if (!bodies[i] || bodies[i].transform != rig[ids[i]].Transform || !colliders[i] || !colliders[i].transform.IsChildOf(bodies[i].transform) ||
                    (i > 0 && (!joints[i - 1] || joints[i - 1].transform != bodies[i].transform || joints[i - 1].connectedBody != bodies[parents[i]])))
                    throw new InvalidOperationException("Invalid cloned ragdoll ownership.");
            }
            Bodies = bodies; Colliders = colliders; Joints = joints;
            SetDynamic(false);
        }

        internal RagdollPhysicsRig(HumanoidRigBinding rig, float mass, int layer)
        {
            float size = rig.CreateMetrics().Size;
            foreach (var id in ids)
                if (rig[id].Transform.GetComponent<Rigidbody>() || rig[id].Transform.GetComponent<Joint>())
                    throw new InvalidOperationException("Ragdoll bone already has a physics owner: " + id);
            // Joint reference rotations must be authored at rest, even when first activated in a posed frame.
            var positions = new Vector3[rig.Bones.Length]; var rotations = new Quaternion[rig.Bones.Length];
            for (int i = 0; i < rig.Bones.Length; i++)
            {
                var b = rig.Bones[i]; if (b == null || !b.Transform) continue;
                positions[i] = b.Transform.localPosition; rotations[i] = b.Transform.localRotation;
                b.Transform.SetLocalPositionAndRotation(b.LocalPosition, b.LocalRotation);
            }
            Bodies = new Rigidbody[ids.Length]; Colliders = new Collider[ids.Length]; Joints = new CharacterJoint[ids.Length - 1];
            float total = 0; foreach (float w in weights) total += w;
            try
            {
                for (int i = 0; i < ids.Length; i++)
                {
                    Transform bone = rig[ids[i]].Transform;
                    var body = bone.gameObject.AddComponent<Rigidbody>(); Bodies[i] = body;
                    body.isKinematic = true; body.useGravity = false; body.detectCollisions = false;
                    body.mass = mass * weights[i] / total; body.linearDamping = .08f; body.angularDamping = .8f;
                    body.solverIterations = 12; body.solverVelocityIterations = 4;
                    body.maxAngularVelocity = 20; body.maxDepenetrationVelocity = 2;
                    body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                    var shape = new GameObject("RagdollCollider_" + ids[i]); shape.layer = layer;
                    shape.transform.SetParent(bone, false);
                    if (i == 0 || i == 1 || i == 11 || i == 14)
                    {
                        var box = shape.AddComponent<BoxCollider>();
                        box.size = (i == 0 ? new Vector3(.27f,.19f,.21f) : i == 1 ? new Vector3(.30f,.29f,.20f) : new Vector3(.10f,.09f,.23f)) * size;
                        Vector3 offset = (i == 0 ? new Vector3(0,.035f,0) : i == 1 ? new Vector3(0,.035f,0) : new Vector3(0,.015f,.065f)) * size;
                        shape.transform.rotation = rig.transform.rotation;
                        shape.transform.position = bone.position + rig.transform.TransformVector(offset);
                        Colliders[i] = box;
                    }
                    else if (i == 2 || i == 5 || i == 8)
                    {
                        var sphere = shape.AddComponent<SphereCollider>(); sphere.radius = (i == 2 ? .115f : .05f) * size;
                        if (i == 2) shape.transform.position += rig.transform.TransformVector(Vector3.up * .055f * size);
                        Colliders[i] = sphere;
                    }
                    else
                    {
                        Vector3 end = rig[ids[i + 1]].Transform.position, delta = end - bone.position;
                        shape.transform.position = (bone.position + end) * .5f;
                        shape.transform.rotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
                        var capsule = shape.AddComponent<CapsuleCollider>(); capsule.direction = 1;
                        capsule.radius = (i == 9 || i == 12 ? .07f : i == 10 || i == 13 ? .048f : i == 3 || i == 6 ? .047f : .038f) * size;
                        capsule.height = Mathf.Max(capsule.radius * 2, delta.magnitude / rig.Frame.Scale);
                        Colliders[i] = capsule;
                    }
                    Colliders[i].enabled = false;
                }
                for (int i = 1; i < ids.Length; i++)
                {
                    var bone = Bodies[i].transform; var joint = bone.gameObject.AddComponent<CharacterJoint>(); Joints[i - 1] = joint;
                    joint.connectedBody = Bodies[parents[i]]; joint.autoConfigureConnectedAnchor = false;
                    joint.anchor = Vector3.zero; joint.connectedAnchor = joint.connectedBody.transform.InverseTransformPoint(bone.position);
                    ConfigureJoint(joint, rig, ids[i]);
                    joint.enableCollision = false; joint.enablePreprocessing = false;
                    joint.enableProjection = true; joint.projectionDistance = .035f * size * rig.Frame.Scale; joint.projectionAngle = 15;
                }
            }
            finally
            {
                for (int i = 0; i < rig.Bones.Length; i++)
                    if (rig.Bones[i]?.Transform) rig.Bones[i].Transform.SetLocalPositionAndRotation(positions[i], rotations[i]);
            }
        }
        // CharacterJoint's twist axis is the main flexion axis here, not the bone's imported local up.
        // All axes come from the captured anatomical frame; mirrored/swapped semantic arm slots work too.
        static void ConfigureJoint(CharacterJoint joint, HumanoidRigBinding rig, BoneId id)
        {
            Vector3 axis = Vector3.right, swing = Vector3.up;
            float low, high, swing1, swing2;
            switch (id)
            {
                case BoneId.Chest:
                    low = -20; high = 40; swing1 = 30; swing2 = 25;
                    break;
                case BoneId.Head:
                    low = -35; high = 45; swing1 = 60; swing2 = 30;
                    break;
                case BoneId.LeftUpperArm:
                case BoneId.RightUpperArm:
                    axis = FlexionAxis(rig, id, id == BoneId.LeftUpperArm ? BoneId.LeftLowerArm : BoneId.RightLowerArm, Vector3.forward);
                    swing = Vector3.forward;
                    low = -65; high = 110; swing1 = 95; swing2 = 75;
                    break;
                case BoneId.LeftLowerArm:
                case BoneId.RightLowerArm:
                    axis = FlexionAxis(rig, id, id == BoneId.LeftLowerArm ? BoneId.LeftHand : BoneId.RightHand, Vector3.forward);
                    swing = Vector3.forward;
                    low = 0; high = 145; swing1 = 0; swing2 = 0;
                    break;
                case BoneId.LeftHand:
                case BoneId.RightHand:
                    axis = FlexionAxis(rig, id == BoneId.LeftHand ? BoneId.LeftLowerArm : BoneId.RightLowerArm, id, Vector3.forward);
                    swing = Vector3.forward;
                    low = -45; high = 55; swing1 = 25; swing2 = 25;
                    break;
                case BoneId.LeftUpperLeg:
                case BoneId.RightUpperLeg:
                    axis = Vector3.left; swing = Vector3.forward;
                    low = -25; high = 115; swing1 = 45; swing2 = 35;
                    break;
                case BoneId.LeftLowerLeg:
                case BoneId.RightLowerLeg:
                    axis = FlexionAxis(rig, id, id == BoneId.LeftLowerLeg ? BoneId.LeftFoot : BoneId.RightFoot, Vector3.back);
                    swing = Vector3.forward;
                    low = 0; high = 145; swing1 = 0; swing2 = 0;
                    break;
                case BoneId.LeftFoot:
                case BoneId.RightFoot:
                    swing = Vector3.forward;
                    low = -25; high = 45; swing1 = 15; swing2 = 15;
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(id), id, "No ragdoll joint limits defined.");
            }
            swing = Vector3.ProjectOnPlane(swing, axis).normalized;
            joint.axis = joint.transform.InverseTransformDirection(rig.transform.TransformDirection(axis));
            joint.swingAxis = joint.transform.InverseTransformDirection(rig.transform.TransformDirection(swing));
            // PhysX measures the connected frame relative to this body, opposite to the bone's
            // anatomical rotation. Negate AND swap the bounds so knees cannot fold forwards.
            joint.lowTwistLimit = Limit(-high);
            joint.highTwistLimit = Limit(-low);
            joint.swing1Limit = Limit(swing1);
            joint.swing2Limit = Limit(swing2);
            // Hard, non-bouncing stops preserve anatomical bounds instead of springing back to a pose.
            joint.twistLimitSpring = new SoftJointLimitSpring();
            joint.swingLimitSpring = new SoftJointLimitSpring();
        }
        static Vector3 FlexionAxis(HumanoidRigBinding rig, BoneId root, BoneId end, Vector3 bendDirection)
        {
            Vector3 axis = Vector3.Cross(rig[end].ModelPosition - rig[root].ModelPosition, bendDirection);
            if (axis.sqrMagnitude < .000001f) throw new InvalidOperationException("Cannot determine ragdoll flexion axis: " + root);
            return axis.normalized;
        }
        static SoftJointLimit Limit(float angle) => new SoftJointLimit { limit = angle, bounciness = 0, contactDistance = 0 };
        internal void SetDynamic(bool value)
        {
            for (int i = 0; i < Bodies.Length; i++)
            {
                var body = Bodies[i];
                if (!value && !body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
                body.isKinematic = !value; body.useGravity = value; body.detectCollisions = value;
                body.interpolation = value ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
                Colliders[i].enabled = value;
            }
            // Per actor only. Animated crouching/holding poses can overlap; never disable collision globally.
            if (value) for (int i = 0; i < Colliders.Length; i++) for (int j = i + 1; j < Colliders.Length; j++)
                Physics.IgnoreCollision(Colliders[i], Colliders[j], true);
        }
        internal void ApplyImpulse(Vector3 impulse,Vector3 point)
        {
            int index=0; float nearest=float.PositiveInfinity; Vector3 contact=point;
            // Select the struck shape, not the nearest bone pivot. Clamp stale/remote points to its surface
            // so an out-of-date network or explosion point cannot create an unbounded torque arm.
            for(int i=0;i<Colliders.Length;i++)
            {
                Vector3 candidate=Colliders[i].ClosestPoint(point);
                float distance=(candidate-point).sqrMagnitude;
                if(i==0||distance<nearest){nearest=distance;index=i;contact=candidate;}
            }
            Bodies[index].AddForceAtPosition(impulse,contact,ForceMode.Impulse);
        }
        internal void Dispose()
        {
            foreach (var joint in Joints) Remove(joint);
            foreach (var collider in Colliders) if (collider) Remove(collider.gameObject);
            foreach (var body in Bodies) Remove(body);
        }
        static void Remove(UnityEngine.Object value) { if (!value) return; if (Application.isPlaying) UnityEngine.Object.Destroy(value); else UnityEngine.Object.DestroyImmediate(value); }
    }
}
