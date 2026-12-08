using System.Collections.Generic;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Marks an AI "다른 플레이어" in the field: 적대 (<see cref="Team.Rival"/>) or 호의 (player side).</summary>
    public sealed class FieldPlayer : MonoBehaviour
    {
        public bool Hostile;
        /// <summary>Fixed identity key (<see cref="FieldPlayerIdentity.Id"/>).</summary>
        public string Id;
        public string Nickname;
        public int Level;
        public string DisplayName => $"{Nickname} Lv.{Level}";
    }

    /// <summary>
    /// PvP 기초: AI 다른 플레이어. 침입: a living 적대 플레이어 near the player starts hunting the player after
    /// <see cref="InvadeDelay"/> s (침입 경고 on the HUD: 교전 / 귀환 / 무시); it gives up when the player dies, reaches a town or
    /// gets more than <see cref="InvadeRange"/> m away, and tries again later. around the hunting spot the player is in. Every spot gets one 호의 플레이어 (hunts monsters,
    /// fights 적대 플레이어); spots from Lv.<see cref="PvpRules.MinHostileLevel"/> also get one 적대 플레이어 (attacks the player,
    /// 호의 플레이어 and monsters). They spawn when the player comes near, despawn far away and come back 45 s after dying.
    /// </summary>
    public sealed class FieldPlayerSpawner : MonoBehaviour
    {
        /// <summary>Field players show up once you are this close to a spot centre.</summary>
        public static float NearSpotOf(int level) => HuntingGrounds.RadiusOf(level) + 20f;
        public const float DespawnRange = 90f;
        public const float RespawnDelay = 45f;
        public const float CorpseTime = 4f;
        public const ItemGrade GearGrade = ItemGrade.Rare;
        public const int GearEnhance = 5;
        public const float InvadeRange = 60f;

        /// <summary>Seconds a 적대 플레이어 waits near the player before 침입 (tests set 0).</summary>
        public float InvadeDelay = 20f;

        /// <summary>Fired when a 적대 플레이어 starts hunting the player.</summary>
        public event System.Action<Combatant> InvasionStarted;

        private sealed class Slot
        {
            public int Level;
            public Vector3 SpotPos;
            public bool Hostile;
            public Combatant Unit;
            public float DiedAt = -1f;
            public float InvadeAt;
            public bool Invading;
        }

        private readonly List<Slot> _slots = new List<Slot>();
        private float _nextTick;

        private Combatant _lead;

        /// <summary>
        /// The 적대 플레이어 currently hunting the player (null = no 침입). With two at once the first one stays the answer
        /// until its 침입 ends, so the warning doesn't flip between them.
        /// </summary>
        public Combatant Invader
        {
            get
            {
                Combatant first = null;
                foreach (var s in _slots)
                {
                    if (!s.Invading || s.Unit == null || s.Unit.IsDead) continue;
                    if (s.Unit == _lead) return _lead;
                    if (first == null) first = s.Unit;
                }
                return _lead = first;
            }
        }

        public int ActiveCount
        {
            get
            {
                int n = 0;
                foreach (var s in _slots) if (s.Unit != null) n++;
                return n;
            }
        }

        private void Update()
        {
            if (Time.time < _nextTick) return;
            _nextTick = Time.time + 1f;
            Tick();
        }

        /// <summary>One spawn / despawn pass (also called by tests).</summary>
        public void Tick()
        {
            var boot = PrototypeBootstrap.Instance;
            var player = PrototypeBootstrap.Player;
            if (boot == null || player == null || HuntingGrounds.Spots.Count == 0) return;
            Vector3 p = player.transform.position;

            for (int i = _slots.Count - 1; i >= 0; i--)
            {
                var s = _slots[i];
                if (CombatantRegistry.FlatDistance(p, s.SpotPos) > DespawnRange)
                {
                    if (s.Unit != null) Destroy(s.Unit.gameObject);
                    _slots.RemoveAt(i);
                    continue;
                }
                if (s.Unit != null && s.Unit.IsDead)
                {
                    if (s.DiedAt < 0f) s.DiedAt = Time.time;
                    if (Time.time - s.DiedAt >= CorpseTime)
                    {
                        Destroy(s.Unit.gameObject);
                        s.Unit = null;
                    }
                }
                if (s.Unit == null && (s.DiedAt < 0f || Time.time - s.DiedAt >= RespawnDelay)) Spawn(boot, s);
                if (s.Hostile) UpdateInvasion(s, player);
            }

            if (boot.InInstance) return;
            var spot = HuntingGrounds.NearestSpot(p);
            if (CombatantRegistry.FlatDistance(p, spot.Position) > NearSpotOf(spot.Level)) return;
            foreach (var s in _slots)
                if (s.Level == spot.Level && s.SpotPos == spot.Position) return;
            AddSlot(boot, spot, false);
            if (PvpRules.SpotHasHostile(spot.Level)) AddSlot(boot, spot, true);
        }

        private void UpdateInvasion(Slot s, PlayerController player)
        {
            var me = player.Self;
            bool alive = s.Unit != null && !s.Unit.IsDead;
            bool reachable = alive && me != null && !me.IsDead && !SafeZone.IsSafe(me) && !PrototypeBootstrap.Instance.InInstance &&
                             !Combatant.PvpBlocked(s.Unit, me) &&
                             CombatantRegistry.FlatDistance(me.transform.position, s.Unit.transform.position) <= InvadeRange;
            if (s.Invading)
            {
                if (reachable) return;
                s.Invading = false; // gave up (player dead / in town / ran away) — try again later
                s.InvadeAt = Time.time + InvadeDelay;
                return;
            }
            if (!reachable || Time.time < s.InvadeAt) return;
            s.Invading = true;
            InvasionStarted?.Invoke(s.Unit);
        }

        private void AddSlot(PrototypeBootstrap boot, HuntingSpot spot, bool hostile)
        {
            var s = new Slot { Level = spot.Level, SpotPos = spot.Position, Hostile = hostile };
            _slots.Add(s);
            Spawn(boot, s);
        }

        private void Spawn(PrototypeBootstrap boot, Slot s)
        {
            var classes = new List<ClassData>();
            if (boot.Classes != null)
                foreach (var c in boot.Classes)
                    if (c != null) classes.Add(c);
            if (classes.Count == 0) return;

            s.DiedAt = -1f;
            s.Invading = false;
            s.InvadeAt = Time.time + InvadeDelay;
            var identity = FieldPlayerIdentity.For(s.Level, s.Hostile, classes.Count);
            var data = classes[identity.ClassSlot];
            string nick = identity.Nickname;
            Vector3 offset = s.Hostile ? new Vector3(5f, 0f, 3f) : new Vector3(-5f, 0f, -3f);

            var body = data.Body != null ? data.Body : DefaultContent.CreateClass(data.Id).Body;
            var unit = CharacterFactory.Create(body, s.Hostile ? Team.Rival : Team.Player, s.SpotPos + offset, nick);
            var tag = unit.gameObject.AddComponent<FieldPlayer>();
            tag.Hostile = s.Hostile;
            tag.Id = identity.Id;
            tag.Nickname = nick;
            tag.Level = s.Level;

            var progression = unit.gameObject.AddComponent<PlayerProgression>();
            progression.EarnsExp = false;
            progression.Setup(data, new CharacterProgress { Level = s.Level, Awakening = CharacterProgress.AwakeningForLevel(s.Level) },
                GearBalance.FieldLoadout(data.Id, s.Level, _ => GearGrade, s.Level, GearEnhance));

            var ai = unit.gameObject.AddComponent<CompanionController>();
            ai.Role = CompanionController.RoleFor(data.Id);
            ai.RangedBasicAttack = data.RangedBasicAttack;
            ai.TracerColor = s.Hostile ? new Color(1f, 0.55f, 0.2f) : Color.Lerp(data.Color, Color.white, 0.4f);
            if (s.Hostile)
                ai.HuntTarget = () =>
                {
                    var me = PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.Self : null;
                    // 마을 안 · 안전 사냥터: no PvP, stop at once
                    return s.Invading && me != null && !SafeZone.IsSafe(me) && !Combatant.PvpBlocked(unit, me) ? me : null;
                };

            var caster = unit.gameObject.AddComponent<SkillCaster>();
            caster.ReadKeyboard = false;
            caster.Mechanic = data.Mechanic;
            caster.SetSkills(data.Skills);
            s.Unit = unit;
        }
    }
}
