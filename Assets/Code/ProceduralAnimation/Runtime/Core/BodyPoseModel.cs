using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public sealed class BodyPoseModel
    {
        float pelvisY, yaw, pitch;
        public void Reset() { pelvisY = yaw = pitch = 0; }
        public void Evaluate(CharacterFrame frame, AnimationInput input, GaitPlanner gait,
            SkeletonMetrics metrics, AnimationSettings settings, float dt, CharacterPose pose)
        {
            float movement = Mathf.Clamp01(gait.Speed / (1.2f * metrics.Size));
            float run = input.Sprint * (1 - input.Crouch);
            float bob = Mathf.Cos(gait.Phase * Mathf.PI * 4) * Mathf.Lerp(settings.WalkBob, settings.RunBob, run) * movement;
            float desiredY = (-.035f - input.Crouch * settings.CrouchDrop + bob) * metrics.LegLength;
            float backward = -.06f * input.Crouch * metrics.Size;
            pose.HipsRotation = Quaternion.Euler(0, Mathf.Sin(gait.Phase * Mathf.PI * 2) * 2 * movement * (1 - input.Aim),
                Mathf.Sin(gait.Phase * Mathf.PI * 2) * 1.2f * movement * (1 - input.Crouch));
            Vector3 leftHip = metrics.Hips + pose.HipsRotation * (metrics.LeftHip - metrics.Hips);
            Vector3 rightHip = metrics.Hips + pose.HipsRotation * (metrics.RightHip - metrics.Hips);
            // Both support and swinging legs must be reachable, including the running flight phase.
            desiredY = LimitHeight(frame, gait.Left, leftHip, metrics.LeftLegLength, backward, desiredY);
            desiredY = LimitHeight(frame, gait.Right, rightHip, metrics.RightLegLength, backward, desiredY);
            // Reach correction lowers promptly; returning upward is filtered to avoid terrain jitter.
            pelvisY = desiredY < pelvisY ? desiredY : AnimationMath.Damp(pelvisY, desiredY, settings.BodyResponse, dt);
            pose.HipsOffset = new Vector3(0, pelvisY, backward);
            Vector3 direction = frame.LocalVector(input.AimPoint - frame.Point(metrics.Chest + pose.HipsOffset));
            float targetYaw = Mathf.Clamp(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, -settings.MaximumYaw, settings.MaximumYaw) * input.Aim;
            float targetPitch = Mathf.Clamp(-Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg,
                -settings.MaximumPitch, settings.MaximumPitch) * input.Aim;
            yaw = AnimationMath.Damp(yaw, targetYaw, settings.AimResponse, dt);
            pitch = AnimationMath.Damp(pitch, targetPitch, settings.AimResponse, dt);
            float lean = settings.CrouchLean * input.Crouch + settings.RunLean * run * movement;
            pose.SpineRotation = Quaternion.Euler(lean + pitch * .35f, yaw * .4f, 0);
            pose.ChestRotation = Quaternion.Euler(pitch * .65f - lean * .25f, yaw * .6f, 0);
            pose.HeadRotation = Quaternion.Euler(-lean * .6f, 0, 0);
            pose.Crouch = input.Crouch; pose.GaitPhase = gait.Phase; pose.Speed = gait.Speed;
        }
        static float LimitHeight(CharacterFrame frame, LimbTarget foot, Vector3 hip, float length, float backward, float height)
        {
            Vector3 target = frame.InversePoint(foot.Position);
            float x = target.x - hip.x, z = target.z - hip.z - backward;
            float reach = length * .985f;
            float vertical = Mathf.Sqrt(Mathf.Max(.05f * length * length, reach * reach - x * x - z * z));
            return Mathf.Max(-length * .65f, Mathf.Min(height, target.y + vertical - hip.y));
        }

        public static Vector3 UpperPoint(Vector3 point, SkeletonMetrics m, CharacterPose pose)
        {
            Vector3 spine = m.Hips + pose.HipsOffset + pose.HipsRotation * (m.Spine - m.Hips);
            Quaternion spineRotation = pose.HipsRotation * pose.SpineRotation;
            Vector3 chest = spine + spineRotation * (m.Chest - m.Spine);
            return chest + spineRotation * pose.ChestRotation * (point - m.Chest);
        }
    }
}
