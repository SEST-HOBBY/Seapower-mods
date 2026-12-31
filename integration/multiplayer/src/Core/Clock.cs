using System.Collections.Generic;

namespace MNO.Multiplayer
{
    /// <summary>
    /// Decides the battle's speed from every player's wish: anyone may pause, and
    /// otherwise the slowest wish wins, so no player is rushed past something they
    /// are dealing with. A player who leaves no longer counts.
    /// </summary>
    public sealed class SharedClock
    {
        private readonly SortedDictionary<byte, ClockRequest> _wishes = new SortedDictionary<byte, ClockRequest>();

        /// <summary>Highest time compression a session allows.</summary>
        public ushort MaxSpeed = 60;

        public void Set(byte seat, bool pause, ushort speed)
        {
            if (speed < 1) speed = 1;
            if (speed > MaxSpeed) speed = MaxSpeed;
            _wishes[seat] = new ClockRequest { Pause = pause, Speed = speed };
        }

        public void Remove(byte seat) { _wishes.Remove(seat); }

        public ClockState Decide()
        {
            var state = new ClockState { Paused = false, Speed = MaxSpeed, DecidedBySeat = 0 };
            bool any = false;
            foreach (var kv in _wishes)
            {
                var w = kv.Value;
                if (w.Pause)
                {
                    if (!state.Paused) { state.Paused = true; state.DecidedBySeat = kv.Key; }
                }
                if (!any || w.Speed < state.Speed)
                {
                    state.Speed = w.Speed;
                    if (!state.Paused) state.DecidedBySeat = kv.Key;
                }
                any = true;
            }
            if (!any) state.Speed = 1;
            return state;
        }
    }
}
