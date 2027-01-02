using System.Collections.Generic;

namespace MNO.Multiplayer
{
    /// <summary>
    /// Who may order which unit. The host keeps this and checks every order against
    /// it, so a changed guest cannot move units that are not its own. In co-op all
    /// players are on one team; in versus the same table keeps the sides apart.
    /// </summary>
    public sealed class SeatTable
    {
        private readonly Dictionary<byte, byte> _teamOfSeat = new Dictionary<byte, byte>();
        private readonly Dictionary<int, byte> _teamOfUnit = new Dictionary<int, byte>();
        private readonly Dictionary<int, byte> _seatOfUnit = new Dictionary<int, byte>();

        /// <summary>When true, a unit given to one player takes orders only from that
        /// player. When false, anyone on the unit's team may order it.</summary>
        public bool LockUnitsToPlayers = true;

        public void Seat(byte seat, byte team) { _teamOfSeat[seat] = team; }

        public void Leave(byte seat)
        {
            _teamOfSeat.Remove(seat);
            var freed = new List<int>();
            foreach (var kv in _seatOfUnit) if (kv.Value == seat) freed.Add(kv.Key);
            foreach (int u in freed) _seatOfUnit.Remove(u); // back to the whole team
        }

        public void UnitJoinsTeam(int unitId, byte team) { _teamOfUnit[unitId] = team; }

        /// <summary>Gives a unit to one player. False when that player is not on the
        /// unit's team.</summary>
        public bool Assign(int unitId, byte seat)
        {
            byte team, unitTeam;
            if (!_teamOfSeat.TryGetValue(seat, out team) || !_teamOfUnit.TryGetValue(unitId, out unitTeam) || team != unitTeam) return false;
            _seatOfUnit[unitId] = seat;
            return true;
        }

        public void Unassign(int unitId) { _seatOfUnit.Remove(unitId); }

        public void UnitGone(int unitId) { _teamOfUnit.Remove(unitId); _seatOfUnit.Remove(unitId); }

        public bool MayOrder(byte seat, int unitId)
        {
            byte team, unitTeam, owner;
            if (!_teamOfSeat.TryGetValue(seat, out team)) return false;
            if (!_teamOfUnit.TryGetValue(unitId, out unitTeam) || unitTeam != team) return false;
            if (!LockUnitsToPlayers) return true;
            return !_seatOfUnit.TryGetValue(unitId, out owner) || owner == seat;
        }

        /// <summary>Whether a seat's team is the unit's own. The host uses this to
        /// decide which units go into a guest's snapshots in full; units of another
        /// team go in only while that guest's side holds a contact on them.</summary>
        public bool SameTeam(byte seat, int unitId)
        {
            byte team, unitTeam;
            return _teamOfSeat.TryGetValue(seat, out team) && _teamOfUnit.TryGetValue(unitId, out unitTeam) && team == unitTeam;
        }
    }
}
