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
    }
}
