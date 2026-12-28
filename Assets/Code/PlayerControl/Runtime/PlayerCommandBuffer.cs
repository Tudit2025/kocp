using System;

namespace Kocp.PlayerControl
{
    /// <summary>Converts render-frame input into tick input without dropping a pressed edge.</summary>
    public sealed class PlayerCommandBuffer
    {
        PlayerCommand latest;
        double receivedAt;
        bool hasInput, pressed;

        public bool Submit(PlayerCommand command, double now)
        {
            if (!command.IsValid || !double.IsFinite(now)) return false;
            latest = command; pressed |= command.FirePressed; receivedAt = now; hasInput = true;
            return true;
        }
        public PlayerCommand Consume(double now, double timeout)
        {
            if (!double.IsFinite(now) || !double.IsFinite(timeout) || timeout < 0)
                throw new ArgumentOutOfRangeException(nameof(now));
            if (!hasInput || now < receivedAt || now - receivedAt > timeout) { Clear(); return default; }
            var command = latest; command.FirePressed = pressed; pressed = false;
            return command;
        }
        public void Clear() { latest = default; hasInput = pressed = false; receivedAt = 0; }
    }
}
