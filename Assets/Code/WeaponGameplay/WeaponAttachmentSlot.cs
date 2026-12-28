using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    // Authored at build time. No runtime install/remove API.
    [Serializable]
    public sealed class WeaponAttachmentSlot
    {
        public string id = "optic";
        public WeaponAttachmentType type = WeaponAttachmentType.Optic;
        public WeaponAttachmentDefinition attachment;
        [Tooltip("Path relative to the weapon prefab root. Empty uses the root.")]
        public string modelAnchorPath = "";
        public Vector3 modelPosition, modelEulerAngles;
        [Tooltip("Top-left origin, normalized within the fitted weapon HUD icon.")]
        public Rect hudRect = new Rect(.4f, .15f, .14f, .22f);

        public static void Validate(WeaponDefinition weapon)
        {
            if (weapon.attachmentSlots == null) return;
            var ids = new HashSet<string>();
            foreach (var slot in weapon.attachmentSlots)
            {
                if (slot == null || string.IsNullOrWhiteSpace(slot.id) || !ids.Add(slot.id) || !Enum.IsDefined(typeof(WeaponAttachmentType), slot.type))
                    throw new InvalidOperationException("Invalid/duplicate attachment slot: " + weapon.id);
                if (!slot.attachment) continue;
                slot.attachment.Validate();
                if (slot.type != slot.attachment.type)
                    throw new InvalidOperationException("Attachment type does not match slot: " + slot.id);
                if (!Finite(slot.modelPosition) || !Finite(slot.modelEulerAngles) ||
                    !float.IsFinite(slot.hudRect.x) || !float.IsFinite(slot.hudRect.y) ||
                    !float.IsFinite(slot.hudRect.width) || !float.IsFinite(slot.hudRect.height) ||
                    slot.hudRect.width <= 0 || slot.hudRect.height <= 0 || slot.hudRect.x < 0 || slot.hudRect.y < 0 ||
                    slot.hudRect.xMax > 1 || slot.hudRect.yMax > 1)
                    throw new InvalidOperationException("Invalid attachment presentation: " + slot.id);
                if (slot.attachment.visualPrefab && (!weapon.visualPrefab ||
                    (!string.IsNullOrEmpty(slot.modelAnchorPath) && !weapon.visualPrefab.transform.Find(slot.modelAnchorPath))))
                    throw new InvalidOperationException("Missing attachment model anchor: " + slot.id);
            }
        }
        static bool Finite(Vector3 value) => float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
    }
}
