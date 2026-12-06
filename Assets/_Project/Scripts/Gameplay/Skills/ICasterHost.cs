using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>What a <see cref="SkillCaster"/> needs from whoever drives it (player input or companion AI).</summary>
    public interface ICasterHost
    {
        /// <summary>Preferred aim target, or null to aim at the nearest enemy.</summary>
        Combatant CurrentTarget { get; }
        /// <summary>True while a skill animation (e.g. dash) owns movement.</summary>
        bool IsLocked { get; }
        void LockFor(float seconds);
        /// <summary>
        /// Whether a skill move (순간이동 · 후방 돌진) may end at <paramref name="point"/>. The player's 자동 사냥 keeps it
        /// inside the 사냥 기준점 range; everyone else is unrestricted.
        /// </summary>
        bool AllowsSkillMoveTo(Vector3 point) => true;
    }
}
