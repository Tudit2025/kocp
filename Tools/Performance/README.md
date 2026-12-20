# Playable park performance evaluation

`park-gameplay.ps1` builds and runs a Windows development Player from an isolated copy of
the current project. No scene, quality setting, source script or material is copied back.
The probe and scoped CPU markers exist only under `Temp/ParkGameplayPerformance`.

```powershell
powershell -ExecutionPolicy Bypass -File Tools/Performance/park-gameplay.ps1
# Reuse the same executable for a repeat or selected cases:
powershell -ExecutionPolicy Bypass -File Tools/Performance/park-gameplay.ps1 -SkipBuild -Cases spawn_1080_full,spawn_1080_no_grass -Run repeat
# Separate release executable, without development tracing or custom CPU scopes:
powershell -ExecutionPolicy Bypass -File Tools/Performance/park-gameplay.ps1 -Release -Cases spawn_1080_full,spawn_720_low -Run release
```

The Player is launched with Windows hidden startup and explicitly renders the complete camera
once per frame into a fixed-size D3D11 target after gameplay LateUpdate. This is required
because hidden-window automatic rendering can be suspended. Overlay canvases use the same
camera; automatic camera rendering is disabled after the explicit submission to avoid a
duplicate view. Display presentation is excluded, so this is an offscreen workload measurement,
not a directly observed monitor frame rate. The native window stays at 1920 x 1080; only the
camera target changes to 1280 x 720. Resizing a hidden native window can wake additional
backbuffer/IMGUI work and invalidate a resolution comparison. IMGUI/display presentation
are not part of the captured image. It uses no VSync or frame cap and muted audio. Each case loads a
fresh park scene and retains the authored PC render pipeline, player, three AI, animation,
vision, map replicas, shadows, grass and gameplay presentation unless that case explicitly
disables one feature. Commands use the existing character motor and weapon controller;
native mouse/keyboard capture is disabled for unattended runs, while scripted animation and
the crosshair remain active. Character health is temporarily raised to 100,000 so death
cannot lower the workload. AI perception/attacks and hit feedback still run; this does not
measure a large population of dead ragdolls. Successful runs must render grass and retain
the player alive for at least 99% of sampled frames. Recorder buffers wrap every frame.

Cases cover the spawn, grass area, 10 m close camera, 15 m normal maximum camera, boundary
crossing and shooting. The 45 m panorama is an additional stress view outside the normal
10–15 m camera range. Feature ablations disable grass, debris, replicas, vision or AI, or
replace layered ground with the original shared ground materials. The experimental 720p
low preset retains one in three grass placements and disables light shadows. It is a
diagnostic configuration, not a published graphics option or an emulated low-end GPU.

Each sample includes at least three seconds/180 warmup frames and ten seconds/600 measured
frames. Reports contain frame-time mean/median/P95/P99/maximum, slow-frame fractions, unique
FrameTiming CPU/GPU timings, render submissions, grass image submissions, replica counts,
managed allocation, memory, collections and custom CPU scopes. CSV series and captures
support inspection. GPU samples are deduplicated by `frameStartTimestamp`; missing counters
remain empty rather than being interpreted as zero cost. API durations are milliseconds;
ProfilerRecorder timer values are converted from nanoseconds.
Collection-count deltas must not be read as the number of full stop-the-world GC pauses;
incremental collection accounting can advance across many frames. Scoped CPU markers are
read only in the development build. Unsupported release counters remain empty.
Replica CPU recording covers both presentation refresh and contact refresh, so splitting
their update phases does not hide fixed-step work. New captures also record contact-demanding
entities and distinguish presentation replicas from collider-only proxies.

Logs go to `Logs/Performance`, disposable results to `output/Performance/<run>`. Confirm
actual resolution, rendered images, alive/shot/wrap counts and available counters before
using any result. Compare repeated cases and inspect outliers. Development instrumentation,
background activity and the laptop's power/thermal state can affect measurements. These
runs do not replace a release build on the minimum supported hardware or long-session
combat/asset-streaming tests. Scoped timings can be nested and must not be added together.

Generate the interactive report and Markdown table with:

```powershell
python Tools/Performance/report.py output/Performance/release
```

Use `--exclude case1,case2` and `--note "reason"` to disclose invalid samples while preserving
the raw capture. The first `main` capture predates fixed-window rendering: its 720p cases,
subsequent panorama and final repeat are excluded because native-window resizing added
unrelated drawing work. Use the fixed-window release run for resolution comparisons.

Unity references: [FrameTiming](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/frametiming),
[ProfilerRecorder](https://docs.unity.com/en-us/engine/6000.0/script-reference/unity/profiling/profilerrecorder).
