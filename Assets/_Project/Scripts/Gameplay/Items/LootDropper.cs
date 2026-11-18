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
            var data = victim.Data;
            if (data == null || data.LootTable == null) return;
            Spawn(victim.transform.position, LootRoller.Roll(data.LootTable.ToTable(), data.Level, ItemCatalog.FindTemplate, Random));
        }

        public void Spawn(Vector3 at, LootResult loot)
        {
            foreach (var item in loot.Items) LootPickup.SpawnItem(at, item, Bag);
            if (loot.Gold > 0 || loot.Shards > 0) LootPickup.SpawnCurrency(at, loot.Gold, loot.Shards, Bag);
        }
    }
}
