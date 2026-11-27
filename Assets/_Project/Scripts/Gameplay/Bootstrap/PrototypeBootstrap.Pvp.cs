using ProjectJ.Core.Combat;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>연속 사망 보호 wiring: counts the player's PvP deaths and answers who is protected where.</summary>
    public sealed partial class PrototypeBootstrap
    {
        public RepeatDeathGuard DeathGuard { get; } = new RepeatDeathGuard();

        /// <summary>Raised when the protection starts (spot level).</summary>
        public event System.Action<int> PvpProtectionStarted;

        private void OnAnyDiedForPvp(Combatant victim, Combatant killer)
        {
            if (victim == null || Player == null || victim != Player.Self || !victim.KilledByPlayer || InInstance) return;
            int spot = HuntingGrounds.NearestSpot(victim.transform.position).Level;
            if (DeathGuard.RecordDeath(victim.KillerPlayerId, spot, Time.time)) PvpProtectionStarted?.Invoke(spot);
        }

        /// <summary>Seconds of PvP 보호 the player has at <paramref name="p"/> (0 = none).</summary>
        public float PvpProtectionAt(Vector3 p) =>
            DeathGuard.AnyActive(Time.time) ? DeathGuard.Remaining(HuntingGrounds.NearestSpot(p).Level, Time.time) : 0f;

        /// <summary>
        /// True when PvP 보호 stops a fight between the player and <paramref name="a"/> / <paramref name="b"/>, in either
        /// direction: the player stands in a protected spot, or the opponent belongs to that spot (chasing out of it
        /// doesn't end the protection against them).
        /// </summary>
        public bool IsPvpProtected(Combatant a, Combatant b)
        {
            if (Player == null || !DeathGuard.AnyActive(Time.time)) return false;
            var me = Player.Self;
            var other = a == me ? b : b == me ? a : null;
            if (other == null) return false;
            if (PvpProtectionAt(me.transform.position) > 0f) return true;
            var opponent = other.GetComponent<FieldPlayer>();
            return opponent != null && DeathGuard.Remaining(opponent.Level, Time.time) > 0f;
        }
    }
}
