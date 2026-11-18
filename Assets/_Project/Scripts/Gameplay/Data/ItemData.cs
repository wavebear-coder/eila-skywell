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
        [Tooltip("Stats that random option lines may roll (distinct per item).")]
        public ItemStat[] OptionPool;
        [Tooltip("Raid set id (ItemSets), empty for none.")]
        public string SetId;

        public ItemTemplate ToTemplate() => new ItemTemplate
        {
            Id = Id,
            Name = DisplayName,
            SlotType = SlotType,
            MainStat = MainStat,
            MainBase = MainBase,
            MainPerLevel = MainPerLevel,
            OptionPool = OptionPool ?? System.Array.Empty<ItemStat>(),
            SetId = string.IsNullOrEmpty(SetId) ? null : SetId,
        };
    }
}
