using ProjectJ.Core.Combat;
using ProjectJ.Core.Items;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Applies Core damage math to scene combatants, including status modifiers.</summary>
    /// <summary>What kind of hit: 일반 공격 bonuses/lifesteal vs 스킬 피해 bonus.</summary>
    public enum HitKind
    {
        Skill,
        Basic,
    }

    public static class CombatService
    {
        private sealed class UnityRandomSource : IRandomSource
        {
            public float NextFloat()
            {
                float v = UnityEngine.Random.value; // inclusive of 1.0; contract is [0, 1)
                return v >= 1f ? 0.999999f : v;
            }
        }

        public static IRandomSource Random { get; set; } = new UnityRandomSource();

        /// <param name="kind">일반 공격 or 스킬 — selects which damage bonus applies; basic attacks also lifesteal.</param>
        public static DamageResult Hit(Combatant attacker, Combatant defender, float multiplier, HitKind kind = HitKind.Skill)
        {
            float now = Time.time;
            float accuracy = Accuracy(attacker, now);
            if (HitChance.Rolls(accuracy, Evasion(defender, now), Random))
            {
                defender.ReceiveDamage(DamageResult.Miss, attacker);
                return DamageResult.Miss;
            }
            if (attacker != null)
            {
                float bonus = kind == HitKind.Basic ? attacker.Stats.BasicAttackDamage : attacker.Stats.SkillDamage;
                if (attacker.SetEffects != null) bonus += attacker.SetEffects.OutgoingBonus(defender, kind);
                multiplier *= 1f + bonus;
            }
            var result = DamageCalculator.Calculate(EffectiveAttack(attacker, defender), EffectiveDefense(defender, now), multiplier, Random);
            float reduction = defender.Stats.DamageReduction + (defender.SetEffects != null ? defender.SetEffects.IncomingReduction() : 0f);
            result = Reduce(result, reduction);
            defender.ReceiveDamage(result, attacker);
            if (kind == HitKind.Skill && attacker != null && attacker.SetEffects != null) attacker.SetEffects.OnSkillHit(defender);
            if (kind == HitKind.Basic && attacker != null && !attacker.IsDead && attacker.Stats.Lifesteal > 0f && result.Amount > 0)
                attacker.Regenerate(result.Amount * attacker.Stats.Lifesteal);
            return result;
        }

        /// <summary>받는 피해 감소 (equipment), at least 1 damage left on a hit.</summary>
        public static DamageResult Reduce(DamageResult r, float reduction)
        {
            if (reduction <= 0f || r.Amount <= 0) return r;
            int amount = Mathf.Max(1, Mathf.RoundToInt(r.Amount * (1f - Mathf.Min(ItemStats.MaxDamageReduction, reduction))));
            return new DamageResult(amount, r.IsCritical, r.Absorbed, r.IsMiss);
        }

        /// <summary>명중: equipment rating (as a fraction) plus any 명중 buff.</summary>
        public static float Accuracy(Combatant c, float now) =>
            c == null ? 0f : c.Stats.Accuracy + c.Status.Magnitude(StatusKind.AccuracyUp, now);

        /// <summary>회피: equipment rating, 회피 buff, and monster evasion from data (by level).</summary>
        public static float Evasion(Combatant c, float now)
        {
            if (c == null) return 0f;
            float e = c.Stats.Evasion + c.Status.Magnitude(StatusKind.EvasionUp, now);
            if (c.Team == Team.Monster && c.Data != null) e += c.Data.EffectiveEvasion;
            return e;
        }

        /// <summary>Defender stats after 방어 buffs.</summary>
        public static CombatStats EffectiveDefense(Combatant defender, float now)
        {
            var stats = defender.Stats;
            stats.Defense *= 1f + defender.Status.Magnitude(StatusKind.DefenseUp, now);
            return stats;
        }

        /// <summary>Attacker stats after its own buffs and the defender's marks.</summary>
        public static CombatStats EffectiveAttack(Combatant attacker, Combatant defender)
        {
            float now = Time.time;
            var stats = attacker.Stats;
            stats.Attack *= (1f + attacker.Status.Magnitude(StatusKind.AttackUp, now)) *
                            (1f + attacker.Status.Magnitude(StatusKind.StrengthUp, now));
            if (defender != null && ReferenceEquals(defender.Status.Source(StatusKind.Mark, now), attacker))
                stats.CritChance += defender.Status.Magnitude(StatusKind.Mark, now);
            return stats;
        }

        /// <summary>Heal = healer attack × multiplier × healer heal power.</summary>
        public static int Heal(Combatant healer, Combatant target, float multiplier)
        {
            float amount = healer.Stats.Attack * multiplier * healer.HealPower;
            return target.Heal(amount, healer);
        }

        public static void ApplyStatus(SkillData skill, Combatant target, Combatant source)
        {
            if (skill.Status == StatusKind.None || target.IsDead) return;
            target.Status.Apply(skill.Status, Time.time, skill.StatusDuration, skill.StatusMagnitude, source);
        }

        public static Vector3 FlatDirection(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.zero;
        }
    }
}
