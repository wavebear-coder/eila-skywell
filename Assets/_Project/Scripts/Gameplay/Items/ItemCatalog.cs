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
            switch (grade)
            {
                case ItemGrade.Sturdy: return new Color(0.55f, 0.85f, 0.55f);
                case ItemGrade.Shining: return new Color(0.45f, 0.75f, 1f);
                case ItemGrade.Starlit: return new Color(0.78f, 0.55f, 1f);
                case ItemGrade.Wellspring: return new Color(0.4f, 1f, 0.9f);
                default: return new Color(0.72f, 0.7f, 0.66f);
            }
        }
    }
}
