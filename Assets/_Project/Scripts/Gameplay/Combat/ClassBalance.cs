namespace ProjectJ.Gameplay
{
    /// <summary>직업 보정 (2026-12-07 측정 후속). 방벽수 · 샘지기 only.</summary>
    public static class ClassBalance
    {
        public const int BulwarkFieldLevel = 31;
        public const float BulwarkMonsterDamage = 1.25f;
        public const int WellkeeperFieldLevel = 21;
        public const float WellkeeperMonsterDamage = 1.20f;
        /// <summary>PvP 중 회복 · 보호막 배율 (물약 제외, 전 레벨).</summary>
        public const float PvpSustain = 0.5f;
        /// <summary>A character stays "in PvP" this long after dealing or taking a hit from an enemy character.</summary>
        public const float PvpSeconds = 10f;
        /// <summary>캐릭터에게 주는 피해 배율 (2차 보정, 전 레벨. 즉사 제외).</summary>
        public const float PvpDamage = 0.7f;

        /// <summary>Multiplier on the damage this class deals to other characters.</summary>
        public static float PvpDamageScale(ClassId cls) => cls == ClassId.Bulwark || cls == ClassId.Wellkeeper ? PvpDamage : 1f;

        /// <summary>Damage multiplier against monsters (bosses included). PvP never uses it.</summary>
        public static float MonsterDamage(ClassId cls, int level) =>
            cls == ClassId.Bulwark && level >= BulwarkFieldLevel ? BulwarkMonsterDamage
            : cls == ClassId.Wellkeeper && level >= WellkeeperFieldLevel ? WellkeeperMonsterDamage
            : 1f;

        /// <summary>Multiplier on the healing and 보호막 this class produces while in PvP.</summary>
        public static float PvpSustainScale(ClassId cls) => cls == ClassId.Bulwark || cls == ClassId.Wellkeeper ? PvpSustain : 1f;
    }
}
