using Kocp.Audio.Footsteps;
using Kocp.ProceduralAnimation;
using UnityEngine;

namespace Kocp.Audio.Animation
{
    [DisallowMultipleComponent]
    public sealed class ProceduralFootstepAdapter : MonoBehaviour
    {
        public ProceduralAnimator Animation;
        public FootstepEmitter Emitter;
        ProceduralAnimator observed;
        void OnEnable() { Bind(); }
        public void Bind()
        {
            if (!Animation) Animation = GetComponent<ProceduralAnimator>();
            if (!Emitter) Emitter = GetComponent<FootstepEmitter>();
            if (observed == Animation) return;
            Unbind(); observed = Animation;
            if (observed) observed.FootPlanted += OnPlant;
        }
        void OnPlant(FootPlant plant)
        {
            if (!isActiveAndEnabled || !Emitter || !observed || !observed.isActiveAndEnabled || observed.PhysicsOwnsPose || Time.timeScale <= 0) return;
            var input = plant.Input;
            Emitter.Emit(new FootstepContact(plant.Position, input.Velocity, input.Grounded, input.Sprint, input.Crouch));
        }
        void Unbind() { if (observed) observed.FootPlanted -= OnPlant; observed = null; }
        void OnDisable() { Unbind(); if (Emitter) Emitter.Release(); }
    }
}
