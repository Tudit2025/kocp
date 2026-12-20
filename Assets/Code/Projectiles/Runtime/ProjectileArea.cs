using System.Collections.Generic;
using UnityEngine;

namespace Kocp.Projectiles
{
    // Presentation reads these leases; the effects adapter owns advancing/disposing them.
    public sealed class ProjectileArea
    {
        static readonly List<ProjectileArea> active = new List<ProjectileArea>();
        public static IReadOnlyList<ProjectileArea> Active => active;
        public readonly ProjectileInstance Source;
        public float Remaining { get; private set; }
        public ProjectileArea(ProjectileInstance source)
        { Source = source; Remaining = source.Payload.Duration; active.Add(this); }
        public void Advance(float dt) => Remaining = Mathf.Max(0, Remaining - dt);
        public void Dispose() => active.Remove(this);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => active.Clear();
    }
}
