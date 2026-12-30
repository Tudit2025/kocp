# Project organization and asset maintenance standard

This is the canonical project organization standard for code, scenes, tools, assets and documentation. [System boundaries](system-boundaries.md) defines module ownership; module production guides define their asset contracts. Link to these documents instead of creating another cleanup standard.

## Architecture acceptance criteria

- Each mutable gameplay state and lifecycle has one owner. Input, AI, UI and scene components submit commands or consume results through that owner; they must not maintain parallel health, ammunition, cooldown, movement or pose implementations.
- Core assemblies cannot depend on scene composition, samples, editor code or tests. Adapters translate concrete contracts rather than duplicate domain rules. A wrapper must have an actual integration responsibility and consumer.
- Fix defects at the authoritative implementation and migrate all callers. Do not retain an old path plus a corrective pass. Keep serialized compatibility only while existing assets require it: stable GUIDs, `MovedFrom` and rig-slot mappings protect identity rather than create another gameplay implementation.
- Read current-life values from the state owner. Authoring settings that take effect on reset are not live UI state. Action blocking uses `WeaponGameInput.SetActionBlock(owner, active)`; each consumer releases its own block on disable/cancellation. Do not add another global action-block boolean.
- Similar code is a review candidate, not automatic proof of duplication. Distinct collision filters, independent audio budgets and different authored body catalogs can have valid contracts. Establish their responsibilities before merging or deleting them.

## Maintained scenes

`ProjectSettings/KocpSceneInventory.json` owns the scene inventory, purpose and default-build role. Its build entries are ordered. Static architecture checks and Unity tests consume the same file; `EditorBuildSettings.asset` must match its build subset exactly. Separately built training scenes and reusable authoring galleries can remain outside that subset.

When adding or retiring a scene, update the inventory and build settings together, inspect builders and dynamic-load consumers, and run architecture checks. Delete a scene only after establishing its replacement or lack of maintained use. Names containing `Demo`, `Prototype`, `Preview` or version numbers are not deletion evidence.

## What belongs in the project

Keep runtime and editor assets, source art and audio, original design references, licenses, attribution, source manifests, reproducible generators, configuration catalogs and tests. A generated mesh or texture is still a production asset when a scene, prefab, material, Resources load or editor workflow uses it.

Preserve Unity `.meta` files with their assets. Existing GUIDs and mesh subasset file IDs are stable interfaces. Update assets in place; do not delete and recreate them to refresh content. Preserve local edits and uncommitted work outside the explicit change scope.

`Preview` is a naming convention, not a deletion rule. Park character meshes ending in `_Preview.asset` provide the saved editor appearance. Preview materials and meshes can support reusable editor tools. Runtime HUD icons are production textures. Check references and consumers before deleting any of them.

## Disposable output

Screenshots, contact sheets, rendered frames, GIF/MP4 demonstrations, audition mixes, generated HTML reviews, one-run validation summaries, NUnit XML, logs, browser profiles, Python bytecode and isolated build copies are temporary evidence. Prefer `output/<task>`, `Temp/<task>` and `Logs/<task>` for new outputs. Existing generators may still write review media into module `Preview` directories; those files are ignored and may be removed after review.

Do not keep before/after images or obsolete success reports merely as project history. Git retains tracked history. Never remove source recordings, reference inputs, licenses, catalogs or required machine-readable build manifests under a blanket output rule.

Some files called reports are maintained inputs: map builders merge `BuildReport.json`, validators read current geometry/material reports, and audio import reads `AudioCatalog.json`. Keep these contracts until their consumers are migrated. `detail-baseline-v1.json` is a live quality regression baseline, not an obsolete test result. Prototype02 `mesh.json` remains a rig compatibility and comparison input to Prototype03 tooling.

The PixelMaterials build report owns the canonical base-palette IDs, and `Tools/PixelMaterials/.cache` contains source textures consumed by surface builders. Neither is disposable merely because it is called a report or cache. Derived character surface materials are valid production assets, but must not be counted as additional base-palette entries by map generators.

## Safe production workflow

Ignored paths are not automatically disposable. Preserve designer-edited `WeaponParameters/*.xlsx`, source inputs, standalone deliverables and unique unpublished changes even when located under `output` or staging folders. Inspect backups before discarding them in a dirty working tree.

Remove one-time migrations when current assets satisfy the new contract, maintained builders generate it directly, and no tool or document invokes them. Keep repeatable capture, verification and generation tools even after deleting their latest output.

1. Inspect the working tree and capture hashes for the production assets that must remain unchanged.
2. Identify the authoritative recipe and the narrowest generator. Use `Tools/Unity/StageProject.ps1` for supported isolated Unity builds; staging destinations must remain inside the workspace's `Temp` directory. Follow any tool-specific validated location, such as the hit-zone tool's Library staging directory.
3. Build and run the relevant checks in the isolated copy. Review shape, materials and behavior with fresh output when the change affects them.
4. Before copying back, compare source hashes again to detect concurrent edits. Copy only the declared outputs and preserve identities and tuned configuration according to the generator's contract.
5. Check serialized GUIDs, dynamic path/Resources loads, builder inputs, test fixtures and documentation links. Remove asset metadata together with removed assets. Delete an empty directory's `.meta` only when the directory is actually removed.
6. Remove disposable evidence after review. Do not clean a directory or log that a running Unity/build/browser process is using. Do not stop unrelated work to clean its cache.

Before deletion, record exact candidates and why each group has no maintained use. Check serialized references, Resources/Addressables and string paths, editor menu/batch entries, generator imports, tests and documentation; a failed text search alone does not establish that an asset is unused. Resolve recursive deletion targets inside the intended workspace and reject junctions/symlinks. Never implement cleanup using `git clean`, `reset --hard` or filename-only bulk deletion. Keep current validation evidence until review and purge superseded evidence later.

## Validation modes

Map, material and weapon asset validators check production data by default. Their `--with-previews` option additionally requires freshly rendered review images. Generate the review set before using that option; absent historical captures do not invalidate production assets.

Run `python Tools/Architecture/verify_boundaries.py` and relevant module checks after structural changes. A cleanup limited to documents and unreferenced review files can be verified by hashes and reference checks without rebuilding every asset. Report any checks not run or failures honestly.

Minimum structural validation includes `verify_boundaries.py`, `test_boundaries.py` and affected Unity tests through `Tools/Architecture/test.ps1`. Scene inventory or shared runtime changes require the full `Kocp.` suite. Use `test-staging.ps1` when changing staging and `verify-builds.ps1` when changing generators. Static policies and exact-file duplicate searches are guardrails, not proof against arbitrary semantic duplication. Review ownership, lifecycle, units and data contracts as well. Record unresolved findings without describing an incomplete check as a pass.

## Documentation rules

Keep document roles separate under `Docs/`: `standards/` owns maintained maintenance and production requirements; `guides/` describes current implementations and workflows; `reports/` holds scoped research, audits and dated validation evidence; `design/` holds proposals and intended behavior. Use `Docs/README.md` as the entry point and maintain each category index. Put historical validation sections in reports and link them from the relevant guide. A report does not establish a new maintenance requirement or certify a later revision.

When moving documentation, update relative links, repository-root path references and generated documentation links in tools. Preserve original planning documents, workbooks and art/reference inputs in their existing source directories. Do not duplicate a moved document at its old path.

Write maintained instructions in English. Organize each guide by purpose, authoritative inputs, contracts, workflow, verification and limitations. Link to the canonical standard instead of copying it into multiple READMEs. Keep stable IDs and actual paths verbatim; do not translate identifiers or third-party license text. Remove retired paths, dated delivery narratives and claims tied to deleted screenshots. Separate future requirements from implemented capabilities.
