using System;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    public enum WeaponAttachmentType { Optic, Muzzle, Magazine, Grip, Internal }
    public enum WeaponAttachmentStat
    {
        Damage, SecondsPerShot, Range, Capacity, AimedHalfAngle, UnaimedHalfAngle,
        BloomPerShot, SpreadRecovery, RecoilPerShot, RecoilRecovery, ViewDistance
    }
    public enum WeaponModifierOperation { FlatAdd, PercentAdd, Multiply }

    [Serializable]
    public struct WeaponStatModifier
    {
        public WeaponAttachmentStat stat;
        public WeaponModifierOperation operation;
        public float value;
        public WeaponStatModifier(WeaponAttachmentStat stat, WeaponModifierOperation operation, float value)
        { this.stat = stat; this.operation = operation; this.value = value; }
    }

    [Serializable]
    public sealed class AttachmentDisplayHud
    {
        public Texture2D icon;
        [TextArea] public string description;
    }

    [Serializable]
    public sealed class AttachmentWeaponHud
    {
        public Texture2D icon;
        public Color tint = Color.white;
    }

    [CreateAssetMenu(menuName = "KOCP/Game/Weapon Attachment")]
    public sealed class WeaponAttachmentDefinition : ScriptableObject
    {
        public string id, displayName;
        public WeaponAttachmentType type;
        public string[] tags = Array.Empty<string>();
        public AttachmentDisplayHud displayHud = new AttachmentDisplayHud();
        public AttachmentWeaponHud weaponHud = new AttachmentWeaponHud();
        public GameObject visualPrefab;
        public WeaponStatModifier[] modifiers = Array.Empty<WeaponStatModifier>();

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(displayName) || !Enum.IsDefined(typeof(WeaponAttachmentType), type))
                throw new InvalidOperationException("Invalid attachment identity: " + name);
            if (modifiers == null) return;
            foreach (var modifier in modifiers)
                if (!Enum.IsDefined(typeof(WeaponAttachmentStat), modifier.stat) ||
                    !Enum.IsDefined(typeof(WeaponModifierOperation), modifier.operation) || !float.IsFinite(modifier.value) ||
                    (modifier.operation == WeaponModifierOperation.Multiply && modifier.value < 0))
                    throw new InvalidOperationException("Invalid attachment modifier: " + id);
        }
    }
}
