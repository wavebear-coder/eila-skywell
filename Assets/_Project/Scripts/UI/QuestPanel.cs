using System;
using System.Linq;
using ProjectJ.Core.Quests;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// 퀘스트 창 (메뉴 ▸ 퀘스트). Left: the current main step — chapter, story, goal, progress, reward and 자동 이동.
    /// Right: every sub quest with its level, progress and reward. Quests finish and pay on their own (no claim button).
    /// </summary>
    internal sealed class QuestPanel
    {
        private const float SubRowHeight = 112f, SubRowGap = 6f; // title, 설명 (up to two lines), reward
        private const float RaidHeaderHeight = 44f;
        private const string LastRaidSub = "sub_raid90";
        private static readonly Color Card = new Color(0.14f, 0.16f, 0.21f, 0.97f);
        private static readonly Color CardDone = new Color(0.12f, 0.2f, 0.14f, 0.95f);
        private static readonly Color CardLocked = new Color(0.1f, 0.1f, 0.12f, 0.9f);
        private static readonly Color Go = new Color(0.25f, 0.55f, 0.95f);
        private static readonly Color Off = new Color(0.25f, 0.25f, 0.28f);

        private readonly GameObject _root;
        private readonly Text _chapter, _mainTitle, _mainStory, _mainGoal, _mainReward, _mainCount, _subHeader;
        private readonly Image _barFill;
        private readonly Button _goButton;
        private readonly Image _goBg;
        private readonly Text _goLabel;
        private readonly RectTransform _subContent;
        private Image[] _subBg = new Image[0];
        private Text[] _subText = new Text[0];
        private Text[] _subState = new Text[0];
        private Text _raidHeader;
        private int _shownLevel;
        /// <summary>Row → index in <see cref="QuestBook.Sub"/>: shown by level (raid subs grouped last), saved by position.</summary>
        private int[] _subOrder = new int[0];
        private QuestLog _bound;
        private bool _dirty;

        public event Action<string, Color> Message;
        public bool IsOpen => _root.activeSelf;

        private static PrototypeBootstrap Boot => PrototypeBootstrap.Instance;

        public QuestPanel(RectTransform canvas)
        {
            var dim = NewImage("QuestPanel", canvas, new Color(0f, 0f, 0f, 0.5f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;
            var frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.09f, 0.12f, 0.97f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 860f));
            var title = NewText("Title", frame, 40, TextAnchor.MiddleLeft);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(200f, -55f), new Vector2(300f, 60f));
            title.text = "퀘스트";
            var close = NewButton(frame, "Close", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -55f), new Vector2(140f, 60f));

            // ---- 메인 (left) ----
            var main = NewImage("Main", frame, Card).rectTransform;
            Anchor(main, new Vector2(0f, 1f), new Vector2(50f + 300f, -110f - 340f), new Vector2(600f, 680f));
            _chapter = Line(main, "Chapter", 26, -40f, 52f);
            _mainCount = NewText("Count", main, 20, TextAnchor.MiddleRight);
            Anchor(_mainCount.rectTransform, new Vector2(1f, 1f), new Vector2(-150f, -40f), new Vector2(260f, 40f));
            _mainCount.supportRichText = true;
            _mainTitle = Line(main, "QuestTitle", 34, -110f, 60f);
            _mainStory = Line(main, "Story", 24, -220f, 140f);
            _mainStory.horizontalOverflow = HorizontalWrapMode.Wrap;
            _mainStory.alignment = TextAnchor.UpperLeft;
            _mainGoal = Line(main, "Goal", 26, -340f, 48f);
            var bar = NewImage("Bar", main, new Color(0.05f, 0.05f, 0.07f, 1f)).rectTransform;
            Anchor(bar, new Vector2(0.5f, 1f), new Vector2(0f, -395f), new Vector2(540f, 22f));
            _barFill = NewImage("Fill", bar, new Color(0.95f, 0.75f, 0.25f));
            var frt = _barFill.rectTransform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = new Vector2(0f, 1f);
            frt.pivot = new Vector2(0f, 0.5f);
            frt.offsetMin = frt.offsetMax = Vector2.zero;
            _mainReward = Line(main, "Reward", 24, -460f, 80f);
            _mainReward.horizontalOverflow = HorizontalWrapMode.Wrap;
            var go = NewButton(main, "Go", "자동 이동", 30, Go, OnGo);
            Anchor(go.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(300f, 76f));
            _goButton = go.button;
            _goBg = go.background;
            _goLabel = go.label;

            // ---- 서브 (right, scroll) ----
            _subHeader = NewText("SubHeader", frame, 28, TextAnchor.MiddleLeft);
            Anchor(_subHeader.rectTransform, new Vector2(0f, 1f), new Vector2(680f + 340f, -130f), new Vector2(680f, 44f));
            _subHeader.supportRichText = true;
            var view = NewImage("SubView", frame, new Color(0f, 0f, 0f, 0.15f)).rectTransform;
            Anchor(view, new Vector2(0f, 1f), new Vector2(680f + 340f, -160f - 300f), new Vector2(680f, 600f));
            view.gameObject.AddComponent<RectMask2D>();
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            _subContent = NewRect("Content", view);
            _subContent.anchorMin = new Vector2(0f, 1f);
            _subContent.anchorMax = new Vector2(1f, 1f);
            _subContent.pivot = new Vector2(0.5f, 1f);
            _subContent.anchoredPosition = Vector2.zero;
            scroll.content = _subContent;
            scroll.viewport = view;
            _root.SetActive(false);
        }

        private static Text Line(RectTransform parent, string name, int size, float y, float height)
        {
            var t = NewText(name, parent, size, TextAnchor.MiddleLeft);
            Anchor(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(540f, height));
            t.supportRichText = true;
            return t;
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            if (!open) return;
            _root.transform.SetAsLastSibling();
            Refresh();
        }

        public void Tick()
        {
            if (!IsOpen) return;
            var log = Boot != null ? Boot.Quests : null;
            if (log != _bound)
            {
                if (_bound != null) _bound.Changed -= MarkDirty;
                _bound = log;
                if (_bound != null) _bound.Changed += MarkDirty;
                _dirty = true;
            }
            // Level-ups unlock steps and create raid quests without a log change.
            if (_dirty || (Boot != null && Boot.PlayerLevel != _shownLevel) || Time.frameCount % 30 == 0) Refresh();
        }

        private void MarkDirty() => _dirty = true;

        /// <summary>Builds the rows and the "레이드" title; <see cref="Refresh"/> places the ones that show.</summary>
        private void EnsureSubRows(int count)
        {
            if (_subBg.Length == count) return;
            for (int i = _subContent.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_subContent.GetChild(i).gameObject);
            _subBg = new Image[count];
            _subText = new Text[count];
            _subState = new Text[count];
            for (int i = 0; i < count; i++)
            {
                var row = NewImage($"Sub{i}", _subContent, Card);
                var rt = row.rectTransform;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.sizeDelta = new Vector2(-12f, SubRowHeight);
                var text = NewText("Text", row.transform, 21, TextAnchor.MiddleLeft);
                var trt = text.rectTransform;
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = new Vector2(14f, 2f);
                trt.offsetMax = new Vector2(-150f, -2f);
                text.supportRichText = true;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                var state = NewText("State", row.transform, 22, TextAnchor.MiddleRight);
                var srt = state.rectTransform;
                srt.anchorMin = new Vector2(1f, 0f);
                srt.anchorMax = Vector2.one;
                srt.pivot = new Vector2(1f, 0.5f);
                srt.offsetMin = new Vector2(-150f, 0f);
                srt.offsetMax = new Vector2(-14f, 0f);
                state.supportRichText = true;
                _subBg[i] = row;
                _subText[i] = text;
                _subState[i] = state;
            }
            _raidHeader = NewText("RaidHeader", _subContent, 26, TextAnchor.MiddleLeft);
            var hrt = _raidHeader.rectTransform;
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.sizeDelta = new Vector2(-40f, RaidHeaderHeight);
            _raidHeader.supportRichText = true;
            _raidHeader.text = "<color=#C8A0FF>레이드</color>";
        }

        public void Refresh()
        {
            _dirty = false;
            if (!IsOpen) return;
            var boot = Boot;
            if (boot == null) return;
            var book = boot.QuestBook;
            var log = boot.Quests;
            log.Sanitize(book);
            int level = boot.PlayerLevel;
            _shownLevel = level;

            // 메인
            var def = log.CurrentMain(book);
            int done = log.MainCompleted(book);
            _mainCount.text = $"<color=#AAAAAA>메인 진행 {done:N0} / {book.Main.Count:N0}</color>";
            if (def == null)
            {
                _chapter.text = "<color=#FFD25A>메인 퀘스트</color>";
                _mainTitle.text = "모든 메인 퀘스트 완료";
                // The chain ends at Lv.89; the story ends only once 벨자르 falls.
                int last = book.Sub.FindIndex(q => q.Id == LastRaidSub);
                bool ended = last >= 0 && log.SubDone[last];
                _mainStory.text = ended
                    ? "<color=#BBBBBB>균열의 근원을 끊었습니다. 다음 이야기는 레벨 확장과 함께 이어집니다.</color>"
                    : "<color=#BBBBBB>마지막 문이 열렸습니다. 남은 것은 심연 군주 벨자르입니다.</color>";
                _mainGoal.text = "";
                _mainReward.text = "";
                SetFill(1f);
                SetGo(false, "완료");
            }
            else
            {
                bool locked = level < def.Level;
                _chapter.text = $"<color=#FFD25A>메인 · {def.Chapter}</color>";
                _mainTitle.text = def.Title;
                _mainStory.text = $"<color=#CCCCCC>{def.Story}</color>";
                _mainGoal.text = locked
                    ? $"<color=#FF8A7A>Lv.{def.Level} 달성 후 진행</color>  <color=#888888>(지금 Lv.{level})</color>"
                    : $"{def.Objective}   <color=#FFFFFF>{log.MainProgress:N0} / {def.Target:N0}</color>";
                if (!locked && def.Stages > 1)
                    _mainGoal.text += $"  <color=#AAAAAA>(구간 {log.MainProgress / def.StageSize + 1}/{def.Stages})</color>";
                string split = def.Stages > 1 ? " (구간마다 나눠 지급)" : "";
                _mainReward.text = $"<color=#8FD3FF>보상: {QuestCatalog.RewardText(def.Reward)}{split}</color>";
                SetFill(locked ? 0f : (float)log.MainProgress / Mathf.Max(1, def.Target));
                SetGo(!locked && (def.Goal == QuestGoal.VisitTown || def.Goal == QuestGoal.KillMonsters), locked ? $"Lv.{def.Level} 필요" : "자동 이동");
            }

            // 서브
            int subs = book.Sub.Count;
            if (_subOrder.Length != subs) // OrderBy is stable: same level keeps the book's order
                _subOrder = Enumerable.Range(0, subs).OrderBy(n => book.Sub[n].Goal == QuestGoal.ClearRaid)
                    .ThenBy(n => book.Sub[n].Level).ToArray();
            EnsureSubRows(subs);
            int shown = 0;
            float top = 0f;
            bool raidTitle = false;
            for (int i = 0; i < subs; i++)
            {
                int n = _subOrder[i];
                var sub = book.Sub[n];
                bool hidden = log.SubHidden(book, n, level);
                _subBg[i].gameObject.SetActive(!hidden);
                if (hidden) continue;
                if (!raidTitle && sub.Goal == QuestGoal.ClearRaid) // above the first raid row that shows
                {
                    raidTitle = true;
                    _raidHeader.rectTransform.anchoredPosition = new Vector2(0f, -top);
                    top += RaidHeaderHeight + SubRowGap;
                }
                _subBg[i].rectTransform.anchoredPosition = new Vector2(0f, -top);
                top += SubRowHeight + SubRowGap;
                shown++;
                bool subDone = log.SubDone[n], subLocked = !subDone && log.SubLocked(book, n, level);
                _subBg[i].color = subDone ? CardDone : subLocked ? CardLocked : Card;
                string head = subLocked ? $"<color=#888888>{sub.Title}</color>" : sub.Title;
                // A locked quest keeps its 설명 to itself: later ones give the story away.
                string story = subLocked ? "" : $"<size=18><color=#BBBBBB>{sub.Story}</color></size>\n";
                _subText[i].text = $"{head}  <size=18><color=#AAAAAA>{sub.Objective}</color></size>\n" +
                                   story +
                                   $"<size=18><color={(subLocked ? "#666666" : "#8FD3FF")}>보상: {QuestCatalog.RewardText(sub.Reward)}</color></size>";
                _subState[i].text = subDone ? "<color=#7FE08A>완료</color>"
                    : subLocked ? $"<color=#FF8A7A>Lv.{sub.Level}</color>"
                    : $"{log.SubProgress[n]:N0} / {sub.Target:N0}";
            }
            _raidHeader.gameObject.SetActive(raidTitle);
            _subContent.sizeDelta = new Vector2(0f, top);
            _subHeader.text = $"<color=#C8A0FF>서브 퀘스트</color>  <size=20><color=#AAAAAA>완료 {log.SubCompleted()} / {shown} · 조건을 채우면 자동 완료</color></size>";
        }

        private void SetFill(float t)
        {
            var rt = _barFill.rectTransform;
            rt.anchorMax = new Vector2(Mathf.Clamp01(t), 1f);
        }

        private void SetGo(bool on, string label)
        {
            _goButton.interactable = on;
            _goBg.color = on ? Go : Off;
            _goLabel.text = label;
        }

        private void OnGo()
        {
            var boot = Boot;
            if (boot == null) return;
            bool ok = boot.TravelToQuest(out string message);
            if (!string.IsNullOrEmpty(message)) Message?.Invoke(message, ok ? new Color(0.6f, 0.9f, 1f) : new Color(1f, 0.6f, 0.5f));
            if (ok) SetOpen(false);
        }
    }
}
