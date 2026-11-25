using ProjectJ.Core.Combat;
using ProjectJ.Core.Items;

namespace ProjectJ.Gameplay
{
    /// <summary>Runs an enhancement attempt and refreshes the wearer's stats when the item is equipped.</summary>
    public static class EnhanceService
    {
        public static IRandomSource Random { get; set; } = new SystemRandomSource();

        public static EnhanceOutcome Attempt(ItemInstance item, Inventory bag, EquipmentSet wearer)
        {
            var outcome = Enhancement.Attempt(item, bag, Random);
            if (outcome == EnhanceOutcome.Success || outcome == EnhanceOutcome.Failed)
                Core.Missions.MissionEvents.Report(Core.Missions.MissionGoal.Enhance);
            if (outcome == EnhanceOutcome.Success && wearer != null && wearer.Contains(item)) wearer.NotifyChanged();
            return outcome;
        }
    }
}
