using System.Collections.Generic;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Items;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Runs the conditional top-tier set effects (GDD §7.4) for one character. PlayerProgression pushes the active
    /// effects after every stat recalculation; CombatService asks for the bonuses on each hit. Every number is
    /// multiplied by the set's grade scale (고급 1.0 … 신화 1.5).
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    public sealed class SetEffectController : MonoBehaviour
    {
        public const float LowHealthThreshold = 0.5f, LowHealthGuard = 0.08f;
        public const float ComboFuryBonus = 0.12f, ComboFuryDuration = 4f;
        /// <summary>별무리 예언 6세트: this many different skills within <see cref="SkillSequenceWindow"/> seconds → skill damage bonus.</summary>
        public const int SkillSequenceDistinct = 3;
        public const float SkillSequenceWindow = 6f;
        public const float StarAlignmentBonus = 0.12f;
        public const float TrapHunterBonus = 0.12f;
        public const float JudgementDamageRatio = 0.6f, JudgementBuff = 0.10f, JudgementDuration = 4f, JudgementRadius = 6f;
        public const int JudgementTargets = 2;
        /// <summary>Healing wells pulse often; the damage burst has its own short cooldown.</summary>
        public const float JudgementBurstCooldown = 1f;

        private readonly Dictionary<SetEffect, float> _active = new Dictionary<SetEffect, float>();
        private readonly Dictionary<int, float> _lastCastAt = new Dictionary<int, float>();
        private readonly List<Combatant> _hits = new List<Combatant>();
        private Combatant _self;
        private SkillCaster _caster;
        private float _furyUntil = float.NegativeInfinity, _judgementUntil = float.NegativeInfinity, _nextBurst;

        public bool Has(SetEffect effect) => _active.ContainsKey(effect);
        public float ScaleOf(SetEffect effect) => _active.TryGetValue(effect, out var s) ? s : 0f;
        public bool FuryActive => Time.time < _furyUntil;
        public bool JudgementActive => Time.time < _judgementUntil;

        private void Awake()
        {
            _self = GetComponent<Combatant>();
            _self.SetEffects = this;
            _caster = GetComponent<SkillCaster>();
        }

        private void OnEnable() => Combatant.AnyHealed += OnAnyHealed;

        private void OnDisable() => Combatant.AnyHealed -= OnAnyHealed;

        // The caster may be added after this component (PlayerProgression adds us in its Awake).
        private void Start()
        {
            if (_caster == null) _caster = GetComponent<SkillCaster>();
            if (_caster != null) _caster.SkillCast += OnSkillCast;
        }

        private void OnDestroy()
        {
            if (_caster != null) _caster.SkillCast -= OnSkillCast;
        }

        public void Apply(List<(SetEffect effect, float scale)> effects)
        {
            _active.Clear();
            if (effects == null) return;
            foreach (var (effect, scale) in effects) _active[effect] = scale;
        }

        /// <summary>Extra outgoing damage (added to the hit multiplier's bonus).</summary>
        public float OutgoingBonus(Combatant defender, HitKind kind)
        {
            float bonus = 0f;
            float now = Time.time;
            if (kind == HitKind.Basic && Has(SetEffect.ComboFury) && now < _furyUntil) bonus += ComboFuryBonus * ScaleOf(SetEffect.ComboFury);
            if (kind == HitKind.Skill && Has(SetEffect.StarAlignment) && SequenceActive)
                bonus += StarAlignmentBonus * ScaleOf(SetEffect.StarAlignment);
            if (Has(SetEffect.TrapHunter) && defender != null && ReferenceEquals(defender.Status.Source(StatusKind.Mark, now), _self))
                bonus += TrapHunterBonus * ScaleOf(SetEffect.TrapHunter);
            if (kind == HitKind.Skill && Has(SetEffect.Judgement) && now < _judgementUntil) bonus += JudgementBuff * ScaleOf(SetEffect.Judgement);
            return bonus;
        }

        /// <summary>Extra 받는 피해 감소 for this character right now.</summary>
        public float IncomingReduction() =>
            Has(SetEffect.LowHealthGuard) && _self.HealthFraction <= LowHealthThreshold ? LowHealthGuard * ScaleOf(SetEffect.LowHealthGuard) : 0f;

        /// <summary>샘지기: a skill hit on an enemy standing in one of our wells refreshes the judgement buff.</summary>
        public void OnSkillHit(Combatant defender)
        {
            if (!Has(SetEffect.Judgement) || defender == null || _caster == null) return;
            if (_caster.IsInsideOwnWell(defender.transform.position)) _judgementUntil = Time.time + JudgementDuration;
        }

        /// <summary>칼바람 춤사위 6세트: any skill cast opens 4 s of stronger basic attacks. 별무리 예언 6세트: remember each slot's last cast.</summary>
        private void OnSkillCast(int slot)
        {
            if (Has(SetEffect.ComboFury)) _furyUntil = Time.time + ComboFuryDuration;
            if (Has(SetEffect.StarAlignment)) _lastCastAt[slot] = Time.time;
        }

        /// <summary>별무리 예언 6세트: ≥ <see cref="SkillSequenceDistinct"/> different skill slots were cast within the last <see cref="SkillSequenceWindow"/> s.</summary>
        public bool SequenceActive
        {
            get
            {
                int distinct = 0;
                float now = Time.time;
                foreach (var at in _lastCastAt.Values)
                    if (now - at <= SkillSequenceWindow) distinct++;
                return distinct >= SkillSequenceDistinct;
            }
        }

        private void OnAnyHealed(Combatant target, int restored, Combatant source)
        {
            if (source != _self || restored <= 0 || target == null || target.Team != _self.Team || !Has(SetEffect.Judgement)) return;
            _judgementUntil = Time.time + JudgementDuration;
            if (Time.time < _nextBurst || _self.IsDead) return;
            _nextBurst = Time.time + JudgementBurstCooldown;

            int damage = Mathf.RoundToInt(restored * JudgementDamageRatio * ScaleOf(SetEffect.Judgement));
            if (damage <= 0) return;
            CombatantRegistry.FindEnemiesInRadius(_self, _self.transform.position, JudgementRadius, _hits);
            var me = _self.transform.position;
            _hits.Sort((a, b) => (a.transform.position - me).sqrMagnitude.CompareTo((b.transform.position - me).sqrMagnitude));
            for (int i = 0; i < _hits.Count && i < JudgementTargets; i++)
                _hits[i].ReceiveDamage(new DamageResult(damage, false), _self);
        }
    }
}
