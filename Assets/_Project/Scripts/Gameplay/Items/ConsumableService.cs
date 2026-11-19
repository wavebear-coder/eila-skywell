using ProjectJ.Core.Combat;
using ProjectJ.Core.Items;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    public enum UseResult
    {
        Used,
        NoneLeft,
        Unknown,
        Dead,
        /// <summary>HP/MP potion while already full.</summary>
        AlreadyFull,
        /// <summary>HP/MP potions share a short cooldown.</summary>
        OnCooldown,
    }

    /// <summary>Drinking potions: HP/MP restore (shared 1 s cooldown) and timed buffs (힘·명중·회피·방어).</summary>
    public static class ConsumableService
    {
        public const float PotionCooldown = 1f;
        /// <summary>Auto potion drinks HP below this fraction (and MP below <see cref="AutoMpBelow"/>).</summary>
        public const float AutoHpBelow = 0.4f;
        public const float AutoMpBelow = 0.2f;

        public static StatusKind StatusFor(ConsumableKind kind)
        {
            switch (kind)
            {
                case ConsumableKind.Strength: return StatusKind.StrengthUp;
                case ConsumableKind.Accuracy: return StatusKind.AccuracyUp;
                case ConsumableKind.Evasion: return StatusKind.EvasionUp;
                case ConsumableKind.Defense: return StatusKind.DefenseUp;
                default: return StatusKind.None;
            }
        }

        public static UseResult Use(string id, PlayerController player, Inventory bag)
        {
            var def = ConsumableCatalog.Find(id);
            if (def == null || player == null || bag == null) return UseResult.Unknown;
            if (bag.CountOf(id) <= 0) return UseResult.NoneLeft;
            var self = player.Self;
            if (self.IsDead) return UseResult.Dead;
            float now = Time.time;

            if (!def.IsBuff)
            {
                if (now < player.PotionReadyAt) return UseResult.OnCooldown;
                var caster = player.GetComponent<SkillCaster>();
                if (def.Kind == ConsumableKind.HealHp)
                {
                    if (self.HealthFraction >= 0.999f) return UseResult.AlreadyFull;
                    bag.TryTakeConsumable(id);
                    self.Heal(self.Stats.MaxHealth * def.Magnitude + def.Flat, self);
                }
                else
                {
                    if (caster == null || caster.Mana >= caster.MaxMana - 0.5f) return UseResult.AlreadyFull;
                    bag.TryTakeConsumable(id);
                    caster.RestoreMana(caster.MaxMana * def.Magnitude + def.Flat);
                    DamageNumberSpawner.ShowText(player.transform.position, "MP 회복", new Color(0.45f, 0.65f, 1f), 0.8f, 0.8f);
                }
                player.PotionReadyAt = now + PotionCooldown;
                return UseResult.Used;
            }

            bag.TryTakeConsumable(id);
            // Re-drinking keeps the stronger magnitude and the longer remaining time (StatusSet rules).
            self.Status.Apply(StatusFor(def.Kind), now, def.Duration, def.Magnitude, self);
            DamageNumberSpawner.ShowText(player.transform.position, def.Name, new Color(1f, 0.85f, 0.45f), 0.8f, 1f);
            GroundEffect.Spawn(player.transform.position, 2f, new Color(1f, 0.85f, 0.45f), 0.5f);
            return UseResult.Used;
        }

        /// <summary>Auto potion: one HP or MP potion when low (respects the shared cooldown). Returns what was drunk.</summary>
        public static string TickAuto(PlayerController player, Inventory bag)
        {
            if (player == null || bag == null || player.Self.IsDead || Time.time < player.PotionReadyAt) return null;
            if (player.Self.HealthFraction < AutoHpBelow && Use(ConsumableCatalog.HpPotion, player, bag) == UseResult.Used)
                return ConsumableCatalog.HpPotion;
            var caster = player.GetComponent<SkillCaster>();
            if (caster != null && caster.UsesMana && caster.Mana < caster.MaxMana * AutoMpBelow &&
                Use(ConsumableCatalog.MpPotion, player, bag) == UseResult.Used)
                return ConsumableCatalog.MpPotion;
            return null;
        }

        public static string Message(UseResult r)
        {
            switch (r)
            {
                case UseResult.NoneLeft: return "물약이 없습니다";
                case UseResult.Dead: return "쓰러진 상태에서는 사용할 수 없습니다";
                case UseResult.AlreadyFull: return "이미 가득 차 있습니다";
                case UseResult.OnCooldown: return "잠시 후 다시 사용할 수 있습니다";
                case UseResult.Unknown: return "사용할 수 없는 아이템입니다";
                default: return "";
            }
        }
    }
}
