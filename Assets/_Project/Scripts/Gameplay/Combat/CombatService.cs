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

        /// <summary>
        /// One hit with every 세부 능력치 (GDD §5.2): 일반공격/스킬 accuracy vs evasion, attack power, crit vs 치명타 저항,
        /// 방어력 (+일반/스킬) minus 방어력 무시 % and 관통, damage bonuses (kind, 피해량, 상태이상 대상, 보스, set), 받는 피해 감소
        /// (+일반/스킬), 극대화. Basic attacks also lifesteal.
        /// </summary>
        /// <param name="kind">일반 공격 or 스킬.</param>
        public static DamageResult Hit(Combatant attacker, Combatant defender, float multiplier, HitKind kind = HitKind.Skill)
        {
            // Blocked (마을 · 안전 구역): no damage, and no lifesteal or on-hit set effects either.
            if (Combatant.CombatBlocked(defender, attacker)) return DamageResult.Miss;
            float now = Time.time;
            bool basic = kind == HitKind.Basic;
            bool pvp = attacker != null && PvpRules.IsPvp(attacker.IsCharacter, defender.IsCharacter, attacker.Team == defender.Team);
            if (pvp)
            {
                attacker.MarkPvp();
                defender.MarkPvp();
            }
            var def = EffectiveDefense(defender, now);
            float accuracy = Accuracy(attacker, now) + (attacker == null ? 0f : basic ? attacker.Stats.BasicAccuracy : attacker.Stats.SkillAccuracy);
            float evasion = Evasion(defender, now) + (basic ? def.BasicEvasion : def.SkillEvasion);
            if (HitChance.Rolls(accuracy, evasion, Random))
            {
                defender.ReceiveDamage(DamageResult.Miss, attacker);
                return DamageResult.Miss;
            }

            var atk = attacker != null ? EffectiveAttack(attacker, defender) : CombatStats.Default;
            // 순례 단련: 공격력 · 방어력 +x% against field monsters only (never bosses, 레이드/던전 instances, PvP).
            if (attacker != null && attacker.IsCharacter && !defender.IsCharacter && defender.IsFieldMonster && !defender.IsBoss && attacker.TrainBonus > 0f)
                atk.Attack *= 1f + attacker.TrainBonus;
            if (attacker != null && !attacker.IsCharacter && attacker.IsFieldMonster && !attacker.IsBoss && defender.IsCharacter && defender.TrainBonus > 0f)
                def.Defense *= 1f + defender.TrainBonus;
            atk.Attack = Mathf.Max(0f, (atk.Attack + (basic ? atk.BasicAttackPower : atk.SkillAttackPower)) * (1f + (basic ? atk.BasicPowerBonus : atk.SkillPowerBonus)) * (1f - def.AttackIgnore)
                                       - (basic ? def.BasicAttackIgnore : def.SkillAttackIgnore));
            float resist = def.CritResist + (basic ? def.BasicCritResist : def.SkillCritResist);
            atk.CritChance = Mathf.Clamp(atk.CritChance + (basic ? atk.BasicCritChance : atk.SkillCritChance) - resist, 0f, Core.Growth.StatFormula.MaxCritChance);
            atk.CritMultiplier = Mathf.Max(1f, atk.CritMultiplier - def.CritDamageReduction);

            float ignore = Mathf.Min(ItemStats.MaxArmorIgnore, basic ? atk.BasicArmorIgnore : atk.SkillArmorIgnore);
            def.Defense = Mathf.Max(0f, (def.Defense + (basic ? def.BasicDefense : def.SkillDefense)) * (1f + (basic ? def.BasicDefenseBonus : def.SkillDefenseBonus)) * (1f - ignore)
                                        - atk.Penetration - (basic ? atk.BasicPenetration : atk.SkillPenetration));

            if (attacker != null)
            {
                float bonus = (basic ? atk.BasicAttackDamage : atk.SkillDamage) + atk.DamageBonus;
                if (atk.StatusTargetDamage > 0f && IsControlled(defender, now)) bonus += atk.StatusTargetDamage;
                if (atk.BossDamage > 0f && defender.IsBoss) bonus += atk.BossDamage;
                if (attacker.SetEffects != null) bonus += attacker.SetEffects.OutgoingBonus(defender, kind);
                multiplier *= 1f + bonus;
                if (pvp)
                    multiplier *= PvpRules.DamageScale(atk.PvpAttack, def.PvpDefense);
            }
            var result = DamageCalculator.Calculate(atk, def, multiplier, Random, 1f, attacker != null ? atk.Maximize : 0f);
            float reduction = def.DamageReduction + (basic ? def.BasicDamageReduction : def.SkillDamageReduction)
                              + (defender.SetEffects != null ? defender.SetEffects.IncomingReduction() : 0f);
            result = Reduce(result, reduction);
            defender.ReceiveDamage(result, attacker);
            if (!basic && attacker != null && attacker.SetEffects != null) attacker.SetEffects.OnSkillHit(defender);
            if (basic && attacker != null && !attacker.IsDead && attacker.Stats.Lifesteal > 0f && result.Amount > 0)
                attacker.Regenerate(result.Amount * attacker.Stats.Lifesteal);
            return result;
        }

        /// <summary>Stunned, rooted or slowed (상태이상 대상).</summary>
        public static bool IsControlled(Combatant c, float now) =>
            c != null && (c.Status.Has(StatusKind.Stun, now) || c.Status.Has(StatusKind.Root, now) || c.Status.Has(StatusKind.Slow, now));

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
            stats.CritChance += attacker.Status.Magnitude(StatusKind.CritUp, now);
            if (defender != null && ReferenceEquals(defender.Status.Source(StatusKind.Mark, now), attacker))
                stats.CritChance += defender.Status.Magnitude(StatusKind.Mark, now);
            return stats;
        }

        /// <summary>Heal = healer attack × multiplier × healer heal power.</summary>
        public static int Heal(Combatant healer, Combatant target, float multiplier)
        {
            float amount = healer.Stats.Attack * multiplier * healer.HealPower * HealScale(healer);
            return target.Heal(amount, healer);
        }

        /// <summary>샘지기 1차 각성: 회복량 +15% (skills and wells, not potions).</summary>
        public static float HealScale(Combatant healer) => healer != null && healer.Awakening != null ? healer.Awakening.HealScale : 1f;

        /// <summary>
        /// Applies a skill's status. 기절·속박·둔화 can be resisted (target 상태이상 저항 − source 상태이상 적중률) and are
        /// shortened by 상태이상 지속시간 감소. Marks and buffs always land.
        /// </summary>
        public static void ApplyStatus(SkillData skill, Combatant target, Combatant source)
        {
            if (skill.Status == StatusKind.None || target.IsDead) return;
            if (Combatant.PvpBlocked(source, target)) return; // 안전 구역: no PvP 상태이상 either
            if (skill.Status == StatusKind.Taunt && target.IsCharacter) return; // 도발 is PvE only
            bool knockback = skill.Status == StatusKind.Knockback;
            if (knockback && (target.IsBoss || target == source)) return; // 레이드 보스 immune
            float duration = skill.StatusDuration;
            if (skill.Status == StatusKind.Mark && source != null && source.Awakening != null) duration += source.Awakening.MarkExtension;
            bool control = knockback || skill.Status == StatusKind.Stun || skill.Status == StatusKind.Root || skill.Status == StatusKind.Slow;
            if (control && target != source)
            {
                float resist = target.Stats.StatusResist - (source != null ? source.Stats.StatusHit : 0f);
                if (resist > 0f && Random.NextFloat() < Mathf.Min(1f, resist)) return;
                duration *= 1f - Mathf.Min(ItemStats.MaxStatusDurationReduction, target.Stats.StatusDurationReduction);
            }
            if (knockback)
            {
                KnockbackMotion.Begin(target, source, skill.StatusMagnitude);
                return;
            }
            target.Status.Apply(skill.Status, Time.time, duration, skill.StatusMagnitude, source);
        }

        /// <summary>Basic-attack interval after 공격 속도 증가.</summary>
        public static float AttackInterval(Combatant c) =>
            c.Stats.AttackInterval / (1f + Mathf.Max(0f, c.Status.Magnitude(StatusKind.AttackSpeedUp, Time.time)) +
                                      (c.Awakening != null ? c.Awakening.AttackSpeedBonus : 0f));

        public static Vector3 FlatDirection(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.zero;
        }
    }
}
