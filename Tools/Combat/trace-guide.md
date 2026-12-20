# Combat trace workflow

Editor Play and Development Builds create one JSONL recording per session. Release builds do not record by default. Editor files are in `Logs/CombatTrace`; development-player files are in persistentDataPath/CombatTrace. The Combat Trace menu opens/stops/starts recording. Filenames use UTC, data flushes each second and a 256 MiB limit stops a file explicitly.

Record one weapon against a known target while testing aimed taps, sustained fire, movement and cover. Keep the complete active recording until diagnosis is finished. Completed diagnostic logs are disposable and should not be treated as permanent project fixtures.

```powershell
python Tools/Combat/analyze_trace.py
python Tools/Combat/analyze_trace.py Logs/CombatTrace/combat-example.jsonl
python Tools/Combat/analyze_trace.py --role all
python Tools/Combat/analyze_trace.py --shooter Player --json
```

The default reads the latest recording and selects actual player-input shooters; all includes AI. Session/shot correlates a shot; pellet is zero-based; sequence is monotonic. Time is game time, realtime is elapsed real time and frame is the frame number. Target instance/life separates respawned lives. Use hasTarget and beforeAvailable/afterAvailable rather than interpreting serialized zero placeholders as real objects.

| Event | Meaning |
| --- | --- |
| shot_begin | Weapon/shooter, ammunition, seed, aim/muzzle, cone half-angle and configuration |
| muzzle_check / visibility | Fire-path and eligibility filters |
| candidate / hit_roll | Four zone weights/probabilities and random values actually consumed |
| pellet | Nominal/actual directions, angular offsets, diagnostic sample and contact/result |
| damage / damage_ignored | Settled damage, armor, actual/deferred health loss or rejection |
| health_tick / restoration | Periodic settlement and actual recovery, without inventing shot attribution |
| suppression | Candidate suppression before/after |
| shot_end | Final ammunition and immediate shot totals |
| fire_gate | Rate-limited refusal diagnostics, not a count of all rejected requests |
| projectile_spawn / projectile_resolved | Instance life linked to its original shot |

`healthDamage` includes allocated/deferred/overkill amounts; `healthLost` is actual health loss. Physical surface contact is not identical to an AA probability hit. A negative ray distance marks an invalid/behind-ray zone.

Current `hitProbabilityModel=distance_range_v1` uses clamp01(max(0,(r1-d)/(r1-r0))*rangeFactor). Accuracy/shooter conditions affect dispersion; rangeFactor is the only probability multiplier. Smoke/eligibility filters remain separate. Actual-ray cover reports beyond_surface; near-wall blockage reports muzzle_blocked. The visible flag describes eligibility, not proof that the actual pellet clears cover.

For `spreadModel=angular_ray_v1`, `spreadHalfAngleDegrees` records the actual pre-shot half-angle. Current definitions use 0.88° for settled aim, 3.52° for unaimed fire and a 6.16° cap. The trace records stance, turn and bloom in degrees. The length of the local right/up vector `spreadAnglesDegrees` gives the sampled angular deviation for one pellet. The diagnostic `sample` lies on the actual ray at the original aim distance. `cameraAimProjection` describes base aiming only. The analyzer reports `meanSpreadHalfAngleDegrees` for angular shots and retains `meanAccuracy` for legacy records containing a score.

no_candidate cannot identify the player's intended target. probability_miss means positive-probability candidates failed their actual rolls. surface_no_candidate may combine dispersion and obstruction. Target hurt-shot counts omit unassignable misses; first-damage-to-death time excludes earlier aiming/misses. Pending projectiles are not immediate bullet misses. Analysis reports observations and never automatically changes health or weapon balance.
