using System;
using ProjectJ.Core.Combat;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// 침입 경고: when a 적대 플레이어 starts hunting the player, a pulsing red bar under the location name shows who it is
    /// (이름 · 직업 · 레벨) with 교전 (지정 대상 → fight), 귀환 and 무시. 자동 사냥 waits for the answer (see
    /// <see cref="InvasionPrompt"/> for the timing).
    /// </summary>
    internal sealed class InvasionAlert
    {
        private readonly GameObject _root;
        private readonly Image _bg;
        private readonly Text _text;
        private readonly Action<string, Color> _toast;
        /// <summary>Starts 귀환; false when it couldn't.</summary>
        private readonly Func<bool> _flee;
        private readonly InvasionPrompt _prompt = new InvasionPrompt();
        private Combatant _invader;
        private PlayerController _player;
        private Combatant _listening;

        /// <summary>The hold on 자동 사냥 is renewed every frame and lapses by itself if the HUD stops updating.</summary>
        private const float HoldLease = 1f;

        /// <summary>Bar centre below the top edge.</summary>
        private const float BarY = -150f;

        public bool IsShowing => _root.activeSelf;

        public InvasionAlert(RectTransform canvas, Action<string, Color> toast, Func<bool> flee)
        {
            _toast = toast;
            _flee = flee;
            _bg = NewImage("InvasionAlert", canvas, new Color(0.55f, 0.08f, 0.06f, 0.88f));
            Anchor(_bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, BarY), new Vector2(820f, 70f));
            _root = _bg.gameObject;

            _text = NewText("Text", _bg.transform, 28, TextAnchor.MiddleLeft);
            Anchor(_text.rectTransform, new Vector2(0f, 0.5f), new Vector2(245f, 0f), new Vector2(460f, 64f));
            _text.supportRichText = true;
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _text.resizeTextForBestFit = true;
            _text.resizeTextMinSize = 16;
            _text.resizeTextMaxSize = 25;
            AddOutline(_text);

            Choice("InvasionFight", "교전", new Color(0.85f, 0.45f, 0.15f), -265f, Fight);
            Choice("InvasionFlee", "귀환", new Color(0.22f, 0.42f, 0.32f), -160f, Flee);
            Choice("InvasionIgnore", "무시", new Color(0.3f, 0.34f, 0.42f), -55f, Ignore);
            _root.SetActive(false);
        }

        /// <summary>Moves the bar down by <paramref name="offset"/> when the HUD shows another line above it.</summary>
        public void LowerBy(float offset) => _bg.rectTransform.anchoredPosition = new Vector2(0f, BarY - offset);

        private void Choice(string name, string label, Color color, float x, Action onClick)
        {
            var button = NewButton(_bg.transform, name, label, 26, color, onClick);
            Anchor(button.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(x, 0f), new Vector2(98f, 54f));
        }

        private void Fight()
        {
            if (_player == null || _invader == null) return;
            if (!_player.Engage(_invader))
            {
                _toast?.Invoke("지금은 공격할 수 없습니다", new Color(1f, 0.6f, 0.5f));
                return; // nothing was chosen
            }
            _toast?.Invoke($"교전: {NearbyDetector.NameOf(_invader)}", new Color(1f, 0.75f, 0.45f));
            _prompt.Fight(Time.time);
            Apply();
        }

        private void Flee()
        {
            if (_flee == null || !_flee()) return; // 귀환 didn't start: keep asking
            _prompt.Flee();
            Apply();
        }

        private void Ignore()
        {
            _prompt.Ignore(Time.time);
            Apply();
        }

        /// <summary>Call every frame.</summary>
        public void Tick(PlayerController player, Combatant invader)
        {
            if (_player != null && _player != player) _player.ReleaseAutoHunt();
            _player = player;
            Listen(player != null ? player.Self : null);
            bool dead = player != null && player.Self != null && player.Self.IsDead;
            if (dead) _prompt.Reset(); // a new life is warned again
            var boot = PrototypeBootstrap.Instance;
            // Town, 안전 구역 and instances end the warning at once, without waiting for the spawner's 1 s tick.
            _invader = !dead && player != null && player.Self != null && invader != null && !invader.IsDead &&
                       (boot == null || !boot.InInstance) && !Combatant.CombatBlocked(player.Self, invader)
                ? invader
                : null;

            bool wasVisible = _prompt.Visible;
            _prompt.Tick(_invader != null ? IdOf(_invader) : null, Time.time);
            if (!wasVisible && _prompt.Visible)
                _toast?.Invoke($"침입 경고! {NearbyDetector.NameOf(_invader)}이(가) 노리고 있습니다", new Color(1f, 0.45f, 0.35f));
            Apply();
        }

        private void Apply()
        {
            if (_player != null)
            {
                if (_prompt.HoldsAutoHunt) _player.HoldAutoHunt(HoldLease);
                else _player.ReleaseAutoHunt();
            }
            bool show = _prompt.Visible && _invader != null;
            if (show != _root.activeSelf) _root.SetActive(show); // stays under the modal windows (built after it)
            if (!show) return;
            var progression = _invader.GetComponent<PlayerProgression>();
            string cls = progression != null && progression.Class != null ? $" · {progression.Class.DisplayName}" : "";
            _text.text = $"<color=#FFD25A>침입 경고</color>  {NearbyDetector.NameOf(_invader)}{cls}";
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
            _bg.color = Color.Lerp(new Color(0.45f, 0.06f, 0.05f, 0.85f), new Color(0.8f, 0.12f, 0.08f, 0.95f), pulse);
        }

        private static string IdOf(Combatant invader)
        {
            var tag = invader.GetComponent<FieldPlayer>();
            return tag != null && tag.Id != null ? tag.Id : invader.name;
        }

        /// <summary>HUD teardown: stop listening and give 자동 사냥 back.</summary>
        public void Dispose()
        {
            Listen(null);
            if (_player != null) _player.ReleaseAutoHunt();
            _player = null;
            _prompt.Reset(); // a death while the HUD is off is not seen: don't keep who was asked about
        }

        private void Listen(Combatant self)
        {
            if (self == _listening) return;
            if (_listening != null) _listening.Damaged -= OnPlayerDamaged;
            _listening = self;
            if (_listening != null) _listening.Damaged += OnPlayerDamaged;
        }

        private void OnPlayerDamaged(DamageResult result, Combatant source)
        {
            if (source == null || source != _invader || result.IsMiss || result.Amount <= 0) return; // 피격 = it landed
            _prompt.Hit(Time.time);
            Apply();
        }
    }
}
