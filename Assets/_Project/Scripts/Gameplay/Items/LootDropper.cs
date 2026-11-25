using ProjectJ.Core.Combat;
using ProjectJ.Core.Items;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Rolls a monster's loot rules when the player kills it and scatters pickups at the corpse.</summary>
    public sealed class LootDropper : MonoBehaviour
    {
        public Inventory Bag { get; set; }
        public IRandomSource Random { get; set; } = new SystemRandomSource();

        private void OnEnable() => Combatant.AnyDied += OnAnyDied;
        private void OnDisable() => Combatant.AnyDied -= OnAnyDied;

        private void OnAnyDied(Combatant victim, Combatant killer)
        {
            if (Bag == null || victim == null || killer == null || killer.Team != Team.Player) return;
            if (killer.GetComponent<FieldPlayer>() != null) return; // 호의 플레이어 kills are theirs, not loot for the player
            if (victim.IsCharacter) return; // 적대 플레이어 처치: 보상 없음
            var data = victim.Data;
            if (data == null || data.LootTable == null) return;
            var table = data.LootTable.ToTable();
            var k = killer.Stats;
            table.ItemChance = Mathf.Clamp01(table.ItemChance * (1f + Mathf.Max(0f, k.DropRate))); // 아이템 드롭률
            var loot = LootRoller.Roll(table, data.Level, ItemCatalog.FindTemplate, Random);
            loot.Gold = Mathf.RoundToInt(loot.Gold * (1f + Mathf.Max(0f, k.GoldGain))); // 골드 획득
            Spawn(victim.transform.position, loot);
        }

        public void Spawn(Vector3 at, LootResult loot)
        {
            foreach (var item in loot.Items) LootPickup.SpawnItem(at, item, Bag);
            if (loot.Gold > 0 || loot.Shards > 0) LootPickup.SpawnCurrency(at, loot.Gold, loot.Shards, Bag);
        }
    }
}
