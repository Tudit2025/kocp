using System;
using UnityEngine;

namespace Kocp.Projectiles
{
    public enum ProjectileMotionKind { Ballistic, Straight, Guided }
    [Flags] public enum ProjectileTrigger { Timer = 1, Contact = 2 }

    [CreateAssetMenu(menuName = "KOCP/Projectiles/Profile")]
    public sealed class ProjectileProfile : ScriptableObject
    {
        public string Label = "HE";
        public string Id;
        public ProjectileFamily Family;
        public ProjectilePayload Payload;
        public Texture2D HudIcon;
        public string EffectLabel;
        public ProjectileMotionKind Motion;
        [Tooltip("Swept weapon radius. Rigidbody throwables use their SphereCollider radius.")]
        [Min(.001f)] public float Radius = .06f;
        [Min(0)] public float GravityScale = 1;
        [Min(1)] public float TurnDegreesPerSecond = 720;
        [Tooltip("Swept weapon bounce. Rigidbody throwables use their collider PhysicsMaterial.")]
        [Range(0, 1)] public float Bounce = .35f;
        public GameObject BodyPrefab;
        public ParticleSystem TrailPrefab;
        public ParticleSystem ExplosionPrefab;
        [Min(.01f)] public float EffectScale = 1;
        public bool ShowWarning = true;
        public Color WarningColor = new Color(1, .69f, .18f);
        [TextArea] public string VisualSource;

        public void Validate()
        {
            if (!Enum.IsDefined(typeof(ProjectileMotionKind), Motion) ||
                !Positive(Radius) || !Nonnegative(GravityScale) || !Positive(TurnDegreesPerSecond) ||
                !Nonnegative(Bounce) || Bounce > 1 || !Positive(EffectScale))
                throw new InvalidOperationException("Invalid projectile profile: " + name);
            if (Payload) Payload.Validate();
        }
        static bool Positive(float v) => float.IsFinite(v) && v > 0;
        static bool Nonnegative(float v) => float.IsFinite(v) && v >= 0;
    }
}
