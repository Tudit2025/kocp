using System;
using UnityEngine;

namespace Kocp.AI
{
    public enum AiVisualReaction { None, Acquisition, Reacquisition, TargetSwitch }

    [Serializable]
    public sealed class AiReactionSettings
    {
        [Min(0), Tooltip("Delay when a previously recognized target reappears within RecognitionMemorySeconds.")]
        public float ReacquireSeconds = .45f;
        [Min(0), Tooltip("Delay when switching from a recognized target to another visible target.")]
        public float SwitchTargetSeconds = .55f;
        [Min(0), Tooltip("Delay before acting on a heard gunshot. Repeated shots do not restart the pending reaction.")]
        public float HearingSeconds = .45f;
        [Min(0), Tooltip("Delay before seeking cover in response to suppression, low health or an empty weapon.")]
        public float ThreatSeconds = .35f;
        [Min(0), Tooltip("Random +/- seconds, sampled once per event with a separate reaction seed.")]
        public float VariationSeconds = .15f;
        [Min(0), Tooltip("Extra visual reaction time at 180 degrees from the current facing; scales with bearing.")]
        public float PeripheralExtraSeconds = .3f;
        [Min(0), Tooltip("Extra visual reaction time scaled by 1 minus the shooter's suppression coefficient.")]
        public float SuppressedExtraSeconds = .4f;
        [Min(0), Tooltip("How long a recognized target qualifies for reacquisition/switch delays after losing sight.")]
        public float RecognitionMemorySeconds = 4;
    }

    // Processes already-visible identities and audible event timestamps, never hidden transforms.
    // Reaction, aim tracking and weapon preparation are separate stages with independent random streams.
    public sealed class AiReactionController
    {
        readonly AiReactionSettings settings;
        readonly System.Random random;
        object visible, recognized;
        double clock, visualAt, heardAt, threatAt, recognizedAt = double.NegativeInfinity;
        float latestClue = float.NegativeInfinity;
        bool hearingPending, threatPending;
        public AiVisualReaction VisualKind { get; private set; }
        public bool VisualReady { get; private set; }
        public float VisualRemaining => visible == null ? 0 : (float)Math.Max(0, visualAt - clock);
        public float VisualDelay { get; private set; }
        public bool HearingReady { get; private set; }
        public float AcceptedClueTime { get; private set; } = float.NegativeInfinity;
        public float HearingRemaining => hearingPending ? (float)Math.Max(0, heardAt - clock) : 0;
        public bool ThreatReady { get; private set; }
        public float ThreatRemaining => threatPending ? (float)Math.Max(0, threatAt - clock) : 0;

        public AiReactionController(AiReactionSettings settings, int seed)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            random = new System.Random(seed);
        }

        public void Reset()
        {
            visible = recognized = null; recognizedAt = double.NegativeInfinity;
            VisualKind = AiVisualReaction.None; VisualReady = HearingReady = ThreatReady = false;
            VisualDelay = 0; hearingPending = threatPending = false;
            latestClue = AcceptedClueTime = float.NegativeInfinity;
        }

        public void Tick(float dt, object visibleTarget, float acquisitionSeconds, float bearingDegrees, float suppression,
            bool hasClue = false, float clueTime = float.NegativeInfinity, bool threatened = false)
        {
            if (!float.IsFinite(dt) || dt < 0) throw new ArgumentOutOfRangeException(nameof(dt));
            clock += dt;
            ObserveVisual(visibleTarget, acquisitionSeconds, bearingDegrees, suppression);
            ObserveHearing(hasClue, clueTime);
            if (!threatened) { threatPending = false; ThreatReady = false; }
            else
            {
                if (!threatPending) { threatPending = true; threatAt = clock + Delay(settings.ThreatSeconds); }
                ThreatReady = clock >= threatAt;
            }
        }

        void ObserveVisual(object target, float acquisitionSeconds, float bearingDegrees, float suppression)
        {
            VisualReady = false;
            if (target == null) { visible = null; VisualKind = AiVisualReaction.None; VisualDelay = 0; return; }
            if (!ReferenceEquals(visible, target))
            {
                bool remember = recognized != null && clock - recognizedAt <= Nonnegative(settings.RecognitionMemorySeconds);
                VisualKind = !remember ? AiVisualReaction.Acquisition : ReferenceEquals(recognized, target) ?
                    AiVisualReaction.Reacquisition : AiVisualReaction.TargetSwitch;
                float seconds = VisualKind == AiVisualReaction.Acquisition ? acquisitionSeconds :
                    VisualKind == AiVisualReaction.Reacquisition ? settings.ReacquireSeconds : settings.SwitchTargetSeconds;
                float context = Nonnegative(settings.PeripheralExtraSeconds) * Mathf.Clamp01(Nonnegative(bearingDegrees) / 180) +
                    Nonnegative(settings.SuppressedExtraSeconds) * (1 - (float.IsFinite(suppression) ? Mathf.Clamp01(suppression) : 1));
                VisualDelay = Delay(seconds, context); visualAt = clock + VisualDelay; visible = target;
            }
            VisualReady = clock >= visualAt;
            if (VisualReady) { recognized = target; recognizedAt = clock; }
        }

        void ObserveHearing(bool hasClue, float clueTime)
        {
            if (!hasClue || !float.IsFinite(clueTime))
            {
                hearingPending = HearingReady = false;
                latestClue = AcceptedClueTime = float.NegativeInfinity;
                return;
            }
            if (clueTime != latestClue)
            {
                latestClue = clueTime;
                if (!hearingPending) { hearingPending = true; heardAt = clock + Delay(settings.HearingSeconds); }
            }
            if (hearingPending && clock >= heardAt)
            {
                AcceptedClueTime = latestClue; HearingReady = true; hearingPending = false;
            }
        }

        float Delay(float seconds, float extra = 0)
        {
            float variation = Nonnegative(settings.VariationSeconds);
            float offset = variation > 0 ? ((float)random.NextDouble() * 2 - 1) * variation : 0;
            return Mathf.Max(0, Nonnegative(seconds) + extra + offset);
        }
        static float Nonnegative(float value) => float.IsFinite(value) ? Mathf.Max(0, value) : 0;
    }
}
