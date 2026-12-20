using System;
using UnityEngine;

namespace Kocp.Projectiles
{
    // A value copied into every live instance. No trigger state lives on a shared projectile profile.
    [Serializable]
    public struct ProjectileLaunchSettings
    {
        public ProjectileTrigger Trigger;
        [Min(.01f)] public float FuseSeconds, MaximumLifetime;
        [Min(0)] public float ArmingSeconds;
        public static ProjectileLaunchSettings Timed(float seconds = 2.5f) => new ProjectileLaunchSettings
        { Trigger = ProjectileTrigger.Timer, FuseSeconds = seconds, MaximumLifetime = Mathf.Max(8, seconds) };
        public static ProjectileLaunchSettings Contact(float lifetime = 8) => new ProjectileLaunchSettings
        { Trigger = ProjectileTrigger.Contact, FuseSeconds = 2.5f, MaximumLifetime = lifetime };
        public void Validate() { var fuse = new ProjectileFuse(); fuse.Arm(Trigger, FuseSeconds, MaximumLifetime, ArmingSeconds); }
    }
}
