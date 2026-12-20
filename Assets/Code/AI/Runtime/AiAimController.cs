using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.AI
{
    public enum AiAimRegion { Body, Head }

    [Serializable]
    public sealed class AiAimSettings
    {
        [Min(0), Tooltip("Visible observations reach the aiming motor after this delay.")]
        public float ObservationDelay = .18f;
        [Min(.03f)] public float ObservationInterval = .08f;
        [Min(.01f)] public float TrackingSeconds = .20f;
        [Range(0, .4f), Tooltip("Limited lead inferred from delayed visible samples, never the target's live velocity.")]
        public float PredictionSeconds = .30f;
        [Min(0)] public float PredictionLimit = .9f;
        [Min(1)] public float TurnDegreesPerSecond = 120;
        [Range(.1f, 15)] public float FireAlignmentDegrees = 5;
        [Min(0)] public float RegionSwitchSeconds = .3f, HeadExtraSeconds = .35f;
        [Min(.01f)] public float SettleSeconds = .9f;
        [Min(0), Tooltip("Persistent aim error, separate from weapon dispersion. Metres plus an angular component.")]
        public float ErrorMetres = .07f, ErrorDegrees = 1.15f;
        [Min(.1f)] public float ErrorChangeSeconds = .75f;
        [Min(0)] public float MovingError = .8f, SuppressedError = 1.2f;
    }

    // Consumes visible snapshots only. No target transforms, hidden velocity, weapon stats or damage rolls.
    public sealed class AiAimController
    {
        struct Observation { public float Time; public Vector3 Point; }
        readonly AiAimSettings settings;
        readonly List<Observation> observations = new List<Observation>();
        object target;
        AiAimRegion region;
        uint random;
        float clock, acquiredAt, readyAt, nextObservation, errorStarted;
        Vector3 delayedPoint, delayedVelocity;
        float delayedTime;
        Vector2 errorFrom, errorTo;
        bool hasObservation;
        public Vector3 Point { get; private set; }
        public bool Ready { get; private set; }
        public float ErrorRadius { get; private set; }

        public AiAimController(AiAimSettings settings, uint seed)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            random = seed == 0 ? 1 : seed;
        }

        public void Reset(Vector3 point)
        {
            target = null; observations.Clear(); hasObservation = Ready = false;
            Point = point; ErrorRadius = 0; delayedVelocity = Vector3.zero;
        }

        // Periodic maps may rebase the observer. Keep its remembered samples in the same image.
        public void Translate(Vector3 delta)
        {
            Point += delta; delayedPoint += delta;
            for (int i = 0; i < observations.Count; i++)
            { var sample = observations[i]; sample.Point += delta; observations[i] = sample; }
        }

        public void Tick(float dt, object visibleTarget, AiAimRegion visibleRegion, Vector3 visiblePoint,
            Vector3 origin, Vector3 forward, float reactionSeconds, float movement, float suppression)
        {
            if (!float.IsFinite(dt) || dt < 0) throw new ArgumentOutOfRangeException(nameof(dt));
            clock += dt; Ready = false;
            if (visibleTarget == null)
            {
                // Losing sight immediately revokes fire and discards queued live observations.
                target = null; observations.Clear(); hasObservation = false; return;
            }
            bool newTarget = !ReferenceEquals(target, visibleTarget);
            if (newTarget || region != visibleRegion)
            {
                target = visibleTarget; region = visibleRegion; acquiredAt = clock;
                readyAt = clock + (newTarget ? Mathf.Max(0, reactionSeconds) : Mathf.Max(0, settings.RegionSwitchSeconds)) +
                    (region == AiAimRegion.Head ? Mathf.Max(0, settings.HeadExtraSeconds) : 0);
                observations.Clear(); hasObservation = false; delayedVelocity = Vector3.zero; nextObservation = clock;
                errorFrom = Disk(); errorTo = Disk(); errorStarted = clock;
            }
            if (clock >= nextObservation)
            {
                observations.Add(new Observation { Time = clock, Point = visiblePoint });
                nextObservation = clock + Mathf.Max(.03f, settings.ObservationInterval);
            }
            while (observations.Count > 0 && observations[0].Time <= clock - Mathf.Max(0, settings.ObservationDelay))
            {
                var sample = observations[0];
                if (hasObservation && sample.Time > delayedTime)
                {
                    float interval = sample.Time - delayedTime;
                    Vector3 velocity = Vector3.ClampMagnitude((sample.Point - delayedPoint) / interval, 6);
                    delayedVelocity = Vector3.Lerp(delayedVelocity, velocity, 1 - Mathf.Exp(-interval / .15f));
                }
                delayedPoint = sample.Point; delayedTime = sample.Time; hasObservation = true; observations.RemoveAt(0);
            }
            if (!hasObservation) return;

            float errorPeriod = Mathf.Max(.1f, settings.ErrorChangeSeconds);
            while (clock - errorStarted >= errorPeriod)
            { errorFrom = errorTo; errorTo = Disk(); errorStarted += errorPeriod; }
            float phase = Mathf.Clamp01((clock - errorStarted) / errorPeriod);
            Vector2 error = Vector2.Lerp(errorFrom, errorTo, phase * phase * (3 - 2 * phase));
            Vector3 direction = delayedPoint - origin;
            float distance = Mathf.Max(.1f, direction.magnitude);
            direction = direction.sqrMagnitude > .000001f ? direction.normalized : forward.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, direction);
            if (right.sqrMagnitude < .0001f) right = Vector3.right;
            right.Normalize(); Vector3 up = Vector3.Cross(direction, right).normalized;
            float settling = Mathf.Clamp01((clock - acquiredAt) / Mathf.Max(.01f, settings.SettleSeconds));
            ErrorRadius = (Mathf.Max(0, settings.ErrorMetres) + distance * Mathf.Tan(Mathf.Clamp(settings.ErrorDegrees, 0, 15) * Mathf.Deg2Rad)) *
                Mathf.Lerp(1.8f, 1, settling) * (1 + Mathf.Clamp01(movement) * Mathf.Max(0, settings.MovingError) +
                (1 - Mathf.Clamp01(suppression)) * Mathf.Max(0, settings.SuppressedError)) * (region == AiAimRegion.Head ? 1.35f : 1);
            Vector3 prediction = Vector3.ClampMagnitude(delayedVelocity * Mathf.Clamp(settings.PredictionSeconds, 0, .4f), Mathf.Max(0, settings.PredictionLimit));
            Vector3 desired = delayedPoint + prediction + (right * error.x + up * error.y) * ErrorRadius;
            Vector3 current = Point - origin, desiredDelta = desired - origin;
            if (current.sqrMagnitude < .000001f) current = forward.sqrMagnitude > .000001f ? forward : Vector3.forward;
            float blend = 1 - Mathf.Exp(-dt / Mathf.Max(.01f, settings.TrackingSeconds));
            float angle = Vector3.Angle(current, desiredDelta);
            float turn = angle > .00001f ? Mathf.Min(blend, Mathf.Max(1, settings.TurnDegreesPerSecond) * dt / angle) : 1;
            Vector3 turned = Vector3.Slerp(current.normalized, desiredDelta.normalized, turn).normalized;
            Point = origin + turned * Mathf.Lerp(current.magnitude, desiredDelta.magnitude, blend);
            // Alignment is to the imperfect, delayed aim, never to the true target centre.
            Ready = clock >= readyAt && Vector3.Angle(turned, desiredDelta) <= Mathf.Clamp(settings.FireAlignmentDegrees, .1f, 15);
        }

        float Next()
        {
            random ^= random << 13; random ^= random >> 17; random ^= random << 5;
            return (random >> 8) * (1f / 16777216f);
        }
        Vector2 Disk()
        {
            float radius = Mathf.Sqrt(Next()), angle = Next() * Mathf.PI * 2;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
    }
}
