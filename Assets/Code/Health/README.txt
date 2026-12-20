Health integration contract
===========================

Kocp.Health is engine-free C# (noEngineReferences=true). HealthState is the
single mutable state per life; HealthMath alone distributes health/armor
damage. HealthSettings is validated and deeply copied at creation/reset.
HealthSnapshot and StatusSnapshot are read-only values.

DamageableTarget adapts hit zones/impulses/lifecycle to one HealthState. All
four zones share base and temporary armor; apply zone damage multipliers once
before health resolution. Configuration setters affect the next reset, not
the current life's maxima. Disable/enable pauses advancement without healing.
Reset begins a new life and clears statuses, immunity, temporary armor,
restoration, deferred damage and cooldowns. Healing never revives a dead life.

Default tuning
--------------
100 health. Light/medium/heavy armor use 50/90/130 durability and protection
2/3/4. HealthSettings.ForArmor creates these presets. These values do not
guarantee a weapon's time-to-kill: accuracy, range, fire rate, reloads, cover,
suppression and healing belong to their own systems. Do not add a second
weapon damage table or hidden compensation multiplier in Health.

Commands and restoration
------------------------
ApplyDamage accepts resolved damage; bypassArmor requests pure health damage.
Heal/RepairArmor return actual restoration, without spending caller resources.
Temporary armor caps at 30 and decays linearly over six seconds from its
applied amount; it absorbs before base armor using the same protection grade.

SetRestoration(sourceId, healthRate, armorRate, duration) owns one lease per
stable source. Replacing a source updates its lease; distinct sources choose
the strongest effect per channel, with lower source ID breaking ties.
RemoveRestoration ends the lease. Within three seconds of damage or while
damage remains deferred, actual combined continuous restoration is capped at
12/s and distributed by unmet need. Full channels consume no budget. Restored
reports actual amounts, source and Instant/Effect/Passive kind so callers can
charge resources for real effect rather than requested rates.

Actual health/armor damage and deferred settlement reset the passive-healing
wait; after three seconds, health restores at 15/s. Base armor has no passive
repair. Suppression, exposure/concussion alone, firing and device damage do
not reset that wait.

Statuses and deferral
---------------------
Burning/bleeding/poison/concussion/exposure each accumulate to 100 and decay
independently. Burning peaks at 12 damage/s, decays 25/50 per second while
still/moving and uses ceil(intensity/20) penetration. Bleeding peaks at 6
health/s and decays 25/15; poison peaks at 3 health/s and decays 20.
Concussion decays 25 and at full strength multiplies speed by .6 and accuracy
by .65. Poison's full accuracy multiplier is .85. Exposure decays 25 and
exposes a 1.25 target multiplier; current gunplay does not multiply that value
into its distance/range hit probability. Adapters apply supported effects
without editing shared weapon/movement configuration. EMP belongs to devices.

Cleanse removes bleeding/poison and gives three seconds of matching immunity;
repeated cleansing refreshes the period. TryActivateDeferral provides a
three-second acceptance window with a shared ten-second cooldown. Armor is
spent immediately; each accepted health-damage amount settles over its own
five-second interval. Queues overlap without resetting old clocks. Settlement
cannot re-enter armor or deferral; expiration does not cancel existing debt.
Healing restores actual health and cleansing does not erase debt. An item may
call Heal(10) after successful activation; rejected activation must not spend
the item or grant that heal.

HealthDamageAmount includes allocated, deferred and overkill damage;
HealthLost is actual immediate loss; DeferredDamage is newly queued debt.
Periodic settlement is not another weapon hit. UI shows actual health and
pending debt separately and does not declare death before actual health is
exhausted.

Lifecycle and validation
------------------------
Advance(deltaTime, moving) is the sole clock. Do not call it manually while
the Unity adapter's automatic update is enabled. Damage resolves before
restoration; a dead life cannot be healed later in the same step. If an
observer resets during death notification, remaining old-life time does not
damage the new life. Periodic death carries explicit zero impulse instead
of replaying an old shot impact. Notifications do not own score, loot or UI.
HealthMovementAdapter uses the generic movement modifier interface.

HealthStateTests cover conservation, time steps, statuses and restoration;
HealthIntegrationTests cover single ownership and lifecycle; HealthAssetTests
check saved defaults/adapters; HealthTtkTests use specific actual-shot trials,
not a universal combat guarantee. Run Tools/Architecture/test.ps1 in isolation
and the static boundary verifier. Keep fresh results only for active review.
