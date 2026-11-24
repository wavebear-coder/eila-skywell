using System;
using System.Collections.Generic;

namespace ProjectJ.Core.Items
{
    [Serializable]
    public struct ItemOption
    {
        public ItemStat Stat;
        public float Value;

        public ItemOption(ItemStat stat, float value)
        {
            Stat = stat;
            Value = value;
        }
    }

    /// <summary>
    /// Static description of an item type, independent of grade/level. Gameplay ItemData converts to this.
    /// </summary>
    public sealed class ItemTemplate
    {
        public string Id;
        public string Name;
        public ItemSlotType SlotType;
        public ItemStat MainStat;
        public float MainBase;
        public float MainPerLevel;
        /// <summary>Second main stat (e.g. 투구 = 최대 HP + 방어력); ignored when <see cref="HasSub"/> is false.</summary>
        public ItemStat SubStat;
        public float SubBase;
        public float SubPerLevel;
        /// <summary>Hunting-ground tier multiplier on both main stats (1구간 1.0, 2구간 1.15, 3구간 1.3).</summary>
        public float TierMultiplier = 1f;
        /// <summary>
        /// Fixed item level: every drop of this template has it (필드 = 구간 시작 레벨, 레이드 = 레이드 입장 레벨). Main stats
        /// and regular options are evaluated at this level. 0 = use the level passed to the generator (tests, custom data).
        /// </summary>
        public int Level;
        /// <summary>Class allowed to wear it (Gameplay ClassId as int), or -1 for every class.</summary>
        public int RequiredClass = -1;
        public ItemStat[] OptionPool = Array.Empty<ItemStat>();
        /// <summary>Raid set id (see <see cref="ItemSets"/>), or null.</summary>
        public string SetId;

        public bool HasSub => SubBase > 0f || SubPerLevel > 0f;
    }

    /// <summary>
    /// One concrete item (rolled grade, level and options). Snapshot of its template's main stat so it stays
    /// valid if templates are retuned later. Serializable for the save system.
    /// </summary>
    [Serializable]
    public sealed class ItemInstance
    {
        public long Uid;
        public string TemplateId;
        public string Name;
        public ItemSlotType SlotType;
        public ItemGrade Grade;
        public int ItemLevel = 1;
        /// <summary>강화 단계 +0..+20.</summary>
        public int Enhance;
        /// <summary>Consecutive failed attempts at the current stage (pity counter, reset on success).</summary>
        public int EnhanceFailures;
        public ItemStat MainStat;
        public float MainValue;
        /// <summary>Second main stat; absent when <see cref="SubValue"/> is 0.</summary>
        public ItemStat SubStat;
        public float SubValue;
        /// <summary>Class allowed to wear it (ClassId as int), -1 = any.</summary>
        public int RequiredClass = -1;
        public string SetId;
        public List<ItemOption> Options = new List<ItemOption>();
        /// <summary>잠금: locked items can't be sold or dismantled (single, bulk or auto).</summary>
        public bool Locked;

        public bool HasSub => SubValue > 0f;

        /// <summary>착용 레벨 제한 없음: every item can be worn at any level (class restrictions still apply).</summary>
        public int RequiredLevel => 1;
        /// <summary>"+N 이름" — the grade is shown by colour and the grade label, not in the name.</summary>
        public string DisplayName => Enhance > 0 ? $"+{Enhance} {Name}" : Name;

        /// <summary>Main stat after enhancement (options are not enhanced).</summary>
        public float EffectiveMainValue => ItemGenerator.Round(MainStat, MainValue * Enhancement.MainMultiplier(Enhance));

        /// <summary>Second main stat after enhancement (enhancement scales both main stats).</summary>
        public float EffectiveSubValue => HasSub ? ItemGenerator.Round(SubStat, SubValue * Enhancement.MainMultiplier(Enhance)) : 0f;

        public bool CanBeWornBy(int classId) => RequiredClass < 0 || classId < 0 || RequiredClass == classId;

        /// <summary>Gold received when selling.</summary>
        public int SellPrice => 4 * Math.Max(1, ItemLevel) * ((int)Grade + 1);

        /// <summary>분해: <see cref="DismantleChance"/> to get exactly 1 파편 조각, whatever the grade or level.</summary>
        public const int ShardsPerDismantle = 1;
        public const float DismantleChance = 0.1f;
        /// <summary>파편 조각 a successful dismantle gives (the roll itself: <see cref="RollDismantleShards"/>).</summary>
        public int DismantleShards => ShardsPerDismantle;
        public static int RollDismantleShards(Combat.IRandomSource random) =>
            random != null && random.NextFloat() < DismantleChance ? ShardsPerDismantle : 0;
        /// <summary>Tooltip text: "파편 조각 1개 (10% 확률)".</summary>
        public static string DismantleText => $"파편 조각 {ShardsPerDismantle}개 ({DismantleChance * 100f:0}% 확률)";

        public void AddTo(ref StatBonus bonus)
        {
            bonus.Add(MainStat, EffectiveMainValue);
            if (HasSub) bonus.Add(SubStat, EffectiveSubValue);
            foreach (var o in Options) bonus.Add(o.Stat, o.Value);
        }
    }

    /// <summary>Monotonic item ids. The save system restores the counter via <see cref="EnsureAbove"/>.</summary>
    public static class ItemUid
    {
        private static long _last;

        public static long Next() => ++_last;

        public static long Last => _last;

        public static void EnsureAbove(long uid)
        {
            if (uid > _last) _last = uid;
        }
    }
}
