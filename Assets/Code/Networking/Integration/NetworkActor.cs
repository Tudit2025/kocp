using System;
using System.Collections.Generic;
using Kocp.Inventory;
using Kocp.AI;
using Kocp.Appearance;
using Kocp.CharacterMotion;
using Kocp.Combat;
using Kocp.Consumables;
using Kocp.Consumables.Characters;
using Kocp.PlayerControl;
using Kocp.ProceduralAnimation;
using Kocp.Skills.Characters;
using Kocp.Throwables;
using Kocp.Throwables.Animation;
using Kocp.WeaponGameplay;
using Kocp.WorldMap;
using UnityEngine;

namespace Kocp.Networking
{
    // Scene adapter. Existing frame drivers run once on the server; replicas never advance them.
    public sealed class NetworkActor
    {
        public readonly GameObject Root;
        public readonly CharacterMotor Motor;
        public readonly DamageableTarget Health;
        public readonly GameWeaponController Weapons;
        public readonly SkillActor Skill;
        public readonly ConsumableController Consumables;
        public readonly BackpackController Backpack;
        public readonly WeaponGameInput Input;
        public readonly ProceduralAnimator Animation;
        public readonly MapEntity Entity;
        public readonly ThrowableLauncher Launcher;
        public readonly CharacterAppearance Appearance;
        readonly WeaponBackCarry carry;
        string appearanceJson;
        public readonly int Id, Owner, Generation;
        public readonly string Source;
        public readonly bool Player, Authority;
        public int Life => checked(Generation * 1000000 + (Health ? Health.DiagnosticLife : 1));
        public bool Alive => !Health || Health.Alive;
        readonly PlayerCommandBuffer buffer = new PlayerCommandBuffer();
        readonly LocalPlayerCommandSink local;
        readonly NetworkAnimationSource animationSource;
        readonly Dictionary<string, Transform> poses = new Dictionary<string, Transform>();
        uint revision;
        int discontinuity;
        public void MarkTeleport() { if (Authority) discontinuity++; }
        Vector3 blendFrom, blendTo;
        Quaternion blendRotationFrom, blendRotationTo;
        float blendTime = 1;
        public NetworkActor(GameObject root, int id, int owner, string source, bool player, bool authority, int generation = 1)
        {
            Root = root; Id = id; Owner = owner; Source = source; Player = player; Authority = authority; Generation = generation;
            Appearance = root.GetComponent<CharacterAppearance>();
            Motor = root.GetComponent<CharacterMotor>(); Health = root.GetComponent<DamageableTarget>();
            Weapons = root.GetComponent<GameWeaponController>(); Skill = root.GetComponent<SkillActor>();
            Consumables = root.GetComponent<ConsumableController>(); Input = root.GetComponent<WeaponGameInput>();
            Animation = root.GetComponent<ProceduralAnimator>(); Entity = root.GetComponent<MapEntity>();
            carry = root.GetComponent<WeaponBackCarry>(); if (!authority && carry) carry.enabled = false;
            if (Input) { Input.SetControlsEnabled(false); local = new LocalPlayerCommandSink(Input, false); }
            if (Weapons) { Weapons.Initialize(); Weapons.HasSimulationAuthority = authority; Weapons.AutomaticSimulation = authority; }
            if (Health) Health.HasSimulationAuthority = Health.AutomaticSimulation = authority;
            if (Skill) { Skill.Initialize(); Skill.HasSimulationAuthority = authority; }
            if (Consumables) { Consumables.Initialize(); Consumables.HasSimulationAuthority = authority; }
            if (player && (Consumables || Weapons || Skill)) Backpack = BackpackController.Attach(root, authority);
            if (Motor)
            {
                Motor.AutomaticSimulation = authority;
                // Uncapped headless servers can produce sub-millimetre acceleration steps.
                // Dropping those steps resets measured velocity and prevents acceleration.
                if (authority) root.GetComponent<CharacterController>().minMoveDistance = 0;
            }
            if (Animation) Animation.AutomaticEvaluation = authority;
            if (Animation && player && authority)
            {
                animationSource = root.GetComponent<NetworkAnimationSource>();
                if (!animationSource) animationSource = root.AddComponent<NetworkAnimationSource>();
                animationSource.Motor = Motor; animationSource.Weapons = Weapons; Animation.StateSource = animationSource;
            }
            if (Entity) Entity.AutomaticWrapping = authority;
            Launcher = root.GetComponent<ThrowableLauncher>();
            if (Launcher) { Launcher.Initialize(); Launcher.HasSimulationAuthority = Launcher.AutomaticTick = authority; }
            var ai = root.GetComponent<AiBrain>(); if (ai && (!authority || player)) ai.enabled = false;
            if (!authority)
            {
                foreach (var body in root.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
                var ragdoll = root.GetComponent<HumanoidRagdoll>(); if (ragdoll) ragdoll.enabled = false;
            }
        }
        public void Submit(NetworkInput input, double now)
        {
            if (!Authority || !Alive) return;
            if (Input && !Input.GroundCommandsAllowed) { buffer.Clear(); return; }
            var command = input.Command;
            // Clients cannot shoot while another server-owned upper-body action is active.
            if ((Skill && Skill.HandsBusy) || (Consumables && (Consumables.Prepared || Consumables.Busy)))
                command.FireHeld = command.FirePressed = command.Aiming = false;
            command.AimPoint = Root.transform.position + Vector3.ClampMagnitude(command.AimPoint - Root.transform.position, 2000);
            command.Moving = command.Movement.sqrMagnitude > .001f || (Motor && Vector3.ProjectOnPlane(Motor.Velocity, Vector3.up).sqrMagnitude > .0025f);
            command.Sprint &= !command.Aiming && !command.FireHeld && !command.Crouch && (!Weapons || !Weapons.IsReloading) && command.Movement.sqrMagnitude > .001f;
            if (Input) command.Facing = CharacterMotor.ResolveFacing(command.Movement, command.AimPoint - Root.transform.position, command.Sprint);
            buffer.Submit(command, now);
            if (Skill) Skill.SetAim(Root.transform.position + Vector3.ClampMagnitude(input.SkillAim - Root.transform.position, 2000));
            if (Consumables) Consumables.SetAimPoint(input.ConsumableAim);
        }
        public void Drive(double now)
        {
            if (!Authority || !Player || !Root) return;
            if (Skill && Skill.HoldingShield && Weapons && !Weapons.IsSwitching && Weapons.CurrentIndex != Weapons.SlotIndex(1))
            {
                var request = Skill.RequestRemote; Skill.RequestRemote = null;
                try { Skill.Recall(); } finally { Skill.RequestRemote = request; }
            }
            if (Input && !Input.GroundCommandsAllowed) buffer.Clear();
            var c = Alive && (!Input || Input.GroundCommandsAllowed) ? buffer.Consume(now, .25) : default;
            if (animationSource) animationSource.Command = c;
            if (local != null) local.Submit(c);
            else if (Motor) Motor.SetCommand(c.Movement, c.Facing, c.Sprint, c.Crouch);
        }
        public bool Request(NetworkAction action)
        {
            var skillRequest = Skill ? Skill.RequestRemote : null;
            var consumableRequest = Consumables ? Consumables.RequestRemote : null;
            if (Skill) Skill.RequestRemote = null;
            if (Consumables) Consumables.RequestRemote = null;
            try { return ExecuteAction(action); }
            finally { if (Skill) Skill.RequestRemote = skillRequest; if (Consumables) Consumables.RequestRemote = consumableRequest; }
        }
        bool ExecuteAction(NetworkAction action)
        {
            if (!Authority || !Alive || !Root || (Input && !Input.GroundCommandsAllowed)) return false;
            switch (action.Kind)
            {
                case NetworkActionKind.Backpack:
                    if (!Backpack || string.IsNullOrEmpty(action.Payload) || action.Payload.Length > 512) return false;
                    try { return Backpack.Execute(JsonUtility.FromJson<BackpackCommand>(action.Payload)); }
                    catch (ArgumentException) { return false; }
                case NetworkActionKind.Weapon:
                    if ((Skill && Skill.HandsBusy) || (Consumables && Consumables.Busy)) return false;
                    return local != null && local.Request((PlayerAction)action.Code, action.Argument);
                case NetworkActionKind.Skill:
                    if (!Skill || (Consumables && (Consumables.Prepared || Consumables.Busy))) return false;
                    switch ((SkillCommand)action.Code)
                    {
                        case SkillCommand.Select: return (!Input || Input.TrainingCommandsAllowed) && Skill.Select(action.Argument);
                        case SkillCommand.Prepare: return (!Weapons || Weapons.CanBeginUpperBodyAction) && Skill.Prepare();
                        case SkillCommand.Cancel: Skill.Cancel(); return true;
                        case SkillCommand.Use:
                            if (action.Argument != 0 && action.Argument != 1) return false;
                            bool used = Skill.Use(action.Argument == 1);
                            if (used && Skill.HoldingShield && Weapons) Weapons.RequestEquipSlot(1);
                            return used;
                        case SkillCommand.Command: Skill.Command(); return true;
                        case SkillCommand.Recall: Skill.Recall(); return true;
                    }
                    break;
                case NetworkActionKind.Consumable:
                    if (!Consumables || (Skill && Skill.HandsBusy)) return false;
                    var item = Consumables.Catalog.Find(action.Item);
                    switch ((ConsumableCommand)action.Code)
                    {
                        case ConsumableCommand.Prepare: return Consumables.Prepare(item);
                        case ConsumableCommand.Confirm: return Consumables.Confirm();
                        case ConsumableCommand.Cancel: Consumables.Cancel(); return true;
                        case ConsumableCommand.Pickup:
                            if (Backpack) return Backpack.Execute(new BackpackCommand { Action=BackpackAction.Pickup });
                            int count = 0;
                            foreach (var p in new List<ConsumablePickup>(ConsumablePickup.Active)) if (p) count += p.TryTake(Consumables);
                            return count > 0;
                        case ConsumableCommand.Drop:
                            if (Backpack && item)
                            {
                                var key=ConsumableItems.Key(item);
                                foreach(var stack in Backpack.Bag.Snapshot())if(stack.Item.Equals(key))
                                    return Backpack.Execute(new BackpackCommand { Action=BackpackAction.Drop, StackId=stack.Id, Amount="1" });
                                return false;
                            }
                            if (item && !Consumables.Busy && Consumables.Inventory.Remove(item, 1) > 0)
                            { ConsumablePickup.Create(item, 1, Root.transform.position + Root.transform.forward * .7f + Vector3.up * .1f, Root.transform); return true; }
                            break;
                    }
                    break;
                case NetworkActionKind.Throw:
                    var adapter = Root.GetComponent<ProceduralThrowAdapter>();
                    return adapter && adapter.TryThrow(Root.transform.forward);
                case NetworkActionKind.Appearance:
                    return Appearance && action.Payload != null && action.Payload.Length <= 4096 && Appearance.ApplyReplicaJson(action.Payload);
            }
            return false;
        }
        public NetworkActorState Capture(bool privateState)
        {
            var t = Root.transform;
            var weapon = Weapons ? Weapons.Runtime.CaptureReplica() : null;
            if (!privateState && weapon != null) weapon.Reserve = 0;
            var skill = Skill ? Skill.CaptureReplica() : null;
            if (!privateState && skill != null) skill.Battery = 0;
            return new NetworkActorState { Id = Id, Owner = Owner, Generation = Generation, Source = Source, Player = Player,
                Revision = ++revision, Discontinuity = discontinuity, Active = Root.activeSelf, Position = t.position, Rotation = t.rotation,
                HasMotor = Motor, Motor = Motor ? Motor.CaptureState() : default,
                Health = Health ? Health.CaptureReplica() : null, Weapon = weapon,
                Ammunition = Weapons && privateState ? Weapons.Runtime.CaptureAmmunition() : null,
                WeaponSlots = Weapons ? new[] { Weapons.SlotIndex(0), Weapons.SlotIndex(1), Weapons.SlotIndex(2) } : null,
                ThrowStock = Launcher != null && privateState ? Launcher.Session.Remaining : 0,
                ThrowCooldown = Launcher != null ? Launcher.Session.CooldownRemaining : 0,
                Appearance = Appearance ? Appearance.SaveJson() : null,
                Skill = skill, Consumable = Consumables ? Consumables.CaptureReplica(privateState && !Backpack) : null,
                Backpack = Backpack && privateState ? Backpack.Capture() : null,
                HasBackpack = Backpack && privateState,
                Pose = CapturePose(), Colliders = CaptureColliders() };
        }
        NetworkColliderState[] CaptureColliders()
        {
            var result = new List<NetworkColliderState>();
            foreach (var t in Root.GetComponentsInChildren<Transform>(true))
            {
                var colliders = t.GetComponents<Collider>(); if (colliders.Length == 0) continue;
                var enabled = new bool[colliders.Length]; for (int i = 0; i < enabled.Length; i++) enabled[i] = colliders[i].enabled;
                result.Add(new NetworkColliderState { Path = Path(t, Root.transform), Enabled = enabled });
            }
            return result.ToArray();
        }
        NetworkPose[] CapturePose()
        {
            var result = new List<NetworkPose>();
            foreach (var t in Root.GetComponentsInChildren<Transform>(true))
            {
                if (t == Root.transform || t.GetComponent<ParticleSystem>() || t.GetComponent<LineRenderer>() || t.GetComponent<Light>()) continue;
                result.Add(new NetworkPose { Path = Path(t, Root.transform), Position = Root.transform.InverseTransformPoint(t.position),
                    Rotation = Quaternion.Inverse(Root.transform.rotation) * t.rotation, Scale = t.localScale, Active = t.gameObject.activeSelf,
                    EquippedMagazine = Weapons && Weapons.Equipped && t == Weapons.Equipped.Magazine });
            }
            return result.ToArray();
        }
        public void Apply(NetworkActorState s)
        {
            if (Authority || s.Revision <= revision) return;
            bool first = revision == 0 || discontinuity != s.Discontinuity || (Health && s.Health != null && Health.DiagnosticLife != s.Health.Life);
            discontinuity = s.Discontinuity;
            revision = s.Revision;
            if (Appearance && s.Appearance != null && s.Appearance != appearanceJson)
            { if (Appearance.ApplyReplicaJson(s.Appearance)) appearanceJson = s.Appearance; }
            blendFrom = Root.transform.position; blendRotationFrom = Root.transform.rotation;
            blendTo = s.Position; blendRotationTo = s.Rotation;
            if (Entity && Entity.World) blendTo = Entity.World.Nearest(blendFrom, blendTo);
            if (s.Health != null && Health) Health.ApplyReplica(s.Health);
            if (s.HasBackpack && Backpack) Backpack.Apply(s.Backpack);
            if (Weapons && s.Ammunition != null && s.Ammunition.Length > 0) Weapons.Runtime.ApplyAmmunitionReplica(s.Ammunition);
            if (Weapons && s.WeaponSlots != null) foreach (int index in s.WeaponSlots)
                if (index >= 0 && index < Weapons.Runtime.Count) Weapons.Loadout.Select(index);
            if (s.Weapon != null && Weapons) Weapons.ApplyReplica(s.Weapon);
            if (carry) carry.Refresh();
            if (s.Skill != null && Skill) Skill.ApplyReplica(s.Skill);
            if (s.Consumable != null && Consumables) Consumables.ApplyReplica(s.Consumable, !Backpack);
            if (Launcher) Launcher.Session.ApplyReplica(s.ThrowStock, s.ThrowCooldown);
            if (s.HasMotor && Motor) Motor.RestoreState(s.Motor);
            else Root.transform.SetPositionAndRotation(s.Position, s.Rotation);
            Root.SetActive(s.Active);
            poses.Clear();
            foreach (var t in Root.GetComponentsInChildren<Transform>(true)) poses[Path(t, Root.transform)] = t;
            if (s.Pose != null) foreach (var p in s.Pose)
            {
                poses.TryGetValue(p.Path, out var t);
                if (p.EquippedMagazine && Weapons && Weapons.Equipped) t = Weapons.Equipped.Magazine;
                if (!t) continue;
                t.SetPositionAndRotation(Root.transform.TransformPoint(p.Position), Root.transform.rotation * p.Rotation);
                t.localScale = p.Scale; if (t.gameObject.activeSelf != p.Active) t.gameObject.SetActive(p.Active);
            }
            if (s.Colliders != null) foreach (var p in s.Colliders)
            {
                if (p.Enabled == null || !poses.TryGetValue(p.Path, out var t) || !t) continue;
                var colliders = t.GetComponents<Collider>();
                if (colliders.Length != p.Enabled.Length) continue;
                for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = p.Enabled[i];
            }
            if (Entity) Entity.NotifyPositionChanged();
            blendTime = first ? 1 : 0;
            if (!first) Root.transform.SetPositionAndRotation(blendFrom, blendRotationFrom);
        }
        public void Present(float seconds)
        {
            if (Authority || blendTime >= 1 || !Root) return;
            blendTime = Mathf.Min(1, blendTime + seconds / .1f);
            Vector3 p = Vector3.Lerp(blendFrom, blendTo, blendTime);
            if (Entity && Entity.World && Entity.World.Topology != null) p = Entity.World.Topology.Wrap(p);
            var controller = Root.GetComponent<CharacterController>(); bool restore = controller && controller.enabled;
            if (restore) controller.enabled = false;
            Root.transform.SetPositionAndRotation(p, Quaternion.Slerp(blendRotationFrom, blendRotationTo, blendTime));
            if (restore) controller.enabled = true;
            if (Entity) Entity.NotifyPositionChanged();
        }
        public static string Path(Transform t, Transform root = null)
        {
            string path = "";
            while (t && t != root)
            {
                int ordinal = 0;
                if (t.parent) { for (int i = 0; i < t.GetSiblingIndex(); i++) if (t.parent.GetChild(i).name == t.name) ordinal++; }
                else foreach (var sibling in t.gameObject.scene.GetRootGameObjects())
                { if (sibling.transform == t) break; if (sibling.name == t.name) ordinal++; }
                path = t.name + "[" + ordinal + "]/" + path; t = t.parent;
            }
            return path;
        }
    }
}
