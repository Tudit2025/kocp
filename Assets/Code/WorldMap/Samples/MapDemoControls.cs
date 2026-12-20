using System.Collections.Generic;
using Kocp.CharacterMotion;
using Kocp.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.WorldMap.Samples
{
    [DefaultExecutionOrder(-300)]
    public sealed class MapDemoControls : MonoBehaviour, ICharacterCommandSource
    {
        public MapWorld World;
        public MapEntity Player;
        public CharacterMotor Motor;
        public CharacterMotor ControlledMotor => Motor;
        public Camera ViewCamera;
        public MapReplicaSystem Replicas;
        public MapDemoTarget[] Targets;
        public float AttackRange = 110;
        public string Status { get; private set; } = "Walk across the cyan seams. Orange objects share one health state with their images.";
        Vector3 facing = Vector3.forward;
        void Update()
        {
            if (!World || World.Topology == null || !Motor) return;
            var keyboard = Keyboard.current; var mouse = Mouse.current;
            if (keyboard == null) return;
            var move = new Vector3((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0), 0,
                (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
            if (move.sqrMagnitude > 0) facing = move.normalized;
            Motor.SetCommand(move, facing, keyboard.leftShiftKey.isPressed, false);
            if (keyboard.digit1Key.wasPressedThisFrame) JumpToCase(0);
            if (keyboard.digit2Key.wasPressedThisFrame) JumpToCase(1);
            if (keyboard.digit3Key.wasPressedThisFrame) JumpToCase(2);
            if (keyboard.digit4Key.wasPressedThisFrame) JumpToCase(3);
            if (keyboard.rKey.wasPressedThisFrame) foreach (var target in Targets) if (target) target.GetComponent<DamageableTarget>().ResetTarget();
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) Shoot(ViewCamera.ScreenPointToRay(mouse.position.ReadValue()));
            if (keyboard.eKey.wasPressedThisFrame) Blast(Player.transform.position, 32);
        }

        public void JumpToCase(int index)
        {
            if (World.Topology == null) return;
            var map = World.Topology;
            Vector3 position = index == 0 ? new Vector3(map.Width - 12, .1f, 100) :
                index == 1 ? new Vector3(100, .1f, map.Depth - 12) :
                index == 2 ? new Vector3(map.Width - 12, .1f, map.Depth - 12) : new Vector3(8, .1f, 100);
            Motor.Stop(); Player.Translate(map.Origin + position - Player.transform.position);
            ViewCamera.GetComponent<MapDemoCamera>().Follow(); Replicas.Refresh(); Physics.SyncTransforms();
            Status = new[] { "CASE 1: right/left seam; shoot the target across it.", "CASE 2: top/bottom seam.",
                "CASE 3: corner; diagonal movement wraps both axes.", "CASE 4: west seam; moving target and trail cross repeatedly." }[Mathf.Clamp(index, 0, 3)];
        }

        public bool Shoot(Ray ray)
        {
            var hits = Physics.RaycastAll(ray, 500, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                var endpoint = MapInteractions.Find(hit.collider);
                if (endpoint != null && endpoint.Authority == Player) continue;
                if (Vector3.Distance(hit.point, Player.transform.position) > AttackRange) return false;
                if (endpoint == null) return false;
                bool applied = endpoint.Apply(new MapEffect("damage", 25, hit.point, Player.transform.position,
                    (hit.point - Player.transform.position).normalized * 8, Player.gameObject), new MapInteraction());
                if (applied) Status = $"Hit {endpoint.Authority.name} via {(endpoint.Offset == Vector3.zero ? "original" : "image")}; HP {endpoint.Authority.GetComponent<DamageableTarget>().Health:0}";
                return applied;
            }
            return false;
        }

        public int Blast(Vector3 centre, float radius)
        {
            var transaction = new MapInteraction();
            // Resolve the nearest image per authority before applying distance falloff.
            var nearest = new Dictionary<MapEntity, (IMapEndpoint endpoint, Vector3 point, float distance)>();
            foreach (var collider in Physics.OverlapSphere(centre, radius, ~0, QueryTriggerInteraction.Collide))
            {
                var endpoint = MapInteractions.Find(collider);
                if (endpoint == null || endpoint.Authority == Player) continue;
                var point = collider.ClosestPoint(centre); float distance = Vector3.Distance(centre, point);
                if (!nearest.TryGetValue(endpoint.Authority, out var previous) || distance < previous.distance)
                    nearest[endpoint.Authority] = (endpoint, point, distance);
            }
            foreach (var hit in nearest.Values)
                hit.endpoint.Apply(new MapEffect("damage", 40 * Mathf.Clamp01(1 - hit.distance / radius), hit.point, centre, instigator: Player.gameObject), transaction);
            Status = $"Blast: {transaction.AffectedCount} unique authorities affected.";
            return transaction.AffectedCount;
        }

        void OnGUI()
        {
            if (!World || World.Topology == null || !Player) return;
            GUI.Box(new Rect(16, 16, 650, 155), "BOUNDED / BORDERLESS   |   WORLD MAP LAB");
            GUI.Label(new Rect(30, 45, 625, 24), "WASD move   Shift sprint   LMB damage   E blast   R reset targets");
            GUI.Label(new Rect(30, 69, 625, 24), "1 east seam   2 north seam   3 corner   4 west seam / moving target");
            GUI.Label(new Rect(30, 93, 625, 24), $"200 x 200 tiles | {World.Topology.Width:0} x {World.Topology.Depth:0} world | Images: {Replicas.ReplicaCount} | Wraps: {Player.WrapCount}");
            GUI.Label(new Rect(30, 117, 625, 24), $"Position {Player.transform.position.x:0.0}, {Player.transform.position.z:0.0} | {Status}");
        }
    }
}
