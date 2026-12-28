using System;
using System.Collections.Generic;
using System.Linq;
using Kocp.Combat;
using Kocp.Consumables.Characters;
using Kocp.PlayerControl;
using Kocp.Skills;
using Kocp.Skills.Characters;
using UnityEngine;

namespace Kocp.Networking.Scenes
{
    // Opt-in executable acceptance harness. No RPC exposes fixture supply or artificial damage.
    [DefaultExecutionOrder(30000)]
    public sealed class NetworkProductionSmoke : MonoBehaviour
    {
        readonly HashSet<int> supplied = new HashSet<int>();
        readonly HashSet<int> phases = new HashSet<int>();
        readonly HashSet<int> killed = new HashSet<int>();
        readonly HashSet<int> inspectedMovement = new HashSet<int>();
        double began, readyAt;
        bool two, moved, fired, inventory, skill, respawned;
        int ownGeneration;
        bool requiresSkill, requiresInventory, requiresRespawn;
        bool mapLab, seam;
        Vector3 previousMapPosition;
        bool sampledMapPosition;
        int movementDiagnosticSecond = -1;
        void Start()
        {
            began = Time.realtimeSinceStartupAsDouble;
            mapLab = FindFirstObjectByType<Kocp.WorldMap.Samples.MapDemoControls>(FindObjectsInactive.Include);
            var input = GetComponent<NetworkUnarmedInput>(); if (input) input.enabled = false;
        }
        void Update()
        {
            var world = NetworkGameWorld.Current;
            double elapsed = Time.realtimeSinceStartupAsDouble - began;
            if (world && world.Scene != null)
            {
                var actors = world.Scene.Actors.Values.Where(a => a.Root && a.Player).ToArray();
                two |= actors.Length >= 2;
                requiresSkill |= actors.Any(a => a.Skill && a.Skill.Definitions != null && a.Skill.Definitions.Length > 0);
                requiresInventory |= actors.Any(a => a.Consumables);
                requiresRespawn |= actors.Any(a => a.Health);
                if (world.IsServerInitialized)
                {
                    foreach (var actor in actors)
                    {
                        if (elapsed > 5 && inspectedMovement.Add(actor.Id) && actor.Motor)
                        {
                            var origin = actor.Root.transform.position;
                            var contacts = Physics.OverlapCapsule(origin + Vector3.up * .4f, origin + Vector3.up * 1.4f, .5f, ~0, QueryTriggerInteraction.Ignore)
                                .Where(c => !c.transform.IsChildOf(actor.Root.transform)).Select(c => NetworkActor.Path(c.transform));
                            Debug.Log($"KOCP_SERVER_MOVEMENT actor={actor.Id} controls={(actor.Input && actor.Input.ControlsEnabled)} command={actor.Motor.CaptureState().Movement} velocity={actor.Motor.Velocity} contacts={string.Join(";", contacts)}");
                        }
                        if (!supplied.Add(actor.Id)) continue;
                        if (actor.Consumables) foreach (var item in actor.Consumables.Catalog.Items) actor.Consumables.Inventory.Add(item, 1);
                        if (actor.Health) actor.Health.ApplyHit(HitZone.UpperChest, 15, 5);
                    }
                    fired |= actors.Any(a => a.Weapons && a.Weapons.State.ShotCount > 0);
                    moved |= actors.Any(a => a.Motor && a.Motor.Velocity.sqrMagnitude > .1f);
                    skill |= actors.Any(a => a.Skill && a.Skill.Session.Phase == SkillPhase.Active);
                    inventory |= actors.Any(a => a.Consumables && a.Consumables.Inventory.Stacks.Count > 0);
                    respawned |= actors.Any(a => a.Generation > 1);
                    seam |= actors.Any(a => a.Entity && a.Entity.WrapCount > 0);
                    if (elapsed > 30) foreach (var actor in actors)
                        if (actor.Generation == 1 && actor.Health && actor.Alive && killed.Add(actor.Id))
                            actor.Health.ApplyHit(HitZone.UpperChest, 100000, 5);
                }
                var own = world.Owned;
                if (own != null && own.Root)
                {
                    if (readyAt == 0) { readyAt = Time.realtimeSinceStartupAsDouble; ownGeneration = own.Generation; }
                    double age = Time.realtimeSinceStartupAsDouble - readyAt;
                    if (age < 6 && (int)age != movementDiagnosticSecond)
                    {
                        movementDiagnosticSecond = (int)age;
                        Debug.Log($"KOCP_MOVEMENT_OBSERVATION age={movementDiagnosticSecond} actor={own.Id} position={own.Root.transform.position} velocity={(own.Motor ? own.Motor.Velocity : Vector3.zero)} motorEnabled={(own.Motor && own.Motor.enabled)}");
                    }
                    if (own.Input) own.Input.SetControlsEnabled(false);
                    var skillInput = own.Root.GetComponent<Kocp.Skills.Samples.SkillPlayerInput>(); if (skillInput) skillInput.enabled = false;
                    var itemInput = own.Root.GetComponent<Kocp.Consumables.Samples.ConsumablePlayerInput>(); if (itemInput) itemInput.enabled = false;
                    var aim = own.Root.transform.position + own.Root.transform.forward * 20 + Vector3.up;
                    world.Submit(new PlayerCommand { Movement = mapLab && age > 4 && age < 11 ? new Vector3(1, 0, 1).normalized : age < 3 ? Vector3.forward : Vector3.zero, Facing = Vector3.forward,
                        AimPoint = aim, FireHeld = age > 3 && age < 7, FirePressed = age > 3 && age < 7, Aiming = true });
                    moved |= own.Motor && own.Motor.Velocity.sqrMagnitude > .1f;
                    fired |= own.Weapons && own.Weapons.State.ShotCount > 0;
                    inventory |= own.Consumables && own.Consumables.Inventory.Stacks.Count > 0;
                    skill |= own.Skill && own.Skill.Session.Phase == SkillPhase.Active;
                    respawned |= own.Generation > ownGeneration;
                    if (mapLab && age > 4 && phases.Add(10)) world.SendAction(new NetworkAction { Kind = NetworkActionKind.MapLab, Code = 2, Argument = 2 });
                    if (mapLab && age > 4 && own.Entity && own.Entity.World && own.Entity.World.Topology != null)
                    {
                        var position = own.Root.transform.position; var topology = own.Entity.World.Topology;
                        if (sampledMapPosition) seam |= Mathf.Abs(position.x - previousMapPosition.x) > topology.Width * .5f || Mathf.Abs(position.z - previousMapPosition.z) > topology.Depth * .5f;
                        previousMapPosition = position; sampledMapPosition = true;
                    }
                    if (age > 8 && phases.Add(1)) world.Request(PlayerAction.Reload);
                    if (own.Skill && age > 10 && phases.Add(2))
                    {
                        int index = Array.FindIndex(own.Skill.Definitions, d => d && d.Primary == SkillDelivery.Attach);
                        if (index < 0) index = 0;
                        world.SendAction(new NetworkAction { Kind = NetworkActionKind.Skill, Code = (int)SkillCommand.Select, Argument = index });
                    }
                    if (own.Skill && age > 11 && phases.Add(3)) world.SendAction(new NetworkAction { Kind = NetworkActionKind.Skill, Code = (int)SkillCommand.Prepare });
                    if (own.Skill && age > 12 && phases.Add(4)) world.SendAction(new NetworkAction { Kind = NetworkActionKind.Skill, Code = (int)SkillCommand.Use });
                    if (own.Skill && age > 15 && phases.Add(5)) world.SendAction(new NetworkAction { Kind = NetworkActionKind.Skill, Code = (int)SkillCommand.Recall });
                    if (own.Consumables && age > 17 && phases.Add(6))
                    {
                        var item = own.Consumables.Catalog.Items.FirstOrDefault(i => i && i.IsThrowable);
                        if (item) world.SendAction(new NetworkAction { Kind = NetworkActionKind.Consumable, Code = (int)ConsumableCommand.Prepare, Item = item.Id });
                    }
                    if (own.Consumables && age > 18 && phases.Add(7)) world.SendAction(new NetworkAction { Kind = NetworkActionKind.Consumable, Code = (int)ConsumableCommand.Confirm });
                    if (own.Launcher && age > 19 && phases.Add(9)) world.SendAction(new NetworkAction { Kind = NetworkActionKind.Throw });
                    if (!own.Alive && phases.Add(8)) world.SendAction(new NetworkAction { Kind = NetworkActionKind.Respawn });
                }
                if (!world.Scene.HasPlayerTemplate) two |= world.IsServerInitialized ? world.ReadyClients >= 2 : world.IsClientInitialized;
            }
            bool serverRole = world && world.IsServerInitialized;
            if (elapsed < (serverRole ? 60 : 42)) return;
            bool player = world && world.Scene != null && world.Scene.HasPlayerTemplate;
            bool armed = world && world.Scene != null && world.Scene.Actors.Values.Any(a => a.Player && a.Weapons);
            bool pass = world && two && (!player || moved) && (!armed || fired) && (!requiresSkill || skill) &&
                (!requiresInventory || inventory) && (!requiresRespawn || respawned) && (!mapLab || seam);
            Debug.Log($"KOCP_PRODUCTION_SMOKE {(pass ? "PASS" : "FAIL")} scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name} two={two} moved={moved} fired={fired} inventory={inventory} skill={skill} respawn={respawned} seam={seam}");
            Application.Quit(pass ? 0 : 3); enabled = false;
        }
    }
}
