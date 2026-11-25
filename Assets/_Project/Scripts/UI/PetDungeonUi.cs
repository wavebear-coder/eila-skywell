using System.Text;
using ProjectJ.Core.Cosmetics;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// 펫 경험치 던전 UI: entry window (6 단계 tabs from Lv.15, reward odds, today's entry), a status bar while inside
    /// (monsters left · time) with 포기, and the result window (펫 경험치 결정 소 · 중 · 대) with 나가기.
    /// </summary>
    internal sealed class PetDungeonPanel
    {
        private static readonly Color Good = new Color(0.55f, 1f, 0.65f);

        private readonly GameObject _root, _status, _result;
        private readonly Text _title, _body, _enterLabel, _statusText, _resultText;
        private readonly Button _enter;
        private readonly Image[] _tabBg = new Image[PetDungeonRules.TierCount];
        private readonly Text[] _tabText = new Text[PetDungeonRules.TierCount];

        public event System.Action<string, Color> Message;
        public bool IsOpen => _root.activeSelf;

        private static PrototypeBootstrap Boot => PrototypeBootstrap.Instance;
        private static PetDungeonController Dungeon => Boot != null ? Boot.PetDungeon : null;

        public PetDungeonPanel(RectTransform canvas)
        {
            // Entry window.
            var dim = NewImage("PetDungeonPanel", canvas, new Color(0f, 0f, 0f, 0.5f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;
            var frame = NewImage("Frame", dim.transform, new Color(0.07f, 0.1f, 0.09f, 0.97f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 780f));
            _title = NewText("Title", frame, 40, TextAnchor.MiddleLeft);
            Anchor(_title.rectTransform, new Vector2(0f, 1f), new Vector2(420f, -55f), new Vector2(780f, 70f));
            _title.supportRichText = true;
            var close = NewButton(frame, "Close", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -55f), new Vector2(140f, 60f));
            for (int i = 0; i < PetDungeonRules.TierCount; i++)
            {
                int index = i;
                var tab = NewButton(frame, $"Tier{i}", "", 22, Color.white, () => Select(index));
                Anchor(tab.background.rectTransform, new Vector2(0f, 1f), new Vector2(125f + i * 210f, -130f), new Vector2(195f, 64f));
                tab.label.supportRichText = true;
                _tabBg[i] = tab.background;
                _tabText[i] = tab.label;
            }
            _body = NewText("Body", frame, 26, TextAnchor.UpperLeft);
            var rt = _body.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(50f, -190f);
            rt.sizeDelta = new Vector2(1200f, 440f);
            _body.supportRichText = true;
            _body.horizontalOverflow = HorizontalWrapMode.Wrap;
            var enter = NewButton(frame, "Enter", "입장", 34, new Color(0.3f, 0.65f, 0.45f), Enter);
            Anchor(enter.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 75f), new Vector2(420f, 84f));
            _enter = enter.button;
            _enterLabel = enter.label;
            _root.SetActive(false);

            // Status bar while inside.
            var bar = NewImage("PetDungeonStatus", canvas, new Color(0f, 0f, 0f, 0.55f));
            Anchor(bar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -320f), new Vector2(900f, 64f)); // below the second menu row
            _status = bar.gameObject;
            _statusText = NewText("Text", bar.transform, 28, TextAnchor.MiddleLeft);
            Anchor(_statusText.rectTransform, new Vector2(0f, 0.5f), new Vector2(330f, 0f), new Vector2(640f, 60f));
            _statusText.supportRichText = true;
            var quit = NewButton(bar.transform, "GiveUp", "포기", 26, new Color(0.5f, 0.3f, 0.3f), () => Dungeon?.Abandon());
            Anchor(quit.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(-80f, 0f), new Vector2(140f, 54f));
            _status.SetActive(false);

            // Result window.
            var rdim = NewImage("PetDungeonResult", canvas, new Color(0f, 0f, 0f, 0.55f));
            Stretch(rdim.rectTransform);
            _result = rdim.gameObject;
            var rframe = NewImage("Frame", rdim.transform, new Color(0.07f, 0.1f, 0.09f, 0.97f)).rectTransform;
            Anchor(rframe, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 520f));
            _resultText = NewText("Text", rframe, 30, TextAnchor.UpperCenter);
            Anchor(_resultText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -205f), new Vector2(820f, 330f)); // centre-pivoted: top edge 40 below the frame top
            _resultText.supportRichText = true;
            var leave = NewButton(rframe, "Leave", "나가기", 32, new Color(0.25f, 0.55f, 0.95f), () => Dungeon?.Leave());
            Anchor(leave.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(360f, 80f));
            _result.SetActive(false);
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            if (!open) return;
            _root.transform.SetAsLastSibling();
            var d = Dungeon;
            var p = PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null;
            if (d != null && p != null && !d.IsActive) d.Select(Mathf.Max(0, PetDungeonRules.HighestFor(p.Level)));
            Refresh();
        }

        private void Select(int tier)
        {
            Dungeon?.Select(tier);
            Refresh();
        }

        private void Enter()
        {
            var d = Dungeon;
            if (d == null) return;
            if (d.Begin()) SetOpen(false);
            else
            {
                d.CanStart(out var why);
                Message?.Invoke(why ?? "입장할 수 없습니다", new Color(1f, 0.55f, 0.45f));
                Refresh();
            }
        }

        private void Refresh()
        {
            var d = Dungeon;
            if (d == null || !IsOpen) return;
            var p = PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null;
            int level = p != null ? p.Level : 1;
            for (int i = 0; i < PetDungeonRules.TierCount; i++)
            {
                var t = PetDungeonRules.Tiers[i];
                bool open = level >= t.Level;
                _tabText[i].text = open ? $"{i + 1}단계 <size=16>Lv.{t.Level}</size>" : $"<color=#888888>{i + 1}단계 Lv.{t.Level}</color>";
                _tabBg[i].color = i == d.Selected ? new Color(0.3f, 0.65f, 0.45f) : new Color(0.2f, 0.22f, 0.24f);
            }
            var tier = d.Current;
            _title.text = $"펫 경험치 던전 <size=23><color=#AAAAAA>{tier.Index + 1}단계</color></size>";
            int left = d.Lockout.Remaining;
            var sb = new StringBuilder();
            sb.Append($"입장 Lv.{tier.Level} · 몬스터 Lv.{Mathf.Min(tier.Level, HuntingGrounds.MaxLevel)}\n");
            sb.Append($"곧게 뻗은 길 — 일반 몬스터 {PetDungeonRules.Monsters}마리를 지나 끝의 <color=#E0A0FF>수호자</color>를 쓰러뜨리면 클리어 (제한 {d.TimeLimit / 60f:0}분)\n\n");
            sb.Append($"<color=#FFD25A>보상</color>  펫 경험치 결정 {tier.ItemCount}개\n");
            sb.Append($"   소 (+{PetDungeonRules.ExpOf(PetExpItem.Small)}) {tier.SmallChance * 100f:0}%  ·  " +
                      $"중 (+{PetDungeonRules.ExpOf(PetExpItem.Medium):N0}) {tier.MediumChance * 100f:0}%  ·  " +
                      $"<color=#FFD25A>대 (+{PetDungeonRules.ExpOf(PetExpItem.Large):N0}) {tier.LargeChance * 100f:0}%</color>\n");
            sb.Append($"   평균 펫 경험치 {tier.ExpectedExp:N0}\n\n");
            sb.Append($"오늘 입장 {left}/{PetDungeonRules.DailyEntries}  <color=#AAAAAA>(모든 단계 합산 · 매일 0시 초기화 · 실패하면 차감 안 됨)</color>");
            _body.text = sb.ToString();
            bool can = d.CanStart(out var why);
            _enter.interactable = can;
            _enterLabel.text = can ? "입장" : left <= 0 ? "오늘 입장 완료" : level < tier.Level ? $"Lv.{tier.Level}부터" : "입장 불가";
        }

        /// <summary>Per-frame: status bar and the result window follow the run.</summary>
        public void Tick()
        {
            var d = Dungeon;
            bool running = d != null && d.State == PetDungeonState.Running;
            _status.SetActive(running);
            if (running)
            {
                float left = Mathf.Max(0f, d.TimeLimit - d.Elapsed);
                _statusText.text = $"펫 던전 {d.Selected + 1}단계  ·  남은 몬스터 <color=#FFD25A>{d.MonstersLeft}</color>/{PetDungeonRules.Monsters + 1}" +
                                   $"  ·  {Mathf.FloorToInt(left / 60f)}:{Mathf.FloorToInt(left % 60f):00}";
            }
            bool done = d != null && (d.State == PetDungeonState.Cleared || d.State == PetDungeonState.Failed);
            if (done && !_result.activeSelf)
            {
                _result.SetActive(true);
                _result.transform.SetAsLastSibling();
                _resultText.text = d.State == PetDungeonState.Cleared ? ClearedText(d) : "<size=40><color=#FF8C78>실패</color></size>\n\n입장 횟수는 차감되지 않았습니다.";
                if (d.State == PetDungeonState.Cleared) Message?.Invoke("펫 경험치 던전 클리어!", Good);
            }
            else if (!done && _result.activeSelf) _result.SetActive(false);
            if (IsOpen && Time.frameCount % 30 == 0) Refresh();
        }

        private static string ClearedText(PetDungeonController d)
        {
            var r = d.LastRewards ?? new int[3];
            var sb = new StringBuilder("<size=40><color=#7CFF9A>클리어!</color></size>\n\n");
            if (r[0] + r[1] + r[2] == 0) return sb.Append("오늘 보상은 이미 받았습니다.").ToString();
            sb.Append("<color=#AAAAAA>획득</color>\n");
            for (int i = 2; i >= 0; i--)
                if (r[i] > 0) sb.Append($"{PetDungeonRules.NameOf((PetExpItem)i)} ×{r[i]}\n");
            int exp = 0;
            for (int i = 0; i < 3; i++) exp += r[i] * PetDungeonRules.ExpOf((PetExpItem)i);
            sb.Append($"\n<size=22><color=#8CD8FF>펫 경험치 {exp:N0} — 외형 ▸ 펫 탭에서 사용</color></size>");
            return sb.ToString();
        }
    }
}
