using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    /// <summary>One stride clock owns stance, swing and flight. Reach can release a plant early without resetting cadence.</summary>
    public sealed class GaitPlanner
    {
        sealed class Foot
        {
            public Vector3 Position, Start, End, ToeAnchor, Normal = Vector3.up;
            public Quaternion Rotation = Quaternion.identity, StartRotation, EndRotation;
            public float Progress, StartPhase, LastPhase, SettleElapsed, SettleDuration, InitialTrail, RecoveryRun, ToePitch;
            public bool Swing, Settling, Handoff, ToeSupport;
        }
        readonly Foot left = new Foot(), right = new Foot();
        readonly SkeletonMetrics metrics;
        readonly AnimationSettings settings;
        readonly IGroundProbe ground;
        bool initialized, wasMoving, grounded, preferredStart, preferredLeft;
        float cycleRate;
        Vector3 previousRoot, rootTravel;
        LegReach leftReach, rightReach;
        public float Phase { get; private set; }
        public float Speed { get; private set; }
        public float RunWeight { get; private set; }
        public float FlightWeight { get; private set; }
        public float VerticalOffset { get; private set; }
        public float StepsPerSecond => wasMoving ? cycleRate * 2 : 0;
        public LimbTarget Left { get; private set; }
        public LimbTarget Right { get; private set; }
        public float LeftSupport => grounded && !left.Swing ? 1 : 0;
        public float RightSupport => grounded && !right.Swing ? 1 : 0;
        public float LeftSwing => left.Swing ? left.Progress : 0;
        public float RightSwing => right.Swing ? right.Progress : 0;
        public float LeftToePitch => ToePitch(left);
        public float RightToePitch => ToePitch(right);
        static float ToePitch(Foot foot) => foot.ToeSupport ? foot.ToePitch :
            foot.Swing ? foot.ToePitch * (1 - AnimationMath.Smooth(foot.Progress / .3f)) : 0;
        public float Stride { get; private set; }
        public float LandingImpact { get; private set; }
        public bool LeftLanded { get; private set; }
        public bool RightLanded { get; private set; }
        float MaximumTrail => Mathf.Lerp(settings.MaximumFootTrail, settings.RunMaximumFootTrail, RunWeight);

        public GaitPlanner(SkeletonMetrics metrics, AnimationSettings settings, IGroundProbe ground)
        { this.metrics = metrics; this.settings = settings; this.ground = ground; }
        public void Reset()
        {
            initialized = wasMoving = grounded = preferredStart = false;
            Phase = Speed = RunWeight = FlightWeight = VerticalOffset = cycleRate = Stride = LandingImpact = 0;
            LeftLanded = RightLanded = false;
        }
        public void TranslateWorld(Vector3 delta)
        {
            previousRoot += delta; left.Position += delta; right.Position += delta;
            left.ToeAnchor += delta; right.ToeAnchor += delta;
            // Swing Start/End are root-relative offsets and must not be shifted.
            Left = Left.Translated(delta); Right = Right.Translated(delta);
        }
        public void AdoptFeet(CharacterFrame frame, LimbTarget leftTarget, LimbTarget rightTarget, bool leftFirst)
        {
            Adopt(left, leftTarget, frame.Up); Adopt(right, rightTarget, frame.Up);
            initialized = true; wasMoving = false; previousRoot = frame.Position;
            preferredStart = true; preferredLeft = leftFirst;
        }
        static void Adopt(Foot foot, LimbTarget target, Vector3 up)
        {
            foot.Position = foot.Start = foot.End = target.Position;
            foot.Rotation = foot.StartRotation = foot.EndRotation = target.Rotation;
            foot.Normal = up; foot.Swing = foot.Settling = foot.ToeSupport = false; foot.Handoff = true; foot.Progress = foot.ToePitch = 0;
        }
        public void Tick(CharacterFrame frame, AnimationInput input, float dt, CharacterPose previousPose = null)
        {
            Vector3 velocity = Vector3.ProjectOnPlane(input.Velocity, frame.Up);
            grounded = input.Grounded; LeftLanded = RightLanded = false;
            LandingImpact *= Mathf.Exp(-18 * dt); Speed = velocity.magnitude / frame.Scale;
            FlightWeight = VerticalOffset = 0;
            RunWeight = input.Sprint * (1 - input.Crouch) * Mathf.Clamp01(Speed / (1.4f * metrics.Size));
            bool reset = !initialized || Vector3.Distance(frame.Position, previousRoot) > settings.TeleportDistance * metrics.Size * frame.Scale;
            leftReach = Workspace(true, frame, input, reset ? null : previousPose);
            rightReach = Workspace(false, frame, input, reset ? null : previousPose);
            if (reset)
                Initialize(frame);
            rootTravel = reset ? Vector3.zero : frame.Position - previousRoot;
            previousRoot = frame.Position;
            if (!grounded)
            {
                left.Swing = right.Swing = left.ToeSupport = right.ToeSupport = false;
                left.Position = frame.Point(metrics.LeftAnkle + Vector3.up * (.1f * metrics.LegLength));
                right.Position = frame.Point(metrics.RightAnkle + Vector3.up * (.1f * metrics.LegLength));
                left.Rotation = right.Rotation = frame.Rotation;
                initialized = false; wasMoving = false; Stride = 0;
                Left = Target(left, metrics.LeftHip, frame, false, 0); Right = Target(right, metrics.RightHip, frame, false, 0); return;
            }
            bool moving = Speed > .04f * metrics.Size;
            float step = Mathf.Lerp(Mathf.Lerp(settings.WalkStep, settings.RunStep, RunWeight), settings.CrouchStep, input.Crouch) * metrics.LegLength;
            float gaitMultiplier = Mathf.Lerp(settings.GaitSpeedMultiplier, settings.RunGaitSpeedMultiplier, RunWeight);
            float targetRate = Mathf.Clamp(Speed / Mathf.Max(step, .01f), .8f, settings.MaximumStepsPerSecond) * .5f * gaitMultiplier;
            float duty = Mathf.Lerp(settings.WalkDutyFactor, settings.RunDutyFactor, RunWeight);
            float width = Mathf.Lerp(Mathf.Lerp(settings.WalkStepWidth, settings.RunStepWidth, RunWeight), settings.CrouchStepWidth, input.Crouch);
            float lift = Mathf.Lerp(Mathf.Lerp(settings.WalkLift, settings.RunLift, RunWeight), settings.CrouchLift, input.Crouch) * metrics.LegLength * frame.Scale;
            bool leftWasSwing = left.Swing, rightWasSwing = right.Swing;
            if (moving)
            {
                bool starting = !wasMoving;
                if (starting)
                {
                    bool trailingLeft = preferredStart ? preferredLeft : Vector3.Dot(left.Position - right.Position, velocity) < 0;
                    Phase = trailingLeft ? .5f : 0; cycleRate = targetRate; preferredStart = false;
                }
                else
                {
                    cycleRate = AnimationMath.Damp(cycleRate, targetRate, 8, dt);
                    Phase = Mathf.Repeat(Phase + cycleRate * dt, 1);
                }
                MovingFoot(left, true, Phase, leftReach, frame, velocity, duty, width, lift, starting, dt);
                MovingFoot(right, false, Mathf.Repeat(Phase + .5f, 1), rightReach, frame, velocity, duty, width, lift, starting, dt);
                // Less than 50% stance creates two genuine double-swing windows per stride.
                float stepPhase = Mathf.Repeat(Phase * 2, 1), support = Mathf.Min(1, duty * 2);
                if (stepPhase > support && left.Swing && right.Swing)
                {
                    float t = (stepPhase - support) / (1 - support);
                    FlightWeight = Mathf.Pow(Mathf.Sin(t * Mathf.PI), 2);
                }
                float height = RunCycle.Height(Phase);
                VerticalOffset = height * (height >= 0 ? settings.RunFlightLift : settings.RunCompression) * RunWeight;
            }
            else
            {
                // Ending an existing swing and stationary repositioning use the same foot trajectory.
                if (wasMoving)
                {
                    if (left.Swing || left.ToeSupport) Settle(left, true, frame, .25f);
                    if (right.Swing || right.ToeSupport) Settle(right, false, frame, .25f);
                }
                AdvanceSettle(left, true, leftReach, frame, lift, dt); AdvanceSettle(right, false, rightReach, frame, lift, dt);
                // Turning in place can exhaust one leg's workspace even while the other foot is settling.
                if (!left.Swing && !leftReach.Contains(left.Position, Vector3.zero)) Settle(left, true, frame, .28f);
                if (!right.Swing && !rightReach.Contains(right.Position, Vector3.zero)) Settle(right, false, frame, .28f);
                if (!left.Swing && !right.Swing)
                {
                    float tolerance = settings.IdleFootTolerance * metrics.Size * frame.Scale;
                    float Error(Foot f, bool isLeft) => Mathf.Max(Vector3.Distance(f.Position, IdleLanding(isLeft, frame, out _)),
                        PlantedTurn(f, frame) > settings.MaximumPlantedTurn ? tolerance * 2 : 0);
                    float l = Error(left, true), r = Error(right, false);
                    if (Mathf.Max(l, r) > tolerance) Settle(l >= r ? left : right, l >= r, frame, .28f);
                }
            }
            LeftLanded = leftWasSwing && !left.Swing; RightLanded = rightWasSwing && !right.Swing;
            if (LeftLanded || RightLanded) LandingImpact = Mathf.Min(1, LandingImpact + .45f + RunWeight * .4f);
            wasMoving = moving;
            Stride = Mathf.Clamp(frame.LocalVector(left.Position - right.Position).z / (metrics.LegLength * .8f), -1, 1);
            float detail = input.SuppressDetails ? 0 : settings.Details.Weight;
            Left = Target(left, metrics.LeftHip, frame, !left.Swing && !left.ToeSupport, detail);
            Right = Target(right, metrics.RightHip, frame, !right.Swing && !right.ToeSupport, detail);
        }
        LegReach Workspace(bool isLeft, CharacterFrame frame, AnimationInput input, CharacterPose previous)
        {
            float length = isLeft ? metrics.LeftLegLength : metrics.RightLegLength;
            float thigh = isLeft ? metrics.LeftUpperLegLength : metrics.RightUpperLegLength;
            Vector3 hip = isLeft ? metrics.LeftHip : metrics.RightHip;
            // Predict with the same sprint pelvis height used by BodyPoseModel.
            float drop = Mathf.Lerp(settings.StandingDrop, settings.RunDrop, RunWeight);
            Vector3 offset = new Vector3(0, -(drop + settings.CrouchDrop * input.Crouch) * metrics.LegLength, -.06f * input.Crouch * metrics.Size);
            if (previous != null)
            {
                hip = metrics.Hips + previous.HipsRotation * (hip - metrics.Hips);
                // Compression is intentional support motion, not a reach-induced pelvis
                // correction. Excluding it releases the foot while the bent leg still has room.
                float height = RunCycle.Height(Phase);
                offset.y += height * (height >= 0 ? settings.RunFlightLift : settings.RunCompression) * RunWeight * metrics.LegLength;
                // Use the displayed hip pose, but never conceal an overextended support leg by
                // feeding last frame's reach-induced pelvis drop back into the release decision.
                offset.x = previous.HipsOffset.x;
                offset.y = Mathf.Max(offset.y, previous.HipsOffset.y);
                offset.z = previous.HipsOffset.z;
            }
            return new LegReach(frame.Point(hip + offset), thigh * frame.Scale, (length - thigh) * frame.Scale, settings.MinimumKneeBend);
        }
        static float PlantedTurn(Foot foot, CharacterFrame frame) =>
            Vector3.Angle(Vector3.ProjectOnPlane(foot.Rotation * Vector3.forward, frame.Up), frame.Forward);
        bool MustRelease(Foot foot, LegReach reach, CharacterFrame frame, Vector3 velocity, float phase, float duty, float dt)
        {
            float untilLift = Mathf.Max(0, duty - phase) / Mathf.Max(cycleRate, .01f);
            // During sprint, retain a usable plant until the next posed frame would exhaust
            // its workspace. A fixed 0.1 s preview consumes most of a slower stride's support.
            float lookAhead = Mathf.Lerp(settings.FootReleaseLookAhead, Mathf.Min(settings.FootReleaseLookAhead, dt), RunWeight);
            Vector3 travel = velocity * Mathf.Min(lookAhead, untilLift);
            return !reach.Contains(foot.Position, travel) || PlantedTurn(foot, frame) > settings.MaximumPlantedTurn ||
                Vector3.Dot(reach.Hip + travel - foot.Position, velocity.normalized) > MaximumTrail * reach.Length;
        }
        void MovingFoot(Foot foot, bool isLeft, float phase, LegReach reach, CharacterFrame frame, Vector3 velocity,
            float duty, float width, float lift, bool starting, float dt)
        {
            bool landed = false;
            if (!starting && phase < foot.LastPhase && foot.Swing)
            {
                // Land where the current swing was going. Replacing the endpoint with a fresh
                // velocity prediction here snaps the foot on reversals and stance changes.
                float ankleHeight = isLeft ? metrics.LeftAnkle.y : metrics.RightAnkle.y;
                foot.Position = ReachableGround(frame.Position + foot.End - frame.Up * ankleHeight * frame.Scale,
                    ankleHeight, reach, frame, velocity.normalized, out foot.Normal);
                foot.Rotation = Quaternion.FromToRotation(frame.Up, foot.Normal) * frame.Rotation;
                foot.Swing = foot.Settling = foot.ToeSupport = false; foot.Progress = foot.ToePitch = 0; landed = true;
            }
            bool exhausted = !foot.Swing && !landed && MustRelease(foot, reach, frame, velocity, phase, duty, dt);
            bool hasToes = isLeft ? metrics.HasLeftToes : metrics.HasRightToes;
            Vector3 toeOffset = ((isLeft ? metrics.LeftToes - metrics.LeftAnkle : metrics.RightToes - metrics.RightAnkle)) * frame.Scale;
            // The reference pushes off a stationary forefoot while the heel rises. Keeping
            // the ankle locked through this interval either straightens the leg or releases
            // it too early. Planted means ankle lock; Support includes this toe pivot.
            bool pushOff = phase >= duty * .45f && Vector3.Dot(reach.Hip - foot.Position, velocity.normalized) > 0;
            if (!foot.Swing && !foot.ToeSupport && (exhausted || pushOff) && phase < duty && RunWeight > .5f && hasToes && !starting &&
                Vector3.Dot(frame.Forward, velocity.normalized) > .5f &&
                PlantedTurn(foot, frame) < settings.MaximumPlantedTurn)
            {
                foot.ToeSupport = true; foot.ToePitch = 0; foot.StartPhase = phase;
                foot.StartRotation = foot.Rotation;
                foot.ToeAnchor = foot.Position + foot.Rotation * toeOffset;
            }
            if (foot.ToeSupport)
            {
                float t = Mathf.Clamp01((phase - foot.StartPhase) / Mathf.Max(.01f, duty - foot.StartPhase));
                float pitch = 40 * AnimationMath.Smooth(t) * RunWeight;
                Quaternion rotation = foot.StartRotation * Quaternion.Euler(pitch, 0, 0);
                Vector3 ankle = foot.ToeAnchor - rotation * toeOffset;
                if (phase < duty && RunWeight > .4f && reach.Contains(ankle, Vector3.zero) && PlantedTurn(foot, frame) < settings.MaximumPlantedTurn)
                {
                    foot.Position = ankle; foot.Rotation = rotation; foot.ToePitch = pitch; foot.LastPhase = phase;
                    return;
                }
                // Start the airborne recovery from the last reachable pivot, without a snap.
                foot.ToeSupport = false; exhausted = true;
            }
            bool release = !foot.Swing && !landed && (phase >= duty || exhausted);
            if (release || (starting && foot.Swing))
            {
                foot.Start = foot.Position - frame.Position; foot.StartRotation = foot.Rotation;
                foot.Swing = true; foot.Settling = false; foot.StartPhase = phase;
                foot.RecoveryRun = RunWeight;
                foot.InitialTrail = MaximumTrail * reach.Length;
                if (foot.Handoff) foot.InitialTrail = Mathf.Max(foot.InitialTrail, Vector3.Dot(reach.Hip - foot.Position, velocity.normalized));
                foot.Handoff = false;
                foot.End = MovingLanding(isLeft, reach, frame, velocity, duty, width, out foot.Normal) - frame.Position;
            }
            // An early-released foot follows the same swing until the next scheduled contact.
            // It must keep advancing even while the global phase still lies in the support interval.
            if (foot.Swing)
            {
                Vector3 previousRelativePosition = foot.Position + rootTravel;
                float t = Mathf.Clamp01((phase - foot.StartPhase) / Mathf.Max(.01f, 1 - foot.StartPhase));
                Vector3 end = MovingLanding(isLeft, reach, frame, velocity, duty, width, out Vector3 normal) - frame.Position;
                // Commit the contact during the final third of recovery. A sudden speed or
                // stance change must not shift the landing point underneath a descending foot.
                float retarget = 1 - AnimationMath.Smooth((t - .65f) / .35f);
                Vector3 filteredEnd = AnimationMath.Damp(foot.End, end, 18 * retarget, dt);
                foot.End = Vector3.MoveTowards(foot.End, filteredEnd, settings.LandingRetargetSpeed * reach.Length * retarget * dt);
                foot.Normal = normal;
                foot.EndRotation = Quaternion.FromToRotation(frame.Up, normal) * frame.Rotation;
                Trajectory(foot, frame, t, lift, foot.RecoveryRun);
                // A start/stance handoff can leave only part of a stride for recovery.
                // Bound that transient in root space (reference peak ~5.3 leg lengths/s),
                // while retaining the scheduled contact and the steady-state curve.
                if (RunWeight > .01f)
                    foot.Position = Vector3.MoveTowards(previousRelativePosition, foot.Position, 6.5f * reach.Length * dt);
                Vector3 direction = velocity.normalized;
                // A handoff from a split/kneeling stance may already exceed the normal trail.
                // Recover that initial offset during the first part of this swing, without a snap.
                float trailLimit = Mathf.Lerp(foot.InitialTrail, MaximumTrail * reach.Length, AnimationMath.Smooth(t / .35f));
                float excess = Vector3.Dot(reach.Hip - foot.Position, direction) - trailLimit;
                if (excess > 0) foot.Position += direction * excess;
                foot.Position = reach.Limit(foot.Position);
            }
            foot.LastPhase = phase;
        }
        Vector3 MovingLanding(bool isLeft, LegReach reach, CharacterFrame frame, Vector3 velocity, float duty, float width, out Vector3 normal)
        {
            Vector3 direction = velocity.normalized, lateral = Vector3.Cross(frame.Up, direction).normalized;
            float alignment = Vector3.Dot(lateral, frame.Rotation * Vector3.right);
            if (alignment < -.001f) lateral = -lateral;
            float side = Mathf.Sign(isLeft ? metrics.LeftAnkle.x : metrics.RightAnkle.x);
            // Swing offsets travel with the root, so predict only the following support interval.
            // Adding the remaining swing travel here would count root movement twice.
            float contactHalf = duty / (2 * Mathf.Max(cycleRate, .01f));
            Vector3 reference = frame.Position + direction * Vector3.Dot(reach.Hip - frame.Position, direction) + velocity * contactHalf +
                lateral * (side * width * metrics.LegLength * frame.Scale * .5f);
            float ankleHeight = isLeft ? metrics.LeftAnkle.y : metrics.RightAnkle.y;
            return ReachableGround(reference, ankleHeight, reach, frame, direction, out normal);
        }
        Vector3 ReachableGround(Vector3 reference, float ankleHeight, LegReach reach, CharacterFrame frame, Vector3 direction, out Vector3 normal)
        {
            Vector3 point = Ground(reference, ankleHeight, frame, out normal);
            Vector3 axis = Vector3.ProjectOnPlane(direction, normal).normalized;
            float excess = Vector3.Dot(reach.Hip - point, direction) - MaximumTrail * reach.Length;
            if (excess > 0) point += axis * (excess / Mathf.Max(.1f, Vector3.Dot(axis, direction)));
            Vector3 limited = reach.LimitStep(point, normal, direction);
            if ((limited - point).sqrMagnitude > .000001f)
                limited = Ground(limited - normal * ankleHeight * frame.Scale, ankleHeight, frame, out normal);
            return reach.Limit(limited);
        }
        Vector3 IdleLanding(bool isLeft, CharacterFrame frame, out Vector3 normal)
        {
            Vector3 ankle = isLeft ? metrics.LeftAnkle : metrics.RightAnkle;
            Vector3 rest = new Vector3(Mathf.Sign(ankle.x) * settings.IdleStepWidth * metrics.LegLength * .5f, 0,
                (isLeft ? 1 : -1) * settings.IdleStepStagger * metrics.LegLength * .5f);
            return Ground(frame.Point(rest), ankle.y, frame, out normal);
        }
        Vector3 Ground(Vector3 reference, float ankleHeight, CharacterFrame frame, out Vector3 normal)
        {
            if (ground.Sample(reference, frame.Up, settings.GroundProbeAbove * metrics.Size * frame.Scale,
                settings.GroundProbeBelow * metrics.Size * frame.Scale, out GroundContact contact))
            { normal = contact.Normal; return contact.Point + normal * (ankleHeight * frame.Scale); }
            normal = frame.Up; return reference + frame.Up * (ankleHeight * frame.Scale);
        }
        void Initialize(CharacterFrame frame)
        {
            Vector3 l = IdleLanding(true, frame, out Vector3 ln), r = IdleLanding(false, frame, out Vector3 rn);
            Adopt(left, new LimbTarget(l, Quaternion.FromToRotation(frame.Up, ln) * frame.Rotation, Vector3.zero, true), ln);
            Adopt(right, new LimbTarget(r, Quaternion.FromToRotation(frame.Up, rn) * frame.Rotation, Vector3.zero, true), rn);
            left.Handoff = right.Handoff = false;
            wasMoving = false; initialized = true; preferredStart = false; Phase = 0;
        }
        void Settle(Foot foot, bool isLeft, CharacterFrame frame, float duration)
        {
            foot.ToeSupport = false;
            foot.Start = foot.Position - frame.Position; foot.StartRotation = foot.Rotation;
            foot.End = IdleLanding(isLeft, frame, out foot.Normal) - frame.Position;
            foot.EndRotation = Quaternion.FromToRotation(frame.Up, foot.Normal) * frame.Rotation;
            foot.Swing = foot.Settling = true; foot.SettleElapsed = foot.Progress = 0; foot.SettleDuration = duration / settings.GaitSpeedMultiplier;
        }
        void AdvanceSettle(Foot foot, bool isLeft, LegReach reach, CharacterFrame frame, float lift, float dt)
        {
            if (!foot.Swing || !foot.Settling) return;
            foot.End = IdleLanding(isLeft, frame, out foot.Normal) - frame.Position;
            foot.EndRotation = Quaternion.FromToRotation(frame.Up, foot.Normal) * frame.Rotation;
            foot.SettleElapsed = Mathf.Min(foot.SettleElapsed + dt, foot.SettleDuration);
            float clearance = Mathf.Max(0, lift - Mathf.Max(0, Vector3.Dot(foot.Start - foot.End, frame.Up)));
            Trajectory(foot, frame, foot.SettleElapsed / foot.SettleDuration, clearance);
            foot.Position = reach.Limit(foot.Position);
            if (foot.Progress >= 1) { foot.Position = frame.Position + foot.End; foot.Swing = foot.Settling = false; }
        }
        static void Trajectory(Foot foot, CharacterFrame frame, float t, float lift, float run = 0)
        {
            foot.Progress = t;
            Vector2 recovery = RunCycle.Recovery(t);
            float along = Mathf.Lerp(AnimationMath.Smooth(t), recovery.x, run);
            // Keep terrain height interpolation monotonic even when the running heel kicks back.
            Vector3 travel = Vector3.ProjectOnPlane(foot.End - foot.Start, frame.Up);
            float runLift = Mathf.Max(0, lift - Mathf.Max(0, Vector3.Dot(foot.Start - foot.End, frame.Up)) * (1 - AnimationMath.Smooth(.4f)));
            foot.Position = frame.Position + Vector3.Lerp(foot.Start, foot.End, AnimationMath.Smooth(t)) +
                travel * (along - AnimationMath.Smooth(t)) + frame.Up * Mathf.Lerp(Mathf.Sin(Mathf.PI * t) * lift, recovery.y * runLift, run);
            foot.Rotation = Quaternion.Slerp(foot.StartRotation, foot.EndRotation, AnimationMath.Smooth(t));
        }
        LimbTarget Target(Foot foot, Vector3 hip, CharacterFrame frame, bool planted, float detail)
        {
            Vector3 hint = frame.Point(hip + new Vector3(Mathf.Sign(hip.x) * .04f, -.25f, .65f) * metrics.Size);
            float t = foot.Swing ? foot.Progress : 0;
            float roll = Mathf.Sin(t * Mathf.PI) * (1 - 2 * t) * settings.Details.SwingFootRoll * detail;
            // Point the recovering toes down, then return to the ground angle before contact. This is part of
            // the running silhouette rather than optional decorative foot wobble.
            roll = Mathf.Lerp(roll, (42 * Mathf.Sin(Mathf.PI * t) - 24 * Mathf.Sin(Mathf.PI * t) * t) * (1 - AnimationMath.Smooth((t - .72f) / .28f)), RunWeight);
            return new LimbTarget(foot.Position, foot.Rotation * Quaternion.Euler(roll, 0, 0), hint, planted);
        }
    }
}
