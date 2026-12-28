using System;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    public static class WeaponAttachmentVisuals
    {
        // Call once immediately after creating a weapon visual; children share its lifetime.
        public static void Create(WeaponDefinition weapon, Transform weaponRoot)
        {
            if (!weaponRoot) throw new ArgumentNullException(nameof(weaponRoot));
            if (weapon.attachmentSlots == null) return;
            foreach (var slot in weapon.attachmentSlots)
            {
                if (slot == null || !slot.attachment || !slot.attachment.visualPrefab) continue;
                var anchor = string.IsNullOrEmpty(slot.modelAnchorPath) ? weaponRoot : weaponRoot.Find(slot.modelAnchorPath);
                if (!anchor) throw new InvalidOperationException("Missing attachment anchor: " + slot.id);
                var visual = UnityEngine.Object.Instantiate(slot.attachment.visualPrefab, anchor, false);
                visual.name = "Attachment_" + slot.id;
                visual.transform.localPosition = slot.modelPosition;
                visual.transform.localRotation = Quaternion.Euler(slot.modelEulerAngles);
                foreach (var part in visual.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = weaponRoot.gameObject.layer;
                foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            }
        }
    }
}
