using System;
using ProjectJ.Core.Cosmetics;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Bridges Core growth rules to the player: EXP from kills, level-ups (stats grow automatically), derived combat stats.
    /// The <see cref="CharacterProgress"/> object is owned by the bootstrap so it survives class switches/respawns.
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    public sealed class PlayerProgression : MonoBehaviour
    {
        /// <summary>(new level) — raised once per level gained.</summary>
        public event Action<int> LevelUp;
        /// <summary>Raised whenever level, EXP, skills or equipment change.</summary>
        public event Action Changed;

        private Combatant _self;

        /// <summary>Raid companions use progression for stats/unlocks only.</summary>
        public bool EarnsExp = true;

        /// <summary>When on, skills above level 1 also need their skill book (스킬서) to be learned.</summary>
        public bool RequireSkillBooks;

        public float MaxMana { get; private set; } = 50f;
        /// <summary>자연 MP 재생 per pulse (every <see cref="StatFormula.ManaRegenInterval"/> s).</summary>
        public float ManaRegen { get; private set; } = 30f;

        public ClassData Class { get; private set; }
        public CharacterProgress Progress { get; private set; } = new CharacterProgress();
        public ClassGrowthProfile Profile { get; private set; }
        /// <summary>Equipment + set bonuses currently applied (for the stat window).</summary>
        public StatBonus Bonus { get; private set; }
        public EquipmentSet Equipment { get; private set; } = new EquipmentSet();
        public int Level => Progress.Level;

        /// <summary>외형 보관함 (costumes · mount · pet stats); null for raid companions.</summary>
        public CosmeticCollection Cosmetics { get; private set; }
        /// <summary>(pet name, new level) — the worn pet leveled up.</summary>
        public event Action<string, int> PetLevelUp;
        private string _cosmeticKey;

        /// <summary>Hooks the account's 외형 보관함; worn looks add their stats. Call before or after <see cref="Setup"/>.</summary>
        public void SetCosmetics(CosmeticCollection cosmetics)
        {
            if (Cosmetics != null) Cosmetics.Changed -= OnCosmeticsChanged;
            Cosmetics = cosmetics;
            if (Cosmetics != null) Cosmetics.Changed += OnCosmeticsChanged;
            _cosmeticKey = null;
            if (Class != null) OnCosmeticsChanged();
        }

        /// <summary>Recomputes stats only when what is worn (or the pet's level) changed — pet EXP ticks every kill.</summary>
        private void OnCosmeticsChanged()
        {
            string key = CosmeticKey();
            if (key == _cosmeticKey) return;
            _cosmeticKey = key;
            if (Class == null) return;
            Recalculate(); // SetStats keeps the HP fraction
            Changed?.Invoke();
        }

        private string CosmeticKey()
        {
            var c = Cosmetics;
            if (c == null) return "";
            var pet = c.Equipped(CosmeticKind.Pet);
            return $"{c.WeaponCostume}/{c.BodyCostume}/{c.Mount}/{c.Pet}:{pet?.DefId}:{pet?.Level}";
        }

        private SetEffectController _setEffects;
        private AwakeningController _awakening;

        private void Awake()
        {
            _self = GetComponent<Combatant>();
            _setEffects = GetComponent<SetEffectController>();
            if (_setEffects == null) _setEffects = gameObject.AddComponent<SetEffectController>();
            _awakening = GetComponent<AwakeningController>();
            if (_awakening == null) _awakening = gameObject.AddComponent<AwakeningController>();
        }

        /// <summary>Completes 각성 <paramref name="stage"/> (the next one, at its level): stats, 패시브, 스킬, 칭호 · 오라.</summary>
        public bool Awaken(int stage)
        {
            if (Class == null || stage != AwakeningRules.PendingStage(Progress)) return false;
            Progress.Awakening = stage;
            Recalculate();
            _self.HealToFull();
            Changed?.Invoke();
            return true;
        }

        /// <summary>순례 단련: buys the next 단계 with <paramref name="bag"/> gold (field-only bonus, see <see cref="PilgrimTraining"/>).</summary>
        public TrainResult Train(Inventory bag)
        {
            if (Class == null) return TrainResult.LevelTooLow;
            var result = PilgrimTraining.TryTrain(Progress, bag);
            if (result != TrainResult.Trained) return result;
            _self.SetFieldTraining(Progress.Training);
            Changed?.Invoke();
            return result;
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

        public void GainExp(long amount)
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

        private void OnDestroy()
        {
            if (Equipment != null) Equipment.Changed -= OnEquipmentChanged;
            if (Cosmetics != null) Cosmetics.Changed -= OnCosmeticsChanged;
        }

        private void OnEquipmentChanged()
        {
            Recalculate();
            Changed?.Invoke();
        }

        // ---------- 스킬 HUD 배치 · 자동 사용 (스킬 창) ----------

        /// <summary>Number of skill buttons on the HUD.</summary>
        public const int HotbarSize = 5;

        /// <summary>Raised when the HUD layout or a 자동 사용 switch changes.</summary>
        public event Action SkillLayoutChanged;

        private int SkillCount => Class != null && Class.Skills != null ? Class.Skills.Length : 0;

        private int IndexOf(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return -1;
            for (int i = 0; i < SkillCount; i++)
                if (Class.Skills[i] != null && Class.Skills[i].Id == skillId) return i;
            return -1;
        }

        /// <summary>Skill index (into the class skill list) on HUD slot <paramref name="slot"/>, or −1 if empty.</summary>
        public int HotbarSkill(int slot)
        {
            if (slot < 0 || slot >= HotbarSize) return -1;
            var bar = Progress.Hotbar;
            if (bar == null || bar.Count == 0) return slot < SkillCount ? slot : -1; // default: the first five skills
            return slot < bar.Count ? IndexOf(bar[slot]) : -1;
        }

        /// <summary>HUD slot holding skill <paramref name="skillIndex"/>, or −1 when it isn't on the HUD.</summary>
        public int HotbarSlotOf(int skillIndex)
        {
            for (int s = 0; s < HotbarSize; s++)
                if (HotbarSkill(s) == skillIndex && skillIndex >= 0) return s;
            return -1;
        }

        public bool IsOnHotbar(int skillIndex) => HotbarSlotOf(skillIndex) >= 0;

        /// <summary>
        /// Puts skill <paramref name="skillIndex"/> on HUD slot <paramref name="slot"/>. A skill already on the HUD swaps places
        /// with the slot's skill; a skill from outside the HUD pushes the slot's skill off the HUD.
        /// </summary>
        public void SetHotbar(int slot, int skillIndex)
        {
            if (slot < 0 || slot >= HotbarSize || skillIndex < 0 || skillIndex >= SkillCount) return;
            var ids = CurrentHotbarIds();
            string id = Class.Skills[skillIndex].Id;
            int from = Array.IndexOf(ids, id);
            if (from == slot) return;
            if (from >= 0) ids[from] = ids[slot]; // swap
            ids[slot] = id;
            SaveHotbar(ids);
        }

        /// <summary>Empties HUD slot <paramref name="slot"/> (the skill keeps working through 자동 사용).</summary>
        public void ClearHotbar(int slot)
        {
            if (slot < 0 || slot >= HotbarSize) return;
            var ids = CurrentHotbarIds();
            ids[slot] = "";
            SaveHotbar(ids);
        }

        private string[] CurrentHotbarIds()
        {
            var ids = new string[HotbarSize];
            for (int s = 0; s < HotbarSize; s++)
            {
                int i = HotbarSkill(s);
                ids[s] = i >= 0 ? Class.Skills[i].Id : "";
            }
            return ids;
        }

        private void SaveHotbar(string[] ids)
        {
            Progress.Hotbar = new System.Collections.Generic.List<string>(ids);
            SkillLayoutChanged?.Invoke();
            Changed?.Invoke();
        }

        /// <summary>자동 사용 switch of skill <paramref name="skillIndex"/> (on unless turned off in the 스킬 window).</summary>
        public bool AutoUse(int skillIndex)
        {
            if (skillIndex < 0 || skillIndex >= SkillCount || Class.Skills[skillIndex] == null) return false;
            return Progress.AutoOff == null || !Progress.AutoOff.Contains(Class.Skills[skillIndex].Id);
        }

        public void SetAutoUse(int skillIndex, bool on)
        {
            if (skillIndex < 0 || skillIndex >= SkillCount || Class.Skills[skillIndex] == null) return;
            if (Progress.AutoOff == null) Progress.AutoOff = new System.Collections.Generic.List<string>();
            string id = Class.Skills[skillIndex].Id;
            bool changed = on ? Progress.AutoOff.Remove(id) : !Progress.AutoOff.Contains(id);
            if (!on && changed) Progress.AutoOff.Add(id);
            if (!changed) return;
            SkillLayoutChanged?.Invoke();
            Changed?.Invoke();
        }

        /// <summary>
        /// Should auto-combat cast skill <paramref name="skillIndex"/>? HUD 밖 skills: whenever 자동 사용 is on (any mode).
        /// HUD skills: only in AUTO mode (<paramref name="autoMode"/>) and with 자동 사용 on.
        /// </summary>
        public bool ShouldAutoCast(int skillIndex, bool autoMode) => AutoUse(skillIndex) && (autoMode || !IsOnHotbar(skillIndex));

        public bool IsUnlocked(SkillData skill) => MeetsLevel(skill) && IsLearned(skill);

        /// <summary>Level requirement met, or waived (<see cref="CharacterProgress.LevelExempt"/>).</summary>
        public bool MeetsLevel(SkillData skill) => skill != null && Progress.MeetsLevel(skill.Id, skill.UnlockLevel);

        /// <summary>Level-1 skills are innate; others need their book when <see cref="RequireSkillBooks"/> is on.</summary>
        public bool IsLearned(SkillData skill)
        {
            if (skill == null) return false;
            if (skill.IsAwakening) return Awakened(skill); // 각성 스킬: no book, the saved 각성 단계 decides
            return !RequireSkillBooks || skill.UnlockLevel <= 1 || Progress.Knows(skill.Id);
        }

        /// <summary>The saved 각성 단계 reaches the skill's <see cref="SkillData.AwakeningStage"/> (always true for normal skills).</summary>
        public bool Awakened(SkillData skill) => skill != null && Progress.Awakening >= skill.AwakeningStage;

        /// <summary>Learns a skill book for this character. False if already known.</summary>
        public bool Learn(SkillData skill)
        {
            if (skill == null || !Progress.Learn(skill.Id)) return false;
            Changed?.Invoke();
            return true;
        }

        private void Recalculate()
        {
            var bonus = Equipment.ComputeBonus();
            Cosmetics?.AddBonusTo(ref bonus);
            _cosmeticKey = CosmeticKey();
            Bonus = bonus;
            var stats = StatFormula.Derive(Profile, Progress.Level, bonus);
            AwakeningCatalog.ApplyStats(ref stats, Class.Id, Progress.Awakening);
            _self.SetStats(stats);
            _self.SetClassBalance(Class.Id, Progress.Level);
            _self.SetFieldTraining(Progress.Training);
            if (_awakening != null) _awakening.Apply(Class.Id, Progress.Awakening);
            _self.HealPower = StatFormula.HealPower(Profile, Progress.Level, bonus);
            MaxMana = StatFormula.MaxMana(Profile, Progress.Level, bonus);
            ManaRegen = StatFormula.ManaRegen(Progress.Level) + bonus[ItemStat.MpRegenFlat]; // + MP 자연 회복량 (코스튬)
            if (_setEffects != null) _setEffects.Apply(ItemSets.ActiveEffects(Equipment.Slots));
        }

        private void OnAnyDied(Combatant victim, Combatant killer)
        {
            if (!EarnsExp || killer != _self || victim == null || victim.Data == null) return;
            if (victim.IsCharacter) return; // 플레이어(적대 · 호의) 처치는 경험치 없음 — 몬스터만
            int exp = ExpReward.Scale(victim.Data.ExpReward, victim.Data.Level, Progress.Level);
            long earned = (long)System.Math.Round(exp * (1.0 + Mathf.Max(0f, _self.Stats.ExpGain)), System.MidpointRounding.AwayFromZero);
            GainExp(earned); // pets don't learn from kills — they only follow; pet EXP comes from items (펫 경험치 던전)
        }

        /// <summary>Gives the worn pet EXP (pet EXP items — kills give the pet nothing).</summary>
        public void GivePetExp(int amount)
        {
            var pet = Cosmetics?.Equipped(CosmeticKind.Pet);
            if (pet == null) return;
            if (Cosmetics.GainPetExp(amount) > 0) PetLevelUp?.Invoke(pet.Def.Name, pet.Level);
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
