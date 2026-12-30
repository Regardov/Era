using UnityEngine;

namespace Era
{
    // One slot per button on the host. An early tap can use the next ready
    // tick, but never shortens a cooldown or issues a second command.
    public struct ActionWindow
    {
        public const float Seconds = .125f;
        float dash, primary, secondary, relic;
        Vector3 heading;

        static bool Ready(ref float time, bool pressed, float remaining, float rate, float dt)
        {
            // A cooldown can end inside the last fraction of a simulation tick.
            if (pressed) time = remaining <= Seconds * rate ? Seconds : 0;
            else if (remaining > 0) time = Mathf.Max(0, time - dt);
            if (remaining > 0 || time <= 0) return false;
            time = 0;
            return true;
        }

        public bool Dodge(bool pressed, float remaining, float rate, float dt,
            Vector3 direction, out Vector3 intent)
        {
            if (pressed) heading = direction;
            intent = heading;
            return Ready(ref dash, pressed, remaining, rate, dt);
        }

        public bool Primary(InputFrame i, PlayerState p, float rate, float dt)
            => Ready(ref primary, i.primary, p.qCooldown, rate, dt);
        public bool Secondary(InputFrame i, PlayerState p, float rate, float dt)
            => Ready(ref secondary, i.secondary, p.eCooldown, rate, dt);
        public bool Relic(InputFrame i, PlayerState p, float rate, float dt)
            => Ready(ref relic, i.relic, p.relicCooldown, rate, dt);
    }
}
