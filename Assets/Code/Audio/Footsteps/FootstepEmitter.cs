using UnityEngine;

namespace Kocp.Audio.Footsteps
{
    [DisallowMultipleComponent]
    public sealed class FootstepEmitter : MonoBehaviour
    {
        public FootstepSoundSet Sounds;
        public int Played { get; private set; }
        public bool LastWasRun { get; private set; }
        public FootstepSurfaceKind LastSurface { get; private set; }
        ISoundPlayer player;
        IFootstepSurfaceResolver surfaces;
        public void Bind(ISoundPlayer output, IFootstepSurfaceResolver resolver)
        { Release(); player = output; surfaces = resolver; }
        public bool Emit(in FootstepContact contact)
        {
            if (!isActiveAndEnabled || !Sounds || !contact.Grounded || player == null || surfaces == null ||
                (player is Object owner && !owner) || (surfaces is Object probe && !probe) ||
                !float.IsFinite(contact.Velocity.sqrMagnitude) || !float.IsFinite(contact.Position.sqrMagnitude) ||
                !float.IsFinite(contact.Sprint) || !float.IsFinite(contact.Crouch)) return false;
            float speed = Vector3.ProjectOnPlane(contact.Velocity, Vector3.up).magnitude;
            if (speed < Sounds.MinimumSpeed || !surfaces.TryResolve(contact.Position, out var surface)) return false;
            bool run = contact.Sprint > .5f && contact.Crouch < .2f && speed >= Sounds.RunningSpeed;
            var cue = Sounds.Select(surface, run); if (!cue) return false;
            if (!player.TryPlay(new SoundRequest(cue, contact.Position, GetInstanceID(), Sounds.CrouchGainDb * Mathf.Clamp01(contact.Crouch)))) return false;
            Played++; LastWasRun = run; LastSurface = surface; return true;
        }
        public void Release() { if (player != null && !(player is Object owner && !owner)) player.ReleaseEmitter(GetInstanceID()); }
        void OnDisable() { Release(); }
    }
}
