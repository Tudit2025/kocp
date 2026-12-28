# Footstep audio

ParkPrototype03 and CharacterDemo use animation-driven walking/running footsteps. Runtime assets are in `Assets/Audio/Footsteps`: Concrete, Grass and Wood each have five walk and five run variants, 30 clips total. Archived Kenney sources, attribution and hashes remain with the source/asset manifests.

## Production

Use 48 kHz mono PCM16 WAV, Decompress On Load, preload and no importer Normalize. Walk/run versions are different processing of the same source group, not separately recorded gait performances. Running targets 4 dB higher active RMS and a longer audible range. Keep original recordings and license text unchanged.

## Event and playback ownership

ProceduralAnimator emits FootPlanted once after a swing-to-contact transition and pose write. ProceduralFootstepAdapter forwards FootstepContact to FootstepEmitter; an IFootstepSurfaceResolver selects the cue. ISoundPlayer/SoundPlaybackSystem handles variants/cooldowns and delegates voices to SoundVoicePool. Do not create a second footstep clock or looping walking track.

Only grounded contacts with actual horizontal movement and a valid support query play. Pushing a wall, stationary aim rotation, airborne poses, zero time and ragdoll do not create movement footsteps. Sprint intent plus actual speed selects running; crouched walking applies another -8 dB. Random selection avoids immediate repetition and uses an audio-only random stream.

History/cooldown is per emitter and cue, not global. ReleaseEmitter clears ownership on disable/destruction. The general cue group uses 32 voices, replacing older/lower-priority sounds; gunshots keep a separate 24-voice group using the same pool implementation. Cue gain defaults to -2 dB, player volume 85%, linear walk/run distances 2–15/2–22 m, Doppler zero. Tune assets rather than duplicate attenuation in processing and playback.

## Surface and listener integration

Tag a ground collider or ancestor with FootstepSurface; untagged ground defaults to Concrete. Ignore triggers and the actor, selecting the nearest valid support. ParkSurfaceMap maps visible paving over the ground collider using a baked 0.2 m grid; rebuild it after changing park paving geometry.

`CharacterFootstepSetup.Attach(actor, player, soundSet)` composes an existing actor. Other animation systems can submit FootstepContact directly. CharacterAudioListener follows Target.position plus a default 1.4 m world offset with fixed orientation, independently of camera orbit/aim. It restores the explicitly replaced camera listener on disable and does not seize unrelated listeners. WeaponAudioFocus is a thin compatibility adapter in the character integration layer.

## Build and verification

```powershell
python Tools/Footsteps/prepare_audio.py
python Tools/Architecture/verify_boundaries.py
powershell -ExecutionPolicy Bypass -File Tools/Footsteps/build-and-test.ps1 -CopyBack
```

Preparation reads the archived source package. The isolated build refreshes audio assets and the surface map while preserving tuned cues/mappings; only its declared audio directory is copied back. Tests cover gait selection, cadence, silence cases, surface queries, repetition, per-emitter limits, voice budget and listener lifecycle. Fresh Unity audio captures validate audible output; old mixes and result XML are disposable.

`FootstepSurfaceMap.Periodic` optionally repeats baked cells on both axes. RandomLoopMap
enables it because staggered terrain can extend beyond the canonical 800 m coordinate
range; replica hits are converted to source coordinates before sampling. Existing
nonperiodic maps continue to reject out-of-range samples.
