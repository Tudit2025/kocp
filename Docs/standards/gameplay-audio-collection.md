# Gameplay audio collection and maintenance

`Assets/Audio/Gameplay` contains prepared music, ambience and effect assets. `Tools/GameplayAudio/Sources` contains archived originals, publisher snapshots and licenses. Retain both, plus AudioCatalog, Sources, CREDITS, EventMap and preparation recipes. A publisher snapshot is provenance, not a disposable generated review page.

## Scope and event mapping

The collection supplies menu/roaming/KOTH music, a wind/bird ambience layer, helicopter passage, UI, interaction, pickups, navigation, objective transitions, revival, results, world actions and impact variants. The maintained event map defines IDs and files. Footsteps now use the separate [runtime footstep library](../guides/footstep-audio-system.md); damage feedback also consumes the impact collection. Asset availability does not imply that every menu/objective event or music state machine is connected.

Music source selection is preserved in the manifests: Forest Ambience for menu, Exploration Theme for roaming, Infiltration for KOTH, Pressure as an alternative, and Birds and Wind for ambience. Preserve the original material so processing can be revised. Long music with a processed crossfade seam still needs musical loop listening; waveform continuity alone does not establish phrasing continuity.

## Preparation and mixing contract

Long audio is 48 kHz OGG Vorbis: music/ambience stereo, helicopter mono, Streaming/background loading, no preload/Normalize. Short effects are 48 kHz mono PCM16 WAV with preload and Decompress On Load. UI active RMS targets -32 dBFS and other short effects -27 dBFS, subject to peak limits. True-peak limits are -20 dBTP for UI, -16 for ordinary interactions/long audio and -14 for footsteps/impacts; encoded verification allows 0.3 dB tolerance.

Prepared gain is already in the file. Start integration at source volume one and additional gain zero, then tune buses. Keep Music/Ambience independently adjustable, use 2D for UI/critical notifications and 3D for world events. Prefer one music and one ambience layer. Planned music transitions use about 3 s crossfade after 2 s stable state; planned combat ducking is -6 dB with 80 ms attack/1.2 s recovery, and objective cues -3 dB for about 0.6 s. These are integration targets, not claims of an implemented music director.

Trigger on actual state changes/contact frames, not every update. Coalesce pickups, limit UI repetition, emit low-health cues only on threshold crossing and rearm after recovery. Countdowns use the final three seconds. Per-actor footsteps must never share a global cooldown. Coordinate voice budgets through the existing audio playback system; do not create a second allocator.

## Workflow and verification

```powershell
python Tools/GameplayAudio/download_sources.py
python Tools/GameplayAudio/prepare_audio.py
python Tools/GameplayAudio/verify_audio.py
```

Preparation requires Python, NumPy and FFmpeg/FFprobe and overwrites prepared batch outputs, not archived originals. Change the recipe before regenerating intentionally tuned files. The downloader verifies hashes before reuse. Verify complete decoding, rate/channels, silence/clipping, encoded peaks, hashes, loop boundaries and Unity importer settings; then listen in a real scene and on target devices.

Generated audition audio, waveform/review pages and previous verification summaries are disposable. `review.template.html` is a reusable production template and remains. Do not delete licenses, source.json files, publisher snapshots or original archives with those outputs.
