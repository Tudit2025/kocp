using System;
using UnityEngine;

namespace Kocp.Consumables.Characters
{
    public enum ConsumableCommand { Prepare, Confirm, Cancel, Pickup, Drop }
    [Serializable]
    public sealed class ConsumableReplicaState
    {
        public string Prepared;
        public bool Medical, Busy;
        public float Progress;
        public ConsumableStackReplica[] Inventory;
    }
    
}
