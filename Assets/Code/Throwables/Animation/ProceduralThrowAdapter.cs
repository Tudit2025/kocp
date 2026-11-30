using System;
using UnityEngine;
using Kocp.ProceduralAnimation;

namespace Kocp.Throwables.Animation
{
    // Event adapter only: no throw clock, trajectories, IK or bone writes live outside ProceduralAnimation.
    [DisallowMultipleComponent, DefaultExecutionOrder(1050)]
    public sealed class ProceduralThrowAdapter : MonoBehaviour
    {
        public ProceduralAnimator Animation;
        public ThrowableLauncher Launcher;
        public HandSide Hand = HandSide.Right;
        public GameObject HeldVisual;
        public event Action<bool> ReleaseAttempted;
        ProceduralAnimator observed;
        bool ownsAction, hasReleased;
        public bool Busy => ownsAction && Animation && Animation.ThrowActive;
        public void Initialize()
        {
            if (!Animation) Animation = GetComponent<ProceduralAnimator>();
            if (!Launcher) Launcher = GetComponent<ThrowableLauncher>();
            if (!Animation || !Launcher) throw new InvalidOperationException("Assign the animator and throwable launcher.");
            Launcher.Initialize();
            if (observed == Animation) return;
            Unbind(); observed = Animation;
            observed.ThrowReleased += Release; observed.ThrowFinished += Finished;
        }
        void Start() { Initialize(); ShowHeld(ownsAction && !hasReleased); }
        public bool TryThrow(Vector3 direction)
        {
            if (!isActiveAndEnabled || !ThrowTrajectory.IsFinite(direction) || direction.sqrMagnitude < .0001f) return false;
            Initialize();
            if (!Launcher.isActiveAndEnabled || !Launcher.Session.CanThrow || ownsAction || !Animation.BeginThrow(new ThrowRequest(direction,Hand))) return false;
            ownsAction = true; hasReleased = false; ShowHeld(true); SyncHeld(); return true;
        }
        void Release(ThrowRelease release)
        {
            if (!ownsAction || hasReleased) return;
            hasReleased = true; ShowHeld(false);
            // Physics spawn/fuse/stock still belong to the launcher; only its release origin comes from animation.
            bool accepted = Launcher && Launcher.TryThrowFrom(release.Pose.position,release.Direction,release.Velocity);
            ReleaseAttempted?.Invoke(accepted);
        }
        void Finished(bool cancelled) { if (!ownsAction) return; ownsAction = hasReleased = false; ShowHeld(false); }
        public void SyncHeld()
        {
            if (!ownsAction || hasReleased || !HeldVisual || !Animation) return;
            var pose = Animation.ReadThrowPose(Hand); HeldVisual.transform.SetPositionAndRotation(pose.position,pose.rotation);
        }
        void LateUpdate()
        {
            if (ownsAction && (!Launcher || !Launcher.isActiveAndEnabled || !Animation || !Animation.isActiveAndEnabled || Animation.PhysicsOwnsPose))
            { if (Animation) Animation.CancelThrow(true); Finished(true); }
            SyncHeld();
        }
        void ShowHeld(bool value) { if (HeldVisual) HeldVisual.SetActive(value); }
        void Unbind()
        {
            if (observed) { observed.ThrowReleased -= Release; observed.ThrowFinished -= Finished; }
            observed = null;
        }
        void OnDisable()
        {
            if (ownsAction && Animation) Animation.CancelThrow(true);
            ownsAction = hasReleased = false; ShowHeld(false); Unbind();
        }
    }
}
