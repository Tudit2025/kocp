using Kocp.AI;
using Kocp.Combat;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;
using UnityEngine;

namespace Kocp.WorldMap.Gameplay
{
    [DisallowMultipleComponent, RequireComponent(typeof(MapEntity))]
    public sealed class MapCharacterBinding : MonoBehaviour
    {
        MapEntity entity;
        GameWeaponController weapons;
        AiNavigation navigation;
        DamageableTarget target;
        HumanoidRagdoll ragdoll;
        void OnEnable()
        {
            entity = GetComponent<MapEntity>();
            entity.RequiresContactReplicas = true;
            weapons = GetComponent<GameWeaponController>(); navigation = GetComponent<AiNavigation>();
            target = GetComponent<DamageableTarget>();
            ragdoll = GetComponent<HumanoidRagdoll>();
            entity.Wrapped += Shift;
            if (weapons) weapons.EquippedChanged += EquipmentChanged;
            if (target) { target.Incapacitated += Incapacitated; target.Reset += Changed; }
            if (ragdoll) { ragdoll.StateChanged += RagdollChanged; RagdollChanged(ragdoll.IsRagdoll); }
            entity.InvalidatePresentation();
        }
        void OnTransformChildrenChanged() { Changed(); }
        void Changed() { if (entity) entity.InvalidatePresentation(); }
        void Incapacitated(TargetHit hit) { Changed(); }
        void RagdollChanged(bool active)
        {
            entity.WrapAnchor = active && ragdoll.Bodies.Count > 0 ? ragdoll.Bodies[0].transform : null;
            Changed();
        }
        void EquipmentChanged(int index) { entity.InvalidatePresentation(); }
        void Shift(Vector3 delta)
        {
            if (navigation) navigation.Relocate(delta);
            if (weapons && weapons.Animation) weapons.Animation.TranslateWorld(delta);
        }
        void OnDisable()
        {
            if (entity) entity.Wrapped -= Shift;
            if (weapons) weapons.EquippedChanged -= EquipmentChanged;
            if (target) { target.Incapacitated -= Incapacitated; target.Reset -= Changed; }
            if (ragdoll) ragdoll.StateChanged -= RagdollChanged;
            if (entity) entity.WrapAnchor = null;
        }
    }
}
