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
                    bool knee = i == 10 || i == 13, elbow = i == 4 || i == 7, ankle = i == 11 || i == 14;
                    Vector3 axis = knee || ankle ? rig.transform.right : elbow ? rig.transform.up * (i == 4 ? 1 : -1) : bone.up;
                    joint.axis = bone.InverseTransformDirection(axis);
                    Vector3 swing = Vector3.ProjectOnPlane(rig.transform.forward, axis).normalized;
                    if (swing.sqrMagnitude < .01f) swing = Vector3.ProjectOnPlane(rig.transform.right, axis).normalized;
                    joint.swingAxis = bone.InverseTransformDirection(swing);
                    joint.lowTwistLimit = new SoftJointLimit { limit = knee || elbow ? -5 : -40 };
                    joint.highTwistLimit = new SoftJointLimit { limit = knee ? 135 : elbow ? 145 : 40 };
                    joint.swing1Limit = new SoftJointLimit { limit = knee || elbow ? 0 : i == 1 ? 30 : 65 };
                    joint.swing2Limit = new SoftJointLimit { limit = knee || elbow ? 0 : i == 1 ? 25 : 40 };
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
