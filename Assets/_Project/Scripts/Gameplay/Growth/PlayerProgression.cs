using System;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Bridges Core growth rules to the player: EXP from kills, level-ups, stat points, derived combat stats.
    /// The <see cref="CharacterProgress"/> object is owned by the bootstrap so it survives class switches/respawns.
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    public sealed class PlayerProgression : MonoBehaviour
    {
        /// <summary>(new level) — raised once per level gained.</summary>
        public event Action<int> LevelUp;
        /// <summary>Raised whenever level, EXP or stat points change.</summary>
        public event Action Changed;

        private Combatant _self;

        /// <summary>Raid companions use progression for stats/unlocks only.</summary>
        public bool EarnsExp = true;

        /// <summary>When on, skills above level 1 also need their skill book (스킬서) to be learned.</summary>
        public bool RequireSkillBooks;

        public float MaxMana { get; private set; } = 50f;
        public float ManaRegen { get; private set; } = 2f;

        public ClassData Class { get; private set; }
        public CharacterProgress Progress { get; private set; } = new CharacterProgress();
        public ClassGrowthProfile Profile { get; private set; }
        /// <summary>Primary stats from growth only (base + level + allocated points).</summary>
        public PrimaryStats Primary { get; private set; }
        /// <summary>Primary stats including equipment.</summary>
        public PrimaryStats TotalPrimary { get; private set; }
        public EquipmentSet Equipment { get; private set; } = new EquipmentSet();
        public int Level => Progress.Level;

        private SetEffectController _setEffects;

        private void Awake()
        {
            _self = GetComponent<Combatant>();
            _setEffects = GetComponent<SetEffectController>();
            if (_setEffects == null) _setEffects = gameObject.AddComponent<SetEffectController>();
        }

        private void OnEnable() => Combatant.AnyDied += OnAnyDied;
        private void OnDisable() => Combatant.AnyDied -= OnAnyDied;

        public void Setup(ClassData classData, CharacterProgress progress, EquipmentSet equipment = null)
        {
            if (_self == null) _self = GetComponent<Combatant>();
            if (Equipment != null) Equipment.Changed -= OnEquipmentChanged;
            Class = classData;
            Progress = progress ?? new CharacterProgress();
            Equipment = equipment ?? new EquipmentSet();
            Equipment.Changed += OnEquipmentChanged;
            Profile = classData.ToProfile();
            Recalculate();
            _self.HealToFull();
        }

        public void GainExp(int amount)
        {
            int before = Progress.Level;
            int gained = Progress.AddExp(amount);
            if (gained > 0)
            {
                Recalculate();
                _self.HealToFull();
                if (TryGetComponent<SkillCaster>(out var caster)) caster.RefillMana();
                for (int lv = before + 1; lv <= Progress.Level; lv++) LevelUp?.Invoke(lv);
                LevelUpEffect();
            }
            Changed?.Invoke();
        }

        public bool TryAllocate(PrimaryStat stat)
        {
            if (!Progress.TryAllocate(stat)) return false;
            Recalculate();
            Changed?.Invoke();
            return true;
        }

        public void ResetAllocation()
        {
            Progress.ResetAllocation();
            Recalculate();
            Changed?.Invoke();
        }

        private void OnDestroy()
        {
            if (Equipment != null) Equipment.Changed -= OnEquipmentChanged;
        }

        private void OnEquipmentChanged()
        {
            Recalculate();
            Changed?.Invoke();
        }

        public bool IsUnlocked(SkillData skill) => skill != null && Progress.Level >= skill.UnlockLevel && IsLearned(skill);

        /// <summary>Level-1 skills are innate; others need their book when <see cref="RequireSkillBooks"/> is on.</summary>
        public bool IsLearned(SkillData skill) =>
            skill != null && (!RequireSkillBooks || skill.UnlockLevel <= 1 || Progress.Knows(skill.Id));

        /// <summary>Learns a skill book for this character. False if already known.</summary>
        public bool Learn(SkillData skill)
        {
            if (skill == null || !Progress.Learn(skill.Id)) return false;
            Changed?.Invoke();
            return true;
        }

        private void Recalculate()
        {
            Primary = StatFormula.PrimaryAt(Profile, Progress.Level, Progress.Allocated);
            var bonus = Equipment.ComputeBonus();
            TotalPrimary = Primary + bonus.Primary;
            _self.SetStats(StatFormula.Derive(Profile, Progress.Level, Primary, bonus));
            _self.HealPower = StatFormula.HealPower(TotalPrimary);
            MaxMana = StatFormula.MaxMana(Progress.Level, TotalPrimary);
            ManaRegen = StatFormula.ManaRegen(MaxMana, TotalPrimary);
            if (_setEffects != null) _setEffects.Apply(ItemSets.ActiveEffects(Equipment.Slots));
        }

        private void OnAnyDied(Combatant victim, Combatant killer)
        {
            if (!EarnsExp || killer != _self || victim == null || victim.Data == null) return;
            GainExp(ExpReward.Scale(victim.Data.ExpReward, victim.Data.Level, Progress.Level));
        }

        private void LevelUpEffect()
        {
            var gold = new Color(1f, 0.85f, 0.35f);
            GroundEffect.Spawn(transform.position, 3.2f, gold, 0.9f);
            GroundEffect.Spawn(transform.position, 1.6f, gold, 0.6f, PlaceholderSprites.SoftCircle);
            DamageNumberSpawner.ShowText(transform.position + Vector3.up * 0.6f, "LEVEL UP!", gold, 1.4f);
        }
    }
}
