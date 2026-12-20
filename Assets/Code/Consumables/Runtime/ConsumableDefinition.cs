using System;
using Kocp.Audio;
using Kocp.Projectiles;
using Kocp.Throwables;
using UnityEngine;

namespace Kocp.Consumables
{
    public enum ConsumableKind { Throwable, ArmorRepair, ArmorPlating, FirstAid, Recovery, HealingSpray, Cleanse, Adrenaline }
    public enum MedicalMotion { Chest, Bandage, Injection, Spray }

    [CreateAssetMenu(menuName = "KOCP/Consumables/Item")]
    public sealed class ConsumableDefinition : ScriptableObject
    {
        public string Id, Label;
        public ConsumableKind Kind;
        public Color Color = Color.white;
        public Texture2D Icon;
        public GameObject HeldPrefab;
        public ThrowableProjectile ThrowablePrefab;
        public ProjectileProfile Projectile;
        [Min(1)] public int Width = 1, Height = 1, StackLimit = 2;
        [Min(0)] public int BudgetCost;
        public bool ProvisionalPrice;
        [Min(.8f)] public float UseSeconds = 1.2f;
        [Range(0, 1)] public float MovementMultiplier = .45f;
        public bool InterruptOnDamage = true, InterruptOnMovement;
        public MedicalMotion Motion;
        public Vector3 ContactLocal = new Vector3(-.16f, 1.24f, .18f);
        public Vector3 ContactEuler = new Vector3(0, -50, 0);
        [Min(0)] public float Amount, Duration = 8, Rate = 8;
        public ParticleSystem CompletionEffect;
        public SoundCue PrepareSound, UseSound, CompleteSound, CancelSound, DetonateSound;
        public bool IsThrowable => Kind == ConsumableKind.Throwable;
        public bool IsArmor => Kind == ConsumableKind.ArmorRepair || Kind == ConsumableKind.ArmorPlating;
        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(Id) || string.IsNullOrWhiteSpace(Label) || !Enum.IsDefined(typeof(ConsumableKind), Kind) ||
                Width < 1 || Height < 1 || StackLimit < 1 || BudgetCost < 0 || !float.IsFinite(UseSeconds) || UseSeconds < .8f ||
                !float.IsFinite(MovementMultiplier) || MovementMultiplier < 0 || MovementMultiplier > 1)
                throw new InvalidOperationException("Invalid consumable: " + name);
            foreach (float v in new[] { Amount, Duration, Rate })
                if (!float.IsFinite(v) || v < 0) throw new InvalidOperationException("Invalid effect tuning: " + name);
            if (Duration <= 0 && (Kind == ConsumableKind.Recovery || Kind == ConsumableKind.ArmorPlating))
                throw new InvalidOperationException("Effect duration must be positive.");
        }
    }
}
