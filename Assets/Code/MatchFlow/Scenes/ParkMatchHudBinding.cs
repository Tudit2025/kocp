using System;
using System.Collections.Generic;
using Kocp.MatchFlow.Unity;
using Kocp.SceneReview;
using UnityEngine;

namespace Kocp.MatchFlow.Scenes
{
    /// <summary>Read-only projection into the park HUD's clock port, never another LateUpdate timer writer.</summary>
    public sealed class ParkMatchHudBinding : MonoBehaviour, IMatchFlowObserver
    {
        public ParkCombatHud Hud;
        MatchSnapshot snapshot;
        Func<float> clock;
        public void Present(MatchSnapshot value, IReadOnlyList<FlowEvent> events)
        {
            snapshot = value;
            if (!Hud) return;
            if (clock == null) clock = () => snapshot == null ? 0 : snapshot.RemainingMilliseconds / 1000f;
            if (Hud.RemainingSecondsSource != null && Hud.RemainingSecondsSource != clock)
                throw new InvalidOperationException("HUD clock already has an owner.");
            Hud.RemainingSecondsSource = clock;
        }
        public void Clear()
        {
            if (Hud && Hud.RemainingSecondsSource == clock) Hud.RemainingSecondsSource = null;
            snapshot = null;
        }
        void OnDisable() => Clear();
    }
}
