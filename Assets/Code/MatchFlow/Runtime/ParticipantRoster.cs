using System;
using System.Collections.Generic;
using System.Linq;

namespace Kocp.MatchFlow
{
    internal sealed class ParticipantRoster
    {
        internal sealed class Member
        {
            public readonly int Id, Squad;
            public int Generation = 1, Budget;
            public LifePhase Phase = LifePhase.Ready;
            public long PreparationEndsAt;
            public bool Inside, Capable = true, IsReady;
            public Member(ParticipantRegistration registration) { Id = registration.Id; Squad = registration.SquadId; }
        }
        readonly Dictionary<int, Member> members;
        public IEnumerable<Member> Members => members.Values;
        public ParticipantRoster(IEnumerable<ParticipantRegistration> registrations, MatchRules rules)
        {
            var array = (registrations ?? throw new ArgumentNullException(nameof(registrations))).ToArray();
            if (array.Length == 0 || array.Any(p => p.Id <= 0 || p.SquadId <= 0) || array.Select(p => p.Id).Distinct().Count() != array.Length)
                throw new ArgumentException("A roster requires unique positive participant IDs.", nameof(registrations));
            var groups = array.GroupBy(p => p.SquadId).ToArray();
            if (groups.Length < rules.MinimumSquads || groups.Length > rules.MaximumSquads || groups.Any(g => g.Count() != rules.SquadSize))
                throw new ArgumentException("The roster must contain complete squads matching the selected rules.", nameof(registrations));
            members = array.ToDictionary(p => p.Id, p => new Member(p));
        }
        public bool TryGet(int id, out Member member) => members.TryGetValue(id, out member);
    }
}
