using UnityEngine;

namespace Kocp.WorldMap.Tests
{
    [ExecuteAlways]
    public sealed class MapTestProbe : MonoBehaviour, IMapEffectReceiver, IMapReplicaPresentation
    {
        public static int Awakes, Enables;
        public int Hits;
        public int PresentationUpdates;
        public MapEffect Last;
        void Awake() { Awakes++; }
        void OnEnable() { Enables++; }
        public void ReceiveMapEffect(MapEffect effect) { Hits++; Last = effect; }
        public void SynchronizeReplica(MapReplica replica) { PresentationUpdates++; }
    }
}
