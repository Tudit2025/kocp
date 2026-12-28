using System;

namespace Kocp.Skills
{
    public enum SkillPhase { Idle, Prepared, Active, Cooling }
    // Commands and an explicit clock, just like WeaponSystem. No Unity, input or effects.
    public sealed class SkillSession
    {
        public SkillPhase Phase { get; private set; }
        public float Battery { get; private set; }
        public float Capacity { get; }
        public float Deposit { get; private set; }
        public float Cooldown { get; private set; }
        bool committing;
        public SkillSession(float capacity = 100)
        { Check(capacity); if (capacity == 0) throw new ArgumentOutOfRangeException(nameof(capacity)); Capacity = Battery = capacity; }
        static void Check(float value) { if (float.IsNaN(value) || float.IsInfinity(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value)); }
        public bool Prepare()
        { if (committing || Phase != SkillPhase.Idle) return false; Phase = SkillPhase.Prepared; return true; }
        public void Cancel() { if (!committing && Phase == SkillPhase.Prepared) Phase = SkillPhase.Idle; }
        public bool Activate(float deposit, Func<bool> create)
        {
            if (Phase != SkillPhase.Prepared) return false;
            if (!Pay(deposit, create)) return false;
            Deposit = deposit; Phase = SkillPhase.Active; return true;
        }
        public bool UseOnce(float cost, Func<bool> apply)
        {
            if (Phase != SkillPhase.Prepared || !Pay(cost, apply)) return false;
            Phase = SkillPhase.Cooling; Cooldown = 2; return true;
        }
        public bool Effect(float cost, Func<bool> apply) => Phase == SkillPhase.Active && Pay(cost, apply);
        bool Pay(float cost, Func<bool> action)
        {
            Check(cost); if (action == null) throw new ArgumentNullException(nameof(action));
            if (committing || Battery + .00001f < cost) return false;
            committing = true; Battery -= cost; bool success = false;
            try { success = action(); return success; }
            finally { if (!success) Battery += cost; committing = false; }
        }
        // Caller supplies the authoritative Combat durability fraction. No duplicate health pool.
        public float Recall(float remainingFraction)
        {
            Check(remainingFraction);
            if (committing || Phase != SkillPhase.Active) return 0;
            float refund = Deposit * Math.Min(1, remainingFraction);
            Battery = Math.Min(Capacity, Battery + refund); Deposit = 0;
            Phase = SkillPhase.Cooling; Cooldown = 2; return refund;
        }
        public void Advance(float dt)
        {
            Check(dt); if (Phase != SkillPhase.Cooling) return;
            Cooldown = Math.Max(0, Cooldown - dt); if (Cooldown == 0) Phase = SkillPhase.Idle;
        }
        public void Supply(float amount) { Check(amount); if (!committing) Battery = Math.Min(Capacity, Battery + amount); }
    
        // Replacement is used only by a non-simulating display owner; no effect/payment callbacks run.
        public void ApplyReplica(SkillPhase phase, float battery, float deposit, float cooldown)
        {
            Check(battery); Check(deposit); Check(cooldown);
            if (committing || battery > Capacity || phase < SkillPhase.Idle || phase > SkillPhase.Cooling)
                throw new ArgumentException("Invalid skill replica.");
            Phase = phase; Battery = battery; Deposit = deposit; Cooldown = cooldown;
        }
    
    }
}
