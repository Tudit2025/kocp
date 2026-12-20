namespace Kocp.CharacterMotion
{
    /// <summary>Optional movement constraint. The motor knows neither combat nor the source of the multiplier.</summary>
    public interface ICharacterSpeedModifier
    {
        float SpeedMultiplier { get; }
    }
}
