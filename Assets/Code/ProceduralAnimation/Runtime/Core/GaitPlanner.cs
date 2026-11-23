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
        bool initialized, wasMoving;
        int nextFoot;
        float stepTimer;
        Vector3 previousRoot;
        public float Phase { get; private set; }
        public float Speed { get; private set; }
        public LimbTarget Left { get; private set; }
        public LimbTarget Right { get; private set; }

        public GaitPlanner(SkeletonMetrics metrics, AnimationSettings settings, IGroundProbe ground)
        { this.metrics = metrics; this.settings = settings; this.ground = ground; }

        public void Reset() { initialized = wasMoving = false; Phase = stepTimer = 0; nextFoot = 0; }

        public void Tick(CharacterFrame frame, AnimationInput input, float dt)
        {
            Vector3 velocity = Vector3.ProjectOnPlane(input.Velocity, frame.Up);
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
                return;
            }
            float run = input.Sprint * (1 - input.Crouch);
            float step = Mathf.Lerp(Mathf.Lerp(settings.WalkStep, settings.RunStep, run), settings.CrouchStep, input.Crouch) * metrics.LegLength;
            float interval = Mathf.Clamp(step / Mathf.Max(Speed, .05f), .14f, .65f);
            float duration = interval * Mathf.Lerp(.80f, 1.16f, run);
            float lift = Mathf.Lerp(Mathf.Lerp(settings.WalkLift, settings.RunLift, run), settings.CrouchLift, input.Crouch) * metrics.LegLength * frame.Scale;
            bool moving = Speed > .04f * metrics.Size;

            Advance(left, metrics.LeftAnkle, frame, velocity, interval, lift, dt);
            Advance(right, metrics.RightAnkle, frame, velocity, interval, lift, dt);
            stepTimer -= dt;
            if (moving)
            {
                Phase = Mathf.Repeat(Phase + Speed * dt / (2 * step), 1);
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
                if (Mathf.Max(leftError, rightError) > tolerance)
                {
                    bool chooseLeft = leftError >= rightError;
                    Start(chooseLeft ? left : right, chooseLeft ? metrics.LeftAnkle : metrics.RightAnkle,
                        frame, Vector3.zero, .22f, 0);
                }
            }
            wasMoving = moving;
            Left = Target(left, metrics.LeftHip, frame, !left.Swing);
            Right = Target(right, metrics.RightHip, frame, !right.Swing);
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
        LimbTarget Target(Foot foot, Vector3 hip, CharacterFrame frame, bool planted)
        {
            Vector3 hint = frame.Point(hip + new Vector3(Mathf.Sign(hip.x) * .04f, -.25f, .65f) * metrics.Size);
            return new LimbTarget(foot.Position, foot.Rotation, hint, planted);
        }
    }
}
