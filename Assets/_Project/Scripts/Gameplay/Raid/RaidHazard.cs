using System.Collections.Generic;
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
        private static void ResetStatics() => ActiveList.Clear();

        public static IReadOnlyList<RaidHazard> Active => ActiveList;

        private Combatant _owner;
        private float _radius, _multiplier, _warn, _armAt, _endAt, _tickInterval, _nextTick;
        private bool _lingering, _fired, _unavoidable;
        private SpriteRenderer _ring, _fill;

        public float Radius => _radius;
        public bool IsArmed => Time.time >= _armAt;

        /// <summary>Raid-wide attacks cannot be dodged; AI ignores them instead of running in circles.</summary>
        public RaidHazard MarkUnavoidable()
        {
            _unavoidable = true;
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
                if (CombatantRegistry.FlatSqrDistance(transform.position, c.transform.position) <= rSq)
                    CombatService.Hit(_owner, c, _multiplier);
            }
        }
    }
}
