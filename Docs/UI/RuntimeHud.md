# Unified combat HUD runtime

The approved `Tools/UIConcept` design now renders in both ParkVisualReview and CharacterDemo (GunplayDemoOverlay).

- Bottom center: a 120-degree compass cap, neutral gray at 30% opacity with a short edge fade. Camera yaw drives the scale. The whole skill/weapon row is centered and keeps the concept's half-size proportions.
- Active weapon occupies the left weapon column; the other two silhouettes stack at the right. Only the active weapon displays rounds / capacity and reserve, with a dark text shadow. Empty magazines turn red. Slots continue to use the real weapon controller and its authorization checks.
- Throwable and medical icons/counts come from inventory. Prepared items receive a short underline. The backpack remains available on B; its interaction UI is separate from the combat HUD.
- Skill uses a white lightning bolt and the actual J binding. The current skill model uses battery, not discrete charges: the number is floor(battery / primary action cost). There is no level-calibration model yet; `PlayerCombatHud.SkillCalibration` is a separate 0..1 input and remains empty until supplied. A scene without a skill owner displays a dash rather than fabricated charges.
- The top ruler displays a 25-minute training-session countdown based on Unity game time. It stops at zero and does not end a match or change gameplay. `ParkCombatHud.HudSessionDuration` configures this display clock; a future match owner can supply `RemainingSeconds` directly.
- Player feet: depth-tested world-space health/shield/plating rings. Damage opens a clockwise gap from the camera-facing edge. Rings are independent; full is closed and zero is hidden. Plating uses the combat configuration's temporary-armor limit.
- Observed living actors: 20x8 downward health triangles, red for enemies and green for allies. Shield is one outer transparent-backed perimeter, horizontally filled; existing plating changes that shield perimeter to yellow without encoding plating amount. Visibility, world-space boundaries and camera clipping still apply.

Old location/health/weapon panels, skill debug box, consumable footer and static park tactical markers are no longer drawn. CharacterDemo camera presets use Alt+digits; 1/2/3 select weapon slots. Optional hit-zone diagnostics use F8 and opponent-fire diagnostics F9.

Runtime sources: `Assets/Code/PlayerVisualHints/Runtime/PlayerCombatHud.cs`, `PlayerVitalsRingHint.cs`, `HudDrawing.cs`; combat marker adapter: `Assets/Code/PlayerVisualHints/Combat/EnemyMarkerHint.cs`.

Validation: `Tools/UIConcept/validate-runtime.ps1` runs the relevant Unity tests in an isolated system-temp project (the workspace drive may lack room for a fresh Library). Pass `-Capture` to also capture the real Park game view at 1440x810 and 1024x576 under `output/ui-runtime`.

## Validation record — 2026-12-17

- Unity 6000.3.29f1: runtime compiled successfully.
- Full focused suite: 141 / 142 passed. The one remaining failure exposed an omitted Park countdown assignment; the assignment and heading binding were fixed, and the complete ParkCombatHud integration test then passed on rerun.
- Reports: `Logs/Architecture/HudRuntimeResults-Full.xml` and `HudRuntimeResults.xml`.
- Real game-view captures: `output/ui-runtime/combat-hud-1440.png` and `combat-hud-1024.png`.
- The Park scene's saved Prototype03 outfit was incompatible with its current body catalog. Startup now uses the catalog's existing checked migration API; no scene or outfit assets were overwritten.
