# Network validation record

Date: 2026-12-28. Unity 6000.3.29f1, pinned FishNet 4.7.5, Windows loopback.

## Automated evidence

- Static architecture: 84 assemblies covered; dependency, ownership, cycle and GUID checks passed. All 18 boundary-policy tests passed.
- Network policy: dependency direction, RPC sender handling, state ownership and decompression-budget checks passed.
- Network regression: 28 tests passed (`Logs/Architecture/Results-20261228-010941.xml`). Includes read-only snapshots, private ammunition, all six skill definitions, atomic inventory restoration, old-life/rate validation, periodic/explicit teleport behavior, local session entry, cloned tuning-range execution and 1 ms server movement steps.
- Shared-runtime regression checkpoint: 985 tests, 973 passed, 12 failed (`Logs/Architecture/Results-20261228-004654.xml`). The initialized-actor back-carry cloning regression was fixed; the remaining failures match the earlier baseline.

The production player is built in `Temp/FishNetValidation/output/Networking/Production/Complete/Kocp.exe`. Generated networking resources are copied back only after matching source code and preserving their GUIDs. The player includes all ten maintained scenes. Runtime logs are disposable under `Logs/Networking`; rerun the commands in [networking-runtime.md](../guides/networking-runtime.md) to produce fresh evidence.

The Complete player passed all six gameplay compositions in both topologies (30 successful process reports, no logged exceptions). The log names include the following run stamps:

| Scene | Server + two clients | Host + client |
| --- | --- | --- |
| CharacterDemo | PASS, 20261228-011208 | PASS, 20261228-011310 |
| SkillTraining | PASS, 20261228-011225 | PASS, 20261228-011327 |
| ParkPrototype03 | PASS, 20261228-011411 | PASS, 20261228-011513 |
| WeaponTuningRange | PASS, 20261228-011429 | PASS, 20261228-011531 |
| RandomLoopMap | PASS, 20261228-011615 | PASS, 20261228-011716 |
| WorldMapDemo | PASS, 20261228-011633 | PASS, 20261228-011734 |

AppearanceWardrobe, HolographicComparison, MapPathWalls and MapPathWallCatalog passed spectator readiness in both topologies on the earlier production build, before the final gameplay movement/clone fixes. Their authoring operations remain local.

## Existing regression failures

Five weapon tests remain failing: shoulder/stock alignment across stances, two reload-side cases, one rifle running-arm case, and relative-pointer capture/fire behavior. Seven map tests remain failing: the shared gameplay seam, dense seam traversal, navigation/composition, shield traversal, seeded rebuilding, saved terrain edges and staggered surface sampling.

The random-loop-map source includes incomplete `WideWalkSide` imports and stale or missing terrain/navigation references. Networking does not repair these authored assets or add missing skill composition. A successful connection/movement smoke test must not be reported as full map-content acceptance.

## Limits of the evidence

The executable harness exercises Server plus two clients with delayed join, and Host plus client. Its assertions cover movement, shooting where armed, inventory availability where present, an active skill where configured, death/respawn where health exists, and the WorldMapDemo seam. Four gallery scenes use spectator readiness checks. Requesting reload or a consumable throw alone does not assert every transaction and rendered effect.

Disconnect/reconnect, detailed consumable drop/pickup presentation, graphical review, latency/loss behavior and population/bandwidth limits still require the behavioral matrix in [network-code-standard.md](../standards/network-code-standard.md). This record does not certify those checks. Production uses server-current shooting and interpolated movement; the separate locomotion prediction sample is not the production combat path.
