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

        /// <summary>Raised when the player earns 명예 (amount, opponent).</summary>
        public event System.Action<int, FieldPlayer> HonorGained;

        private void OnAnyDiedForPvp(Combatant victim, Combatant killer)
        {
            if (victim == null || Player == null || InInstance) return;
            PayHonor(victim, killer);
            if (victim != Player.Self || !victim.KilledByPlayer) return;
            RecordRevenge(killer);
            int spot = HuntingGrounds.NearestSpot(victim.transform.position).Level;
            if (DeathGuard.RecordDeath(victim.KillerPlayerId, spot, Time.time)) PvpProtectionStarted?.Invoke(spot);
        }

        /// <summary>복수 목록 of this save.</summary>
        public RevengeList Revenge => SaveState.Revenge ?? (SaveState.Revenge = new RevengeList());

        private void RecordRevenge(Combatant killer)
        {
            var opponent = killer != null ? killer.GetComponent<FieldPlayer>() : null;
            if (opponent == null) return;
            var progression = killer.GetComponent<PlayerProgression>();
            Revenge.Record(new RevengeEntry
            {
                OpponentId = opponent.Id,
                Nickname = opponent.Nickname,
                ClassName = progression != null && progression.Class != null ? progression.Class.DisplayName : "",
                Level = opponent.Level,
                KilledAt = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            });
            Bag.NotifyChanged(); // marks the save dirty
        }

        /// <summary>명예 only for the player's own last hit on a 적대 플레이어 (동료 and 호의 플레이어 kills don't count).</summary>
        private void PayHonor(Combatant victim, Combatant killer)
        {
            if (killer == null || killer != Player.Self) return;
            var opponent = victim.GetComponent<FieldPlayer>();
            if (opponent == null || !opponent.Hostile) return;
            var progression = Player.GetComponent<PlayerProgression>();
            if (progression == null) return;
            int honor = Bag.AwardHonor(opponent.Id, opponent.Level, progression.Level, System.DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            if (honor > 0) HonorGained?.Invoke(honor, opponent);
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
