using ProjectJ.Core.Combat;

namespace ProjectJ.Core.Growth
{
    /// <summary>
    /// 각성 (1차 Lv.30 · 2차 Lv.50): when a stage's quest is open and the stat bonus every stage gives.
    /// The stage itself is saved in <see cref="CharacterProgress.Awakening"/>.
    /// </summary>
    public static class AwakeningRules
    {
        /// <summary>공격 · 방어 · HP per stage (additive: 2차 = +10%).</summary>
        public const float StatPerStage = 0.05f;

        public static int LevelOf(int stage) => stage >= 2 ? 50 : 30;

        /// <summary>Stage whose quest is open now (1 or 2), or 0. 2차 opens only after 1차.</summary>
        public static int PendingStage(CharacterProgress progress)
        {
            if (progress == null) return 0;
            int next = progress.Awakening + 1;
            return next <= CharacterProgress.MaxAwakening && progress.Level >= LevelOf(next) ? next : 0;
        }

        public static void ApplyStats(ref CombatStats stats, int stage)
        {
            if (stage <= 0) return;
            float scale = 1f + StatPerStage * stage;
            stats.Attack *= scale;
            stats.Defense *= scale;
            stats.MaxHealth *= scale;
        }
    }
}
