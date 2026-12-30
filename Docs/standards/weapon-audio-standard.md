# Gunshot audio production and integration

Gunshot audio is triggered by accepted shots, once per shot even for shotguns. Reload, casing, footstep and hit sounds are separate events. Current files and profiles include the original firearm batch and supplemental sidearm/heavy groups.

## Provenance

Keep `Tools/WeaponAudio/Sources`, its original WAVs, manifests, author index and licenses. The original library is The Free Firearm Sound Library, archived at commit `beb2f4041f3d6740fa0aeaf0e71159bd65a78c1b`; asset-side Sources/SourceManifest and CC0 files retain provenance. Category mappings are approximations, not claims of exact-model recordings.

Original groups: Carbine300 (Savage .300), Rifle556 (AR-15), Rifle762 (AK-47), SMG9 (M45), PDW (PPSh), ShotgunSemi (Nova), ShotgunPump (Model 12), HeavyRifle (Tikka .30-06). Supplemental Pistol9/Revolver357 use PPQ/642 sources; launcher, grenade launcher and crossbow groups are reproducible synthesis. Keep mappings and source hashes with the recipes.

## Processing contract

| Property | Standard |
| --- | --- |
| Engine file | 48 kHz, mono, PCM16 WAV |
| Original | Preserve original recording and sample format |
| Stereo downmix | 0.5 left + 0.5 right |
| Filters | 70 Hz high-pass, 14 kHz low-pass for original gunshot preparation |
| Edit | About 2 ms preroll, 0.5 ms fade-in, 100 ms tail fade |
| Original shot duration | 0.65–1.10 s by group |
| Match | First 120 ms RMS target -24 dBFS, subject to peak headroom |
| True peak | Four-times oversampled check, no higher than -6 dBTP; production target -6.2 dBTP |
| Variants | At least two independently selected source shots per recorded group |

Do not use a whole automatic-fire recording as one shot or force whole-clip LUFS normalization to flatten transients. Unity uses PCM, Decompress On Load, preload and no Normalize. Inspect preparation metrics and listen on the target system; a signal check is not a final mix approval.

## Playback

WeaponDefinition references shared WeaponAudioProfile plus model pitch/gain. WeaponEffects responds only to accepted ShotFired. Rejected shots remain silent. Sample selection avoids immediate repeats and applies only small pitch variation, independently of gameplay randomness.

WeaponAudioWorld adapts to SoundVoicePool with 24 voices, replacing the sound nearest its end when full. Tails stay at their shot origin. Defaults are fully 3D, Doppler zero, near/far 2/70 m and a custom rolloff to silence. Gunshots.mixer is independent of general cue volume. Existing group/bus gains and compressor settings are tuning data; the compressor is not a guaranteed true-peak limiter.

CharacterAudioListener follows the observed actor with fixed world orientation; WeaponAudioFocus provides the character integration wrapper. Keep one effective local listener. Slow motion changes shot scheduling, not an automatic 0.35x audio pitch.

## Workflow

Run `Tools/WeaponAudio/download_sources.py` only to restore/verify inputs, then `prepare_audio.py` or `prepare_slot23.py` for the intended batch. Run the appropriate weapon integration build and `verify_audio.py`. Original and supplemental source manifests remain tracked. Audition mixes, HTML reviews and captured RuntimeMix files are generated evidence and may be deleted after inspection.

Verify format, hashes, peaks, profile references, one sound per accepted shot, refused-fire silence, no immediate repeats, bounded voices, mute/volume behavior and listener switching. Rebuilds preserve tuned profile gain/distance/pitch. See [weapon tools](../../Tools/Weapons/README.md).
