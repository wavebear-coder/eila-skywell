using System;
using ProjectJ.Core.Cosmetics;
using ProjectJ.Core.Missions;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// 과제 창. 일일: today's 3 offers (each pays a different 뽑기권) — pick one, finish it, 받기 1장. 주간: 3 과제, 1장 each.
    /// </summary>
    internal sealed class MissionPanel
    {
        private static readonly Color CardIdle = new Color(0.14f, 0.16f, 0.21f, 0.97f);
        private static readonly Color CardChosen = new Color(0.32f, 0.27f, 0.12f, 0.97f);
        private static readonly Color CardLocked = new Color(0.1f, 0.1f, 0.12f, 0.9f);
        private static readonly Color Go = new Color(0.25f, 0.55f, 0.95f);
        private static readonly Color Claim = new Color(0.85f, 0.55f, 0.15f);
        private static readonly Color Off = new Color(0.25f, 0.25f, 0.28f);

        private readonly GameObject _root;
        private readonly Text _dailyHeader, _weeklyHeader;
        private readonly Image[] _cardBg = new Image[MissionRules.DailyOffers];
        private readonly Text[] _cardText = new Text[MissionRules.DailyOffers];
        private readonly Button[] _cardButton = new Button[MissionRules.DailyOffers];
        private readonly Image[] _cardButtonBg = new Image[MissionRules.DailyOffers];
        private readonly Text[] _cardButtonText = new Text[MissionRules.DailyOffers];
        private readonly Text[] _weekText = new Text[3];
        private readonly Button[] _weekButton = new Button[3];
        private readonly Image[] _weekButtonBg = new Image[3];
        private readonly Text[] _weekButtonText = new Text[3];
        private MissionBoard _bound;

        public event Action<string, Color> Message;
        public bool IsOpen => _root.activeSelf;

        private static PrototypeBootstrap Boot => PrototypeBootstrap.Instance;

        public MissionPanel(RectTransform canvas)
        {
            var dim = NewImage("MissionPanel", canvas, new Color(0f, 0f, 0f, 0.5f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;
            var frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.09f, 0.12f, 0.97f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 860f));
            var title = NewText("Title", frame, 40, TextAnchor.MiddleLeft);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(200f, -55f), new Vector2(300f, 60f));
            title.text = "과제";
            var close = NewButton(frame, "Close", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -55f), new Vector2(140f, 60f));

            _dailyHeader = NewText("DailyHeader", frame, 28, TextAnchor.MiddleLeft);
            Anchor(_dailyHeader.rectTransform, new Vector2(0f, 1f), new Vector2(700f, -125f), new Vector2(1300f, 44f));
            _dailyHeader.supportRichText = true;
            for (int i = 0; i < MissionRules.DailyOffers; i++)
            {
                int index = i;
                var card = NewImage($"Daily{i}", frame, CardIdle);
                Anchor(card.rectTransform, new Vector2(0f, 1f), new Vector2(50f + 215f + i * 440f, -290f), new Vector2(430f, 260f));
                _cardBg[i] = card;
                var text = NewText("Text", card.transform, 26, TextAnchor.UpperCenter);
                Anchor(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -85f), new Vector2(400f, 150f));
                text.supportRichText = true;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                _cardText[i] = text;
                var b = NewButton(card.transform, "Action", "", 28, Go, () => OnDaily(index));
                Anchor(b.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 45f), new Vector2(240f, 62f));
                _cardButton[i] = b.button;
                _cardButtonBg[i] = b.background;
                _cardButtonText[i] = b.label;
            }

            _weeklyHeader = NewText("WeeklyHeader", frame, 28, TextAnchor.MiddleLeft);
            Anchor(_weeklyHeader.rectTransform, new Vector2(0f, 1f), new Vector2(700f, -460f), new Vector2(1300f, 44f));
            _weeklyHeader.supportRichText = true;
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                var row = NewImage($"Weekly{i}", frame, CardIdle);
                Anchor(row.rectTransform, new Vector2(0f, 1f), new Vector2(700f, -540f - i * 95f), new Vector2(1300f, 84f));
                var text = NewText("Text", row.transform, 26, TextAnchor.MiddleLeft);
                Anchor(text.rectTransform, new Vector2(0f, 0.5f), new Vector2(530f, 0f), new Vector2(1020f, 80f));
                text.supportRichText = true;
                _weekText[i] = text;
                var b = NewButton(row.transform, "Claim", "", 28, Claim, () => OnWeekly(index));
                Anchor(b.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(-130f, 0f), new Vector2(220f, 62f));
                _weekButton[i] = b.button;
                _weekButtonBg[i] = b.background;
                _weekButtonText[i] = b.label;
            }
            _root.SetActive(false);
        }

        private static MissionBoard Board
        {
            get
            {
                var boot = Boot;
                if (boot == null) return null;
                boot.Missions.Roll(boot.MissionClock());
                return boot.Missions;
            }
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
            var b = Boot != null ? Boot.Missions : null;
            if (b != _bound)
            {
                if (_bound != null) _bound.Changed -= Refresh;
                _bound = b;
                if (_bound != null) _bound.Changed += Refresh;
                Refresh();
            }
            if (Time.frameCount % 30 == 0) Refresh(); // reset timers
        }

        private static string Ticket(GachaBanner banner) => $"{CosmeticCatalog.BannerName(banner)} 뽑기권 1장";

        private static string Left(TimeSpan t) => t.TotalHours >= 24 ? $"{(int)t.TotalDays}일 {t.Hours}시간" : $"{(int)t.TotalHours}시간 {t.Minutes}분";

        public void Refresh()
        {
            if (!IsOpen) return;
            var board = Board;
            if (board == null) return;
            var now = Boot.MissionClock();
            _dailyHeader.text = $"<color=#FFD25A>일일 과제</color>  3개 중 1개를 골라 완료하면 뽑기권 1장   " +
                                $"<size=20><color=#AAAAAA>초기화까지 {Left(MissionRules.NextDay(now) - now)}</color></size>";
            for (int i = 0; i < MissionRules.DailyOffers; i++)
            {
                var def = board.DailyOffer(i);
                var banner = board.DailyBanner(i);
                bool chosen = board.DailyChosen == i;
                bool locked = board.DailyChosen >= 0 && !chosen;
                int progress = chosen ? board.DailyProgress : 0;
                _cardBg[i].color = chosen ? CardChosen : locked ? CardLocked : CardIdle;
                string status = chosen ? $"<color=#FFFFFF>{progress:N0} / {def.Target:N0}</color>" : locked ? "<color=#777777>오늘은 다른 과제를 골랐습니다</color>" : "";
                _cardText[i].text = $"<color={(locked ? "#888888" : "#FFFFFF")}>{def.Name}</color>\n" +
                                    $"<size=22><color={(locked ? "#777777" : "#8FD3FF")}>보상: {Ticket(banner)}</color></size>\n{status}";
                string label;
                Color color;
                bool interactable;
                if (!chosen && !locked)
                {
                    label = "선택";
                    color = Go;
                    interactable = board.DailyChosen < 0;
                }
                else if (chosen && board.DailyClaimed)
                {
                    label = "완료";
                    color = Off;
                    interactable = false;
                }
                else if (chosen && board.DailyDone)
                {
                    label = "받기";
                    color = Claim;
                    interactable = true;
                }
                else
                {
                    label = chosen ? "진행 중" : "-";
                    color = Off;
                    interactable = false;
                }
                _cardButtonText[i].text = label;
                _cardButtonBg[i].color = color;
                _cardButton[i].interactable = interactable;
            }

            _weeklyHeader.text = $"<color=#FFD25A>주간 과제</color>  과제마다 뽑기권 1장   " +
                                 $"<size=20><color=#AAAAAA>초기화까지 {Left(MissionRules.NextWeek(now) - now)} (월요일 0시)</color></size>";
            for (int i = 0; i < MissionRules.Weekly.Length; i++)
            {
                var def = MissionRules.Weekly[i];
                bool done = board.WeeklyDone(i), claimed = board.WeeklyClaimed[i];
                _weekText[i].text = $"{def.Name}   <color=#FFFFFF>{board.WeeklyProgress[i]:N0} / {def.Target:N0}</color>   " +
                                    $"<size=22><color=#8FD3FF>보상: {Ticket((GachaBanner)i)}</color></size>";
                _weekButtonText[i].text = claimed ? "완료" : done ? "받기" : "진행 중";
                _weekButtonBg[i].color = !claimed && done ? Claim : Off;
                _weekButton[i].interactable = done && !claimed;
            }
        }

        private void OnDaily(int index)
        {
            var board = Board;
            if (board == null) return;
            if (board.DailyChosen < 0)
            {
                if (board.ChooseDaily(index))
                    Message?.Invoke($"오늘의 과제: {board.DailyOffer(index).Name}", new Color(0.6f, 0.9f, 1f));
            }
            else if (board.DailyChosen == index && board.ClaimDaily(Boot.Cosmetics) == ClaimResult.Claimed)
                Message?.Invoke($"일일 과제 완료! {Ticket(board.DailyBanner(index))}", new Color(1f, 0.85f, 0.4f));
            Refresh();
        }

        private void OnWeekly(int index)
        {
            var board = Board;
            if (board == null) return;
            if (board.ClaimWeekly(index, Boot.Cosmetics) == ClaimResult.Claimed)
                Message?.Invoke($"주간 과제 완료! {Ticket((GachaBanner)index)}", new Color(1f, 0.85f, 0.4f));
            Refresh();
        }
    }
}
