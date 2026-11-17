using System.Collections.Generic;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Keeps a fixed population of monsters around fixed spawn points, reviving the dead after a delay.</summary>
    public sealed class MonsterSpawner : MonoBehaviour
    {
        public CharacterData Monster;
        public int Count = 6;
        public float MinRadius = 6f;
        public float MaxRadius = 14f;
        public float RespawnDelay = 5f;
        public int Seed = 7;

        private readonly List<(Combatant unit, float diedAt)> _units = new List<(Combatant, float)>();

        public IReadOnlyList<(Combatant unit, float diedAt)> Units => _units;

        public void SpawnAll()
        {
            var rng = new System.Random(Seed);
            for (int i = 0; i < Count; i++)
            {
                float angle = (float)(rng.NextDouble() * Mathf.PI * 2f);
                float radius = Mathf.Lerp(MinRadius, MaxRadius, (float)rng.NextDouble());
                Vector3 pos = transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                SpawnAt(pos);
            }
        }

        public Combatant SpawnAt(Vector3 position)
        {
            var unit = CharacterFactory.Create(Monster, Team.Monster, position, $"{(Monster != null ? Monster.DisplayName : "Monster")} {_units.Count + 1}");
            unit.transform.SetParent(transform, true);
            var ai = unit.gameObject.AddComponent<MonsterController>();
            ai.Home = position;
            int index = _units.Count;
            _units.Add((unit, -1f));
            unit.Died += () => _units[index] = (unit, Time.time);
            return unit;
        }

        private void Update()
        {
            for (int i = 0; i < _units.Count; i++)
            {
                var (unit, diedAt) = _units[i];
                if (unit == null || diedAt < 0f || Time.time < diedAt + RespawnDelay) continue;

                var home = unit.GetComponent<MonsterController>().Home;
                var body = unit.GetComponent<CharacterController>();
                body.enabled = false;
                unit.transform.position = home;
                unit.Revive();
                _units[i] = (unit, -1f);
            }
        }
    }
}
