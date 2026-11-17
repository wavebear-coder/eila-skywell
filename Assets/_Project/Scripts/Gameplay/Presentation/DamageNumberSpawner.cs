using System.Collections.Generic;
using ProjectJ.Core.Combat;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Pooled floating damage numbers for every hit in the scene.</summary>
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
        }

        private readonly List<Popup> _active = new List<Popup>();
        private readonly Stack<Popup> _pool = new Stack<Popup>();
        private Font _font;

        private void OnEnable() => Combatant.AnyDamaged += OnAnyDamaged;
        private void OnDisable() => Combatant.AnyDamaged -= OnAnyDamaged;

        private void Awake() => _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        private void OnAnyDamaged(Combatant target, DamageResult result, Combatant source)
        {
            var p = _pool.Count > 0 ? _pool.Pop() : CreatePopup();
            p.Text.gameObject.SetActive(true);
            p.Text.text = result.IsCritical ? result.Amount + "!" : result.Amount.ToString();
            p.Text.characterSize = result.IsCritical ? 0.07f : 0.05f;
            p.Color = target.Team == Team.Player
                ? new Color(1f, 0.35f, 0.35f)
                : result.IsCritical ? new Color(1f, 0.85f, 0.2f) : Color.white;
            p.Origin = target.transform.position + new Vector3(Random.Range(-0.3f, 0.3f), 1.6f, 0f);
            p.Born = Time.time;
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
                float t = (Time.time - p.Born) / Lifetime;
                if (t >= 1f)
                {
                    p.Text.gameObject.SetActive(false);
                    _active.RemoveAt(i);
                    _pool.Push(p);
                    continue;
                }
                p.Text.transform.position = p.Origin + Vector3.up * (Rise * (1f - (1f - t) * (1f - t)));
                CameraFacing.Billboard(p.Text.transform);
                var c = p.Color;
                c.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                p.Text.color = c;
            }
        }
    }
}
