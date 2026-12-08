using System.Collections.Generic;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Rocks and crystal shards of the field, in 150 m chunks: only the 3 × 3 around the player (else the camera) are
    /// active. A chunk is built the first time it is needed, always the same way, and reused afterwards.
    /// </summary>
    public sealed class FieldDecor : MonoBehaviour
    {
        public const float ChunkSize = 150f;
        /// <summary>One prop per this many square metres (before the spots, towns and roads are left clear).</summary>
        private const float AreaPerProp = 330f;

        public Material RockMaterial;
        public Material ShardMaterial;

        private readonly Dictionary<Vector2Int, GameObject> _chunks = new Dictionary<Vector2Int, GameObject>();
        private Vector2Int? _centre;

        public IReadOnlyDictionary<Vector2Int, GameObject> Chunks => _chunks;

        public static Vector2Int ChunkOf(Vector3 p) =>
            new Vector2Int(Mathf.FloorToInt(p.x / ChunkSize), Mathf.FloorToInt(p.z / ChunkSize));

        private void LateUpdate()
        {
            var player = PrototypeBootstrap.Player;
            var focus = player != null ? player.transform : Camera.main != null ? Camera.main.transform : null;
            if (focus != null) Show(focus.position);
        }

        /// <summary>Activates the 3 × 3 chunks around <paramref name="p"/> and hides the others.</summary>
        public void Show(Vector3 p)
        {
            var centre = ChunkOf(p);
            if (_centre == centre) return;
            _centre = centre;
            foreach (var pair in _chunks)
                pair.Value.SetActive(Mathf.Abs(pair.Key.x - centre.x) <= 1 && Mathf.Abs(pair.Key.y - centre.y) <= 1);
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                {
                    var key = centre + new Vector2Int(x, z);
                    if (!_chunks.ContainsKey(key)) _chunks[key] = Build(key);
                }
        }

        /// <summary>True if a prop may stand at <paramref name="p"/>: on the ground, off the spots, towns and roads.</summary>
        public static bool Allowed(Vector3 p)
        {
            if (!HuntingGrounds.OnLand(p, 4f) || HuntingGrounds.OnLane(p, 3f)) return false;
            var spot = HuntingGrounds.NearestSpot(p);
            // Zone 1 also keeps the 휴식 ring outside the circle clear.
            float clear = HuntingGrounds.ZoneOf(spot.Level) == 0
                ? HuntingGrounds.Zone1SpotRadius + HuntingGrounds.Zone1RestMargin + 2f
                : HuntingGrounds.SpotRadius + 1.5f;
            if (CombatantRegistry.FlatDistance(p, spot.Position) < clear) return false;
            var towns = HuntingGrounds.Towns;
            for (int i = 0; i < towns.Count; i++)
                if (CombatantRegistry.FlatDistance(p, towns[i].Position) < HuntingGrounds.TownRadius + 5f) return false;
            return true;
        }

        private GameObject Build(Vector2Int key)
        {
            var root = new GameObject($"Chunk {key.x} {key.y}");
            root.transform.SetParent(transform, false);
            var rng = new System.Random(unchecked(key.x * 73856093 ^ key.y * 19349663 ^ 42));
            float R(float min, float max) => Mathf.Lerp(min, max, (float)rng.NextDouble());
            int attempts = Mathf.RoundToInt(ChunkSize * ChunkSize / AreaPerProp);
            int placed = 0;
            for (int i = 0; i < attempts; i++)
            {
                var pos = new Vector3((key.x + R(0f, 1f)) * ChunkSize, 0f, (key.y + R(0f, 1f)) * ChunkSize);
                if (!Allowed(pos)) continue;
                placed++;
                int region = HuntingGrounds.RegionAt(pos);
                bool crystalRegion = region == 2 || region == 5 || region == 8;
                bool shard = crystalRegion ? placed % 3 != 0 : placed % 5 == 0;
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.SetParent(root.transform, false);
                Vector3 size;
                float lift, tilt;
                if (shard)
                {
                    go.name = "Shard";
                    size = new Vector3(R(0.35f, 0.7f), R(1.6f, 3.6f), R(0.35f, 0.7f));
                    lift = size.y * 0.45f;
                    tilt = 12f;
                }
                else
                {
                    go.name = "Rock";
                    size = new Vector3(R(0.6f, 1.6f), R(0.4f, 1f), R(0.6f, 1.6f));
                    lift = size.y * 0.4f;
                    tilt = 8f;
                }
                go.transform.localScale = size;
                go.transform.localPosition = pos + Vector3.up * lift;
                go.transform.localRotation = Quaternion.Euler(R(-tilt, tilt), R(0f, 360f), R(-tilt, tilt));
                var material = shard ? ShardMaterial : RockMaterial;
                if (material != null) go.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
            return root;
        }
    }
}
