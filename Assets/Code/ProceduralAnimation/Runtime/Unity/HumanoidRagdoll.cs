using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    /// <summary>Owns physics handoff only. Health, death rules and game buses call Activate/ResetToAnimation.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(-1000)]
    public sealed class HumanoidRagdoll : MonoBehaviour
    {
        public ProceduralAnimator Animation;
        [Min(1)] public float TotalMass = 72;
        [Min(0)] public float MaximumImpulse = 120, MaximumInheritedSpeed = 10;
        [Range(0,31)] public int PhysicsLayer;
        [Tooltip("Additional movement/AI drivers to pause. Animation state source and weapon pose modifier are included automatically.")]
        public Behaviour[] SuspendBehaviours = Array.Empty<Behaviour>();
        public bool IsRagdoll { get; private set; }
        public event Action<bool> StateChanged;
        public IReadOnlyList<Rigidbody> Bodies => physics?.Bodies ?? Array.Empty<Rigidbody>();
        public IReadOnlyList<CharacterJoint> Joints => physics?.Joints ?? Array.Empty<CharacterJoint>();
        RagdollPhysicsRig physics;
        // Unity clones components but not the managed rig wrapper. Retain explicit ownership
        // so an initialized scene actor can be cloned without creating a second physics rig.
        [SerializeField, HideInInspector] Rigidbody[] ownedBodies;
        [SerializeField, HideInInspector] Collider[] ownedColliders;
        [SerializeField, HideInInspector] CharacterJoint[] ownedJoints;
        readonly Dictionary<Behaviour,bool> behaviours = new Dictionary<Behaviour,bool>();
        readonly Dictionary<Collider,bool> rootColliders = new Dictionary<Collider,bool>();
        readonly Dictionary<SkinnedMeshRenderer,bool> renderers = new Dictionary<SkinnedMeshRenderer,bool>();
        Transform weapon, weaponHand;
        Vector3 weaponLocalPosition, gripOffset; Quaternion weaponLocalRotation, gripRotation;
        bool weaponActive;

        void Awake() { Initialize(); }
        public void Initialize()
        {
            if (physics != null) return;
            if (!Animation) Animation = GetComponent<ProceduralAnimator>();
            if (!Animation || !Animation.Rig) throw new InvalidOperationException("Assign the procedural animator and semantic rig before initializing ragdoll.");
            if (!float.IsFinite(TotalMass) || TotalMass < 1 || !float.IsFinite(MaximumImpulse) || MaximumImpulse < 0 ||
                !float.IsFinite(MaximumInheritedSpeed) || MaximumInheritedSpeed < 0 || PhysicsLayer < 0 || PhysicsLayer > 31)
                throw new InvalidOperationException("Invalid ragdoll settings.");
            physics = ownedBodies != null && ownedBodies.Length > 0
                ? new RagdollPhysicsRig(Animation.Rig, ownedBodies, ownedColliders, ownedJoints)
                : new RagdollPhysicsRig(Animation.Rig, TotalMass, PhysicsLayer);
            ownedBodies = physics.Bodies; ownedColliders = physics.Colliders; ownedJoints = physics.Joints;
        }
        // World-space velocity (m/s), impulse (N*s) and point. Returns false for repeated notifications.
        public bool Activate(Vector3 inheritedVelocity = default, Vector3 impulse = default, Vector3? point = null)
        {
            if (IsRagdoll || !isActiveAndEnabled) return false;
            if (!Finite(inheritedVelocity) || !Finite(impulse) || (point.HasValue && !Finite(point.Value))) throw new ArgumentException("Ragdoll input must be finite.");
            Initialize();
            Animation.SetPhysicsOwnership(true);
            IsRagdoll = true;
            var rig = Animation.Rig;
            if (Animation.Weapon)
            {
                weapon = Animation.Weapon.transform;
                weaponLocalPosition = weapon.localPosition; weaponLocalRotation = weapon.localRotation; weaponActive = weapon.gameObject.activeSelf;
                var hand = rig[WeaponHandRoles.PrimaryFor(rig.CreateMetrics()) == HandSide.Left ? BoneId.LeftHand : BoneId.RightHand].Transform;
                weaponHand = hand;
                gripOffset = hand.InverseTransformPoint(weapon.position); gripRotation = Quaternion.Inverse(hand.rotation) * weapon.rotation;
            }
            behaviours.Clear(); rootColliders.Clear(); renderers.Clear();
            Remember(Animation.StateSource); Remember(Animation.PoseModifier);
            foreach (var behaviour in SuspendBehaviours) Remember(behaviour);
            foreach (var collider in rig.GetComponents<Collider>()) { rootColliders[collider] = collider.enabled; collider.enabled = false; }
            foreach (var renderer in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            { renderers[renderer] = renderer.updateWhenOffscreen; renderer.updateWhenOffscreen = true; }
            foreach (var entry in behaviours) if (entry.Key) entry.Key.enabled = false;
            // Keep the visible weapon on its primary hand; the weapon controller no longer writes its pose.
            if (weapon) weapon.gameObject.SetActive(weaponActive);
            Physics.SyncTransforms(); physics.SetDynamic(true);
            Vector3 velocity = Vector3.ClampMagnitude(inheritedVelocity, MaximumInheritedSpeed);
            foreach (var body in physics.Bodies) { body.linearVelocity = velocity; body.angularVelocity = Vector3.zero; body.WakeUp(); }
            Vector3 at = point ?? rig[BoneId.Chest].Transform.position;
            physics.ApplyImpulse(Vector3.ClampMagnitude(impulse, MaximumImpulse), at);
            StateChanged?.Invoke(true); return true;
        }
        void Remember(Behaviour behaviour)
        {
            if (behaviour && behaviour != this && behaviour != Animation && !behaviours.ContainsKey(behaviour)) behaviours.Add(behaviour, behaviour.enabled);
        }
        // Explicit respawn/pool reset, not an automatic get-up animation. The actor root remains the spawn origin.
        public void ResetToAnimation()
        {
            if (!IsRagdoll) return;
            physics.SetDynamic(false);
            if (weapon) { weapon.SetLocalPositionAndRotation(weaponLocalPosition, weaponLocalRotation); weapon.gameObject.SetActive(weaponActive); }
            weapon = weaponHand = null;
            IsRagdoll = false;
            Animation.SetPhysicsOwnership(false);
            foreach (var entry in rootColliders) if (entry.Key) entry.Key.enabled = entry.Value;
            foreach (var entry in renderers) if (entry.Key) entry.Key.updateWhenOffscreen = entry.Value;
            foreach (var entry in behaviours) if (entry.Key) entry.Key.enabled = entry.Value;
            behaviours.Clear(); rootColliders.Clear(); renderers.Clear();
            Physics.SyncTransforms(); StateChanged?.Invoke(false);
        }
        void OnDisable() { ResetToAnimation(); }
        void OnDestroy() { physics?.Dispose(); }
        void LateUpdate() { SyncAttachments(); }
        // Keep hierarchy stable for weapon ownership and for SetActive(false) pool callbacks.
        // Only the non-physical weapon visual is written here; skeleton transforms belong exclusively to PhysX.
        public void SyncAttachments()
        {
            if (!IsRagdoll || !weapon) return;
            var hand = weaponHand;
            weapon.SetPositionAndRotation(hand.TransformPoint(gripOffset), hand.rotation * gripRotation);
        }
        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }
}
