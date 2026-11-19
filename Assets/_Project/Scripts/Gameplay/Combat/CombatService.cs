using ProjectJ.Core.Combat;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Applies Core damage math to scene combatants, including status modifiers.</summary>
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

        public static DamageResult Hit(Combatant attacker, Combatant defender, float multiplier)
        {
            float now = Time.time;
            float accuracy = attacker != null ? attacker.Status.Magnitude(StatusKind.AccuracyUp, now) : 0f;
            if (HitChance.Rolls(accuracy, Evasion(defender, now), Random))
            {
                defender.ReceiveDamage(DamageResult.Miss, attacker);
                return DamageResult.Miss;
            }
            var result = DamageCalculator.Calculate(EffectiveAttack(attacker, defender), EffectiveDefense(defender, now), multiplier, Random);
            defender.ReceiveDamage(result, attacker);
            return result;
        }

        /// <summary>Monster evasion from data (by level) plus any 회피 buff.</summary>
        public static float Evasion(Combatant c, float now)
        {
            if (c == null) return 0f;
            float e = c.Status.Magnitude(StatusKind.EvasionUp, now);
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
