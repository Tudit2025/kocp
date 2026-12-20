using System;
using UnityEngine;

namespace Kocp.Audio.Footsteps
{
    public enum FootstepSurfaceKind { Concrete, Grass, Wood }
    public interface IFootstepSurfaceResolver { bool TryResolve(Vector3 position, out FootstepSurfaceKind surface); }
    [CreateAssetMenu(menuName = "KOCP/Audio/Footstep Sound Set")]
    public sealed class FootstepSoundSet : ScriptableObject
    {
        [Serializable] public struct SurfaceSounds { public FootstepSurfaceKind Surface; public SoundCue Walk, Run; }
        public SurfaceSounds[] Surfaces;
        [Min(0)] public float MinimumSpeed = .08f, RunningSpeed = 2.1f;
        [Range(-30, 0)] public float CrouchGainDb = -8;
        public SoundCue Select(FootstepSurfaceKind surface, bool run)
        {
            if (Surfaces == null) return null;
            foreach (var entry in Surfaces) if (entry.Surface == surface) return run ? entry.Run : entry.Walk;
            foreach (var entry in Surfaces) if (entry.Surface == FootstepSurfaceKind.Concrete) return run ? entry.Run : entry.Walk;
            return null;
        }
    }
    public readonly struct FootstepContact
    {
        public readonly Vector3 Position, Velocity;
        public readonly bool Grounded;
        public readonly float Sprint, Crouch;
        public FootstepContact(Vector3 position, Vector3 velocity, bool grounded, float sprint, float crouch)
        { Position = position; Velocity = velocity; Grounded = grounded; Sprint = sprint; Crouch = crouch; }
    }
}
