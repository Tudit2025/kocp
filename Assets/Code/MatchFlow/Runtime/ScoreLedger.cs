using System;
using System.Collections.Generic;
using System.Linq;

namespace Kocp.MatchFlow
{
    /// <summary>Session-private ledger. Only authoritative facts may reach this owner.</summary>
    internal sealed class ScoreLedger
    {
        sealed class Entry
        {
            public int Id, BossKills, PlayerKills;
            public long Occupancy;
            public decimal Total;
            public readonly Dictionary<ScoreKind, decimal> Breakdown = new Dictionary<ScoreKind, decimal>();
        }
        readonly Dictionary<int, Entry> squads;
        readonly HashSet<string> facts = new HashSet<string>(StringComparer.Ordinal);
        public ScoreLedger(IEnumerable<int> ids) => squads = ids.Distinct().ToDictionary(id => id, id => new Entry { Id = id });
        public bool Contains(int id) => squads.ContainsKey(id);
        public decimal Gap(int id) => squads.Values.Max(s => s.Total) - squads[id].Total;
        public bool Award(string fact, int squadId, ScoreKind kind, decimal points)
        {
            if (string.IsNullOrWhiteSpace(fact) || fact.Length > 160 || !squads.TryGetValue(squadId, out var entry) || points < 0 || !facts.Add(fact)) return false;
            Add(entry, kind, points);
            if (kind == ScoreKind.BossKill) entry.BossKills++;
            if (kind == ScoreKind.PlayerKill) entry.PlayerKills++;
            return true;
        }
        public void Occupy(int id, long milliseconds, decimal rate)
        {
            var entry = squads[id]; entry.Occupancy = checked(entry.Occupancy + milliseconds);
            Add(entry, ScoreKind.Occupancy, milliseconds * rate / 1000m);
        }
        static void Add(Entry entry, ScoreKind kind, decimal points)
        { entry.Total += points; entry.Breakdown.TryGetValue(kind, out var prior); entry.Breakdown[kind] = prior + points; }
        public SquadSnapshot[] Snapshot()
        {
            var sorted = squads.Values.OrderByDescending(s => s.Total).ThenByDescending(s => s.Occupancy)
                .ThenByDescending(s => s.BossKills).ThenByDescending(s => s.PlayerKills).ThenBy(s => s.Id).ToArray();
            var result = new SquadSnapshot[sorted.Length]; int rank = 1;
            for (int i = 0; i < sorted.Length; i++)
            {
                var s = sorted[i];
                if (i > 0 && !Tied(sorted[i - 1], s)) rank = i + 1;
                result[i] = new SquadSnapshot(s.Id, rank, s.Total, s.Occupancy, s.BossKills, s.PlayerKills, s.Breakdown);
            }
            return result;
        }
        static bool Tied(Entry a, Entry b) => a.Total == b.Total && a.Occupancy == b.Occupancy && a.BossKills == b.BossKills && a.PlayerKills == b.PlayerKills;
    }
}
