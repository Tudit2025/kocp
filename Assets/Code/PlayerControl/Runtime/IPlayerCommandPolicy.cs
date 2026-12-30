namespace Kocp.PlayerControl
{
    /// <summary>Optional authority capability source. Independent of local input ownership or networking.</summary>
    public interface IPlayerCommandPolicy
    {
        bool GroundCommandsAllowed { get; }
        bool TrainingCommandsAllowed { get; }
    }
}
