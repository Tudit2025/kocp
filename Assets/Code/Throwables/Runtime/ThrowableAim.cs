using UnityEngine;

namespace Kocp.Throwables
{
    /// <summary>Current command intent and hand/release position; publishing it does not execute a throw.</summary>
    public readonly struct ThrowableAim
    {
        public readonly Vector3 Origin, Direction, InheritedVelocity;
        public ThrowableAim(Vector3 origin, Vector3 direction, Vector3 inheritedVelocity)
        { Origin = origin; Direction = direction; InheritedVelocity = inheritedVelocity; }
    }

    public interface IThrowableAimSource
    {
        bool TryGetThrowAim(out ThrowableAim aim);
    }
}
