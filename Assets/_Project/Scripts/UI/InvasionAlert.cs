using System;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// 침입 경고: while a 적대 플레이어 hunts the player, a pulsing red bar under the location name shows who and how far,
    /// with 맞서기 (지정 대상 → fight) and 피하기 (귀환). 자동 전투 leaves 적대 플레이어 alone unless 설정 says otherwise,
    /// so the player decides.
    /// </summary>
    internal sealed class InvasionAlert
    {
        private readonly GameObject _root;
        private readonly Image _bg;
        private readonly Text _text;
        private readonly Action<string, Color> _toast;
        private readonly Action _flee;
        private Combatant _shown;
        private PlayerController _player;

        public bool Visible => _root.activeSelf;
        public Combatant Invader => _shown;

        public InvasionAlert(RectTransform canvas, Action<string, Color> toast, Action flee)
        {
            _toast = toast;
            _flee = flee;
            _bg = NewImage("InvasionAlert", canvas, new Color(0.55f, 0.08f, 0.06f, 0.88f));
            Anchor(_bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(820f, 70f));
            _root = _bg.gameObject;

            _text = NewText("Text", _bg.transform, 28, TextAnchor.MiddleLeft);
            Anchor(_text.rectTransform, new Vector2(0f, 0.5f), new Vector2(255f, 0f), new Vector2(490f, 64f));
            _text.supportRichText = true;
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _text.resizeTextForBestFit = true;
            _text.resizeTextMinSize = 16;
            _text.resizeTextMaxSize = 25;
            AddOutline(_text);

            var fight = NewButton(_bg.transform, "InvasionFight", "맞서기", 26, new Color(0.85f, 0.45f, 0.15f), Fight);
            Anchor(fight.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(-215f, 0f), new Vector2(130f, 54f));
            var fleeButton = NewButton(_bg.transform, "InvasionFlee", "피하기", 26, new Color(0.22f, 0.42f, 0.32f), () => _flee?.Invoke());
            Anchor(fleeButton.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(-75f, 0f), new Vector2(130f, 54f));
            _root.SetActive(false);
        }

        private void Fight()
        {
            if (_player == null || _shown == null) return;
            if (_player.Engage(_shown)) _toast?.Invoke($"맞서기: {NearbyDetector.NameOf(_shown)}", new Color(1f, 0.75f, 0.45f));
            else _toast?.Invoke("지금은 공격할 수 없습니다", new Color(1f, 0.6f, 0.5f));
        }

        /// <summary>Call every frame.</summary>
        public void Tick(PlayerController player, Combatant invader)
        {
            _player = player;
            bool show = player != null && invader != null && !invader.IsDead;
            if (show != _root.activeSelf) _root.SetActive(show); // stays under the modal windows (built after it)
            if (!show)
            {
                _shown = null;
                return;
            }
            if (invader != _shown)
            {
                _shown = invader;
                _toast?.Invoke($"침입 경고! {NearbyDetector.NameOf(invader)}이(가) 노리고 있습니다", new Color(1f, 0.45f, 0.35f));
            }
            Vector3 a = player.transform.position, b = invader.transform.position;
            float d = CombatantRegistry.FlatDistance(a, b);
            _text.text = $"<color=#FFD25A>침입 경고</color>  {NearbyDetector.NameOf(invader)} · {d:0}m {Direction(b - a)}";
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
            _bg.color = Color.Lerp(new Color(0.45f, 0.06f, 0.05f, 0.85f), new Color(0.8f, 0.12f, 0.08f, 0.95f), pulse);
        }

        /// <summary>8-way compass word (north = +Z, like the minimap).</summary>
        public static string Direction(Vector3 delta)
        {
            if (delta.x * delta.x + delta.z * delta.z < 0.01f) return "";
            float angle = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg; // 0 = north, clockwise
            int sector = Mathf.RoundToInt(((angle + 360f) % 360f) / 45f) % 8;
            string[] names = { "북쪽", "북동쪽", "동쪽", "남동쪽", "남쪽", "남서쪽", "서쪽", "북서쪽" };
            return names[sector];
        }
    }
}
