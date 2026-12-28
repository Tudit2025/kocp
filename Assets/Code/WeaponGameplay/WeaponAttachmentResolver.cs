using System;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    public static class WeaponAttachmentResolver
    {
        // Returns the original for bare weapons; the caller owns any returned clone.
        public static WeaponDefinition Resolve(WeaponDefinition source)
        {
            if (!source) throw new ArgumentNullException(nameof(source));
            WeaponAttachmentSlot.Validate(source);
            bool attached = false;
            if (source.attachmentSlots != null)
                foreach (var slot in source.attachmentSlots) attached |= slot.attachment;
            if (!attached) return source;
            var result = UnityEngine.Object.Instantiate(source);
            result.name = source.name + " (attachment stats)";
            result.hideFlags = HideFlags.HideAndDontSave;
            result.viewDistanceMultiplier = source.viewDistanceMultiplier;
            try
            {
                foreach (WeaponAttachmentStat stat in Enum.GetValues(typeof(WeaponAttachmentStat)))
                {
                    double add = 0, percent = 0, multiply = 1;
                    foreach (var slot in source.attachmentSlots)
                    {
                        if (!slot.attachment || slot.attachment.modifiers == null) continue;
                        foreach (var modifier in slot.attachment.modifiers)
                        {
                            if (modifier.stat != stat) continue;
                            switch (modifier.operation)
                            {
                                case WeaponModifierOperation.FlatAdd: add += modifier.value; break;
                                case WeaponModifierOperation.PercentAdd: percent += modifier.value; break;
                                case WeaponModifierOperation.Multiply: multiply *= modifier.value; break;
                            }
                        }
                    }
                    float value = (float)((Read(source, stat) + add) * (1 + percent) * multiply);
                    if (!float.IsFinite(value)) throw new InvalidOperationException("Attachment stat overflow: " + stat);
                    Write(result, stat, value);
                }
                result.Validate();
                return result;
            }
            catch { WeaponRangeParameters.Release(result); throw; }
        }

        public static float Read(WeaponDefinition weapon, WeaponAttachmentStat stat)
        {
            switch (stat)
            {
                case WeaponAttachmentStat.Damage: return weapon.damage;
                case WeaponAttachmentStat.SecondsPerShot: return weapon.secondsPerShot;
                case WeaponAttachmentStat.Range: return weapon.range;
                case WeaponAttachmentStat.Capacity: return weapon.capacity;
                case WeaponAttachmentStat.AimedHalfAngle: return weapon.aimedHalfAngleDegrees;
                case WeaponAttachmentStat.UnaimedHalfAngle: return weapon.unaimedHalfAngleDegrees;
                case WeaponAttachmentStat.BloomPerShot: return weapon.bloomPerShotDegrees;
                case WeaponAttachmentStat.SpreadRecovery: return weapon.spreadRecoveryRate;
                case WeaponAttachmentStat.RecoilPerShot: return weapon.recoilPerShot;
                case WeaponAttachmentStat.RecoilRecovery: return weapon.recoilRecovery;
                case WeaponAttachmentStat.ViewDistance: return weapon.viewDistanceMultiplier;
                default: throw new ArgumentOutOfRangeException(nameof(stat));
            }
        }
        static void Write(WeaponDefinition weapon, WeaponAttachmentStat stat, float value)
        {
            switch (stat)
            {
                case WeaponAttachmentStat.Damage: weapon.damage = value; break;
                case WeaponAttachmentStat.SecondsPerShot: weapon.secondsPerShot = value; break;
                case WeaponAttachmentStat.Range: weapon.range = value; break;
                case WeaponAttachmentStat.Capacity:
                    if (value < 1 || value > 200) throw new InvalidOperationException("Attachment capacity must be 1..200.");
                    weapon.capacity = Mathf.RoundToInt(value); break;
                case WeaponAttachmentStat.AimedHalfAngle: weapon.aimedHalfAngleDegrees = value; break;
                case WeaponAttachmentStat.UnaimedHalfAngle: weapon.unaimedHalfAngleDegrees = value; break;
                case WeaponAttachmentStat.BloomPerShot: weapon.bloomPerShotDegrees = value; break;
                case WeaponAttachmentStat.SpreadRecovery: weapon.spreadRecoveryRate = value; break;
                case WeaponAttachmentStat.RecoilPerShot: weapon.recoilPerShot = value; break;
                case WeaponAttachmentStat.RecoilRecovery: weapon.recoilRecovery = value; break;
                case WeaponAttachmentStat.ViewDistance: weapon.viewDistanceMultiplier = value; break;
            }
        }
    }
}
