using ProjectJ.Core.AI;
using ProjectJ.Core.Combat;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    [CreateAssetMenu(menuName = "ProjectJ/Character Data", fileName = "CharacterData")]
    public sealed class CharacterData : ScriptableObject
    {
        public string DisplayName = "Character";
        public CombatStats Stats = CombatStats.Default;

        [Header("Monster (ignored for players)")]
        [Min(1)] public int Level = 1;
        [Tooltip("EXP granted to the killer before level-gap scaling.")]
        [Min(0)] public int ExpReward = 15;
        public LootTableData LootTable;
        public float AggroRange = 6f;
        public float LeashRange = 12f;

        [Header("Presentation")]
        [Tooltip("Optional real art. When empty a generated placeholder sprite is used.")]
        public DirectionalSpriteSet Sprites;
        public Color PlaceholderColor = Color.white;
        [Min(0.1f)] public float Scale = 1f;

        public MonsterTuning ToMonsterTuning() => new MonsterTuning
        {
            AggroRange = AggroRange,
            AttackRange = Stats.AttackRange,
            LeashRange = LeashRange,
        };
    }
}
