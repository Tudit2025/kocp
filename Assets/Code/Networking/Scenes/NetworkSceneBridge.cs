using System;
using System.Collections.Generic;
using System.Linq;
using Kocp.Audio;
using Kocp.CharacterMotion;
using Kocp.Combat;
using Kocp.Consumables.Characters;
using Kocp.Consumables.Samples;
using Kocp.PlayerControl;
using Kocp.Projectiles;
using Kocp.Projectiles.Samples;
using Kocp.Throwables;
using Kocp.PlayerVisualHints.Combat;
using Kocp.PlayerVisualHints.Weapons;
using Kocp.SceneReview;
using Kocp.Skills.Samples;
using Kocp.Throwables.Samples;
using Kocp.WeaponGameplay;
using Kocp.WeaponGameplay.Samples;
using Kocp.WorldMap;
using Kocp.WorldMap.Samples;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kocp.Networking.Scenes
{
    public sealed class NetworkSceneBridge
    {
        public readonly Dictionary<int, NetworkActor> Actors = new Dictionary<int, NetworkActor>();
        readonly Dictionary<string, GameObject> sources = new Dictionary<string, GameObject>();
        readonly bool authority;
        GameObject template;
        string templateKey;
        readonly MapDemoControls mapControls;
        readonly GunplayOpponent[] opponents;
        int nextId;
        readonly Dictionary<int, string> projectileSelections = new Dictionary<int, string>();
        public bool HasPlayerTemplate => template;
        public NetworkSceneBridge(bool authority)
        {
            this.authority = authority;
            opponents = UnityEngine.Object.FindObjectsByType<GunplayOpponent>(FindObjectsSortMode.None);
            if (!authority)
            {
                foreach (var projectile in ProjectileInstance.Active.ToArray()) projectile.Cancel();
                if (ProjectileSimulation.Current) ProjectileSimulation.Current.enabled = false;
                foreach (var projectile in UnityEngine.Object.FindObjectsByType<ThrowableProjectile>(FindObjectsSortMode.None)) projectile.gameObject.SetActive(false);
                foreach (var pickup in ConsumablePickup.Active.ToArray()) if (pickup) pickup.gameObject.SetActive(false);
                foreach (var pickup in Kocp.Inventory.ResourcePickup.Active.ToArray()) if (pickup) pickup.gameObject.SetActive(false);
            }
            mapControls = UnityEngine.Object.FindFirstObjectByType<MapDemoControls>();
            var inputs = UnityEngine.Object.FindObjectsByType<WeaponGameInput>(FindObjectsSortMode.None);
            var player = inputs.OrderByDescending(p => p.ControlsEnabled).ThenBy(p => NetworkActor.Path(p.transform)).FirstOrDefault();
            if (player) template = player.gameObject;
            if (!template)
            {
                var throwing = UnityEngine.Object.FindFirstObjectByType<ThrowableSampleInput>();
                if (throwing) template = throwing.gameObject;
            }
            if (!template && mapControls && mapControls.Motor) template = mapControls.Motor.gameObject;
            if (mapControls) mapControls.enabled = false;
            // Joining after local play must not register the old player's temporary device as a scene actor.
            if (template)
            {
                var localSkill = template.GetComponent<Kocp.Skills.Characters.SkillActor>();
                if (localSkill) { localSkill.Cancel(); localSkill.Recall(); }
                var localConsumable = template.GetComponent<ConsumableController>(); if (localConsumable) localConsumable.Cancel();
            }
            var devices = new HashSet<GameObject>(UnityEngine.Object.FindObjectsByType<Kocp.Skills.Characters.SkillActor>(FindObjectsSortMode.None)
                .Where(s => s.Device).Select(s => s.Device));
            var roots = new HashSet<GameObject>();
            foreach (var health in UnityEngine.Object.FindObjectsByType<DamageableTarget>(FindObjectsSortMode.None)) roots.Add(health.gameObject);
            foreach (var motor in UnityEngine.Object.FindObjectsByType<CharacterMotor>(FindObjectsSortMode.None)) roots.Add(motor.gameObject);
            foreach (var weapon in UnityEngine.Object.FindObjectsByType<GameWeaponController>(FindObjectsSortMode.None)) roots.Add(weapon.gameObject);
            foreach (var entity in UnityEngine.Object.FindObjectsByType<MapEntity>(FindObjectsSortMode.None))
                if (entity.GetComponent<Rigidbody>()) roots.Add(entity.gameObject);
            foreach (var root in roots.OrderBy(r => NetworkActor.Path(r.transform)))
            {
                if (root.GetComponentInParent<MapReplica>() || devices.Contains(root)) continue;
                var key = NetworkActor.Path(root.transform); sources.Add(key, root);
                if (root == template) { templateKey = key; continue; }
                ConfigureInputs(root, false);
                var actor = new NetworkActor(root, ++nextId, -1, key, false, authority);
                Actors.Add(actor.Id, actor);
            }
            if (template)
            {
                ConfigureInputs(template, false); template.SetActive(false);
            }
            // A local training composition must not reset or drive actors during a network session.
            foreach (var b in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                var n = b.GetType().Name;
                if (n == "WeaponInteractionDemo" || n == "RagdollDemoControls" || n == "WeaponAudioDemoControls" ||
                    n == "WeaponTuningRange" || n == "ProjectileRangeSelector" || n == "ParkAiEncounter") b.enabled = false;
                if (!authority && (n == "GunplayOpponent" || n == "WeaponInteractionShowcase" || n == "SkillPracticeTarget" || n == "ProjectileEffectWorld")) b.enabled = false;
            }
            if (authority && Application.isBatchMode) foreach (var replica in UnityEngine.Object.FindObjectsByType<MapReplicaSystem>(FindObjectsSortMode.None))
            { replica.PresentationEnabled = false; replica.Refresh(); }
        }
        public NetworkActor SpawnPlayer(int owner, int generation = 1, int forcedId = 0)
        {
            if (!template) return null;
            int id = forcedId > 0 ? forcedId : ++nextId;
            var clone = UnityEngine.Object.Instantiate(template, template.transform.parent);
            clone.name = "NetworkPlayer_" + id;
            clone.transform.position = template.transform.position + template.transform.right * ((owner % 4) * 2.5f);
            ConfigureInputs(clone, false); clone.SetActive(true);
            var actor = new NetworkActor(clone, id, owner, templateKey, true, authority, generation);
            Actors.Add(id, actor); return actor;
        }
        public NetworkActor Apply(NetworkActorState state)
        {
            if (!Actors.TryGetValue(state.Id, out var actor))
            {
                if (state.Player) actor = SpawnPlayer(state.Owner, state.Generation, state.Id);
                else if (sources.TryGetValue(state.Source, out var source))
                { actor = new NetworkActor(source, state.Id, state.Owner, state.Source, false, authority, state.Generation); Actors[state.Id] = actor; }
            }
            if (actor != null && (actor.Source != state.Source || actor.Player != state.Player || actor.Owner != state.Owner))
                throw new InvalidOperationException("Scene actor identity differs: " + state.Source);
            if (actor != null && actor.Generation == state.Generation) actor.Apply(state);
            return actor;
        }
        public void Remove(int id)
        {
            if (!Actors.TryGetValue(id, out var actor)) return;
            if (actor.Player && actor.Root) UnityEngine.Object.Destroy(actor.Root);
            Actors.Remove(id);
        }
        public bool RequestMapLab(NetworkActor actor, NetworkAction action)
        {
            if (!authority || !mapControls || !actor.Entity || !actor.Motor || !CharacterMotionState.Finite(action.Point)) return false;
            mapControls.Player = actor.Entity; mapControls.Motor = actor.Motor;
            switch (action.Code)
            {
                case 0:
                    var origin = actor.Root.transform.position + Vector3.up;
                    return mapControls.Shoot(new Ray(origin, action.Point - origin));
                case 1: mapControls.Blast(actor.Root.transform.position, 32); return true;
                case 2: if (action.Argument < 0 || action.Argument > 3) return false; mapControls.JumpToCase(action.Argument); actor.MarkTeleport(); return true;
                case 3: foreach (var target in mapControls.Targets) if (target) target.GetComponent<DamageableTarget>().ResetTarget(); return true;
                default: return false;
            }
        }
        public void RefreshOpponentTargets()
        {
            if (!authority) return;
            foreach (var opponent in opponents)
            {
                if (!opponent) continue;
                if (opponent.Target && opponent.Target.Alive && Actors.Values.Any(a => a.Player && a.Health == opponent.Target)) continue;
                opponent.Target = Actors.Values.Where(a => a.Player && a.Health && a.Alive).OrderBy(a => a.Id).Select(a => a.Health).FirstOrDefault();
            }
        }
        public string ProjectileSelection(NetworkActor actor) => projectileSelections.TryGetValue(actor.Id, out var id) ? id : actor.Weapons ? actor.Weapons.SelectedProjectileId : null;
        public bool RequestProjectile(NetworkActor actor, NetworkAction action)
        {
            if (!authority || !actor.Alive) return false;
            var selector = actor.Root.GetComponent<ProjectileRangeSelector>();
            if (!selector) return false;
            var recipe = ProjectileCatalog.Load()?.Find(action.Item); if (recipe == null) return false;
            var remote = selector.RequestRemote; selector.RequestRemote = null;
            try { if (!selector.Select(recipe)) return false; projectileSelections[actor.Id] = recipe.Id; return true; }
            finally { selector.RequestRemote = remote; }
        }
        public bool RequestThrowLab(NetworkActor actor, NetworkAction action)
        {
            if (!authority || !actor.Alive) return false;
            var input = actor.Root.GetComponent<ThrowableSampleInput>();
            if (!input) return false;
            switch (action.Code)
            {
                case 1: if (input.Launcher.Session.Stock != null) return false; input.Launcher.Session.Refill(6); return true;
                case 2: foreach (var target in input.Targets) if (target) target.ResetHealth(); return true;
                case 3:
                    var spawner = actor.Root.GetComponent<RigidbodyThrowableSpawner>();
                    if (!spawner || !spawner.Prefab) return false;
                    var settings = spawner.NextTriggerSettings ?? spawner.Prefab.LaunchSettings;
                    spawner.NextTriggerSettings = settings.Trigger == ProjectileTrigger.Timer ? ProjectileLaunchSettings.Contact() : ProjectileLaunchSettings.Timed();
                    return true;
                default: return false;
            }
        }
        public void BindOwned(NetworkActor actor, IPlayerCommandSink sink)
        {
            if (actor == null || !actor.Root) return;
            ConfigureInputs(actor.Root, true);
            if (actor.Input) { actor.Input.BindCommandSink(sink); actor.Input.Camera = Camera.main; actor.Input.SetControlsEnabled(true); }
            var throwing = actor.Root.GetComponent<ThrowableSampleInput>();
            if (throwing)
            {
                throwing.ViewCamera = Camera.main;
                throwing.SubmitMovement = (move, facing, sprint, crouch) => sink.Submit(new PlayerCommand {
                    Movement = Vector3.ClampMagnitude(move, 1), Facing = facing, Sprint = sprint, Crouch = crouch,
                    AimPoint = actor.Root.transform.position + facing * 20 });
                throwing.RequestRemote = code => NetworkGameWorld.Current.SendAction(new NetworkAction { Kind = NetworkActionKind.Throw, Code = code });
            }
            var selector = actor.Root.GetComponent<ProjectileRangeSelector>();
            if (selector)
            {
                selector.RequestRemote = id => NetworkGameWorld.Current.SendAction(new NetworkAction { Kind = NetworkActionKind.Projectile, Item = id });
                selector.RequestTrigger = () => NetworkGameWorld.Current.SendAction(new NetworkAction { Kind = NetworkActionKind.Throw, Code = 3 });
            }
            foreach (var camera in UnityEngine.Object.FindObjectsByType<WeaponFollowCamera>(FindObjectsSortMode.None)) camera.Target = actor.Root.transform;
            if (actor.Input) foreach (var demo in UnityEngine.Object.FindObjectsByType<WeaponInteractionDemo>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            { demo.Player = actor.Input; demo.NetworkSession = true; demo.enabled = true; demo.SetView(0); }
            foreach (var camera in UnityEngine.Object.FindObjectsByType<MapDemoCamera>(FindObjectsSortMode.None)) camera.Target = actor.Root.transform;
            foreach (var camera in UnityEngine.Object.FindObjectsByType<MapCameraAnchor>(FindObjectsSortMode.None)) camera.Bind(actor.Entity);
            foreach (var sound in UnityEngine.Object.FindObjectsByType<Kocp.WorldMap.Gameplay.MapAudioBinding>(FindObjectsSortMode.None)) sound.Observer = actor.Root.transform;
            foreach (var effects in UnityEngine.Object.FindObjectsByType<Kocp.WorldMap.Gameplay.MapWeaponPresentation>(FindObjectsSortMode.None)) effects.Observer = actor.Root.transform;
            foreach (var listener in UnityEngine.Object.FindObjectsByType<CharacterAudioListener>(FindObjectsSortMode.None)) listener.Target = actor.Root.transform;
            foreach (var source in UnityEngine.Object.FindObjectsByType<CombatPlayerVisualSource>(FindObjectsSortMode.None))
            { source.Actor = actor.Root.transform; source.Combatant = actor.Health; }
            foreach (var source in UnityEngine.Object.FindObjectsByType<WeaponPlayerVisualSource>(FindObjectsSortMode.None)) source.Weapons = actor.Weapons;
            foreach (var park in UnityEngine.Object.FindObjectsByType<ParkVisualReview>(FindObjectsSortMode.None))
            {
                // Tuning-range composition lives on its player. Remote clones must not own a camera or run local initialization.
                if (Actors.Values.Any(a => a.Player && a.Root == park.gameObject && a != actor)) continue;
                park.BindNetworkPlayer(actor.Input);
                park.NetworkRespawn = () => NetworkGameWorld.Current.SendAction(new NetworkAction { Kind = NetworkActionKind.Respawn });
                park.enabled = true;
            }
        }
        static void ConfigureInputs(GameObject root, bool owned)
        {
            var park = root.GetComponent<ParkVisualReview>(); if (park && !owned) park.enabled = false;
            var input = root.GetComponent<WeaponGameInput>(); if (input) { input.SetControlsEnabled(owned); input.ShowHUD = owned; }
            var skill = root.GetComponent<SkillPlayerInput>(); if (skill) { skill.TrainingSupply = false; skill.enabled = owned; }
            var consumable = root.GetComponent<ConsumablePlayerInput>(); if (consumable) { consumable.AllowTrainingSupply = false; consumable.enabled = owned; }
            var throwing = root.GetComponent<ThrowableSampleInput>(); if (throwing) throwing.enabled = owned;
            var selector = root.GetComponent<ProjectileRangeSelector>(); if (selector) selector.enabled = owned;
        }
    }
}
