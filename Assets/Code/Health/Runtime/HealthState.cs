using System;

namespace Kocp.Health
{
    /// <summary>
    /// Sole owner of a life. No engine clock, scene objects, inventory, input, team or presentation dependencies.
    /// Commands take effect immediately; only Advance moves time. Reset starts an entirely new life.
    /// </summary>
    public sealed class HealthState
    {
        HealthSettings settings;
        StatusState statuses;
        readonly DeferredDamageQueue debt = new DeferredDamageQueue();
        readonly RestorationEffects restoration = new RestorationEffects();
        double time, lastDamage = double.NegativeInfinity, deferralEnd, deferralAvailable, temporaryDecay;
        double health, armor, temporaryArmor;
        int generation;
        bool advancing;
        public float Health => (float)health;
        public float Armor => (float)armor;
        public float TemporaryArmor => (float)temporaryArmor;
        public float MaximumHealth => settings.MaximumHealth;
        public float MaximumArmor => settings.MaximumArmor;
        public float TemporaryArmorLimit => settings.TemporaryArmorLimit;
        public int ArmorGrade => settings.ArmorGrade;
        public float PendingDamage => debt.Pending;
        public bool Alive => health > 0;
        public StatusSnapshot Statuses => statuses.Snapshot;
        public double Time => time;
        public event Action<HealthDamage> Damaged;
        public event Action<RestorationResult> Restored;
        public event Action<HealthSnapshot> Changed;
        public HealthSnapshot Snapshot => new HealthSnapshot(Health, MaximumHealth, Armor, MaximumArmor, TemporaryArmor,
            ArmorGrade, PendingDamage, (float)Math.Max(0, lastDamage + settings.RegenerationDelay - time),
            (float)Math.Max(0, deferralEnd - time), (float)Math.Max(0, deferralAvailable - time), Statuses);

        public HealthState(HealthSettings settings) { Reset(settings); }

        public void Reset(HealthSettings configuration)
        {
            if (configuration == null) throw new ArgumentNullException(nameof(configuration));
            var copy = configuration.Copy(); // Validate before mutating the existing life.
            settings = copy; statuses = new StatusState(copy.Statuses);
            health = copy.MaximumHealth; armor = copy.MaximumArmor; temporaryArmor = temporaryDecay = 0;
            time = deferralEnd = deferralAvailable = 0; lastDamage = double.NegativeInfinity;
            debt.Clear(); restoration.Clear(); generation++;
            Changed?.Invoke(Snapshot);
        }

        public HealthDamage ApplyDamage(float amount, int penetration = 0, bool bypassArmor = false, int sourceId = 0)
        {
            HealthMath.NonNegative(amount, nameof(amount)); HealthMath.Grade(penetration, nameof(penetration));
            return Damage(amount, penetration, bypassArmor, HealthDamageKind.Direct, sourceId, time < deferralEnd - 1e-9);
        }

        HealthDamage Damage(float amount, int penetration, bool bypassArmor, HealthDamageKind kind, int source, bool defer)
        {
            if (!Alive || amount <= 0) return default;
            double previousArmor = armor + temporaryArmor;
            var split = bypassArmor ? new ArmorDamage(amount, 0) : HealthMath.SplitDamage(amount, penetration, settings.ArmorGrade, (float)previousArmor);
            double temporaryLoss = Math.Min(temporaryArmor, split.Armor);
            temporaryArmor = Math.Max(0, temporaryArmor - temporaryLoss);
            armor = Math.Max(0, armor - (split.Armor - temporaryLoss));
            if (armor < 1e-7) armor = 0;
            if (temporaryArmor < 1e-7) temporaryArmor = 0;
            float deferred = defer ? split.Health : 0;
            if (deferred > 0) debt.Add(deferred, time, settings.DeferralWindow, source);
            double lost = Math.Min(health, split.Health - deferred);
            health = Math.Max(0, health - lost);
            if (health < 1e-7) health = 0;
            lastDamage = time;
            bool killed = !Alive;
            bool broken = previousArmor > 0 && armor + temporaryArmor == 0;
            if (killed) EndLifeEffects();
            var result = new HealthDamage(split.Health, (float)lost, split.Armor, (float)temporaryLoss, deferred,
                broken, killed, kind, source);
            Damaged?.Invoke(result);
            Changed?.Invoke(Snapshot);
            return result;
        }

        public float Heal(float amount, int sourceId = 0)
        {
            HealthMath.NonNegative(amount, nameof(amount));
            if (!Alive) return 0;
            double restored = Math.Min(amount, settings.MaximumHealth - health);
            health += restored;
            if (restored > 0) { Restored?.Invoke(new RestorationResult((float)restored, 0, sourceId)); Changed?.Invoke(Snapshot); }
            return (float)restored;
        }

        public float RepairArmor(float amount, int sourceId = 0)
        {
            HealthMath.NonNegative(amount, nameof(amount));
            if (!Alive) return 0;
            double restored = Math.Min(amount, settings.MaximumArmor - armor);
            armor += restored;
            if (restored > 0) { Restored?.Invoke(new RestorationResult(0, (float)restored, sourceId)); Changed?.Invoke(Snapshot); }
            return (float)restored;
        }

        public float AddTemporaryArmor(float amount)
            => AddTemporaryArmor(amount, settings.TemporaryArmorLimit, settings.TemporaryArmorDuration);

        public float AddTemporaryArmor(float amount, float limit, float duration)
        {
            HealthMath.NonNegative(amount, nameof(amount));
            HealthMath.NonNegative(limit, nameof(limit)); HealthMath.Positive(duration, nameof(duration));
            if (!Alive || amount == 0) return 0;
            double before = temporaryArmor;
            temporaryArmor = Math.Max(before, Math.Min(limit, temporaryArmor + amount));
            temporaryDecay = temporaryArmor / duration;
            Changed?.Invoke(Snapshot);
            return (float)(temporaryArmor - before);
        }

        public bool ApplyStatus(HealthStatus status, float intensity, int sourceId = 0)
        {
            if (!Alive) return false;
            bool added = statuses.Add(status, intensity, sourceId);
            if (added) Changed?.Invoke(Snapshot);
            return added;
        }

        public bool Cleanse()
        {
            if (!Alive) return false;
            statuses.Cleanse(settings.CleansingImmunity);
            Changed?.Invoke(Snapshot);
            return true;
        }

        public bool TryActivateDeferral()
        {
            if (!Alive || time < deferralAvailable - 1e-9) return false;
            deferralEnd = time + settings.DeferralDuration;
            deferralAvailable = time + settings.DeferralCooldown;
            Changed?.Invoke(Snapshot);
            return true;
        }

        /// <summary>Refresh/remove by a stable effect-source ID. No item ownership or payment is performed here.</summary>
        public bool SetRestoration(int sourceId, float healthPerSecond, float armorPerSecond, float duration)
        {
            HealthMath.NonNegative(healthPerSecond, nameof(healthPerSecond));
            HealthMath.NonNegative(armorPerSecond, nameof(armorPerSecond)); HealthMath.Positive(duration, nameof(duration));
            if (!Alive) return false;
            restoration.Set(sourceId, healthPerSecond, armorPerSecond, time + duration);
            return true;
        }
        public void RemoveRestoration(int sourceId) => restoration.Remove(sourceId);

        /// <summary>
        /// Bounded integration, split at effect and armor-grade boundaries. Deferred records integrate their exact time overlap.
        /// Actual displacement determines moving; callers never need to expose a player controller to this model.
        /// Damage resolves before restoration at each step, so healing never resurrects a dead life.
        /// </summary>
        public void Advance(float deltaTime, bool moving = false)
        {
            HealthMath.NonNegative(deltaTime, nameof(deltaTime));
            if (advancing) throw new InvalidOperationException("Health time cannot advance recursively.");
            if (!Alive || deltaTime == 0) return;
            advancing = true;
            int life = generation;
            try
            {
                double remaining = deltaTime;
                while (remaining > 1e-9 && Alive && life == generation)
                {
                    double dt = Math.Min(remaining, 1.0 / 120);
                    dt = statuses.LimitStep(dt, moving);
                    dt = debt.LimitStep(time, dt);
                    dt = restoration.LimitStep(time, dt);
                    if (deferralEnd > time + 1e-9) dt = Math.Min(dt, deferralEnd - time);
                    double regenerationReady = lastDamage + settings.RegenerationDelay;
                    if (regenerationReady > time + 1e-9) dt = Math.Min(dt, regenerationReady - time);
                    double from = time;
                    var rates = restoration.Rates(from);
                    bool deferThisInterval = from < deferralEnd - 1e-9;
                    time += dt; remaining = Math.Max(0, remaining - dt);
                    temporaryArmor = Math.Max(0, temporaryArmor - temporaryDecay * dt);
                    float due = debt.Take(from, time, out int source);
                    if (due > 0) Damage(due, 0, true, HealthDamageKind.Deferred, source, false);
                    if (!Alive || life != generation) break;
                    var tick = statuses.Advance(dt, moving);
                    if (tick.Burning > 0) Damage(tick.Burning, tick.Penetration, false, HealthDamageKind.Burning, tick.BurningSource, deferThisInterval);
                    if (!Alive || life != generation) break;
                    if (tick.Bleeding > 0) Damage(tick.Bleeding, 0, true, HealthDamageKind.Bleeding, tick.BleedingSource, deferThisInterval);
                    if (!Alive || life != generation) break;
                    if (tick.Poison > 0) Damage(tick.Poison, 0, true, HealthDamageKind.Poison, tick.PoisonSource, deferThisInterval);
                    if (!Alive || life != generation) break;
                    Restore(rates, dt);
                    if (!Alive || life != generation) break;
                    double regenerationTime = Math.Max(0, time - Math.Max(from, lastDamage + settings.RegenerationDelay));
                    if (debt.Pending == 0 && regenerationTime > 0)
                    {
                        double restored = Math.Min(settings.MaximumHealth - health, settings.RegenerationPerSecond * regenerationTime);
                        health += restored;
                        if (restored > 0) Restored?.Invoke(new RestorationResult((float)restored, 0, kind: RestorationKind.Passive));
                    }
                }
                if (life == generation) Changed?.Invoke(Snapshot);
            }
            finally { advancing = false; }
        }

        void Restore(RestorationEffects.ActiveRates rates, double dt)
        {
            double hp = Math.Min(settings.MaximumHealth - health, rates.Health * dt);
            double ap = Math.Min(settings.MaximumArmor - armor, rates.Armor * dt);
            if (time - dt < lastDamage + settings.RegenerationDelay - 1e-9 || debt.Pending > 0)
            {
                double total = hp + ap, budget = settings.CombatRestorationPerSecond * dt;
                if (total > budget && total > 0) { double ratio = budget / total; hp *= ratio; ap *= ratio; }
            }
            health += hp; armor += ap;
            int life = generation;
            if (rates.HealthSource == rates.ArmorSource)
            {
                if (hp + ap > 0) Restored?.Invoke(new RestorationResult((float)hp, (float)ap, rates.HealthSource, RestorationKind.Effect));
            }
            else
            {
                if (hp > 0) Restored?.Invoke(new RestorationResult((float)hp, 0, rates.HealthSource, RestorationKind.Effect));
                if (ap > 0 && life == generation) Restored?.Invoke(new RestorationResult(0, (float)ap, rates.ArmorSource, RestorationKind.Effect));
            }
        }

        void EndLifeEffects()
        {
            debt.Clear(); restoration.Clear(); statuses = new StatusState(settings.Statuses);
            deferralEnd = deferralAvailable = time;
            temporaryArmor = temporaryDecay = 0;
        }
    }
}
