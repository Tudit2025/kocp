using System;
using Kocp.CharacterMotion;
using Kocp.Combat;
using Kocp.Consumables.Characters;
using Kocp.PlayerControl;
using Kocp.Skills.Characters;
using Kocp.WeaponGameplay;
using UnityEngine;

namespace Kocp.Networking
{
    public enum NetworkActionKind { Weapon, Skill, Consumable, Throw, Respawn, MapLab, Projectile, Appearance, Backpack }
    [Serializable]
    public struct NetworkAction
    {
        public NetworkActionKind Kind;
        public int Code, Argument;
        public string Item;
        public Vector3 Point;
        public string Payload;
    }
    [Serializable]
    public struct NetworkInput
    {
        public uint Sequence;
        public int Life;
        public PlayerCommand Command;
        public Vector3 SkillAim, ConsumableAim;
        public bool IsValid => Sequence != 0 && Life > 0 && Command.IsValid &&
            CharacterMotionState.Finite(SkillAim) && CharacterMotionState.Finite(ConsumableAim) &&
            float.IsFinite(SkillAim.sqrMagnitude) && float.IsFinite(ConsumableAim.sqrMagnitude);
    }
    [Serializable]
    public struct NetworkPose
    {
        public string Path;
        public Vector3 Position, Scale;
        public Quaternion Rotation;
        public bool Active;
        public bool EquippedMagazine;
    }
    [Serializable]
    public struct NetworkColliderState
    {
        public string Path;
        public bool[] Enabled;
    }
    [Serializable]
    public sealed class NetworkActorState
    {
        public int Id, Owner, Generation, Discontinuity;
        public string Source;
        public uint Revision;
        public bool Player, Active, HasMotor;
        public Vector3 Position;
        public Quaternion Rotation;
        public CharacterMotionState Motor;
        public CombatReplicaState Health;
        public WeaponReplicaState Weapon;
        public WeaponReplicaState[] Ammunition;
        public int[] WeaponSlots;
        public SkillReplicaState Skill;
        public ConsumableReplicaState Consumable;
        public Kocp.Inventory.BackpackSnapshot Backpack;
        public bool HasBackpack;
        public NetworkPose[] Pose;
        public NetworkColliderState[] Colliders;
        public string Projectile;
        public string Appearance;
        public int ThrowStock;
        public float ThrowCooldown;
    }
    // A connection owns the gate, not a client-supplied actor id. Resets require a new life.
    public sealed class NetworkCommandGate
    {
        uint inputSequence, actionSequence;
        int life;
        double actionWindow, inputWindow;
        int actions, inputs;
        public void BeginLife(int value) { life = value; inputSequence = actionSequence = 0; actions = inputs = 0; actionWindow = inputWindow = 0; }
        public bool Input(NetworkInput value, double now)
        {
            if (!value.IsValid || value.Life != life || value.Sequence <= inputSequence) return false;
            if (now - inputWindow >= 1) { inputWindow = now; inputs = 0; }
            if (++inputs > 90) return false;
            inputSequence = value.Sequence; return true;
        }
        public bool Action(uint sequence, int actorLife, double now)
        {
            if (sequence == 0 || actorLife != life || sequence <= actionSequence) return false;
            if (now - actionWindow >= 1) { actionWindow = now; actions = 0; }
            if (++actions > 20) return false;
            actionSequence = sequence; return true;
        }
    }
}
