using System.Text;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// 각성 창 (메뉴 ▸ 각성): both stages with condition, reward, 패시브 and state, the 2차 도전 button, plus the status
    /// bar (포기) and result window (다시 도전 · 나가기) of the 각성의 시험.
    /// </summary>
    internal sealed class AwakeningPanel
    {
        private readonly GameObject _root, _status, _result;
        private readonly Text _body, _challengeLabel, _statusText, _resultText;
        private readonly Button _challenge;
        private readonly GameObject _retry;

        public event System.Action<string, Color> Message;
        public bool IsOpen => _root.activeSelf;

        private static PrototypeBootstrap Boot => PrototypeBootstrap.Instance;
        private static AwakeningTrialController Trial => Boot != null ? Boot.AwakeningTrial : null;
        private static PlayerProgression Me =>
            PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null;

        public AwakeningPanel(RectTransform canvas)
        {
            var dim = NewImage("AwakeningPanel", canvas, new Color(0f, 0f, 0f, 0.5f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;
            var frame = NewImage("Frame", dim.transform, new Color(0.1f, 0.09f, 0.06f, 0.97f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200f, 760f));
            var title = NewText("Title", frame, 40, TextAnchor.MiddleLeft);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(200f, -55f), new Vector2(300f, 60f));
            title.text = "각성";
            var close = NewButton(frame, "Close", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -55f), new Vector2(140f, 60f));
            _body = NewText("Body", frame, 27, TextAnchor.UpperLeft);
            var rt = _body.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(50f, -120f);
            rt.sizeDelta = new Vector2(1100f, 500f);
            _body.supportRichText = true;
            _body.horizontalOverflow = HorizontalWrapMode.Wrap;
            var go = NewButton(frame, "Challenge", "2차 시험 입장", 32, new Color(0.7f, 0.55f, 0.2f), Challenge);
            Anchor(go.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(420f, 82f));
            _challenge = go.button;
            _challengeLabel = go.label;
            _root.SetActive(false);

            var bar = NewImage("TrialStatus", canvas, new Color(0f, 0f, 0f, 0.55f));
            Anchor(bar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -320f), new Vector2(900f, 64f));
            _status = bar.gameObject;
            _statusText = NewText("Text", bar.transform, 28, TextAnchor.MiddleLeft);
            Anchor(_statusText.rectTransform, new Vector2(0f, 0.5f), new Vector2(330f, 0f), new Vector2(640f, 60f));
            _statusText.supportRichText = true;
            var quit = NewButton(bar.transform, "GiveUp", "포기", 26, new Color(0.5f, 0.3f, 0.3f), () => Trial?.Abandon());
            Anchor(quit.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(-80f, 0f), new Vector2(140f, 54f));
            _status.SetActive(false);

            var rdim = NewImage("TrialResult", canvas, new Color(0f, 0f, 0f, 0.55f));
            Stretch(rdim.rectTransform);
            _result = rdim.gameObject;
            var rframe = NewImage("Frame", rdim.transform, new Color(0.1f, 0.09f, 0.06f, 0.97f)).rectTransform;
            Anchor(rframe, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 480f));
            _resultText = NewText("Text", rframe, 30, TextAnchor.UpperCenter);
            Anchor(_resultText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(820f, 300f));
            _resultText.supportRichText = true;
            var retry = NewButton(rframe, "Retry", "다시 도전", 30, new Color(0.7f, 0.55f, 0.2f), () => Trial?.Retry());
            Anchor(retry.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(-190f, 70f), new Vector2(340f, 80f));
            _retry = retry.background.gameObject;
            var leave = NewButton(rframe, "Leave", "나가기", 30, new Color(0.25f, 0.55f, 0.95f), () => Trial?.Leave());
            Anchor(leave.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(190f, 70f), new Vector2(340f, 80f));
            _result.SetActive(false);
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            if (!open) return;
            _root.transform.SetAsLastSibling();
            Refresh();
        }

        private void Challenge()
        {
            var t = Trial;
            if (t == null) return;
            if (t.Begin()) SetOpen(false);
            else
            {
                t.CanStart(out var why);
                Message?.Invoke(why ?? "입장할 수 없습니다", new Color(1f, 0.55f, 0.45f));
            }
        }

        private void Refresh()
        {
            var me = Me;
            var t = Trial;
            if (!IsOpen || me == null || me.Class == null) return;
            int done = me.Progress.Awakening, pending = Boot.PendingAwakening;
            var sb = new StringBuilder();
            for (int stage = 1; stage <= 2; stage++)
            {
                string state = done >= stage ? "<color=#7FE08A>완료</color>"
                    : pending == stage ? "<color=#FFD25A>퀘스트 진행 중</color>"
                    : "<color=#888888>잠김</color>";
                int level = Core.Growth.AwakeningRules.LevelOf(stage);
                sb.Append($"<b>{stage}차 각성 「{AwakeningCatalog.Name(me.Class.Id, stage)}」</b>   {state}\n");
                sb.Append($"<color=#BBBBBB>조건: Lv.{level} + {PrototypeBootstrap.AwakeningGoal(stage)}{(stage == 2 ? " · 1차 각성 완료" : "")}</color>\n");
                sb.Append($"패시브: <color=#8FD3FF>{AwakeningCatalog.Passive(me.Class.Id, stage)}</color>\n");
                sb.Append($"보상: 각성 스킬 · 공격 · 방어 · HP +{Core.Growth.AwakeningRules.StatPerStage * 100f:0}% · 칭호 · 오라\n\n");
            }
            sb.Append("<size=22><color=#AAAAAA>각성의 시험: 1인 입장 · 횟수 제한 없음 · 전리품 없음</color></size>");
            _body.text = sb.ToString();
            bool can = t != null && t.CanStart(out _);
            _challenge.interactable = can;
            _challengeLabel.text = done >= 2 ? "각성 완료" : can ? "2차 시험 입장" : "2차 시험 (잠김)";
        }

        /// <summary>Per-frame: status bar and result window follow the run.</summary>
        public void Tick()
        {
            var t = Trial;
            bool running = t != null && t.State == TrialState.Running;
            _status.SetActive(running);
            if (running && t.Boss != null)
                _statusText.text = $"각성의 시험  ·  보스 HP <color=#FFD25A>{t.Boss.HealthFraction * 100f:0}%</color>  ·  " +
                                   $"{Mathf.FloorToInt(t.Elapsed / 60f)}:{Mathf.FloorToInt(t.Elapsed % 60f):00}";
            bool done = t != null && (t.State == TrialState.Cleared || t.State == TrialState.Failed);
            if (done && !_result.activeSelf)
            {
                bool cleared = t.State == TrialState.Cleared;
                _result.SetActive(true);
                _result.transform.SetAsLastSibling();
                _retry.SetActive(!cleared);
                var me = Me;
                _resultText.text = cleared && me != null
                    ? $"<size=40><color=#FFD25A>2차 각성!</color></size>\n\n「{AwakeningCatalog.Name(me.Class.Id, 2)}」\n{AwakeningCatalog.Passive(me.Class.Id, 2)}"
                    : "<size=40><color=#FF8C78>실패</color></size>\n\n바로 다시 도전할 수 있습니다.";
            }
            else if (!done && _result.activeSelf) _result.SetActive(false);
            if (IsOpen && Time.frameCount % 30 == 0) Refresh();
        }
    }
}
