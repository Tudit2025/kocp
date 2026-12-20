namespace Kocp.CharacterMotion
{
    // Implemented by command-producing behaviours. Hosts can suspend them without knowing input devices.
    public interface ICharacterCommandSource
    {
        CharacterMotor ControlledMotor { get; }
    }
}
