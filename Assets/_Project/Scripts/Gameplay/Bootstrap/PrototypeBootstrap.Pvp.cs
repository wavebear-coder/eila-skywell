using ProjectJ.Core.Combat;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>연속 사망 보호 wiring: counts the player's PvP deaths and answers who is protected where.</summary>
    public sealed partial class PrototypeBootstrap
    {
        public RepeatDeathGuard DeathGuard { get; } = new RepeatDeathGuard();

        /// <summary>Raised when the protection starts (opponent's name).</summary>
        public event System.Action<string> PvpProtectionStarted;

        private string _protectedId, _protectedName;

        /// <summary>Raised when the player earns 명예 (amount, opponent's name).</summary>
        public event System.Action<int, string> HonorGained;

        private void OnAnyDiedForPvp(Combatant victim, Combatant killer)
        {
            if (victim == null || Player == null || InInstance) return;
            PayHonor(victim, killer);
            if (victim != Player.Self || !victim.KilledByPlayer) return;
            RecordRevenge(killer);
            if (!DeathGuard.RecordDeath(victim.KillerPlayerId, Time.time)) return;
            var opponent = killer.GetComponent<FieldPlayer>();
            _protectedId = victim.KillerPlayerId;
            _protectedName = opponent != null ? opponent.DisplayName : "상대";
            PvpProtectionStarted?.Invoke(_protectedName);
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

        /// <summary>
        /// The player's own last hit on a 적대 플레이어 out in the field. The source stays <see cref="HonorSource.FieldPk"/>:
        /// field kills pay nothing.
        /// </summary>
        private void PayHonor(Combatant victim, Combatant killer)
        {
            if (killer == null || killer != Player.Self) return;
            var opponent = victim.GetComponent<FieldPlayer>();
            if (opponent == null || !opponent.Hostile) return;
            GrantHonor(HonorSource.FieldPk, opponent.Id, opponent.Level, opponent.DisplayName);
        }

        /// <summary>
        /// The one way 명예 is earned: PvP content calls this for the player's kill with its own <paramref name="source"/>.
        /// Returns the amount paid (0 for 필드 PK — see <see cref="HonorRules.Pays"/>).
        /// Deaths inside instances are not handled here, so instanced content must call this itself.
        /// </summary>
        public int GrantHonor(HonorSource source, string opponentId, int opponentLevel, string opponentName)
        {
            var progression = Player != null ? Player.GetComponent<PlayerProgression>() : null;
            if (progression == null) return 0;
            int honor = Bag.AwardHonor(source, opponentId, opponentLevel, progression.Level,
                System.DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            if (honor > 0) HonorGained?.Invoke(honor, opponentName);
            return honor;
        }

        /// <summary>The newest PvP 보호: seconds left (0 = none) and against whom.</summary>
        public float PvpProtectionLeft(out string opponentName)
        {
            opponentName = _protectedName;
            return DeathGuard.Remaining(_protectedId, Time.time);
        }

        /// <summary>
        /// True when PvP 보호 stops a fight between the player and one opponent who killed them repeatedly, in either
        /// direction. Position doesn't matter; 동료 are not covered.
        /// </summary>
        public bool IsPvpProtected(Combatant a, Combatant b)
        {
            if (Player == null || !DeathGuard.AnyActive(Time.time)) return false;
            var me = Player.Self;
            var other = a == me ? b : b == me ? a : null;
            if (other == null) return false;
            var opponent = other.GetComponent<FieldPlayer>();
            return opponent != null && DeathGuard.Remaining(opponent.Id, Time.time) > 0f;
        }
    }
}
