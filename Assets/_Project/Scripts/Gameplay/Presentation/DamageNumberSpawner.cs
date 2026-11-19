using System.Collections.Generic;
using ProjectJ.Core.Combat;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Pooled floating damage / heal numbers for every hit in the scene, plus free text popups.</summary>
    public sealed class DamageNumberSpawner : MonoBehaviour
    {
        private const float Lifetime = 0.8f;
        private const float Rise = 1.1f;

        private sealed class Popup
        {
            public TextMesh Text;
            public Vector3 Origin;
            public float Born;
            public Color Color;
            public float Life;
            public float Size;
            public float Pop;
        }

        private static DamageNumberSpawner _instance;

        /// <summary>Floating text (e.g. "LEVEL UP!") if a spawner exists in the scene.</summary>
        public static void ShowText(Vector3 position, string text, Color color, float sizeScale = 1f, float life = 1.2f)
        {
            if (_instance == null) return;
            _instance.Show(position + Vector3.up * 1.6f, text, color, 0.05f * sizeScale, life);
        }

        private readonly List<Popup> _active = new List<Popup>();
        private readonly Stack<Popup> _pool = new Stack<Popup>();
        private Font _font;

        private void OnEnable()
        {
            _instance = this;
            Combatant.AnyDamaged += OnAnyDamaged;
            Combatant.AnyHealed += OnAnyHealed;
        }

        private void OnDisable()
        {
            if (_instance == this) _instance = null;
            Combatant.AnyDamaged -= OnAnyDamaged;
            Combatant.AnyHealed -= OnAnyHealed;
        }

        private void OnAnyHealed(Combatant target, int amount, Combatant source) =>
            Show(Jitter(target), "+" + amount, new Color(0.45f, 1f, 0.5f), 0.05f, Lifetime);

        private static Vector3 Jitter(Combatant target) =>
            target.transform.position + new Vector3(Random.Range(-0.3f, 0.3f), 1.6f, 0f);

        private void Awake() => _font = GameFonts.Ui;

        private void OnAnyDamaged(Combatant target, DamageResult result, Combatant source)
        {
            if (result.IsMiss)
            {
                Show(Jitter(target), "MISS", new Color(0.8f, 0.8f, 0.85f), 0.04f, Lifetime);
                return;
            }
            if (result.Amount <= 0 && result.Absorbed > 0)
            {
                Show(Jitter(target), "흡수", new Color(0.6f, 0.85f, 1f), 0.045f, Lifetime);
                return;
            }
            string text = result.IsCritical ? result.Amount + "!" : result.Amount.ToString();
            var color = target.Team == Team.Player
                ? new Color(1f, 0.35f, 0.35f)
                : result.IsCritical ? new Color(1f, 0.85f, 0.2f) : Color.white;
            Show(Jitter(target), text, color, result.IsCritical ? 0.075f : 0.05f, Lifetime, result.IsCritical ? 1.8f : 1.35f);
        }

        private void Show(Vector3 origin, string text, Color color, float size, float life, float pop = 1f)
        {
            var p = _pool.Count > 0 ? _pool.Pop() : CreatePopup();
            p.Text.gameObject.SetActive(true);
            p.Text.text = text;
            p.Size = size;
            p.Pop = pop;
            p.Text.characterSize = size * pop;
            p.Color = color;
            p.Origin = origin;
            p.Born = Time.time;
            p.Life = life;
            _active.Add(p);
        }

        private Popup CreatePopup()
        {
            var go = new GameObject("DamageNumber");
            go.transform.SetParent(transform, false);
            var tm = go.AddComponent<TextMesh>();
            tm.font = _font;
            tm.fontSize = 64;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _font.material;
            mr.sortingOrder = 20;
            return new Popup { Text = tm };
        }

        private void LateUpdate()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var p = _active[i];
                float t = (Time.time - p.Born) / p.Life;
                if (t >= 1f)
                {
                    p.Text.gameObject.SetActive(false);
                    _active.RemoveAt(i);
                    _pool.Push(p);
                    continue;
                }
                p.Text.transform.position = p.Origin + Vector3.up * (Rise * (1f - (1f - t) * (1f - t)));
                // Pop: starts oversized and snaps down to normal size in the first ~12% of its life.
                float pop = t < 0.12f ? Mathf.Lerp(p.Pop, 1f, t / 0.12f) : 1f;
                p.Text.characterSize = p.Size * pop;
                CameraFacing.Billboard(p.Text.transform);
                var c = p.Color;
                c.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                p.Text.color = c;
            }
        }
    }
}
