using UnityEngine;

namespace Kocp.Combat
{
    // Negative teams are neutral/unknown. AI can expose its existing team through this contract.
    public interface ICombatAffiliation { int Team { get; } }
    [DisallowMultipleComponent]
    public sealed class CombatAffiliation : MonoBehaviour, ICombatAffiliation
    {
        public int Team = -1;
        int ICombatAffiliation.Team => Team;
        public static void AssignIfMissing(GameObject actor, int team)
        {
            if (actor && actor.GetComponent<ICombatAffiliation>() == null)
                actor.AddComponent<CombatAffiliation>().Team = team;
        }
    }
}
