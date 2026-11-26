using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    /// <summary>Alternating world-space foot plants. It never moves the actor or reads input devices.</summary>
    public sealed class GaitPlanner
    {
        sealed class Foot
        {
            public Vector3 Position, Start, End, Normal = Vector3.up;
            public Quaternion Rotation = Quaternion.identity, StartRotation, EndRotation;
            public float Elapsed, Duration;
            public bool Swing;
        }
        readonly Foot left = new Foot(), right = new Foot();
        readonly SkeletonMetrics metrics;
        readonly AnimationSettings settings;
        readonly IGroundProbe ground;
        bool initialized, wasMoving, grounded;
        int nextFoot;
        float stepTimer;
        Vector3 previousRoot;
        public float Phase { get; private set; }
        public float Speed { get; private set; }
        public LimbTarget Left { get; private set; }
        public LimbTarget Right { get; private set; }
        public float LeftSupport => grounded && !left.Swing ? 1 : 0;
        public float RightSupport => grounded && !right.Swing ? 1 : 0;
        public float LeftSwing => left.Swing ? left.Elapsed / left.Duration : 0;
        public float RightSwing => right.Swing ? right.Elapsed / right.Duration : 0;
        public float Stride { get; private set; }
        public float LandingImpact { get; private set; }
        public bool LeftLanded { get; private set; }
        public bool RightLanded { get; private set; }

        public GaitPlanner(SkeletonMetrics metrics, AnimationSettings settings, IGroundProbe ground)
        { this.metrics = metrics; this.settings = settings; this.ground = ground; }

        public void Reset() { initialized = wasMoving = grounded = false; Phase = stepTimer = Stride = LandingImpact = 0; nextFoot = 0; }

        // Transfer ownership from a resting pose to locomotion without jumping back to bind-pose feet.
        public void AdoptFeet(CharacterFrame frame, LimbTarget leftTarget, LimbTarget rightTarget, bool leftFirst)
        {
            void Adopt(Foot foot, LimbTarget target)
            {
                foot.Position = foot.Start = foot.End = target.Position;
                foot.Rotation = foot.StartRotation = foot.EndRotation = target.Rotation;
                foot.Normal = frame.Up; foot.Swing = false; foot.Elapsed = 0;
            }
            Adopt(left, leftTarget); Adopt(right, rightTarget);
            initialized = true; wasMoving = false; previousRoot = frame.Position;
            nextFoot = leftFirst ? 0 : 1; stepTimer = 0;
        }

        public void Tick(CharacterFrame frame, AnimationInput input, float dt)
        {
            Vector3 velocity = Vector3.ProjectOnPlane(input.Velocity, frame.Up);
            grounded = input.Grounded;
            LeftLanded = RightLanded = false;
            LandingImpact *= Mathf.Exp(-18 * dt);
            Speed = velocity.magnitude / frame.Scale;
            if (!initialized || Vector3.Distance(frame.Position, previousRoot) > settings.TeleportDistance * metrics.Size * frame.Scale)
                Initialize(frame);
            previousRoot = frame.Position;
            if (!input.Grounded)
            {
                left.Swing = right.Swing = false;
                left.Position = frame.Point(metrics.LeftAnkle + Vector3.up * (.1f * metrics.LegLength));
                right.Position = frame.Point(metrics.RightAnkle + Vector3.up * (.1f * metrics.LegLength));
                left.Rotation = right.Rotation = frame.Rotation;
                Left = Target(left, metrics.LeftHip, frame, false);
                Right = Target(right, metrics.RightHip, frame, false);
                initialized = false;
                Stride = 0;
                return;
            }
            float run = input.Sprint * (1 - input.Crouch);
            float step = Mathf.Lerp(Mathf.Lerp(settings.WalkStep, settings.RunStep, run), settings.CrouchStep, input.Crouch) * metrics.LegLength;
            float interval = Mathf.Clamp(step / Mathf.Max(Speed, .05f), .14f, .65f);
            float duration = interval * Mathf.Lerp(Mathf.Lerp(.80f, 1.16f, run), .70f, input.Crouch);
            float lift = Mathf.Lerp(Mathf.Lerp(settings.WalkLift, settings.RunLift, run), settings.CrouchLift, input.Crouch) * metrics.LegLength * frame.Scale;
            bool moving = Speed > .04f * metrics.Size;

            bool leftWasSwing = left.Swing, rightWasSwing = right.Swing;
            Advance(left, metrics.LeftAnkle, frame, velocity, interval, lift, dt);
            Advance(right, metrics.RightAnkle, frame, velocity, interval, lift, dt);
            LeftLanded = leftWasSwing && !left.Swing; RightLanded = rightWasSwing && !right.Swing;
            if (LeftLanded || RightLanded) LandingImpact = Mathf.Min(1, LandingImpact + .45f + run * .4f);
            stepTimer -= dt;
            if (moving)
            {
                if (!wasMoving) stepTimer = 0;
                if (stepTimer <= 0)
                {
                    Foot foot = nextFoot == 0 ? left : right;
                    Vector3 rest = nextFoot == 0 ? metrics.LeftAnkle : metrics.RightAnkle;
                    if (!foot.Swing)
                    {
                        Start(foot, rest, frame, velocity, duration, interval);
                        nextFoot = 1 - nextFoot;
                        // Start from a symmetric stance: the first support foot must lift sooner,
                        // before a fast root travels an entire stride beyond the initial plant.
                        stepTimer = interval * (wasMoving ? 1 : .5f);
                    }
                }
            }
            else if (!left.Swing && !right.Swing)
            {
                // Small settling steps also handle stationary turns. A planted foot never follows the root directly.
                float tolerance = settings.IdleFootTolerance * metrics.Size * frame.Scale;
                float leftError = Vector3.Distance(left.Position, Landing(metrics.LeftAnkle, frame, Vector3.zero, out _));
                float rightError = Vector3.Distance(right.Position, Landing(metrics.RightAnkle, frame, Vector3.zero, out _));
                leftError = Mathf.Max(leftError, Quaternion.Angle(left.Rotation, frame.Rotation) > 35 ? tolerance * 2 : 0);
                rightError = Mathf.Max(rightError, Quaternion.Angle(right.Rotation, frame.Rotation) > 35 ? tolerance * 2 : 0);
                if (Mathf.Max(leftError, rightError) > tolerance)
                {
                    bool chooseLeft = leftError >= rightError;
                    Start(chooseLeft ? left : right, chooseLeft ? metrics.LeftAnkle : metrics.RightAnkle,
                        frame, Vector3.zero, .22f, 0);
                }
            }
            wasMoving = moving;
            // One source of truth: torso and arms follow these actual foot placements and swing phases.
            Stride = Mathf.Clamp(frame.LocalVector(left.Position - right.Position).z / (metrics.LegLength * .68f), -1, 1);
            if (left.Swing) Phase = .5f + LeftSwing * .5f;
            else if (right.Swing) Phase = RightSwing * .5f;
            float detail = input.SuppressDetails ? 0 : settings.Details.Weight;
            Left = Target(left, metrics.LeftHip, frame, !left.Swing, detail);
            Right = Target(right, metrics.RightHip, frame, !right.Swing, detail);
        }

        void Initialize(CharacterFrame frame)
        {
            left.Position = Landing(metrics.LeftAnkle, frame, Vector3.zero, out left.Normal);
            right.Position = Landing(metrics.RightAnkle, frame, Vector3.zero, out right.Normal);
            left.Rotation = Quaternion.FromToRotation(frame.Up, left.Normal) * frame.Rotation;
            right.Rotation = Quaternion.FromToRotation(frame.Up, right.Normal) * frame.Rotation;
            left.Swing = right.Swing = false; stepTimer = 0; wasMoving = false; initialized = true;
        }
        void Start(Foot foot, Vector3 rest, CharacterFrame frame, Vector3 velocity, float duration, float interval)
        {
            foot.Start = foot.Position; foot.Elapsed = 0; foot.Duration = duration; foot.Swing = true;
            foot.End = Landing(rest, frame, velocity * (duration + interval * .40f), out foot.Normal);
            foot.StartRotation = foot.Rotation;
            foot.EndRotation = Quaternion.FromToRotation(frame.Up, foot.Normal) * frame.Rotation;
        }
        void Advance(Foot foot, Vector3 rest, CharacterFrame frame, Vector3 velocity, float interval, float lift, float dt)
        {
            if (!foot.Swing) return;
            foot.Elapsed = Mathf.Min(foot.Elapsed + dt, foot.Duration);
            float remaining = foot.Duration - foot.Elapsed;
            Vector3 end = Landing(rest, frame, velocity * (remaining + interval * .40f), out Vector3 normal);
            foot.End = Vector3.Lerp(foot.End, end, 1 - Mathf.Exp(-18 * dt));
            foot.Normal = normal;
            float t = foot.Elapsed / foot.Duration;
            foot.EndRotation = Quaternion.FromToRotation(frame.Up, normal) * frame.Rotation;
            foot.Rotation = Quaternion.Slerp(foot.StartRotation, foot.EndRotation, AnimationMath.Smooth(t));
            foot.Position = Vector3.Lerp(foot.Start, foot.End, AnimationMath.Smooth(t)) +
                frame.Up * (Mathf.Sin(Mathf.PI * t) * lift);
            if (t >= 1) { foot.Swing = false; foot.Position = foot.End; }
        }
        Vector3 Landing(Vector3 rest, CharacterFrame frame, Vector3 lead, out Vector3 normal)
        {
            Vector3 reference = frame.Point(rest) + lead;
            if (ground.Sample(reference, frame.Up, settings.GroundProbeAbove * metrics.Size * frame.Scale,
                settings.GroundProbeBelow * metrics.Size * frame.Scale, out GroundContact contact))
            {
                normal = contact.Normal;
                return contact.Point + normal * (rest.y * frame.Scale);
            }
            normal = frame.Up;
            return reference;
        }
        LimbTarget Target(Foot foot, Vector3 hip, CharacterFrame frame, bool planted, float detail = 0)
        {
            Vector3 hint = frame.Point(hip + new Vector3(Mathf.Sign(hip.x) * .04f, -.25f, .65f) * metrics.Size);
            float t = foot.Swing ? foot.Elapsed / foot.Duration : 0;
            float roll = Mathf.Sin(t * Mathf.PI) * (1 - 2 * t) * settings.Details.SwingFootRoll * detail;
            return new LimbTarget(foot.Position, foot.Rotation * Quaternion.Euler(roll, 0, 0), hint, planted);
        }
    }
}
