using System;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    public enum TrialState
    {
        Idle,
        Running,
        Cleared,
        Failed,
    }

    /// <summary>
    /// 2차 각성 전용 인스턴스: one player against one boss (an enlarged field monster). No companions, entry limit,
    /// time limit, EXP or loot — defeating the boss is the 2차 각성. Death or giving up can be retried at once.
    /// </summary>
    public sealed class AwakeningTrialController : MonoBehaviour
    {
        public const int Stage = 2;
        public const int BossLevel = 50;
        /// <summary>
        /// Boss = the Lv.50 field monster × these. Hand-calculated (<see cref="Estimate"/>) so every class in Lv.50
        /// field gear on auto combat needs 1~2 minutes.
        /// </summary>
        public const float BossHealth = 22f, BossAttack = 2f, BossScale = 2.4f;
        public const float ArenaRadius = 14f;
        public const string BossName = "각성의 시험자";

        public Vector3 ArenaCenter = new Vector3(700f, 0f, 300f);
        public Material GroundMaterial;

        public event Action<TrialState> StateChanged;
        public event Action<string, Color> Announce;

        private PrototypeBootstrap _boot;
        private GameObject _arena;
        private float _startedAt, _chaseBefore;

        public TrialState State { get; private set; } = TrialState.Idle;
        public bool IsActive => State != TrialState.Idle;
        public Combatant Boss { get; private set; }
        public float Elapsed => State == TrialState.Running ? Time.time - _startedAt : 0f;

        public void Setup(PrototypeBootstrap boot) => _boot = boot;

        public static CharacterData CreateBoss()
        {
            var boss = Instantiate(GearBalance.SpotMonster(BossLevel));
            boss.DisplayName = BossName;
            boss.Stats.MaxHealth = Mathf.Round(boss.Stats.MaxHealth * BossHealth);
            boss.Stats.Attack = Mathf.Round(boss.Stats.Attack * BossAttack);
            boss.Scale *= BossScale;
            boss.ExpReward = 0;
            boss.LootTable = null;
            boss.LeashRange = Mathf.Max(boss.LeashRange, ArenaRadius * 4f);
            boss.AggroRange = Mathf.Max(boss.AggroRange, ArenaRadius * 2f);
            return boss;
        }

        /// <summary>
        /// Hand calculation (no simulation) for a 1차-awakened <paramref name="cls"/> of Lv.50 in 고급 field gear: seconds to
        /// kill the boss with basic attacks plus every damage skill up to Lv.40 · 1차 각성 on cooldown (and with basic
        /// attacks only), and seconds the boss needs to kill it without potions or heals.
        /// </summary>
        public static (float kill, float basicOnlyKill, float survive) Estimate(ClassId cls)
        {
            var data = DefaultContent.CreateClass(cls);
            var me = GearBalance.FieldHunter(cls, BossLevel);
            AwakeningCatalog.ApplyStats(ref me, cls, 1);
            var boss = CreateBoss();
            var target = boss.Stats;
            target.Evasion += boss.EffectiveEvasion;
            float basic = GearBalance.ExpectedHit(me, target, true) / Mathf.Max(0.05f, me.AttackInterval);
            float skillHit = GearBalance.ExpectedHit(me, target, false);
            float skills = 0f;
            foreach (var s in data.Skills)
            {
                if (s.UnlockLevel > BossLevel || s.AwakeningStage > 1) continue;
                if (s.Shape == SkillShape.ShieldSelf || s.Shape == SkillShape.Blessing || s.Shape == SkillShape.HealingWell ||
                    s.Shape == SkillShape.SelfBuff || s.Shape == SkillShape.Blink) continue;
                int hits = s.Shape == SkillShape.ChainDash || s.Shape == SkillShape.MultiFall ? Mathf.Max(1, s.Count) : 1;
                skills += skillHit * s.DamageMultiplier * hits / Mathf.Max(1f, s.Cooldown);
            }
            var attacker = boss.Stats;
            float taken = GearBalance.ExpectedHit(attacker, me, true) / Mathf.Max(0.05f, attacker.AttackInterval);
            float hp = target.MaxHealth;
            DestroyImmediate(boss);
            return (hp / Mathf.Max(0.01f, basic + skills), hp / Mathf.Max(0.01f, basic), me.MaxHealth / Mathf.Max(0.01f, taken));
        }

        private static PlayerProgression Progression =>
            PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null;

        public bool CanStart(out string reason)
        {
            reason = null;
            var p = Progression;
            if (IsActive) reason = "이미 각성의 시험 중입니다";
            else if (_boot == null || p == null) reason = "각성의 시험을 준비할 수 없습니다";
            else if (_boot.InInstance) reason = "레이드 · 던전 중에는 입장할 수 없습니다";
            else if (p.Progress.Awakening >= Stage) reason = "이미 2차 각성을 마쳤습니다";
            else if (p.Progress.Awakening < Stage - 1) reason = "1차 각성을 먼저 마쳐야 합니다";
            else if (p.Level < BossLevel) reason = $"Lv.{BossLevel}부터 도전할 수 있습니다";
            return reason == null;
        }

        public bool Begin()
        {
            if (!CanStart(out var reason))
            {
                Announce?.Invoke(reason, new Color(1f, 0.5f, 0.4f));
                return false;
            }
            var player = PrototypeBootstrap.Player;
            BuildArena();
            player.CancelRecall();
            player.RespawnEnabled = false;
            _chaseBefore = player.AutoChaseRange;
            player.AutoChaseRange = ArenaRadius * 2f;
            player.ReviveNow();
            player.Teleport(ArenaCenter + new Vector3(0f, 0f, -7f));
            SnapCamera();

            var data = CreateBoss();
            Vector3 at = ArenaCenter + new Vector3(0f, 0f, 4f);
            Boss = CharacterFactory.Create(data, Team.Monster, at, data.DisplayName);
            Boss.IsBoss = true;
            Boss.Facing = Vector3.back;
            Boss.GetComponent<WorldHealthBar>().AlwaysVisible = true;
            Boss.gameObject.AddComponent<MonsterController>().Home = at;
            _startedAt = Time.time;
            SetState(TrialState.Running);
            Announce?.Invoke($"각성의 시험 — {BossName}를 쓰러뜨리세요", new Color(1f, 0.85f, 0.4f));
            return true;
        }

        private void Update()
        {
            if (State != TrialState.Running) return;
            var player = PrototypeBootstrap.Player;
            // The kill wins a same-frame double death.
            if (player != null && (Boss == null || Boss.IsDead))
            {
                SetState(TrialState.Cleared);
                _boot.TryAwaken(Stage);
            }
            else if (player == null || player.Self.IsDead)
            {
                Announce?.Invoke("쓰러졌습니다 — 바로 다시 도전할 수 있습니다", new Color(1f, 0.5f, 0.4f));
                SetState(TrialState.Failed);
            }
        }

        public void Abandon()
        {
            if (State == TrialState.Running) SetState(TrialState.Failed);
        }

        /// <summary>Leaves the finished run and starts a new one.</summary>
        public bool Retry()
        {
            if (State != TrialState.Failed) return false;
            Leave();
            return Begin();
        }

        /// <summary>Clears the arena and returns the player to the last town.</summary>
        public void Leave()
        {
            if (!IsActive) return;
            if (Boss != null) Destroy(Boss.gameObject);
            Boss = null;
            if (_arena != null) Destroy(_arena);
            var player = PrototypeBootstrap.Player;
            if (player != null)
            {
                player.RespawnEnabled = true;
                player.AutoChaseRange = _chaseBefore;
                player.ReviveNow();
                player.Teleport(_boot != null ? _boot.RespawnPoint : Vector3.zero);
                SnapCamera();
            }
            SetState(TrialState.Idle);
        }

        private void SetState(TrialState state)
        {
            State = state;
            StateChanged?.Invoke(state);
        }

        private void BuildArena()
        {
            if (_arena != null) Destroy(_arena);
            _arena = new GameObject("Awakening Arena");
            _arena.transform.position = ArenaCenter;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Arena Ground";
            ground.transform.SetParent(_arena.transform, false);
            float size = (ArenaRadius + 10f) * 2f / 10f;
            ground.transform.localScale = new Vector3(size, 1f, size);
            if (GroundMaterial != null) ground.GetComponent<MeshRenderer>().sharedMaterial = GroundMaterial;
            GroundDecal.Disc(_arena.transform, ArenaCenter, ArenaRadius * 2f, new Color(1f, 0.82f, 0.3f, 0.3f), PlaceholderSprites.Ring);

            const int segments = 36;
            float radius = ArenaRadius + 1f, length = 2f * Mathf.PI * radius / segments * 1.3f;
            for (int i = 0; i < segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var wall = new GameObject("Arena Wall");
                wall.transform.SetParent(_arena.transform, false);
                wall.transform.localPosition = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius + Vector3.up * 1.5f;
                wall.transform.localRotation = Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f);
                wall.AddComponent<BoxCollider>().size = new Vector3(length, 3f, 0.6f);
            }
        }

        private static void SnapCamera()
        {
            var cam = Camera.main != null ? Camera.main.GetComponent<QuarterViewCamera>() : null;
            if (cam != null) cam.SnapToTarget();
        }
    }
}
