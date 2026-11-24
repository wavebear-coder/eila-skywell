using ProjectJ.Core.Items;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Item type definition (grade/level independent). Converted to a Core <see cref="ItemTemplate"/>.</summary>
    [CreateAssetMenu(menuName = "ProjectJ/Item Data", fileName = "ItemData")]
    public sealed class ItemData : ScriptableObject
    {
        public string Id = "item";
        public string DisplayName = "Item";
        [Tooltip("Up to 3 characters shown on bag cells until icons exist.")]
        public string ShortName = "?";
        public ItemSlotType SlotType;
        public ItemStat MainStat = ItemStat.Attack;
        [Min(0f)] public float MainBase = 5f;
        [Min(0f)] public float MainPerLevel = 1f;
        [Tooltip("Second main stat (투구: 최대 HP + 방어력 …). Leave base and per-level at 0 for none.")]
        public ItemStat SubStat = ItemStat.Defense;
        [Min(0f)] public float SubBase;
        [Min(0f)] public float SubPerLevel;
        [Tooltip("Hunting-ground tier that drops it (1 이끼 들판, 2 가시 덤불, 3 수정 협곡; 0 = not a field drop, e.g. raid).")]
        [Min(0)] public int Tier = 1;
        [Tooltip("Hunting-ground tier multiplier on both main stats (1구간 1.0, 2구간 1.15, 3구간 1.3).")]
        [Min(0.1f)] public float TierMultiplier = 1f;
        [Tooltip("Exclusive to one class (weapons and offhands).")]
        public bool ClassExclusive;
        public ClassId RequiredClass;
        [Tooltip("Icon shape key (ItemIcons): hammer, sabre, staff, bow, scepter, tower_shield, dagger, star_chart, quiver, flask. Empty = by slot.")]
        public string IconKey;
        [Tooltip("Stats that random option lines may roll (distinct per item).")]
        public ItemStat[] OptionPool;
        [Tooltip("Raid set id (ItemSets), empty for none.")]
        public string SetId;

        [Tooltip("Fixed item level (필드 = 구간 시작 레벨, 레이드 = 입장 레벨); stats are evaluated here. 0 = generator's level.")]
        [Min(0)] public int ItemLevel;

        public ItemTemplate ToTemplate() => new ItemTemplate
        {
            Level = ItemLevel,
            Id = Id,
            Name = DisplayName,
            SlotType = SlotType,
            MainStat = MainStat,
            MainBase = MainBase,
            MainPerLevel = MainPerLevel,
            SubStat = SubStat,
            SubBase = SubBase,
            SubPerLevel = SubPerLevel,
            TierMultiplier = TierMultiplier,
            RequiredClass = ClassExclusive ? (int)RequiredClass : -1,
            OptionPool = OptionPool ?? System.Array.Empty<ItemStat>(),
            SetId = string.IsNullOrEmpty(SetId) ? null : SetId,
        };
    }
}
