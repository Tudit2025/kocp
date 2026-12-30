using System;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Kocp.MatchFlow.Unity
{
    /// <summary>Export DTO only; CreateRules always returns an immutable validated session copy.</summary>
    [Serializable]
    public sealed class MatchRuleDocument
    {
        public int schemaVersion, modeId, teamMin, teamMax, teamSize, scoreDigits, baseBudget, bonusCap;
        public long durationMs, preparationMs;
        public string budgetPerPoint, occupancyPerSecond, bossPoints, playerPoints, enemyPoints, elitePoints;
        public RingDocument[] rings;
        [Serializable] public sealed class RingDocument { public int order; public long atMs; public bool openBoss; }
        public static MatchRuleDocument Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new ArgumentException("Missing exported match rules.");
            var value = JsonUtility.FromJson<MatchRuleDocument>(json);
            if (value == null || value.schemaVersion != 1 || value.modeId <= 0) throw new ArgumentException("Unsupported match rule document.");
            value.CreateRules(); return value;
        }
        public MatchRules CreateRules() => new MatchRules(durationMs, preparationMs, teamMin, teamMax, teamSize,
            scoreDigits, baseBudget, bonusCap, Number(budgetPerPoint), Number(occupancyPerSecond), Number(bossPoints),
            Number(playerPoints), Number(enemyPoints), Number(elitePoints),
            (rings ?? throw new ArgumentException("Missing ring plan.")).Select(r => r == null
                ? throw new ArgumentException("Null ring.") : new RingStep(r.order, r.atMs, r.openBoss)));
        static decimal Number(string value) => decimal.Parse(value, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
    }
}
