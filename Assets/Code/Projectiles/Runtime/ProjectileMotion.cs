using UnityEngine;

namespace Kocp.Projectiles
{
    public static class ProjectileMotion
    {
        public static Vector3 BallisticVelocity(Vector3 origin, Vector3 target, float seconds, float gravityScale) =>
            (target - origin - Physics.gravity * (.5f * gravityScale * seconds * seconds)) / Mathf.Max(.001f, seconds);

        public static Vector3 Step(ref Vector3 velocity, Vector3 position, Vector3 target,
            ProjectileMotionKind motion, float gravityScale, float turnDegrees, float seconds)
        {
            if (motion == ProjectileMotionKind.Guided && (target - position).sqrMagnitude > .000001f)
                velocity = Vector3.RotateTowards(velocity, (target - position).normalized * velocity.magnitude,
                    turnDegrees * Mathf.Deg2Rad * seconds, 0);
            Vector3 acceleration = motion == ProjectileMotionKind.Ballistic ? Physics.gravity * gravityScale : Vector3.zero;
            Vector3 next = position + velocity * seconds + acceleration * (.5f * seconds * seconds);
            velocity += acceleration * seconds;
            return next;
        }

    }
}
