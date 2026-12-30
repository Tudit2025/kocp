using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using Kocp.Inventory;
using Kocp.Operations;
using Kocp.Consumables;
using Kocp.Consumables.Characters;
using Kocp.Projectiles;
using Kocp.Spatial;
using UnityEngine;

namespace Kocp.Networking.Scenes
{
    [Serializable] public struct NetworkFlight
    { public int Id, Profile, Owner; public Vector3 Position, Velocity; public float Remaining, Radius; }
    [Serializable] public struct NetworkPickup
    { public int Id, Count; public string Item; public Vector3 Position; }
    [Serializable] public sealed class NetworkEffectsState
    { public uint Revision; public NetworkFlight[] Flights, Areas; public NetworkPickup[] Pickups; public NetworkResource[] Resources; }
    [Serializable] public struct NetworkResource
    { public int Id,Item; public string Table,Amount; public Vector3 Position; }
    public sealed class NetworkWorldEffects
    {
        readonly NetworkContent content;
        readonly Dictionary<int, ProjectileVisualWorld.FlightVisual> flights = new Dictionary<int, ProjectileVisualWorld.FlightVisual>();
        readonly Dictionary<int, ConsumablePickup> pickups = new Dictionary<int, ConsumablePickup>();
        readonly Dictionary<int, ResourcePickup> resources = new Dictionary<int, ResourcePickup>();
        readonly HashSet<int> resolved = new HashSet<int>();
        readonly Dictionary<int, SightVolumes.Volume> smoke = new Dictionary<int, SightVolumes.Volume>();
        readonly HashSet<int> areaSeen = new HashSet<int>();
        uint revision;
        public NetworkSceneBridge Scene;
        public NetworkWorldEffects(NetworkContent content) { this.content = content; }
        public NetworkEffectsState Capture() => new NetworkEffectsState { Revision = ++revision,
            Flights = ProjectileInstance.Active.Select(p => new NetworkFlight { Id = p.Id,
                Profile = Array.IndexOf(content.Projectiles, p.Profile), Owner = OwnerId(p.Owner), Position = p.Position, Velocity = p.Velocity,
                Remaining = p.Remaining, Radius = p.Payload.Radius }).ToArray(),
            Areas = ProjectileArea.Active.Where(a => a.Source != null).Select(a => new NetworkFlight { Id = a.Source.Id,
                Profile = Array.IndexOf(content.Projectiles, a.Source.Profile), Owner = OwnerId(a.Source.Owner), Position = a.Source.Position,
                Remaining = a.Remaining, Radius = a.Source.Payload.Radius }).ToArray(),
            Pickups = ConsumablePickup.Active.Where(p => p && p.Item && p.Count > 0).Select(p => new NetworkPickup {
                Id = p.GetInstanceID(), Item = p.Item.Id, Count = p.Count, Position = p.transform.position }).ToArray(),
            Resources = ResourcePickup.Active.Where(p => p && p.Authority && p.Amount > 0).Select(p => new NetworkResource {
                Id=p.GetInstanceID(),Item=p.Item.Id,Table=p.Item.Table,Amount=p.Amount.ToString(CultureInfo.InvariantCulture),Position=p.transform.position }).ToArray() };
        int OwnerId(Transform source)
        {
            if (source && Scene != null) foreach (var a in Scene.Actors.Values)
                if (a.Root && (source == a.Root.transform || source.IsChildOf(a.Root.transform))) return a.Id;
            return -1;
        }
        Transform Owner(int id) => Scene != null && Scene.Actors.TryGetValue(id, out var actor) && actor.Root ? actor.Root.transform :
            Scene?.Actors.Values.FirstOrDefault(a => a.Entity && a.Root)?.Root.transform;
        public void Apply(NetworkEffectsState state)
        {
            if (state.Revision <= revision) return; revision = state.Revision;
            var world = ProjectileVisualWorld.Ensure(); var live = new HashSet<int>();
            foreach (var p in state.Flights)
            {
                if (resolved.Contains(p.Id) || p.Profile < 0 || p.Profile >= content.Projectiles.Length) continue;
                live.Add(p.Id);
                if (!flights.TryGetValue(p.Id, out var visual))
                { visual = world.Begin(content.Projectiles[p.Profile], Owner(p.Owner), p.Position, p.Velocity, p.Radius); flights.Add(p.Id, visual); }
                world.Move(visual, p.Position, p.Velocity, p.Remaining);
            }
            foreach (var id in flights.Keys.ToArray()) if (!live.Contains(id)) { world.End(flights[id], false, Vector3.up); flights.Remove(id); }
            live.Clear(); var catalog = ConsumableCatalog.Load();
            foreach (var p in state.Pickups)
            {
                if (!catalog) continue; var item = catalog.Find(p.Item); if (!item) continue;
                live.Add(p.Id);
                if (!pickups.TryGetValue(p.Id, out var pickup) || !pickup)
                { pickup = ConsumablePickup.Create(item, p.Count, p.Position, Scene?.Actors.Values.FirstOrDefault(a => a.Entity && a.Root)?.Root.transform); pickups[p.Id] = pickup; }
                pickup.Count = p.Count; pickup.transform.position = p.Position;
            }
            foreach (var id in pickups.Keys.ToArray()) if (!live.Contains(id)) { if (pickups[id]) UnityEngine.Object.Destroy(pickups[id].gameObject); pickups.Remove(id); }
            live.Clear();
            foreach(var p in state.Resources ?? Array.Empty<NetworkResource>())
            {
                live.Add(p.Id);decimal amount=decimal.Parse(p.Amount,CultureInfo.InvariantCulture);
                if(!resources.TryGetValue(p.Id,out var pickup)||!pickup)
                {pickup=ResourcePickup.Create(new ItemKey(p.Table,p.Item),amount,p.Position,Owner(-1),catalog,false);resources[p.Id]=pickup;}
                pickup.ApplyAmount(amount);pickup.transform.position=p.Position;
                pickup.GetComponent<Kocp.WorldMap.MapEntity>()?.NotifyPositionChanged();
            }
            foreach(var id in resources.Keys.ToArray())if(!live.Contains(id))
            {if(resources[id]){resources[id].gameObject.SetActive(false);UnityEngine.Object.Destroy(resources[id].gameObject);}resources.Remove(id);}
            live.Clear(); var areas = new List<ProjectileVisualWorld.AreaVisual>();
            foreach (var a in state.Areas ?? Array.Empty<NetworkFlight>())
            {
                if (a.Profile < 0 || a.Profile >= content.Projectiles.Length) continue;
                var profile = content.Projectiles[a.Profile]; var owner = Owner(a.Owner); live.Add(a.Id);
                areas.Add(new ProjectileVisualWorld.AreaVisual { Profile = profile, Owner = owner, Position = a.Position, Remaining = a.Remaining });
                // Late join reconstructs the ongoing visual, not the original damage/child-projectile transaction.
                if (areaSeen.Add(a.Id) && !resolved.Contains(a.Id)) world.PlayBurst(profile, a.Position, Vector3.up, WorldSpace.Space(owner));
                if (profile.Payload && profile.Payload.Kind == ProjectileEffectKind.Smoke && !smoke.ContainsKey(a.Id))
                { var volume = new SightVolumes.Volume { Center = a.Position + Vector3.up, Radius = a.Radius, Space = WorldSpace.Space(owner) }; smoke.Add(a.Id, volume); SightVolumes.Add(volume); }
            }
            world.PresentRemoteAreas(areas.ToArray());
            foreach (var id in smoke.Keys.ToArray()) if (!live.Contains(id)) { SightVolumes.Remove(smoke[id]); smoke.Remove(id); }
        }
        public void Dispose()
        {
            foreach (var volume in smoke.Values) SightVolumes.Remove(volume); smoke.Clear();
            if (ProjectileVisualWorld.Current)
            {
                foreach (var flight in flights.Values) ProjectileVisualWorld.Current.End(flight, false, Vector3.up);
                ProjectileVisualWorld.Current.PresentRemoteAreas(null);
            }
            foreach (var pickup in pickups.Values) if (pickup) UnityEngine.Object.Destroy(pickup.gameObject);
            foreach (var pickup in resources.Values) if (pickup) UnityEngine.Object.Destroy(pickup.gameObject);
            resources.Clear();
            flights.Clear(); pickups.Clear(); resolved.Clear(); areaSeen.Clear();
        }
        public void Resolve(int id, int profile, Vector3 position, bool explode)
        {
            if (!resolved.Add(id)) return;
            var world = ProjectileVisualWorld.Ensure();
            if (flights.TryGetValue(id, out var flight))
            { world.Move(flight, position, Vector3.zero, 0); world.End(flight, explode, Vector3.up); flights.Remove(id); }
            else if (explode && profile >= 0 && profile < content.Projectiles.Length) world.PlayBurst(content.Projectiles[profile], position, Vector3.up, WorldSpace.Space(Owner(-1)));
        }
    }
}
