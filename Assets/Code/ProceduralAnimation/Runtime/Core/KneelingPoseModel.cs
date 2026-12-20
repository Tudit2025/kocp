using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    public enum KneelingPhase { None, Entering, Holding, Exiting }

    /// <summary>Ground-aware half-kneeling rest pose. Movement remains owned by the caller.</summary>
    public sealed class KneelingPoseModel
    {
        readonly SkeletonMetrics metrics;
        readonly AnimationSettings settings;
        readonly IGroundProbe ground;
        CharacterFrame anchor;
        LimbTarget startLeft, startRight, restLeft, restRight;
        Vector3 restHipsWorld, kneeWorld;
        float settled, elapsed, weight, exitStart, footPitch, rearProgress;
        public KneelingPhase Phase { get; private set; }
        public void TranslateWorld(Vector3 delta)
        {
            if (Phase == KneelingPhase.None) return;
            anchor = new CharacterFrame(anchor.Position + delta, anchor.Rotation, anchor.Scale);
            startLeft = startLeft.Translated(delta); startRight = startRight.Translated(delta);
            restLeft = restLeft.Translated(delta); restRight = restRight.Translated(delta);
            restHipsWorld += delta; kneeWorld += delta;
        }
        public KneelingPoseModel(SkeletonMetrics metrics, AnimationSettings settings, IGroundProbe ground)
        { this.metrics = metrics; this.settings = settings; this.ground = ground; }

        // Called before the gait planner. On exit it seeds gait with the actual displayed feet.
        public void Prepare(CharacterFrame frame, AnimationInput input, GaitPlanner gait, CharacterPose previous, float dt)
        {
            float speed = Vector3.ProjectOnPlane(input.Velocity, frame.Up).magnitude / frame.Scale;
            bool resting = settings.Kneeling.Enabled && input.Grounded && input.Crouch > .85f && speed < .04f * metrics.Size;
            if (Phase != KneelingPhase.None && (!input.Grounded ||
                Vector3.Distance(frame.Position, anchor.Position) > settings.TeleportDistance * metrics.Size * frame.Scale))
            { Reset(); return; }
            if (Phase == KneelingPhase.None)
            { settled = resting ? settled + dt : 0; return; }
            bool displaced = Vector3.Distance(frame.Position, anchor.Position) > .035f * metrics.Size * frame.Scale ||
                Quaternion.Angle(frame.Rotation, anchor.Rotation) > 6;
            if (Phase != KneelingPhase.Exiting && (!resting || displaced))
            {
                Phase = KneelingPhase.Exiting; elapsed = 0; exitStart = weight; settled = 0;
                gait.AdoptFeet(frame, previous.LeftFoot, previous.RightFoot, settings.Kneeling.LeftKneeDown);
            }
            if (Phase == KneelingPhase.Exiting)
            {
                elapsed += dt; weight = exitStart * (1 - AnimationMath.Smooth(elapsed / settings.Kneeling.ExitTime));
                if (elapsed >= settings.Kneeling.ExitTime) { Phase = KneelingPhase.None; weight = 0; }
            }
        }

        public void Apply(CharacterFrame frame, AnimationInput input, GaitPlanner gait, float dt, CharacterPose pose)
        {
            KneelingSettings k = settings.Kneeling;
            pose.KneelWeight = pose.KneeContactWeight = 0;
            if (Phase == KneelingPhase.None && k.Enabled && settled >= k.SettleTime && input.Grounded && input.Crouch > .85f &&
                gait.Speed < .04f * metrics.Size && gait.Left.Planted && gait.Right.Planted)
            {
                settled = 0;
                if (Plan(frame, pose)) { Phase = KneelingPhase.Entering; elapsed = weight = rearProgress = 0; }
            }
            if (Phase == KneelingPhase.None) return;
            if (Phase == KneelingPhase.Entering)
            {
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / k.EnterTime);
                weight = AnimationMath.Smooth((t - .15f) / .85f);
                float front = AnimationMath.Smooth(t / .42f);
                rearProgress = AnimationMath.Smooth((t - .25f) / .65f);
                float left = k.LeftKneeDown ? rearProgress : front, right = k.LeftKneeDown ? front : rearProgress;
                pose.LeftFoot = Step(startLeft, restLeft, left, frame);
                pose.RightFoot = Step(startRight, restRight, right, frame);
                if (t >= 1) { Phase = KneelingPhase.Holding; weight = 1; }
            }
            if (Phase == KneelingPhase.Holding) { pose.LeftFoot = restLeft; pose.RightFoot = restRight; }

            Vector3 targetHips = frame.InversePoint(restHipsWorld) - metrics.Hips;
            pose.HipsOffset = Vector3.Lerp(pose.HipsOffset, targetHips, weight);
            pose.HipsRotation = Quaternion.Slerp(pose.HipsRotation, Quaternion.Inverse(frame.Rotation) * anchor.Rotation, weight);
            // Upright upper body over the split stance; look and hand targets are solved after this layer.
            pose.SpineRotation = Quaternion.Euler(-settings.CrouchLean * .65f * weight, 0, 0) * pose.SpineRotation;
            pose.ChestRotation = Quaternion.Euler(settings.CrouchLean * .16f * weight, 0, 0) * pose.ChestRotation;
            if (Phase == KneelingPhase.Exiting)
            {
                LimbTarget foot = k.LeftKneeDown ? pose.LeftFoot : pose.RightFoot;
                foot = new LimbTarget(foot.Position, foot.Rotation, Vector3.Lerp(foot.Hint, kneeWorld, weight), foot.Planted);
                if (k.LeftKneeDown) pose.LeftFoot = foot; else pose.RightFoot = foot;
            }
            float toeWeight = Phase == KneelingPhase.Exiting ? weight : rearProgress;
            Quaternion toe = Quaternion.Euler(-footPitch * toeWeight, 0, 0);
            if (k.LeftKneeDown) pose.LeftToesRotation = toe; else pose.RightToesRotation = toe;
            pose.KneelWeight = weight; pose.LeftKneeDown = k.LeftKneeDown; pose.KneeContact = kneeWorld;
            pose.KneeContactWeight = Phase == KneelingPhase.Holding ? 1 : 0;
            pose.LeftSupport = input.Grounded && pose.LeftFoot.Planted ? 1 : 0;
            pose.RightSupport = input.Grounded && pose.RightFoot.Planted ? 1 : 0;
            ConstrainReach(frame, pose);
        }

        LimbTarget Step(LimbTarget from, LimbTarget to, float t, CharacterFrame frame)
        {
            Vector3 point = Vector3.Lerp(from.Position, to.Position, t) + frame.Up * (Mathf.Sin(t * Mathf.PI) * settings.Kneeling.StepLift * metrics.Size * frame.Scale);
            return new LimbTarget(point, Quaternion.Slerp(from.Rotation, to.Rotation, t), Vector3.Lerp(from.Hint, to.Hint, t), t >= 1 || t <= 0);
        }

        bool Plan(CharacterFrame frame, CharacterPose pose)
        {
            KneelingSettings k = settings.Kneeling; float size = metrics.Size;
            bool left = k.LeftKneeDown;
            Vector3 hip = left ? metrics.LeftHip : metrics.RightHip;
            Vector3 rearAnkle = left ? metrics.LeftAnkle : metrics.RightAnkle;
            Vector3 frontAnkle = left ? metrics.RightAnkle : metrics.LeftAnkle;
            Vector3 toes = left ? metrics.LeftToes : metrics.RightToes;
            float upper = left ? metrics.LeftUpperLegLength : metrics.RightUpperLegLength;
            float lower = (left ? metrics.LeftLegLength : metrics.RightLegLength) - upper;
            bool hasToes = left ? metrics.HasLeftToes : metrics.HasRightToes;
            footPitch = hasToes ? k.RearFootPitch : 0;
            Vector3 kneeReference = frame.Point(new Vector3(hip.x, k.KneeClearance * size, -k.KneeBack * size));
            if (!Probe(kneeReference, frame, out var kneeContact)) return false;
            kneeWorld = kneeContact.Point + kneeContact.Normal * (k.KneeClearance * size * frame.Scale);
            Vector3 knee = frame.InversePoint(kneeWorld);
            float z = -k.HipsBack * size;
            float horizontal = Mathf.Pow(knee.x - hip.x, 2) + Mathf.Pow(knee.z - hip.z - z, 2);
            if (horizontal >= upper * upper * .9f) return false;
            Vector3 hipsOffset = new Vector3(0, knee.y + Mathf.Sqrt(upper * upper - horizontal) - hip.y, z);
            restHipsWorld = frame.Point(metrics.Hips + hipsOffset);
            Vector3 frontReference = frame.Point(new Vector3(frontAnkle.x + Mathf.Sign(frontAnkle.x) * k.StanceWidth * size,
                frontAnkle.y, k.FrontFootForward * size));
            if (!Probe(frontReference, frame, out var frontGround)) return false;
            Quaternion frontRotation = Quaternion.FromToRotation(frame.Up, frontGround.Normal) * frame.Rotation;
            Vector3 frontPosition = frontGround.Point + frontGround.Normal * frontAnkle.y * frame.Scale;
            Vector3 frontHint = frame.Point(new Vector3(frontAnkle.x, hipsOffset.y + hip.y, k.FrontFootForward * size + .4f * size));
            var front = new LimbTarget(frontPosition, frontRotation, frontHint, true);

            float rearZ = knee.z - lower;
            Vector3 rearPosition = default; Quaternion rearRotation = frame.Rotation;
            // Solve ankle height from the toe contact, then recover shin length. A few iterations also accommodate slopes.
            for (int i = 0; i < 5; i++)
            {
                Vector3 reference = frame.Point(new Vector3(knee.x, rearAnkle.y, rearZ));
                if (!Probe(reference, frame, out var rearGround)) return false;
                rearRotation = Quaternion.FromToRotation(frame.Up, rearGround.Normal) * frame.Rotation * Quaternion.Euler(footPitch, 0, 0);
                Vector3 toeOffset = rearRotation * ((toes - rearAnkle) * frame.Scale);
                float toeHeight = hasToes ? toes.y : rearAnkle.y;
                rearPosition = rearGround.Point + rearGround.Normal * (toeHeight * frame.Scale) - toeOffset;
                Vector3 local = frame.InversePoint(rearPosition);
                float dy = local.y - knee.y, dx = local.x - knee.x;
                if (dx * dx + dy * dy >= lower * lower * .9f) return false;
                float desiredZ = knee.z - Mathf.Sqrt(lower * lower - dy * dy - dx * dx);
                rearZ += desiredZ - local.z;
            }
            var rear = new LimbTarget(rearPosition, rearRotation, kneeWorld, true);
            anchor = frame; startLeft = pose.LeftFoot; startRight = pose.RightFoot;
            restLeft = left ? rear : front; restRight = left ? front : rear;
            return true;
        }
        bool Probe(Vector3 reference, CharacterFrame frame, out GroundContact contact) => ground.Sample(reference, frame.Up,
            settings.GroundProbeAbove * metrics.Size * frame.Scale, settings.GroundProbeBelow * metrics.Size * frame.Scale, out contact);

        void ConstrainReach(CharacterFrame frame, CharacterPose pose)
        {
            float Limit(Vector3 hip, float length, LimbTarget foot)
            {
                Vector3 joint = metrics.Hips + pose.HipsRotation * (hip - metrics.Hips);
                Vector3 delta = frame.InversePoint(foot.Position) - joint - new Vector3(pose.HipsOffset.x, 0, pose.HipsOffset.z);
                float vertical = Mathf.Sqrt(Mathf.Max(.001f, length * length * .999f - delta.x * delta.x - delta.z * delta.z));
                return delta.y + vertical;
            }
            pose.HipsOffset.y = Mathf.Min(pose.HipsOffset.y, Mathf.Min(
                Limit(metrics.LeftHip, metrics.LeftLegLength, pose.LeftFoot), Limit(metrics.RightHip, metrics.RightLegLength, pose.RightFoot)));
        }
        public void Reset() { Phase = KneelingPhase.None; settled = elapsed = weight = exitStart = rearProgress = 0; }
    }
}
