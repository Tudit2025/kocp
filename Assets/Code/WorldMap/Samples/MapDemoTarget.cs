using Kocp.Combat;
using UnityEngine;

namespace Kocp.WorldMap.Samples
{
    [RequireComponent(typeof(DamageableTarget))]
    public sealed class MapDemoTarget : MonoBehaviour
    {
        public Transform Visual;
        public bool Moving;
        public float Speed = 10;
        public Vector3 Direction = Vector3.forward;
        public ParticleSystem Sparks;
        DamageableTarget health;
        MaterialPropertyBlock block;
        void OnEnable() { block = new MaterialPropertyBlock(); health = GetComponent<DamageableTarget>(); health.Damaged += OnHit; }
        void OnDisable() { if (health) health.Damaged -= OnHit; }
        void OnHit(TargetHit hit) { if (!hit.Periodic && Sparks) { Sparks.Play(false); Sparks.Emit(20); } }
        public void PresentReplicaHit(TargetHit hit) { if (health && !health.HasSimulationAuthority) OnHit(hit); }
        void Update()
        {
            if (health.HasSimulationAuthority && Moving && health.Alive) transform.position += Direction.normalized * Speed * Time.deltaTime;
            if (health.HasSimulationAuthority && Visual) Visual.Rotate(Vector3.up, 35 * Time.deltaTime, Space.Self);
            Color color = health.Alive ? Color.Lerp(new Color(.15f,.2f,.25f), new Color(1,.32f,.1f), health.Health / health.MaximumHealth) : new Color(.12f,.12f,.14f);
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>())
            { block.SetColor("_BaseColor", color); block.SetColor("_Color", color); renderer.SetPropertyBlock(block); }
            foreach (var collider in GetComponentsInChildren<Collider>()) collider.enabled = health.Alive;
        }
    }
}
