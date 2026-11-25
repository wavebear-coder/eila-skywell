using System;
using ProjectJ.Core.Items;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// A dropped item or currency lying on the ground. Pops out, waits briefly, then flies to a nearby living
    /// player and goes into the shared bag. Items stay on the ground while the bag is full.
    /// </summary>
    public sealed class LootPickup : MonoBehaviour
    {
        public const float MagnetRadius = 2.5f;
        public const float CollectRadius = 0.6f;
        private const float PickupDelay = 0.45f;
        private const float Lifetime = 60f;

        /// <summary>(message, colour) for HUD toasts.</summary>
        public static event Action<string, Color> Collected;
        /// <summary>An equipment item went into the bag (the HUD offers to wear it when it is an upgrade).</summary>
        public static event Action<ItemInstance> ItemCollected;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Collected = null;

        private Inventory _bag;
        private Transform _sprite;
        private Vector3 _velocity;
        private float _born, _fullWarnedAt = -10f;
        private bool _landed;

        public ItemInstance Item { get; private set; }
        public int Gold { get; private set; }
        public int Shards { get; private set; }

        public static LootPickup SpawnItem(Vector3 at, ItemInstance item, Inventory bag) =>
            Spawn(at, bag, item, 0, 0, ItemCatalog.GradeColor(item.Grade), item.Grade >= ItemGrade.Rare ? 0.55f : 0.42f);

        public static LootPickup SpawnCurrency(Vector3 at, int gold, int shards, Inventory bag) =>
            Spawn(at, bag, null, gold, shards, gold > 0 ? new Color(1f, 0.82f, 0.3f) : new Color(0.55f, 0.85f, 1f), 0.3f);

        private static LootPickup Spawn(Vector3 at, Inventory bag, ItemInstance item, int gold, int shards, Color color, float size)
        {
            var go = new GameObject(item != null ? $"Loot {item.DisplayName}" : "Loot Currency");
            go.transform.position = at + Vector3.up * 0.4f;
            var p = go.AddComponent<LootPickup>();
            p._bag = bag;
            p.Item = item;
            p.Gold = gold;
            p.Shards = shards;
            p._born = Time.time;
            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            p._velocity = new Vector3(Mathf.Cos(angle) * 1.6f, 4f, Mathf.Sin(angle) * 1.6f);

            var sprite = new GameObject("Sprite");
            sprite.transform.SetParent(go.transform, false);
            sprite.transform.localScale = Vector3.one * size;
            var sr = sprite.AddComponent<SpriteRenderer>();
            sr.sprite = PlaceholderSprites.SoftCircle;
            sr.color = color;
            sr.sortingOrder = 1;
            p._sprite = sprite.transform;

            if (item != null && item.Grade >= ItemGrade.Rare)
                GroundDecal.Disc(go.transform, at, 1.1f, new Color(color.r, color.g, color.b, 0.35f), PlaceholderSprites.Ring);
            return p;
        }

        private void Update()
        {
            if (Time.time - _born > Lifetime)
            {
                Destroy(gameObject);
                return;
            }

            if (!_landed)
            {
                _velocity += Vector3.down * 14f * Time.deltaTime;
                transform.position += _velocity * Time.deltaTime;
                if (transform.position.y <= 0.25f && _velocity.y < 0f)
                {
                    transform.position = new Vector3(transform.position.x, 0.25f, transform.position.z);
                    _landed = true;
                }
            }
            _sprite.localPosition = Vector3.up * (0.08f * Mathf.Sin((Time.time - _born) * 4f));
            CameraFacing.Billboard(_sprite);

            if (Time.time - _born < PickupDelay) return;
            var player = PrototypeBootstrap.Player;
            if (player == null || player.Self.IsDead) return;

            Vector3 target = player.transform.position + Vector3.up * 0.5f;
            if (CombatantRegistry.FlatDistance(transform.position, target) > MagnetRadius) return;
            if (Item != null && _bag.IsFull && !ShouldAutoDismantle(Item, player.GetComponent<PlayerProgression>()))
            {
                if (Time.time - _fullWarnedAt > 3f)
                {
                    _fullWarnedAt = Time.time;
                    Collected?.Invoke("가방이 가득 찼습니다", new Color(1f, 0.5f, 0.4f));
                }
                return;
            }

            _landed = true;
            transform.position = Vector3.MoveTowards(transform.position, target, 9f * Time.deltaTime);
            if (CombatantRegistry.FlatDistance(transform.position, target) <= CollectRadius) Collect();
        }

        /// <summary>
        /// 자동 분해 (설정): equipment at or below <see cref="GameSettings.AutoDismantleGrade"/> turns into shards on pickup —
        /// except an item that would make the current class stronger.
        /// </summary>
        public static bool ShouldAutoDismantle(ItemInstance item, PlayerProgression progression)
        {
            int max = GameSettings.AutoDismantleGrade;
            if (item == null || max < 0 || (int)item.Grade > max) return false;
            return GearBalance.UpgradeGain(progression, item, out _) <= 0f;
        }

        /// <summary>Moves the loot into the bag (no-op for an item while the bag is full); 자동 분해 items become shards.</summary>
        public void Collect()
        {
            if (Item != null && ShouldAutoDismantle(Item, PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null))
            {
                int shards = ItemInstance.RollDismantleShards(Inventory.DismantleRandom);
                Core.Missions.MissionEvents.Report(Core.Missions.MissionGoal.Dismantle);
                _bag.AddCurrency(0, shards);
                Collected?.Invoke($"자동 분해: {Item.DisplayName} · 파편 조각 +{shards}", new Color(0.6f, 0.75f, 0.85f));
            }
            else if (Item != null)
            {
                if (!_bag.TryAdd(Item)) return;
                Collected?.Invoke($"획득: {Item.DisplayName}", ItemCatalog.GradeColor(Item.Grade));
                ItemCollected?.Invoke(Item);
            }
            else
            {
                _bag.AddCurrency(Gold, Shards);
                if (Gold > 0) Collected?.Invoke($"골드 +{Gold}", new Color(1f, 0.82f, 0.3f));
                if (Shards > 0) Collected?.Invoke($"파편 조각 +{Shards}", new Color(0.55f, 0.85f, 1f));
            }
            Destroy(gameObject);
        }
    }
}
