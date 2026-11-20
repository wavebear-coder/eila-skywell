using System.Collections.Generic;
using ProjectJ.Core.Items;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Runtime lookup of item definitions by id (filled by the bootstrap from its item list).</summary>
    public static class ItemCatalog
    {
        private static readonly Dictionary<string, ItemData> Data = new Dictionary<string, ItemData>();
        private static readonly Dictionary<string, ItemTemplate> Templates = new Dictionary<string, ItemTemplate>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Data.Clear();
            Templates.Clear();
        }

        public static void Register(IEnumerable<ItemData> items)
        {
            if (items == null) return;
            foreach (var item in items) Register(item);
        }

        public static void Register(ItemData item)
        {
            if (item == null || string.IsNullOrEmpty(item.Id)) return;
            Data[item.Id] = item;
            Templates[item.Id] = item.ToTemplate();
        }

        public static ItemData Find(string id) => id != null && Data.TryGetValue(id, out var d) ? d : null;

        public static ItemTemplate FindTemplate(string id) => id != null && Templates.TryGetValue(id, out var t) ? t : null;

        public static string ShortName(ItemInstance item)
        {
            var d = Find(item?.TemplateId);
            return d != null && !string.IsNullOrEmpty(d.ShortName) ? d.ShortName : item?.Name ?? "?";
        }

        /// <summary>Grade colours for bag cells, pickups and names (placeholder palette).</summary>
        public static Color GradeColor(ItemGrade grade)
        {
            switch (ItemGrades.Clamp(grade))
            {
                case ItemGrade.Magic: return new Color(0.45f, 0.9f, 0.45f);      // 매직: 초록
                case ItemGrade.Rare: return new Color(0.35f, 0.65f, 1f);         // 고급: 파랑
                case ItemGrade.Heroic: return new Color(0.76f, 0.45f, 1f);       // 영웅: 보라
                case ItemGrade.Legendary: return new Color(1f, 0.66f, 0.2f);     // 전설: 주황
                case ItemGrade.Mythic: return new Color(1f, 0.3f, 0.35f);        // 신화: 붉은색
                default: return new Color(0.8f, 0.8f, 0.78f);                    // 노말: 회백색
            }
        }
    }
}
