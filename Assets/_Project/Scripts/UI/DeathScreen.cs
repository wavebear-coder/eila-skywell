using System;
using System.Text;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// 사망 화면: the 사망 원인 in the middle (killing blow and who dealt how much in the last
    /// <see cref="DeathRecap.Window"/> seconds), with two buttons — 마을에서 부활하기 (counting down
    /// <see cref="PlayerController.RespawnDelay"/>; at 0 the player comes back in town anyway) and 마지막 사냥터로 이동
    /// (come back in town and walk straight back to the last hunting spot). Not shown in raids (respawn disabled there).
    /// </summary>
    internal sealed class DeathScreen
    {
        private readonly GameObject _root;
        private readonly Text _cause, _townLabel;
        private readonly Button _returnButton;
        private readonly Text _returnLabel;
        private PlayerController _shownFor;
        private DeathRecap _shownRecap;
        private int _shownSeconds = -1;

        public bool IsShowing => _root.activeSelf;

        /// <summary>Feedback (HUD toast).</summary>
        public event Action<string, Color> Message;

        public DeathScreen(RectTransform canvas)
        {
            var dim = NewImage("DeathScreen", canvas, new Color(0.08f, 0f, 0f, 0.55f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;

            var frame = NewImage("Frame", dim.transform, new Color(0.07f, 0.06f, 0.08f, 0.95f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1000f, 600f));

            var title = NewText("Title", frame, 52, TextAnchor.MiddleCenter);
            Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(900f, 80f));
            title.text = "쓰러졌습니다";
            title.color = new Color(1f, 0.45f, 0.4f);
            AddOutline(title);

            _cause = NewText("Cause", frame, 28, TextAnchor.UpperCenter);
            Anchor(_cause.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(900f, 280f));
            _cause.supportRichText = true;
            _cause.horizontalOverflow = HorizontalWrapMode.Wrap;

            var town = NewButton(frame, "ReviveInTown", "", 30, new Color(0.3f, 0.34f, 0.42f), ReviveInTown);
            Anchor(town.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(-230f, 75f), new Vector2(420f, 84f));
            _townLabel = town.label;
            _townLabel.supportRichText = true;

            var back = NewButton(frame, "ReturnToSpot", "", 30, new Color(0.25f, 0.55f, 0.95f), ReturnToLastSpot);
            Anchor(back.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(230f, 75f), new Vector2(420f, 84f));
            _returnButton = back.button;
            _returnLabel = back.label;
            _returnLabel.supportRichText = true;

            _root.SetActive(false);
        }

        /// <summary>Shows/hides with the player's state and counts the 마을 부활 timer down.</summary>
        public void Tick(PlayerController player)
        {
            bool show = player != null && player.Self != null && player.Self.IsDead && player.RespawnEnabled;
            if (_root.activeSelf != show)
            {
                _root.SetActive(show);
                if (show) _root.transform.SetAsLastSibling();
                _shownRecap = null;
                _shownSeconds = -1;
            }
            if (!show) return;

            if (player != _shownFor || player.LastDeath != _shownRecap)
            {
                _shownFor = player;
                _shownRecap = player.LastDeath;
                _cause.text = Describe(_shownRecap);
                var boot = PrototypeBootstrap.Instance;
                int spot = boot != null && boot.HasHuntingGrounds ? boot.LastHuntingSpot : 0;
                _returnButton.interactable = spot > 0;
                _returnLabel.text = spot > 0
                    ? $"마지막 사냥터로 이동\n<size=20><color=#CFE3FF>{HuntingGrounds.SpotName(spot)}</color></size>"
                    : "마지막 사냥터로 이동\n<size=20><color=#AAAAAA>기록 없음</color></size>";
            }
            int seconds = Mathf.CeilToInt(player.RespawnRemaining);
            if (seconds != _shownSeconds)
            {
                _shownSeconds = seconds;
                _townLabel.text = $"마을에서 부활하기  <color=#FFD25A>{seconds}</color>";
            }
        }

        /// <summary>Korean 사망 원인 text (also used by tests).</summary>
        internal static string Describe(DeathRecap recap)
        {
            if (recap == null || recap.Sources.Count == 0) return "<color=#AAAAAA>사망 원인을 알 수 없습니다.</color>";
            var sb = new StringBuilder();
            sb.Append($"<size=29>원인: <color=#FF8C78>{recap.Killer}</color></size>\n");
            sb.Append($"<color=#AAAAAA>마지막 일격 {recap.KillingBlow:N0} · 최근 {DeathRecap.Window:0}초간 받은 피해 {recap.TotalDamage:N0}</color>\n\n");
            int shown = 0;
            foreach (var s in recap.Sources)
            {
                if (shown++ >= 4) break;
                float share = recap.TotalDamage > 0 ? s.Damage * 100f / recap.TotalDamage : 0f;
                sb.Append($"{s.Name}  <color=#FFD25A>{s.Damage:N0}</color>  <color=#AAAAAA>({s.Hits}회");
                if (s.Crits > 0) sb.Append($" · 치명타 {s.Crits}");
                sb.Append($" · {share:0}%)</color>\n");
            }
            return sb.ToString();
        }

        private void ReviveInTown()
        {
            if (_shownFor != null) _shownFor.RespawnInTown();
        }

        private void ReturnToLastSpot()
        {
            var boot = PrototypeBootstrap.Instance;
            if (_shownFor == null || boot == null) return;
            if (!_shownFor.RespawnInTown()) return;
            boot.TravelToLastSpot(out string message);
            if (!string.IsNullOrEmpty(message)) Message?.Invoke(message, new Color(0.6f, 0.9f, 1f));
        }
    }
}
