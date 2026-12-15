using System.Collections.Generic;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Keeps a fixed population of monsters around fixed spawn points, reviving the dead after a delay.</summary>
    public sealed class MonsterSpawner : MonoBehaviour
    {
        public CharacterData Monster;
        /// <summary>All monsters of this spawner (split evenly over <see cref="Packs"/>).</summary>
        public int Count = 6;
        public float MinRadius = 6f;
        public float MaxRadius = 14f;
        public float RespawnDelay = 5f;
        public int Seed = 7;
        [Tooltip("Leave a monster-free wedge (e.g. the road to town). Width 0 = full ring.")]
        public float GapDirectionDeg = 90f;
        [Range(0f, 180f)] public float GapWidthDeg;
        [Tooltip("Monsters sleep (deactivated) while the player is farther than this from the spawner. 0 = always active.")]
        [Min(0f)] public float ActiveRange;
        [Tooltip("비선공: monsters only fight whoever attacks them (field monsters). Off = they attack anyone in aggro range.")]
        public bool Passive = true;
        /// <summary>Pack centres relative to the spawner (null = one pack at the spawner). Radii apply around each.</summary>
        public Vector3[] Packs;
        /// <summary>Ground outline (relative to the spawner): a monster that would stand outside it is pulled back in. Null = no limit.</summary>
        public SpotShape Shape;
        private const float ShapeMargin = 2f;

        private const float ActiveCheckInterval = 0.5f;
        private float _nextActiveCheck;
        private bool _spawnPending;
        public bool IsAwake { get; private set; } = true;

        private readonly List<(Combatant unit, float diedAt)> _units = new List<(Combatant, float)>();

        public IReadOnlyList<(Combatant unit, float diedAt)> Units => _units;

        /// <summary>Asleep and empty: the monsters are created the first time the spawner wakes, then reused.</summary>
        public void SpawnWhenAwake()
        {
            _spawnPending = true;
            IsAwake = false;
        }

        /// <summary>Creates a pending population now without waking it (it stays hidden while asleep).</summary>
        public void EnsureSpawned()
        {
            if (!_spawnPending) return;
            SpawnAll();
            if (IsAwake) return;
            foreach (var (unit, _) in _units) unit.gameObject.SetActive(false);
        }

        public void SpawnAll()
        {
            _spawnPending = false;
            var rng = new System.Random(Seed);
            int packs = Packs != null && Packs.Length > 0 ? Packs.Length : 1;
            int perPack = Mathf.Max(1, Count / packs);
            for (int i = 0; i < Count; i++)
            {
                // Angles are sampled over the ring minus the gap, so the count stays the same.
                float gap = GapWidthDeg * Mathf.Deg2Rad;
                float start = gap > 0f ? GapDirectionDeg * Mathf.Deg2Rad + gap * 0.5f : 0f;
                float angle = start + (float)(rng.NextDouble() * (Mathf.PI * 2f - gap));
                float radius = Mathf.Lerp(MinRadius, MaxRadius, (float)rng.NextDouble());
                Vector3 centre = transform.position;
                if (Packs != null && Packs.Length > 0) centre += Packs[Mathf.Min(i / perPack, Packs.Length - 1)];
                var at = centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (Shape != null)
                {
                    var inside = Shape.Clamp(new Vector2(at.x - transform.position.x, at.z - transform.position.z), ShapeMargin);
                    at = new Vector3(transform.position.x + inside.x, at.y, transform.position.z + inside.y);
                }
                SpawnAt(at);
            }
        }

        public Combatant SpawnAt(Vector3 position)
        {
            var unit = CharacterFactory.Create(Monster, Team.Monster, position, $"{(Monster != null ? Monster.DisplayName : "Monster")} {_units.Count + 1}");
            unit.IsFieldMonster = true;
            unit.transform.SetParent(transform, true);
            var ai = unit.gameObject.AddComponent<MonsterController>();
            ai.Home = position;
            ai.Passive = Passive;
            int index = _units.Count;
            _units.Add((unit, -1f));
            unit.Died += () => _units[index] = (unit, Time.time);
            return unit;
        }

        private void Update()
        {
            if (ActiveRange > 0f && Time.time >= _nextActiveCheck)
            {
                _nextActiveCheck = Time.time + ActiveCheckInterval;
                var player = PrototypeBootstrap.Player;
                SetAwake(player == null || CombatantRegistry.FlatDistance(player.transform.position, transform.position) <= ActiveRange);
            }
            if (!IsAwake) return;

            for (int i = 0; i < _units.Count; i++)
            {
                var (unit, diedAt) = _units[i];
                if (unit == null || diedAt < 0f || Time.time < diedAt + RespawnDelay) continue;

                if (!unit.gameObject.activeSelf) unit.gameObject.SetActive(true);
                var home = unit.GetComponent<MonsterController>().Home;
                var body = unit.GetComponent<CharacterController>();
                body.enabled = false;
                unit.transform.position = home;
                unit.Revive();
                _units[i] = (unit, -1f);
            }
        }

        /// <summary>Activates / deactivates the living monsters (dead ones stay hidden until their respawn).</summary>
        public void SetAwake(bool awake)
        {
            if (awake == IsAwake) return;
            IsAwake = awake;
            if (awake && _spawnPending)
            {
                SpawnAll();
                return;
            }
            foreach (var (unit, diedAt) in _units)
            {
                if (unit == null) continue;
                if (!awake) unit.gameObject.SetActive(false);
                else if (diedAt < 0f) unit.gameObject.SetActive(true);
            }
        }
    }
}
