using System.Collections.Generic;
using Kocp.Spatial;
using UnityEngine;

namespace Kocp.Consumables.Characters
{
    public sealed class ConsumablePickup : MonoBehaviour
    {
        static readonly List<ConsumablePickup> active = new List<ConsumablePickup>();
        public static IReadOnlyList<ConsumablePickup> Active => active;
        public static event System.Action<ConsumablePickup> Created;
        public ConsumableDefinition Item;
        [Min(1)] public int Count = 1;
        public IWorldSpace Space;
        public Transform SpaceSource;
        bool taking;
        public static ConsumablePickup Create(ConsumableDefinition item, int count, Vector3 point, Transform source)
        {
            var go = new GameObject("Pickup " + item.Label);
            go.transform.position = point;
            var pickup = go.AddComponent<ConsumablePickup>(); pickup.Item = item; pickup.Count = count; pickup.Space = WorldSpace.Space(source);
            if (item.HeldPrefab) { var model = Instantiate(item.HeldPrefab, go.transform); model.transform.localPosition = Vector3.zero; model.transform.localScale *= 1.6f; }
            if (Created != null) foreach (System.Action<ConsumablePickup> observer in Created.GetInvocationList())
                try { observer(pickup); } catch (System.Exception error) { Debug.LogException(error); }
            return pickup;
        }
        public int TryTake(ConsumableController actor)
        {
            if (SpaceSource) Space = WorldSpace.Space(SpaceSource);
            if (taking || !actor || !actor.HasSimulationAuthority || !actor.Target || !actor.Target.Alive || Count <= 0 || Space != WorldSpace.Space(actor.transform)) return 0;
            var position = Space?.Nearest(actor.transform.position, transform.position) ?? transform.position;
            if (Vector3.Distance(actor.transform.position, position) > 2) return 0;
            taking = true;
            try
            {
                int accepted = actor.Inventory.Add(Item, Count); Count -= accepted;
                if (Count == 0) { gameObject.SetActive(false); Destroy(gameObject); }
                return accepted;
            }
            finally { taking = false; }
        }
        void OnEnable() { if (!active.Contains(this)) active.Add(this); }
        void OnDisable() => active.Remove(this);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetRegistry() { active.Clear(); Created = null; }
    }
}
