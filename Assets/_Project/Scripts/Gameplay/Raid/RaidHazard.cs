using System.Collections.Generic;
using ProjectJ.Core.Combat;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Telegraphed boss attack on the ground: a warning disc grows for <c>warn</c> seconds, then either bursts once
    /// or lingers, ticking damage on enemies of the owner standing inside. AI companions read <see cref="IsDangerous"/>.
    /// </summary>
    public sealed class RaidHazard : MonoBehaviour
    {
        private static readonly List<RaidHazard> ActiveList = new List<RaidHazard>();
        private static readonly Color WarnColor = new Color(1f, 0.25f, 0.2f, 0.35f);
        private static readonly Color LingerColor = new Color(0.7f, 0.2f, 0.9f, 0.45f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveList.Clear();
            Hit = null;
            _arenaRadius = -1f;
        }

        public static IReadOnlyList<RaidHazard> Active => ActiveList;

        /// <summary>(victim, damage, pattern label) for every hazard hit — the balance sim tallies these.</summary>
        public static event System.Action<Combatant, int, string> Hit;

        /// <summary>Pattern name (logs / balance sim).</summary>
        public string Label { get; private set; } = "";

        public RaidHazard Named(string label)
        {
            Label = label ?? "";
            return this;
        }

        private Combatant _owner;
        private float _radius, _multiplier, _warn, _armAt, _endAt, _tickInterval, _nextTick;
        private bool _lingering, _fired, _unavoidable, _maxHealthDamage;
        private SpriteRenderer _ring, _fill;
        private System.Func<Combatant, bool> _executes;

        public float Radius => _radius;
        public bool IsArmed => Time.time >= _armAt;

        /// <summary>Victims matching <paramref name="doomed"/> die outright (<see cref="Combatant.Execute"/>); others take the normal hit.</summary>
        public RaidHazard Executes(System.Func<Combatant, bool> doomed)
        {
            _executes = doomed;
            return this;
        }

        /// <summary>Raid-wide attacks cannot be dodged; AI ignores them instead of running in circles.</summary>
        public RaidHazard MarkUnavoidable()
        {
            _unavoidable = true;
            return this;
        }

        /// <summary>
        /// 회피 패턴: the multiplier becomes a share of each victim's 최대 HP, ignoring 방어력 and 회피 (only 받는 피해 감소
        /// applies) — gear can't tank it, only moving out of the circle avoids it.
        /// </summary>
        public RaidHazard DealsMaxHealth()
        {
            _maxHealthDamage = true;
            return this;
        }

        /// <summary>One-shot burst after the warning.</summary>
        public static RaidHazard Burst(Combatant owner, Vector3 at, float radius, float warn, float multiplier) =>
            Create(owner, at, radius, warn, multiplier, false, 0.25f, 1f);

        /// <summary>Zone that keeps ticking after the warning.</summary>
        public static RaidHazard Linger(Combatant owner, Vector3 at, float radius, float warn, float duration, float tick, float multiplier) =>
            Create(owner, at, radius, warn, multiplier, true, duration, tick);

        private static RaidHazard Create(Combatant owner, Vector3 at, float radius, float warn, float multiplier, bool lingering,
            float duration, float tick)
        {
            var go = new GameObject(lingering ? "Hazard (Linger)" : "Hazard (Burst)");
            go.transform.position = new Vector3(at.x, 0f, at.z);
            var h = go.AddComponent<RaidHazard>();
            h._owner = owner;
            h._radius = radius;
            h._multiplier = multiplier;
            h._warn = Mathf.Max(0.05f, warn);
            h._armAt = Time.time + h._warn;
            h._lingering = lingering;
            h._endAt = h._armAt + duration;
            h._tickInterval = Mathf.Max(0.1f, tick);
            h._nextTick = h._armAt;
            h._ring = GroundDecal.Disc(go.transform, go.transform.position, radius * 2f, WarnColor, PlaceholderSprites.Ring);
            h._fill = GroundDecal.Disc(go.transform, go.transform.position, 0.05f, WarnColor);
            ActiveList.Add(h);
            return h;
        }

        /// <summary>True if the point is inside (or at the edge of) any hazard that is warning or active.</summary>
        public static bool IsDangerous(Vector3 point, out Vector3 escapeDirection)
        {
            foreach (var h in ActiveList)
            {
                if (h == null || h._unavoidable) continue;
                Vector3 d = point - h.transform.position;
                d.y = 0f;
                float r = h._radius + 0.5f;
                if (d.sqrMagnitude > r * r) continue;
                escapeDirection = d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.right;
                return true;
            }
            escapeDirection = Vector3.zero;
            return false;
        }

        public static bool IsDangerous(Vector3 point) => IsDangerous(point, out _);

        private static Vector3 _arenaCenter;
        private static float _arenaRadius = -1f;

        /// <summary>The walled arena escapes must stay inside (raid start); radius &lt; 0 = no bounds.</summary>
        public static void SetArena(Vector3 center, float radius)
        {
            _arenaCenter = center;
            _arenaRadius = radius;
        }

        /// <summary>False outside the raid arena's wall (always true when no arena is set).</summary>
        public static bool InsideArena(Vector3 p) => Reachable(p);

        private static bool Reachable(Vector3 p) =>
            _arenaRadius < 0f || CombatantRegistry.FlatDistance(p, _arenaCenter) <= _arenaRadius - 0.6f;

        /// <summary>
        /// Best way out of every avoidable hazard covering <paramref name="from"/>: the direction (of 16) whose nearest
        /// safe point is closest — so a step never lands in the next pool, and 심연 붕괴 finds its safe circle.
        /// False when <paramref name="from"/> is already safe.
        /// </summary>
        public static bool FindEscape(Vector3 from, out Vector3 direction)
        {
            direction = Vector3.zero;
            if (!IsDangerous(from, out var radial)) return false;
            const int Directions = 16;
            const float Step = 0.75f, MaxDistance = 16f;
            float best = float.MaxValue;
            for (int i = 0; i < Directions; i++)
            {
                float a = i * Mathf.PI * 2f / Directions;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                // A body (the boss, a party member) or the wall right in the way closes this direction.
                float open = Physics.SphereCast(from + Vector3.up, 0.35f, dir, out var hit, MaxDistance, ~0, QueryTriggerInteraction.Ignore)
                    ? hit.distance : MaxDistance;
                for (float d = Step; d <= open && d <= MaxDistance && d < best; d += Step)
                {
                    var p = from + dir * d;
                    if (!Reachable(p)) break; // the wall: this way is closed
                    if (IsDangerous(p)) continue;
                    // prefer the plain way out on ties
                    float score = d - 0.1f * Vector3.Dot(dir, radial);
                    if (score < best)
                    {
                        best = score;
                        direction = dir;
                    }
                    break;
                }
            }
            if (direction == Vector3.zero) direction = radial;
            return true;
        }

        /// <summary>True if walking <paramref name="direction"/> from a safe spot would step into a hazard.</summary>
        public static bool WouldEnter(Vector3 from, Vector3 direction, float lookAhead = 1f) =>
            ActiveList.Count > 0 && !IsDangerous(from) && IsDangerous(from + direction * lookAhead);

        private void OnDestroy() => ActiveList.Remove(this);

        private void Update()
        {
            if (_owner == null || Time.time >= _endAt)
            {
                Destroy(gameObject);
                return;
            }

            if (!IsArmed)
            {
                float t = 1f - (_armAt - Time.time) / _warn;
                _fill.transform.localScale = Vector3.one * Mathf.Lerp(0.05f, _radius * 2f, Mathf.Clamp01(t));
                return;
            }

            if (!_lingering)
            {
                if (_fired) return;
                _fired = true;
                HitInside();
                GroundEffect.Spawn(transform.position, _radius * 2.2f, new Color(1f, 0.45f, 0.3f), 0.4f);
                _ring.enabled = _fill.enabled = false;
                return;
            }

            _ring.color = LingerColor;
            _fill.color = new Color(LingerColor.r, LingerColor.g, LingerColor.b, 0.25f + 0.1f * Mathf.Sin(Time.time * 8f));
            _fill.transform.localScale = Vector3.one * (_radius * 2f);
            if (Time.time < _nextTick) return;
            _nextTick += _tickInterval;
            HitInside();
        }

        private void HitInside()
        {
            float rSq = _radius * _radius;
            for (int i = CombatantRegistry.Combatants.Count - 1; i >= 0; i--)
            {
                var c = CombatantRegistry.Combatants[i];
                if (c.IsDead || !_owner.IsEnemyOf(c)) continue;
                if (CombatantRegistry.FlatSqrDistance(transform.position, c.transform.position) > rSq) continue;
                if (_executes != null && _executes(c))
                {
                    int left = Mathf.CeilToInt(c.Health);
                    c.Execute(_owner);
                    Hit?.Invoke(c, left, Label);
                    continue;
                }
                if (!_maxHealthDamage)
                {
                    var r = CombatService.Hit(_owner, c, _multiplier);
                    Hit?.Invoke(c, r.Amount, Label);
                    continue;
                }
                float reduction = Mathf.Min(ProjectJ.Core.Items.ItemStats.MaxDamageReduction, c.Stats.DamageReduction);
                int amount = Mathf.Max(1, Mathf.RoundToInt(c.Stats.MaxHealth * _multiplier * (1f - reduction) * Mathf.Clamp01(c.HazardDamageScale)));
                c.ReceiveDamage(new DamageResult(amount, false), _owner);
                Hit?.Invoke(c, amount, Label);
            }
        }
    }
}
