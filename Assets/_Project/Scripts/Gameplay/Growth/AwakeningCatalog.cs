using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>직업별 각성 이름(= 칭호) · 패시브 (초안 §2). Passive numbers live here.</summary>
    public static class AwakeningCatalog
    {
        public const float BulwarkShieldGuard = 0.10f;
        public const float BulwarkCounterChance = 0.15f, BulwarkCounterDamage = 0.6f;
        public const float DancerHaste = 0.15f, DancerHasteSeconds = 2f;
        public const int DancerEmpowerEvery = 3;
        public const float DancerEmpower = 0.30f;
        public const float AstroManaDiscount = 0.15f, AstroSkillCrit = 0.10f;
        public const float TrackerMarkSeconds = 4f, TrackerCritDamage = 0.15f;
        public const float KeeperHeal = 0.15f, KeeperWellDamage = 0.20f;

        // ClassId order, then stage − 1.
        private static readonly string[,] Names =
        {
            { "성채의 수호자", "불굴의 수호신" },
            { "바람의 검무", "꽃잎의 검성" },
            { "성운의 현자", "별의 대현자" },
            { "숲의 추적자", "그림자 명사수" },
            { "샘의 수호자", "심연의 샘지기" },
        };

        private static readonly string[,] Passives =
        {
            { "보호막이 있는 동안 받는 피해 −10%", "피격 시 15% 확률로 공격력 60% 반격" },
            { "스킬 사용 후 2초간 공격 속도 +15%", "스킬 3회마다 다음 스킬 피해 +30%" },
            { "스킬 MP 소모 −15%", "스킬 치명타 확률 +10%" },
            { "약점 표식 지속 +4초", "치명타 피해 +15%" },
            { "회복량 +15%", "샘 강화 스킬 피해 +20%" },
        };

        public static string Name(ClassId cls, int stage) => stage >= 1 ? Names[(int)cls, Mathf.Min(stage, 2) - 1] : "";

        public static string Passive(ClassId cls, int stage) => stage >= 1 ? Passives[(int)cls, Mathf.Min(stage, 2) - 1] : "";

        public static Color AuraColor(int stage) => stage >= 2 ? new Color(1f, 0.82f, 0.3f) : new Color(0.45f, 0.85f, 1f);

        /// <summary>+5%/차 and the passives that are plain stats.</summary>
        public static void ApplyStats(ref CombatStats stats, ClassId cls, int stage)
        {
            AwakeningRules.ApplyStats(ref stats, stage);
            if (stage < 2) return;
            if (cls == ClassId.Astromancer) stats.SkillCritChance += AstroSkillCrit;
            if (cls == ClassId.Tracker) stats.CritMultiplier += TrackerCritDamage;
        }
    }
}
