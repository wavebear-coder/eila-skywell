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
        public string Nickname;
        public int Level;
        public string DisplayName => $"{Nickname} Lv.{Level}";
    }

    /// <summary>
    /// PvP 기초: AI 다른 플레이어 around the hunting spot the player is in. Every spot gets one 호의 플레이어 (hunts monsters,
    /// fights 적대 플레이어); spots from Lv.<see cref="PvpRules.MinHostileLevel"/> also get one 적대 플레이어 (attacks the player,
    /// 호의 플레이어 and monsters). They spawn when the player comes near, despawn far away and come back 45 s after dying.
    /// </summary>
    public sealed class FieldPlayerSpawner : MonoBehaviour
    {
        public const float NearSpot = HuntingGrounds.SpotRadius + 20f;
        public const float DespawnRange = 90f;
        public const float RespawnDelay = 45f;
        public const float CorpseTime = 4f;
        public const ItemGrade GearGrade = ItemGrade.Rare;
        public const int GearEnhance = 5;

        private static readonly string[] HostileNames = { "붉은송곳니", "검은까마귀", "흑철", "핏빛달", "그림자칼", "독사", "잿빛늑대", "폭풍도끼" };
        private static readonly string[] FriendlyNames = { "푸른바람", "햇살", "들꽃", "은방울", "새벽별", "솔향", "하늘빛", "봄비" };

        private sealed class Slot
        {
            public int Level;
            public Vector3 SpotPos;
            public bool Hostile;
            public Combatant Unit;
            public float DiedAt = -1f;
            public int Spawns;
        }

        private readonly List<Slot> _slots = new List<Slot>();
        private float _nextTick;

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
            }

            if (boot.InInstance) return;
            var spot = HuntingGrounds.NearestSpot(p);
            if (CombatantRegistry.FlatDistance(p, spot.Position) > NearSpot) return;
            foreach (var s in _slots)
                if (s.Level == spot.Level && s.SpotPos == spot.Position) return;
            AddSlot(boot, spot, false);
            if (PvpRules.SpotHasHostile(spot.Level)) AddSlot(boot, spot, true);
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

            int seed = s.Level * 7 + (s.Hostile ? 3 : 0) + s.Spawns * 5;
            s.Spawns++;
            s.DiedAt = -1f;
            var data = classes[seed % classes.Count];
            var names = s.Hostile ? HostileNames : FriendlyNames;
            string nick = names[(s.Level + s.Spawns) % names.Length];
            Vector3 offset = s.Hostile ? new Vector3(5f, 0f, 3f) : new Vector3(-5f, 0f, -3f);

            var body = data.Body != null ? data.Body : DefaultContent.CreateClass(data.Id).Body;
            var unit = CharacterFactory.Create(body, s.Hostile ? Team.Rival : Team.Player, s.SpotPos + offset, nick);
            var tag = unit.gameObject.AddComponent<FieldPlayer>();
            tag.Hostile = s.Hostile;
            tag.Nickname = nick;
            tag.Level = s.Level;

            var progression = unit.gameObject.AddComponent<PlayerProgression>();
            progression.EarnsExp = false;
            progression.Setup(data, new CharacterProgress { Level = s.Level },
                GearBalance.FieldLoadout(data.Id, s.Level, _ => GearGrade, s.Level, GearEnhance));

            var ai = unit.gameObject.AddComponent<CompanionController>();
            ai.Role = CompanionController.RoleFor(data.Id);
            ai.RangedBasicAttack = data.RangedBasicAttack;
            ai.TracerColor = s.Hostile ? new Color(1f, 0.55f, 0.2f) : Color.Lerp(data.Color, Color.white, 0.4f);

            var caster = unit.gameObject.AddComponent<SkillCaster>();
            caster.ReadKeyboard = false;
            caster.Mechanic = data.Mechanic;
            caster.SetSkills(data.Skills);
            s.Unit = unit;
        }
    }
}
