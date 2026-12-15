using System;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    public enum Team
    {
        Player,
        Monster,
        /// <summary>적대 플레이어 (another side): enemies of the player's side and of monsters.</summary>
        Rival,
    }

    /// <summary>Health, team, stats, statuses and shield for anything that can fight. Controllers drive it; views listen to it.</summary>
    [DisallowMultipleComponent]
    public sealed class Combatant : MonoBehaviour
    {
        /// <summary>Raised for every hit on any combatant (target, result after shields, source). Used by damage numbers.</summary>
        public static event Action<Combatant, DamageResult, Combatant> AnyDamaged;
        /// <summary>Raised for every heal (target, amount actually restored, source).</summary>
        public static event Action<Combatant, int, Combatant> AnyHealed;
        /// <summary>Raised when any combatant dies (victim, killer — may be null).</summary>
        public static event Action<Combatant, Combatant> AnyDied;

        public event Action<DamageResult, Combatant> Damaged;
        public event Action Died;
        public event Action Revived;
        /// <summary>Raised when this combatant performs a basic attack or skill (for presentation).</summary>
        public event Action Attacked;
        /// <summary>Raised after <see cref="SetStats"/> (level up, class change).</summary>
        public event Action StatsChanged;

        [SerializeField] private CharacterData _data;
        [SerializeField] private Team _team;

        public CharacterData Data => _data;
        public Team Team => _team;
        public CombatStats Stats { get; private set; } = CombatStats.Default;

        /// <summary>Conditional set effects of this character (players only; null otherwise).</summary>
        public SetEffectController SetEffects { get; set; }
        /// <summary>각성 패시브 of this character (players only; null otherwise).</summary>
        public AwakeningController Awakening { get; set; }
        /// <summary>True while 반사 damage is being dealt (a 반격 must not answer it).</summary>
        public static bool IsReflecting => _reflecting;
        public float Health { get; private set; }
        public bool IsDead => Health <= 0f;
        public float HealthFraction => Stats.MaxHealth <= 0f ? 0f : Mathf.Clamp01(Health / Stats.MaxHealth);

        public StatusSet Status { get; } = new StatusSet();
        public ShieldPool Shield { get; } = new ShieldPool();
        public float ShieldAmount => Shield.Current(Time.time);

        /// <summary>Multiplier on heals this combatant casts (샘지기 정신 scaling). Set by progression.</summary>
        public float HealPower { get; set; } = 1f;
        /// <summary>Multiplier on max-HP raid pattern damage (레이드 압도: set per raid from 전투력, 1 = full damage).</summary>
        public float HazardDamageScale { get; set; } = 1f;
        /// <summary>Raid boss (보스 피해 증가 applies).</summary>
        public bool IsBoss { get; set; }
        /// <summary>Spawned by the field MonsterSpawner (not raid/dungeon/trial instances): only these receive 순례 단련 effects.</summary>
        public bool IsFieldMonster { get; set; }

        /// <summary>World-space facing on the XZ plane. Set by controllers, read by views.</summary>
        public Vector3 Facing { get; set; } = Vector3.back;
        public bool IsMoving { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AnyDamaged = null;
            AnyHealed = null;
            AnyDied = null;
        }

        public void Initialize(CharacterData data, Team team)
        {
            _data = data;
            _team = team;
            Stats = data != null ? data.Stats : CombatStats.Default;
            Health = Stats.MaxHealth;
        }

        /// <summary>Replaces combat stats, keeping the current health fraction.</summary>
        public void SetStats(CombatStats stats)
        {
            float fraction = HealthFraction;
            bool dead = IsDead;
            Stats = stats;
            Health = dead ? 0f : Mathf.Max(1f, stats.MaxHealth * fraction);
            StatsChanged?.Invoke();
        }

        private float _monsterDamage = 1f;
        private float _bossClassDamage = 1f;
        private float _pvpSustain = 1f;
        private float _pvpDamage = 1f;
        private float _pvpUntil;
        private float _trainBonus;
        private float _trainHpScale = 1f;

        /// <summary>순례 단련 bonus (0.1 = +10%) to 공격력 and 방어력 — field monsters only (see <see cref="PilgrimTraining"/>).</summary>
        public float TrainBonus => _trainBonus;

        /// <summary>Characters only: 순례 단련 <paramref name="steps"/>. Applies to non-boss monsters, never to bosses, 레이드 or PvP.</summary>
        public void SetFieldTraining(int steps)
        {
            _trainBonus = PilgrimTraining.Bonus(steps);
            _trainHpScale = PilgrimTraining.HpDamageScale(steps);
        }

        /// <summary>Characters only: sets the <see cref="ClassBalance"/> multipliers for this class and level.</summary>
        public void SetClassBalance(ClassId cls, int level)
        {
            _pvpDamage = ClassBalance.PvpDamageScale(cls);
            _monsterDamage = ClassBalance.MonsterDamage(cls, level, boss: false);
            _bossClassDamage = ClassBalance.MonsterDamage(cls, level, boss: true);
            _pvpSustain = ClassBalance.PvpSustainScale(cls);
        }

        public bool InPvp => Time.time < _pvpUntil;

        /// <summary>A hit was exchanged with an enemy character. A 보호막 raised before the fight is cut on entry.</summary>
        public void MarkPvp()
        {
            if (!InPvp) Shield.Scale(_pvpSustain, Time.time);
            _pvpUntil = Time.time + ClassBalance.PvpSeconds;
        }

        /// <summary>Multiplier on healing/보호막 from <paramref name="source"/> to this combatant.</summary>
        private float SustainScale(Combatant source) => source != null && (InPvp || source.InPvp) ? source._pvpSustain : 1f;

        /// <summary>Raises a 보호막. Returns the amount actually added.</summary>
        public float AddShield(float amount, float duration)
        {
            amount *= SustainScale(this);
            Shield.Add(amount, Time.time, duration);
            return amount;
        }

        private void Awake()
        {
            if (Health <= 0f && _data != null) Initialize(_data, _team);
        }

        private void OnEnable() => CombatantRegistry.Register(this);
        private void OnDisable() => CombatantRegistry.Unregister(this);

        public bool IsEnemyOf(Combatant other) => other != null && other != this && other._team != _team;
        public bool IsAllyOf(Combatant other) => other != null && other._team == _team;
        /// <summary>A character (player, 동료, 다른 플레이어) rather than a monster: PvP applies between characters of different sides.</summary>
        public bool IsCharacter => _team != Team.Monster;

        /// <summary>True when a hit from <paramref name="b"/> on <paramref name="a"/> does nothing: town rule or 구역 등급.</summary>
        public static bool CombatBlocked(Combatant a, Combatant b) => SafeZone.IsSafe(a) || SafeZone.IsSafe(b) || PvpBlocked(a, b);

        /// <summary>
        /// True when this death was dealt by a character of another side (set before <see cref="Died"/>, kept until the next
        /// death). Recorded for every combatant, monsters killed by players included: it is not a reward check. 명예 must
        /// also test that the victim is a 적대 <see cref="FieldPlayer"/> and who the killer was. Last hit decides.
        /// </summary>
        public bool KilledByPlayer { get; private set; }
        /// <summary><see cref="FieldPlayer.Id"/> of that player (null for PvE deaths).</summary>
        public string KillerPlayerId { get; private set; }

        /// <summary>
        /// 구역 등급: players of different sides can't fight when either stands in a 안전 구역
        /// (<see cref="HuntingGrounds.InPvpArea"/>). Separate from the town rule (<see cref="SafeZone"/>).
        /// </summary>
        public static bool PvpBlocked(Combatant a, Combatant b) =>
            a != null && b != null && PvpRules.IsPvp(a.IsCharacter, b.IsCharacter, a._team == b._team) &&
            (!HuntingGrounds.InPvpArea(a.transform.position) || !HuntingGrounds.InPvpArea(b.transform.position) ||
             (PrototypeBootstrap.Instance != null && PrototypeBootstrap.Instance.IsPvpProtected(a, b)));

        public bool CanMove => !IsDead && Status.CanMove(Time.time);
        public bool CanAct => !IsDead && Status.CanAct(Time.time);
        public float SpeedFactor => Status.SpeedFactor(Time.time);

        private static bool _reflecting;

        /// <param name="reducible">false for 즉사: skips 피해 감소 (각성 스킬).</param>
        public void ReceiveDamage(DamageResult result, Combatant source, bool reducible = true)
        {
            if (IsDead) return;
            // Town rule: no combat inside a safe zone, in either direction.
            if (CombatBlocked(this, source)) return;
            if (result.IsMiss)
            {
                // Dodged: listeners still hear about it ("MISS" popup), nothing else changes.
                Damaged?.Invoke(result, source);
                AnyDamaged?.Invoke(this, result, source);
                return;
            }
            float now = Time.time;
            int incoming = result.Amount;
            if (!IsCharacter && source != null && source.IsCharacter && incoming > 0)
                incoming = Mathf.RoundToInt(incoming * (IsBoss ? source._bossClassDamage : source._monsterDamage));
            else if (reducible && IsCharacter && source != null && source.IsCharacter && IsEnemyOf(source) && source._pvpDamage != 1f && incoming > 0)
                incoming = Mathf.Max(1, Mathf.RoundToInt(incoming * source._pvpDamage));
            else if (reducible && IsCharacter && source != null && !source.IsCharacter && source.IsFieldMonster && !source.IsBoss && _trainHpScale < 1f && incoming > 0)
                incoming = Mathf.Max(1, Mathf.RoundToInt(incoming * _trainHpScale)); // 순례 단련 최대 HP: field monsters only
            float down = reducible ? Status.Magnitude(StatusKind.DamageDown, now) : 0f;
            if (reducible && Awakening != null) down = 1f - (1f - down) * (1f - Awakening.IncomingReduction());
            if (down > 0f && incoming > 0) incoming = Mathf.Max(1, Mathf.RoundToInt(incoming * (1f - Mathf.Min(0.9f, down))));
            int amount = Shield.Absorb(incoming, now);
            float reflect = Status.Magnitude(StatusKind.Reflect, now); // read before a death clears the statuses
            var applied = new DamageResult(amount, result.IsCritical, incoming - amount);
            Health = Mathf.Max(0f, Health - amount);
            Damaged?.Invoke(applied, source);
            AnyDamaged?.Invoke(this, applied, source);
            if (!IsDead)
            {
                ReflectBack(amount, reflect, source);
                return;
            }
            Status.Clear();
            Shield.Clear();
            // Decided before anyone hears of the death, so every Died listener reads the same answer.
            KilledByPlayer = source != null && source.IsCharacter && IsEnemyOf(source);
            var opponent = KilledByPlayer ? source.GetComponent<FieldPlayer>() : null;
            KillerPlayerId = opponent != null ? opponent.Id : null;
            Died?.Invoke();
            AnyDied?.Invoke(this, source);
            ReflectBack(amount, reflect, source);
        }

        /// <summary>반사: returns <paramref name="fraction"/> of the damage taken to an enemy attacker (never reflected again).</summary>
        private void ReflectBack(int amount, float fraction, Combatant source)
        {
            if (_reflecting || fraction <= 0f || amount <= 0 || source == null || source.IsDead || !IsEnemyOf(source)) return;
            _reflecting = true;
            try { source.ReceiveDamage(new DamageResult(Mathf.Max(1, Mathf.RoundToInt(amount * fraction)), false), this); }
            finally { _reflecting = false; }
        }

        /// <summary>즉사: breaks any 보호막 and takes all remaining health (no 받는 피해 감소). Safe-zone rules still apply.</summary>
        public void Execute(Combatant source)
        {
            if (IsDead || CombatBlocked(this, source)) return;
            Shield.Clear();
            ReceiveDamage(new DamageResult(Mathf.CeilToInt(Health), false), source, reducible: false);
        }

        /// <summary>Restores health (capped at max). Returns the amount actually restored.</summary>
        /// <param name="potion">물약: not cut in PvP.</param>
        public int Heal(float amount, Combatant source, bool potion = false)
        {
            if (IsDead || amount <= 0f) return 0;
            if (!potion) amount *= SustainScale(source);
            amount *= 1f + Mathf.Max(-0.9f, Stats.HealingReceived); // 받는 회복량
            float before = Health;
            Health = Mathf.Min(Stats.MaxHealth, Health + amount);
            int restored = Mathf.RoundToInt(Health - before);
            if (restored > 0) AnyHealed?.Invoke(this, restored, source);
            return restored;
        }

        /// <summary>Quiet passive regeneration (no heal event / popup). Used by town rest.</summary>
        /// <param name="environment">안전지대 휴식: not the character's own sustain, so not cut after PvP.</param>
        public void Regenerate(float amount, bool environment = false)
        {
            if (IsDead || amount <= 0f) return;
            if (!environment) amount *= SustainScale(this);
            Health = Mathf.Min(Stats.MaxHealth, Health + amount);
        }

        public void HealToFull()
        {
            if (IsDead) return;
            Health = Stats.MaxHealth;
        }

        public void Revive()
        {
            Status.Clear();
            Shield.Clear();
            _pvpUntil = 0f;
            Health = Stats.MaxHealth;
            Revived?.Invoke();
        }

        public void NotifyAttacked() => Attacked?.Invoke();
    }
}
