# Skill base prototypes

For the playable version, open `Assets/Game/Skills/SkillTraining.unity` and see
`Docs/guides/skill-system.md`. Run `build-runtime.ps1 -CopyBack` to build its definitions,
scene and focused tests; this does not regenerate the art described below.

Six original tactical device studies: shield generator, powered breaching hammer,
supply station, folding turret, guarded quadrotor and six-cell microdrone hive.
The silhouette references are portable tactical equipment and industrial powered
tools. No third-party game assets are included.

## Authoritative input and output

`Assets/Editor/Skills/SkillPrototypeBuilder.cs` owns the procedural recipes.
Generated meshes, prefabs and a measured catalog live in `Assets/Art/Skills`.
Meshes use metres, +Y up and +Z forward. Dimensions are baked into meshes;
prefab transforms have unit scale. Chamfered surfaces have flat normals,
tangents and metric UVs. Regeneration updates existing meshes and prefabs in
place to preserve GUIDs. Preserve recipe part order/names to retain mesh IDs.

All materials reference the existing shared Props and VisualThemes libraries.
Fractured glass and mirror use the existing world-space shard field without
changing shared tuning. The shader requires URP opaque/depth textures and an
environment reflection source; the gallery supplies these explicitly. Smaller
devices intentionally sample a subset of the shared .65 metre shard pattern.
See `Assets/Art/VisualThemes/README.txt` for the material's rendering limits.

## Integration contract

These are art prototypes, not playable skills. No colliders, input, battery,
damage, AI or module logic is attached. Runtime adapters own those behaviours.
Every prefab exposes `Sockets/Mount`, `GripRight`, `GripLeft`, `EffectOrigin`,
`Aim`, `GroundContact` and `HitCenter`. Grip locations are initial art anchors,
not calibrated character IK. `Aim` and effect sockets face local +Z.
Turret has yaw/pitch pivots and a moving muzzle; drone has four rotor pivots,
a sensor pivot and muzzle; hive has six launch sockets. Device-specific muzzle
and launch sockets override the generic effect origin where appropriate.
The shield is shown expanded; mechanical folding and handheld/deployed pose
variants remain future animation work. There are no module-specific variants.

## Build and review

```powershell
powershell -ExecutionPolicy Bypass -File Tools/Skills/build.ps1 -CopyBack
```

Uses the supported isolated `Temp/SkillPrototypeBuild` project, validates six
prefabs, material/shader bindings, shard-volume availability and art-only
components, and renders each device at three-quarter and 65-degree top-down
views. Checks source hashes before copying only skill outputs back. Existing
shared materials and scenes are never copied back. Evidence is temporary under
`output/Skills`; logs are under `Logs/Skills`.
With `-CopyBack`, `review.py` also validates the copied catalog and writes
`output/Skills/index.html`, a local review page with all twelve individual views.

In Unity use `Tools > KOCP > Skills > Open Base Prototype Gallery` for an unsaved
inspection scene. This menu regenerates the art first; the batch workflow is
preferred for production changes. The catalog records bounds, triangle counts,
renderer counts and fractured surface counts. Individual parts are intentionally
editable; renderer counts still require runtime optimization before mass use.
