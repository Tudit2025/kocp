using Kocp.Skills.Characters;
using Kocp.WorldMap.Combat;
using Kocp.Throwables.Combat;
using UnityEngine;

namespace Kocp.WorldMap.Gameplay
{
    [DisallowMultipleComponent, RequireComponent(typeof(MapEntity), typeof(SkillActor))]
    public sealed class MapSkillBinding : MonoBehaviour
    {
        MapEntity owner;
        SkillActor skills;
        void OnEnable()
        {
            owner = GetComponent<MapEntity>(); skills = GetComponent<SkillActor>();
            owner.Wrapped += Shift; skills.DeviceCreated += Register;
            if (skills.Device) Register(skills.Device);
        }
        void Register(GameObject device)
        {
            var entity = device.GetComponent<MapEntity>() ?? device.AddComponent<MapEntity>();
            entity.Bind(owner.World);
            if (!device.GetComponent<MapDamageAdapter>()) device.AddComponent<MapDamageAdapter>();
            if (!device.GetComponent<ThrowableDamageAdapter>()) device.AddComponent<ThrowableDamageAdapter>();
            entity.WrapNow();
        }
        void Shift(Vector3 delta)
        {
            skills.TranslateOwner(delta);
            if (skills.Device) skills.Device.GetComponent<MapEntity>()?.WrapNow();
        }
        void OnDisable()
        {
            if (owner) owner.Wrapped -= Shift;
            if (skills) skills.DeviceCreated -= Register;
        }
    }
}
