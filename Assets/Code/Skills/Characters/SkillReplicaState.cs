using System;
using Kocp.Combat;
using UnityEngine;

namespace Kocp.Skills.Characters
{
    public enum SkillCommand { Select, Prepare, Cancel, Use, Command, Recall }
    [Serializable]
    public sealed class SkillReplicaState
    {
        public int Index;
        public SkillDelivery Mode;
        public SkillPhase Phase;
        public float Battery, Deposit, Cooldown;
        public bool HasDevice, HasPreview, Beam;
        public Vector3 Position, BeamStart, BeamEnd;
        public Quaternion Rotation;
        public Quaternion[] RotorRotations;
        public CombatReplicaState Health;
    }
    
}
