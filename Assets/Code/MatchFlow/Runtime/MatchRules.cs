using System;
using System.Collections.Generic;
using System.Linq;

namespace Kocp.MatchFlow
{
    public readonly struct RingStep
    {
        public int Order { get; }
        public long AtMilliseconds { get; }
        public bool OpensBoss { get; }
        public RingStep(int order, long atMilliseconds, bool opensBoss)
        { Order = order; AtMilliseconds = atMilliseconds; OpensBoss = opensBoss; }
    }

    /// <summary>Immutable validated rules. No scene, singleton, float clock or authoring-state references.</summary>
    public sealed class MatchRules
    {
        public long DurationMilliseconds { get; }
        public long PreparationMilliseconds { get; }
        public int MinimumSquads { get; }
        public int MaximumSquads { get; }
        public int SquadSize { get; }
        public int ScoreDigits { get; }
        public int BaseBudget { get; }
        public int BonusCap { get; }
        public decimal BudgetPerPoint { get; }
        public decimal OccupancyPerSecond { get; }
        public decimal BossPoints { get; }
        public decimal PlayerPoints { get; }
        public decimal EnemyPoints { get; }
        public decimal ElitePoints { get; }
        public IReadOnlyList<RingStep> Rings { get; }

        public MatchRules(long duration, long preparation, int minimumSquads, int maximumSquads, int squadSize,
            int scoreDigits, int baseBudget, int bonusCap, decimal budgetPerPoint,
            decimal occupancyPerSecond, decimal bossPoints, decimal playerPoints, decimal enemyPoints, decimal elitePoints,
            IEnumerable<RingStep> rings)
        {
            if (duration <= 0 || duration > 86400000 || preparation <= 0 || preparation > duration)
                throw new ArgumentOutOfRangeException(nameof(duration));
            if (minimumSquads < 1 || maximumSquads < minimumSquads || maximumSquads > 64 || squadSize < 1 || squadSize > 32)
                throw new ArgumentOutOfRangeException(nameof(minimumSquads));
            if (scoreDigits < 0 || scoreDigits > 6 || baseBudget < 0 || bonusCap < 0 || (long)baseBudget + bonusCap > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(baseBudget));
            foreach (var value in new[] { budgetPerPoint, occupancyPerSecond, bossPoints, playerPoints, enemyPoints, elitePoints })
                if (value < 0 || value > 1000000) throw new ArgumentOutOfRangeException(nameof(occupancyPerSecond));
            var steps = (rings ?? throw new ArgumentNullException(nameof(rings))).OrderBy(r => r.Order).ToArray();
            if (steps.Length == 0 || steps.Length > 1024 || steps.Count(r => r.OpensBoss) != 1)
                throw new ArgumentException("Exactly one ring must activate the Boss.", nameof(rings));
            for (int i = 0; i < steps.Length; i++)
            {
                if (steps[i].Order <= 0 || steps[i].AtMilliseconds <= 0 || steps[i].AtMilliseconds >= duration ||
                    (i > 0 && (steps[i].Order <= steps[i - 1].Order || steps[i].AtMilliseconds <= steps[i - 1].AtMilliseconds)) ||
                    (i > 1 && steps[i].AtMilliseconds - steps[i - 1].AtMilliseconds != steps[1].AtMilliseconds - steps[0].AtMilliseconds))
                    throw new ArgumentException("Ring orders must be unique; times must increase at equal intervals before the deadline.", nameof(rings));
            }
            DurationMilliseconds = duration; PreparationMilliseconds = preparation;
            MinimumSquads = minimumSquads; MaximumSquads = maximumSquads; SquadSize = squadSize;
            ScoreDigits = scoreDigits; BaseBudget = baseBudget; BonusCap = bonusCap; BudgetPerPoint = budgetPerPoint;
            OccupancyPerSecond = occupancyPerSecond; BossPoints = bossPoints; PlayerPoints = playerPoints;
            EnemyPoints = enemyPoints; ElitePoints = elitePoints; Rings = Array.AsReadOnly(steps);
        }

        internal int ReinforcementBudget(decimal gap) => (int)decimal.Floor(BaseBudget + Math.Min(BonusCap, Math.Max(0, gap) * BudgetPerPoint));
    }
}
