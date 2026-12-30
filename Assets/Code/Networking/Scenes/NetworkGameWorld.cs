using System;
using System.Collections.Generic;
using System.Linq;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Transporting;
using Kocp.Audio;
using Kocp.Combat;
using Kocp.Combat.Presentation;
using Kocp.Consumables.Characters;
using Kocp.PlayerControl;
using Kocp.Projectiles;
using Kocp.Skills.Characters;
using UnityEngine;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Kocp.Networking.Scenes
{
    [DefaultExecutionOrder(31000)]
    public sealed class NetworkGameWorld : NetworkBehaviour, IPlayerCommandSink
    {
        sealed class Participant
        {
            public NetworkConnection Connection;
            public NetworkActor Actor;
            public NetworkCommandGate Gate = new NetworkCommandGate();
            public int Generation = 1;
            public int Life;
        }
        public static NetworkGameWorld Current { get; private set; }
        public NetworkContent Content;
        public NetworkSceneBridge Scene { get; private set; }
        public NetworkActor Owned { get; private set; }
        public bool UsesLocalAimResolver => false;
        public int ReadyClients => participants.Count;
        public int AcceptedActions { get; private set; }
        public int RejectedActions { get; private set; }
        readonly Dictionary<int, Participant> participants = new Dictionary<int, Participant>();
        readonly HashSet<int> removed = new HashSet<int>();
        readonly Dictionary<int, uint> eventRevisions = new Dictionary<int, uint>();
        NetworkWorldEffects effects;
        readonly PlayerCommandBuffer localInput = new PlayerCommandBuffer();
        uint inputSequence, actionSequence, eventSequence;
        double nextSnapshot, nextInput;
        int ownId = -1;
        SoundPlaybackSystem replicaSounds;
        DamageFeedbackWorld replicaDamage;
        public override void OnStartNetwork() { Current = this; effects = new NetworkWorldEffects(Content); }
        public override void OnStartServer()
        {
            Scene = new NetworkSceneBridge(true);
            effects.Scene = Scene;
            foreach (var actor in Scene.Actors.Values) Subscribe(actor);
            ServerManager.OnRemoteConnectionState += ConnectionChanged;
            ProjectileInstance.Resolved += ProjectileResolved;
            SoundPlaybackSystem.Accepted += SoundAccepted;
        }
        public override void OnStartClient()
        {
            if (!IsServerInitialized) Scene = new NetworkSceneBridge(false);
            effects.Scene = Scene;
            ReadyServerRpc(NetworkContent.Protocol, UnitySceneManager.GetActiveScene().path,
                Content.Fingerprint(UnitySceneManager.GetActiveScene().path));
        }
        [ServerRpc(RequireOwnership = false)]
        void ReadyServerRpc(int protocol, string scene, string fingerprint, NetworkConnection sender = null)
        {
            if (sender == null || participants.ContainsKey(sender.ClientId)) return;
            if (scene == null || scene.Length > 512 || fingerprint == null || fingerprint.Length > 128 || protocol != NetworkContent.Protocol || scene != UnitySceneManager.GetActiveScene().path ||
                string.IsNullOrEmpty(fingerprint) || fingerprint != Content.Fingerprint(scene))
            { RejectTargetRpc(sender, "Scene or content version differs from the server."); sender.Disconnect(false); return; }
            if (participants.Count >= 16) { RejectTargetRpc(sender, "Session is full."); sender.Disconnect(false); return; }
            var participant = new Participant { Connection = sender };
            participant.Actor = Scene.SpawnPlayer(sender.ClientId);
            if (participant.Actor != null) { participant.Life = participant.Actor.Life; participant.Gate.BeginLife(participant.Life); Subscribe(participant.Actor); }
            participants.Add(sender.ClientId, participant);
            JoinedTargetRpc(sender, participant.Actor?.Id ?? -1);
            SendState(participant);
            Debug.Log($"KOCP_NETWORK_READY connection={sender.ClientId} actor={participant.Actor?.Id ?? -1}");
        }
        [TargetRpc] void RejectTargetRpc(NetworkConnection target, string reason)
        { Debug.LogError("KOCP_NETWORK_REJECT " + reason); NetworkSceneSession.Status = reason; ClientManager.StopConnection(); }
        [TargetRpc] void JoinedTargetRpc(NetworkConnection target, int actor)
        { if (ownId != actor) Owned = null; ownId = actor; TryBindOwner(); }
        void TryBindOwner()
        {
            if (Owned != null && Owned.Root) return;
            Owned = null;
            if (ownId < 0 || Scene == null || !Scene.Actors.TryGetValue(ownId, out var actor) || !actor.Root) return;
            Owned = actor; Scene.BindOwned(actor, this);
            if (actor.Appearance) actor.Appearance.RequestRemote = selection => SendAction(new NetworkAction { Kind = NetworkActionKind.Appearance, Payload = JsonUtility.ToJson(selection) });
            if (actor.Skill) actor.Skill.RequestRemote = (code, arg) => SendAction(new NetworkAction { Kind = NetworkActionKind.Skill, Code = (int)code, Argument = arg });
            if (actor.Consumables) actor.Consumables.RequestRemote = (code, item) => SendAction(new NetworkAction { Kind = NetworkActionKind.Consumable, Code = (int)code, Item = item });
            if (actor.Backpack) actor.Backpack.RequestRemote = command => SendAction(new NetworkAction { Kind = NetworkActionKind.Backpack, Payload = JsonUtility.ToJson(command) });
        }
        public void Submit(PlayerCommand command) => localInput.Submit(command, Time.unscaledTimeAsDouble);
        public void Stop() { localInput.Clear(); }
        public bool Request(PlayerAction action, int argument = 0) => SendAction(new NetworkAction { Kind = NetworkActionKind.Weapon, Code = (int)action, Argument = argument });
        public bool SendAction(NetworkAction action)
        {
            if (!IsClientInitialized || Owned == null) return false;
            ActionServerRpc(++actionSequence, Owned.Life, action); return true;
        }
        [ServerRpc(RequireOwnership = false)]
        void InputServerRpc(NetworkInput value, NetworkConnection sender = null)
        {
            if (sender == null || !participants.TryGetValue(sender.ClientId, out var p) || p.Actor == null ||
                !p.Gate.Input(value, Time.unscaledTimeAsDouble)) return;
            p.Actor.Submit(value, Time.unscaledTimeAsDouble);
        }
        [ServerRpc(RequireOwnership = false)]
        void ActionServerRpc(uint sequence, int life, NetworkAction action, NetworkConnection sender = null)
        {
            if (sender == null || !participants.TryGetValue(sender.ClientId, out var p) || p.Actor == null ||
                (action.Item != null && action.Item.Length > 128) || (action.Payload != null && action.Payload.Length > 4096) || !p.Gate.Action(sequence, life, Time.unscaledTimeAsDouble))
            { RejectedActions++; return; }
            if (action.Kind == NetworkActionKind.Respawn)
            {
                if (p.Actor.Alive || (p.Actor.Input && !p.Actor.Input.TrainingCommandsAllowed)) { RejectedActions++; return; }
                int old = p.Actor.Id; ForgetOwned(old); Scene.Remove(old); RemoveObserversRpc(old); p.Generation++;
                p.Actor = Scene.SpawnPlayer(sender.ClientId, p.Generation);
                p.Life = p.Actor.Life; p.Gate.BeginLife(p.Life); Subscribe(p.Actor); JoinedTargetRpc(sender, p.Actor.Id); AcceptedActions++; return;
            }
            if (p.Actor.Input && (!p.Actor.Input.GroundCommandsAllowed ||
                (!p.Actor.Input.TrainingCommandsAllowed && (action.Kind == NetworkActionKind.MapLab ||
                action.Kind == NetworkActionKind.Projectile || (action.Kind == NetworkActionKind.Throw && action.Code != 0)))))
            { RejectedActions++; return; }
            bool accepted = action.Kind == NetworkActionKind.MapLab ? Scene.RequestMapLab(p.Actor, action) :
                action.Kind == NetworkActionKind.Projectile ? Scene.RequestProjectile(p.Actor, action) :
                action.Kind == NetworkActionKind.Throw && action.Code != 0 ? Scene.RequestThrowLab(p.Actor, action) : p.Actor.Request(action);
            if (accepted) AcceptedActions++; else RejectedActions++;
        }
        void Update()
        {
            double now = Time.unscaledTimeAsDouble;
            if (IsServerInitialized) Scene?.RefreshOpponentTargets();
            if (IsClientInitialized && Owned != null && now >= nextInput)
            {
                nextInput = now + 1.0 / 30;
                InputServerRpc(new NetworkInput { Sequence = ++inputSequence, Life = Owned.Life,
                    Command = localInput.Consume(now, .25), SkillAim = Owned.Skill ? Owned.Skill.AimPoint : default,
                    ConsumableAim = Owned.Consumables ? Owned.Consumables.AimPoint : default });
            }
            if (IsServerInitialized) foreach (var p in participants.Values)
            {
                if (p.Actor != null && p.Life != p.Actor.Life) { p.Life = p.Actor.Life; p.Gate.BeginLife(p.Life); }
                p.Actor?.Drive(now);
            }
            else if (Scene != null) foreach (var actor in Scene.Actors.Values) actor.Present(Time.deltaTime);
        }
        void LateUpdate()
        {
            if (!IsServerInitialized || Time.unscaledTimeAsDouble < nextSnapshot) return;
            nextSnapshot = Time.unscaledTimeAsDouble + .1;
            foreach (var p in participants.Values) SendState(p);
        }
        void SendState(Participant p)
        {
            if (!p.Connection.IsActive) return;
            foreach (var actor in Scene.Actors.Values)
                if (actor.Root)
                {
                    var state = actor.Capture(actor.Owner == p.Connection.ClientId); state.Projectile = Scene.ProjectileSelection(actor);
                    StateTargetRpc(p.Connection, NetworkWire.Encode(state));
                }
            EffectsTargetRpc(p.Connection, NetworkWire.Encode(effects.Capture()));
        }
        [TargetRpc] void StateTargetRpc(NetworkConnection target, byte[] data)
        {
            if (IsServerInitialized) { TryBindOwner(); return; }
            var state = NetworkWire.Decode<NetworkActorState>(data);
            if (removed.Contains(state.Id)) return;
            var actor = Scene.Apply(state);
            if (actor != null && !string.IsNullOrEmpty(state.Projectile)) actor.Root.GetComponent<Kocp.Projectiles.Samples.ProjectileRangeSelector>()?.PresentSelection(state.Projectile);
            TryBindOwner();
        }
        [TargetRpc] void EffectsTargetRpc(NetworkConnection target, byte[] data)
        { if (!IsServerInitialized) effects.Apply(NetworkWire.Decode<NetworkEffectsState>(data)); }
        void Subscribe(NetworkActor actor)
        {
            if (actor.Health) actor.Health.Damaged += hit => {
                if (IsServerInitialized && !hit.Periodic)
                    HitObserversRpc(actor.Id, actor.Life, actor.Health.ZoneCenter((int)hit.Zone), hit.Direction, hit.HealthDamage, hit.ArmorDamage);
            };
            if (actor.Weapons) actor.Weapons.GunplayResolved += shot => {
                if (IsServerInitialized) ShotObserversRpc(actor.Id, actor.Life, ++eventSequence, actor.Weapons.CurrentIndex, shot.Origin, shot.Pellets.Select(p => p.End).ToArray(), shot.Seed);
            };
        }
        [ObserversRpc] void HitObserversRpc(int actorId, int life, Vector3 point, Vector3 direction, float health, float armor)
        {
            if (IsServerInitialized || !Scene.Actors.TryGetValue(actorId, out var actor) || actor.Life != life || !actor.Root) return;
            if (Owned != null && Owned.Entity && Owned.Entity.World) point = Owned.Entity.World.Nearest(Owned.Root.transform.position, point);
            if (!replicaDamage) replicaDamage = gameObject.AddComponent<DamageFeedbackWorld>();
            var hit = new TargetHit(HitZone.UpperChest, health, armor, false, false, direction);
            replicaDamage.PlayImpact(hit, point);
            actor.Root.GetComponent<Kocp.WorldMap.Samples.MapDemoTarget>()?.PresentReplicaHit(hit);
        }
        [ObserversRpc] void ShotObserversRpc(int actor, int life, uint sequence, int weapon, Vector3 origin, Vector3[] ends, uint seed)
        {
            if (IsServerInitialized || !Scene.Actors.TryGetValue(actor, out var value) || value.Life != life ||
                (eventRevisions.TryGetValue(actor, out var previous) && sequence <= previous)) return;
            eventRevisions[actor] = sequence; if (value.Weapons) value.Weapons.PresentReplicaShot(weapon, origin, ends, seed);
        }
        void ProjectileResolved(ProjectileInstance p, ProjectileResolution result) =>
            ProjectileObserversRpc(p.Id, Array.IndexOf(Content.Projectiles, p.Profile), p.Position, result == ProjectileResolution.Detonate);
        [ObserversRpc] void ProjectileObserversRpc(int id, int profile, Vector3 position, bool explode)
        { if (!IsServerInitialized) effects.Resolve(id, profile, position, explode); }
        void SoundAccepted(SoundRequest request)
        {
            int cue = Array.IndexOf(Content.Sounds, request.Cue);
            if (cue >= 0) SoundObserversRpc(cue, request.Position, request.GainDb, request.Emitter);
        }
        [ObserversRpc] void SoundObserversRpc(int cue, Vector3 position, float gain, int emitter)
        {
            if (IsServerInitialized || cue < 0 || cue >= Content.Sounds.Length) return;
            if (!replicaSounds)
            {
                replicaSounds = gameObject.AddComponent<SoundPlaybackSystem>();
                replicaSounds.PositionResolver = p => Owned != null && Owned.Entity && Owned.Entity.World ? Owned.Entity.World.Nearest(Owned.Root.transform.position, p) : p;
            }
            replicaSounds.TryPlay(new SoundRequest(Content.Sounds[cue], position, emitter, gain));
        }
        [ObserversRpc] void RemoveObserversRpc(int id)
        {
            removed.Add(id);
            ForgetOwned(id);
            if (!IsServerInitialized) Scene.Remove(id);
        }
        void ForgetOwned(int id)
        { if (Owned != null && Owned.Id == id) { Owned = null; ownId = -1; localInput.Clear(); } }
        void ConnectionChanged(NetworkConnection connection, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState != RemoteConnectionState.Stopped || !participants.TryGetValue(connection.ClientId, out var p)) return;
            if (p.Actor != null) { ForgetOwned(p.Actor.Id); Scene.Remove(p.Actor.Id); RemoveObserversRpc(p.Actor.Id); }
            participants.Remove(connection.ClientId);
        }
        public override void OnStopNetwork()
        {
            ServerManager.OnRemoteConnectionState -= ConnectionChanged; ProjectileInstance.Resolved -= ProjectileResolved;
            SoundPlaybackSystem.Accepted -= SoundAccepted;
            localInput.Clear(); if (Current == this) Current = null;
            effects?.Dispose();
            if (Scene != null) foreach (var actor in Scene.Actors.Values) if (actor.Input) actor.Input.SetControlsEnabled(false);
        }
    }
}
