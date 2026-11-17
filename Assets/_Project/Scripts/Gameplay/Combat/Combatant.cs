using System;
using ProjectJ.Core.Combat;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    public enum Team
    {
        Player,
        Monster,
    }

    /// <summary>Health, team and stats for anything that can fight. Controllers drive it; views listen to it.</summary>
    [DisallowMultipleComponent]
    public sealed class Combatant : MonoBehaviour
    {
        /// <summary>Raised for every hit on any combatant (target, result, source). Used by damage numbers.</summary>
        public static event Action<Combatant, DamageResult, Combatant> AnyDamaged;

        public event Action<DamageResult, Combatant> Damaged;
        public event Action Died;
        public event Action Revived;
        /// <summary>Raised when this combatant performs a basic attack or skill (for presentation).</summary>
        public event Action Attacked;

        [SerializeField] private CharacterData _data;
        [SerializeField] private Team _team;

        public CharacterData Data => _data;
        public Team Team => _team;
        public CombatStats Stats { get; private set; } = CombatStats.Default;
        public float Health { get; private set; }
        public bool IsDead => Health <= 0f;
        public float HealthFraction => Stats.MaxHealth <= 0f ? 0f : Mathf.Clamp01(Health / Stats.MaxHealth);

        /// <summary>World-space facing on the XZ plane. Set by controllers, read by views.</summary>
        public Vector3 Facing { get; set; } = Vector3.back;
        public bool IsMoving { get; set; }

        public void Initialize(CharacterData data, Team team)
        {
            _data = data;
            _team = team;
            Stats = data != null ? data.Stats : CombatStats.Default;
            Health = Stats.MaxHealth;
        }

        private void Awake()
        {
            if (Health <= 0f && _data != null) Initialize(_data, _team);
        }

        private void OnEnable() => CombatantRegistry.Register(this);
        private void OnDisable() => CombatantRegistry.Unregister(this);

        public bool IsEnemyOf(Combatant other) => other != null && other != this && other._team != _team;

        public void ReceiveDamage(DamageResult result, Combatant source)
        {
            if (IsDead) return;
            Health = Mathf.Max(0f, Health - result.Amount);
            Damaged?.Invoke(result, source);
            AnyDamaged?.Invoke(this, result, source);
            if (IsDead) Died?.Invoke();
        }

        public void HealToFull()
        {
            if (IsDead) return;
            Health = Stats.MaxHealth;
        }

        public void Revive()
        {
            Health = Stats.MaxHealth;
            Revived?.Invoke();
        }

        public void NotifyAttacked() => Attacked?.Invoke();
    }
}
