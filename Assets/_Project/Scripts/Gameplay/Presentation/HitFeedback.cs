using System.Collections.Generic;
using ProjectJ.Core.Combat;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// "Impact" layer for hits involving the player: pooled spark bursts at the target, camera shake and a very
    /// short hit-stop (time slowed for a few hundredths of a second). Crits and kills hit harder.
    /// Hits the player takes shake the screen (the HUD adds the red edge flash).
    /// Other units' hits (companions, raid adds) only get a small spark.
    /// </summary>
    public sealed class HitFeedback : MonoBehaviour
    {
        [Header("Shake (trauma 0..1)")]
        public float ShakeOnHit = 0.14f;
        public float ShakeOnCrit = 0.26f;
        public float ShakeOnKill = 0.32f;
        public float ShakeOnPlayerHurt = 0.3f;

        [Header("Hit-stop (real seconds)")]
        public bool HitStopEnabled = true;
        public float HitStopOnHit = 0.025f;
        public float HitStopOnCrit = 0.06f;
        public float HitStopOnKill = 0.08f;
        [Range(0f, 1f)] public float HitStopTimeScale = 0.05f;

        private const float SparkLife = 0.2f;

        private sealed class Spark
        {
            public SpriteRenderer Renderer;
            public float Born, Size, Spin;
            public Color Color;
        }

        private readonly List<Spark> _active = new List<Spark>();
        private readonly Stack<Spark> _pool = new Stack<Spark>();
        private float _stopUntil = -1f, _restoreScale = 1f;

        /// <summary>True while a hit-stop is holding time (tests / debug).</summary>
        public bool IsHitStopped => _stopUntil >= 0f;

        private void OnEnable()
        {
            Combatant.AnyDamaged += OnAnyDamaged;
            Combatant.AnyDied += OnAnyDied;
        }

        private void OnDisable()
        {
            Combatant.AnyDamaged -= OnAnyDamaged;
            Combatant.AnyDied -= OnAnyDied;
            EndHitStop();
        }

        private static bool IsPlayer(Combatant c) => c != null && PrototypeBootstrap.Player != null && c == PrototypeBootstrap.Player.Self;

        private void OnAnyDamaged(Combatant target, DamageResult result, Combatant source)
        {
            if (target == null || result.IsMiss) return;
            Vector3 at = target.transform.position + Vector3.up * 0.9f;
            if (source != null)
            {
                // Nudge the spark towards the attacker so it reads as "the contact point".
                Vector3 toSource = CombatService.FlatDirection(target.transform.position, source.transform.position);
                at += toSource * 0.25f;
            }

            if (IsPlayer(target))
            {
                SpawnSpark(at, 0.9f, new Color(1f, 0.35f, 0.3f));
                QuarterViewCamera.Shake(ShakeOnPlayerHurt);
                return;
            }

            if (!IsPlayer(source))
            {
                if (result.Amount > 0) SpawnSpark(at, 0.6f, new Color(1f, 1f, 1f, 0.7f));
                return;
            }

            if (result.Amount <= 0) return; // fully absorbed
            if (result.IsCritical)
            {
                SpawnSpark(at, 1.9f, new Color(1f, 0.82f, 0.25f));
                SpawnSpark(at, 1.1f, Color.white);
                QuarterViewCamera.Shake(ShakeOnCrit);
                HitStop(HitStopOnCrit);
            }
            else
            {
                SpawnSpark(at, 1.15f, new Color(1f, 0.97f, 0.85f));
                QuarterViewCamera.Shake(ShakeOnHit);
                HitStop(HitStopOnHit);
            }
        }

        private void OnAnyDied(Combatant victim, Combatant killer)
        {
            if (victim == null || !IsPlayer(killer)) return;
            Vector3 at = victim.transform.position + Vector3.up * 0.6f;
            SpawnSpark(at, 2.6f, new Color(1f, 0.6f, 0.3f, 0.9f));
            GroundEffect.Spawn(victim.transform.position, 2.4f, new Color(1f, 0.8f, 0.5f), 0.3f);
            QuarterViewCamera.Shake(ShakeOnKill);
            HitStop(HitStopOnKill);
        }

        // ---------- hit-stop ----------

        /// <summary>Slows time for <paramref name="seconds"/> of real time. Overlapping calls extend, never stack.</summary>
        public void HitStop(float seconds)
        {
            if (!HitStopEnabled || seconds <= 0f) return;
            if (_stopUntil < 0f)
            {
                if (Time.timeScale <= 0f) return; // paused: leave it alone
                _restoreScale = Time.timeScale;
                Time.timeScale = _restoreScale * HitStopTimeScale;
            }
            _stopUntil = Mathf.Max(_stopUntil, Time.unscaledTime + seconds);
        }

        private void EndHitStop()
        {
            if (_stopUntil < 0f) return;
            _stopUntil = -1f;
            Time.timeScale = _restoreScale;
        }

        // ---------- sparks ----------

        private void SpawnSpark(Vector3 position, float size, Color color)
        {
            var s = _pool.Count > 0 ? _pool.Pop() : CreateSpark();
            s.Renderer.gameObject.SetActive(true);
            s.Renderer.transform.position = position;
            s.Born = Time.unscaledTime;
            s.Size = size;
            s.Spin = Random.Range(0f, 90f);
            s.Color = color;
            _active.Add(s);
            Animate(s, 0f);
        }

        private Spark CreateSpark()
        {
            var go = new GameObject("HitSpark");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PlaceholderSprites.Spark;
            sr.sortingOrder = 15;
            return new Spark { Renderer = sr };
        }

        private void Update()
        {
            if (_stopUntil >= 0f && Time.unscaledTime >= _stopUntil) EndHitStop();
        }

        private void LateUpdate()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var s = _active[i];
                float t = (Time.unscaledTime - s.Born) / SparkLife;
                if (t >= 1f)
                {
                    s.Renderer.gameObject.SetActive(false);
                    _active.RemoveAt(i);
                    _pool.Push(s);
                    continue;
                }
                Animate(s, t);
            }
        }

        private static void Animate(Spark s, float t)
        {
            var tr = s.Renderer.transform;
            CameraFacing.Billboard(tr);
            tr.Rotate(0f, 0f, s.Spin + t * 40f, Space.Self);
            // Pop out fast, then shrink while fading.
            float grow = t < 0.25f ? Mathf.Lerp(0.4f, 1.15f, t / 0.25f) : Mathf.Lerp(1.15f, 0.7f, (t - 0.25f) / 0.75f);
            tr.localScale = Vector3.one * (s.Size * grow);
            var c = s.Color;
            c.a *= 1f - t * t;
            s.Renderer.color = c;
        }
    }
}
