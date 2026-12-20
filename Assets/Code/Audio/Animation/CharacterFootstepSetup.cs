using Kocp.Audio.Footsteps;
using Kocp.ProceduralAnimation;
using UnityEngine;

namespace Kocp.Audio.Animation
{
    // Composition helper only. Playback and emission still accept explicit interfaces in other projects.
    public static class CharacterFootstepSetup
    {
        public const string DefaultSetPath = "Audio/Footsteps/DefaultFootsteps";
        public static FootstepEmitter Attach(GameObject actor, ISoundPlayer player, FootstepSoundSet sounds = null)
        {
            if (!actor || !actor.GetComponent<ProceduralAnimator>()) throw new System.ArgumentException("A procedural character is required.");
            if (!sounds) sounds = Resources.Load<FootstepSoundSet>(DefaultSetPath);
            if (!sounds) throw new System.InvalidOperationException("Footstep assets are missing. Run FootstepAudioBuilder.Build.");
            var probe = actor.GetComponent<PhysicsFootstepSurfaceResolver>();
            if (!probe) probe = actor.AddComponent<PhysicsFootstepSurfaceResolver>();
            probe.IgnoreRoot = actor.transform;
            var emitter = actor.GetComponent<FootstepEmitter>(); if (!emitter) emitter = actor.AddComponent<FootstepEmitter>();
            emitter.Sounds = sounds; emitter.Bind(player, probe);
            var adapter = actor.GetComponent<ProceduralFootstepAdapter>(); if (!adapter) adapter = actor.AddComponent<ProceduralFootstepAdapter>();
            adapter.Animation = actor.GetComponent<ProceduralAnimator>(); adapter.Emitter = emitter; adapter.Bind();
            return emitter;
        }
    }
}
