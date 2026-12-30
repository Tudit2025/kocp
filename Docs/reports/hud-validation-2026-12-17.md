# HUD validation record — 2026-12-17

- Unity 6000.3.29f1: runtime compiled successfully.
- Full focused suite: 141 / 142 passed. The one remaining failure exposed an omitted Park countdown assignment; the assignment and heading binding were fixed, and the complete ParkCombatHud integration test then passed on rerun.
- Reports: `Logs/Architecture/HudRuntimeResults-Full.xml` and `HudRuntimeResults.xml`.
- Real game-view captures: `output/ui-runtime/combat-hud-1440.png` and `combat-hud-1024.png`.
- The Park scene's saved Prototype03 outfit was incompatible with its current body catalog. Startup now uses the catalog's existing checked migration API; no scene or outfit assets were overwritten.

This is historical evidence, not current validation. See the [runtime HUD guide](../guides/RuntimeHud.md) for maintained behavior and verification commands.
