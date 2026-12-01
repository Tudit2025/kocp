using Kocp.Throwables;
using UnityEngine;

namespace Kocp.PlayerVisualHints.Throwables
{
    /// <summary>Adapts launch parameters, never computes or renders a trajectory.</summary>
    public sealed class ThrowablePlayerVisualSource : MonoBehaviour, IPlayerVisualStateSource
    {
        public ThrowableLauncher Launcher;
        [Tooltip("An IThrowableAimSource, such as the sample input or a production input adapter.")]
        public MonoBehaviour AimProvider;
        [Tooltip("Optional underlying IPlayerVisualStateSource to retain health, selection and facing data.")]
        public MonoBehaviour PlayerSource;
        [Tooltip("Used with a custom spawner. The sample Rigidbody spawner supplies its prefab radius and fuse instead.")]
        [Min(.001f)] public float FallbackRadius = .11f;
        [Min(.01f)] public float FallbackLifetime = 2.5f;
        IThrowableAimSource boundAim;
        public void BindAim(IThrowableAimSource source) => boundAim = source;

        public bool TryGetVisualState(out PlayerVisualState state)
        {
            state = default;
            if (!isActiveAndEnabled || !Launcher) return false;
            var actor = Launcher.Owner ? Launcher.Owner.transform : Launcher.transform;
            if (!actor.gameObject.activeInHierarchy) return false;
            var basis = new PlayerVisualState(actor.position, forward: actor.forward);
            if (PlayerSource)
            {
                if (!PlayerSource.isActiveAndEnabled || !(PlayerSource is IPlayerVisualStateSource source) ||
                    ReferenceEquals(source, this) || !source.TryGetVisualState(out basis)) return false;
            }
            PlayerThrowPreviewState? preview = null;
            var aimSource = boundAim ?? AimProvider as IThrowableAimSource;
            if (Launcher.isActiveAndEnabled && Launcher.Definition && Available(Launcher.Spawner) && Launcher.Session != null && Launcher.Session.CanThrow &&
                Available(aimSource) && aimSource.TryGetThrowAim(out var aim) && ThrowTrajectory.IsFinite(aim.Direction) &&
                aim.Direction.sqrMagnitude > .000001f)
            {
                float radius = FallbackRadius, lifetime = FallbackLifetime;
                int flightMask = ~0, releaseMask = ~0;
                bool valid = true;
                if (Launcher.Spawner is RigidbodyThrowableSpawner spawner)
                {
                    valid = spawner.isActiveAndEnabled && spawner.Prefab;
                    var shell = valid ? spawner.Prefab.GetComponent<SphereCollider>() : null;
                    valid &= shell && shell.enabled && !shell.isTrigger && shell.center.sqrMagnitude <= .000001f && spawner.Prefab.enabled;
                    if (valid)
                    {
                        Vector3 scale = spawner.Prefab.transform.localScale;
                        radius = shell.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                        lifetime = spawner.Prefab.FuseSeconds;
                        releaseMask = spawner.ObstructionMask;
                        int layer = spawner.Prefab.gameObject.layer;
                        for (int i = 0; i < 32; i++) if (Physics.GetIgnoreLayerCollision(layer, i)) flightMask &= ~(1 << i);
                    }
                }
                if (valid)
                {
                    var anchor = actor.position; anchor.y = aim.Origin.y;
                    var launch = new PlayerThrowPreviewState(aim.Origin,
                        Launcher.Definition.LaunchVelocity(aim.Direction, aim.InheritedVelocity), Physics.gravity,
                        radius, lifetime, anchor, flightMask, releaseMask);
                    if (launch.IsValid) preview = launch;
                }
            }
            state = new PlayerVisualState(basis.FeetPosition, basis.IsSelected, basis.Vitals, basis.Forward, preview, basis.Crosshair);
            return true;
        }
        static bool Available(object value) => value != null && (!(value is Object obj) || obj) &&
            (!(value is Behaviour behaviour) || behaviour.isActiveAndEnabled);
    }
}
