using System;
using System.Collections.Generic;
using ProjectJ.Core.Items;
using ProjectJ.Core.Save;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// 설정 (full screen): tabs along the top (게임 · 전투 · 자동 보급 · 계정); each tab is a list of rows —
    /// the option's name and a one-line hint on the left, a segmented choice (켜기/끄기, 5단계 …) or a − value + stepper on the right.
    /// 계정 holds save status, 지금 저장, 데이터 초기화 (two-step) and version info. 근처 탐지 항목 opens its own overlay.
    /// </summary>
    internal sealed class SettingsPanel
    {
        private const float RowHeight = 96f, FirstRowY = -250f, RowSide = 110f;
        private static readonly Color OnColor = new Color(0.27f, 0.36f, 0.5f, 1f), OffColor = new Color(0.1f, 0.11f, 0.15f, 1f);
        private static readonly string[] OnOff = { "켜기", "끄기" };

        private readonly GameObject _root, _confirm, _detectRoot;
        private readonly RectTransform _panel;
        private readonly Image[] _detectBgs = new Image[Core.Detection.DetectRules.AllKinds.Length];
        private readonly Text[] _detectLabels = new Text[Core.Detection.DetectRules.AllKinds.Length];
        private readonly List<RectTransform> _tabs = new List<RectTransform>();
        private readonly List<(Image bg, Text label, Image underline)> _tabButtons = new List<(Image, Text, Image)>();
        private readonly List<Action> _refreshers = new List<Action>();
        private readonly Text _status;
        private int _tab;
        private float _rowY;

        public bool IsOpen => _root.activeSelf;

        public SettingsPanel(RectTransform canvas)
        {
            var dim = NewImage("SettingsPanel", canvas, new Color(0.05f, 0.06f, 0.09f, 1f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;
            _panel = dim.rectTransform;

            var icon = NewImage("Icon", _panel, Color.white, ItemIcons.Menu("settings"));
            icon.preserveAspect = true;
            Anchor(icon.rectTransform, new Vector2(0f, 1f), new Vector2(RowSide - 20f, -58f), new Vector2(56f, 56f));
            var title = NewText("Title", _panel, 40, TextAnchor.MiddleLeft);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(RowSide + 20f + 150f, -58f), new Vector2(300f, 60f));
            title.text = "설정";
            var close = IconButton(_panel, "SettingsClose", ItemIcons.Menu("close"), "닫기", Vector2.one * HudTop.IconSize, () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(HudTop.IconX(0), HudTop.IconY), Vector2.one * HudTop.IconSize);

            // ---------- 게임 ----------
            BeginTab("게임");
            Segmented("UI 크기", "버튼 · 글자 · 창 크기 (바로 적용)", GameSettings.UiScaleNames,
                () => GameSettings.UiScaleLevel, v => GameSettings.UiScaleLevel = v);
            Segmented("화면 흔들림", "강한 공격 · 피격 시 화면이 흔들립니다", OnOff,
                () => GameSettings.ScreenShake ? 0 : 1, v => GameSettings.ScreenShake = v == 0);
            Segmented("프레임", "60 FPS는 부드럽지만 배터리 · 발열이 늘어납니다", new[] { "30 FPS", "60 FPS" },
                () => GameSettings.HighFrameRate ? 1 : 0, v => GameSettings.HighFrameRate = v == 1);
            ActionRow("근처 탐지 항목", "미니맵 옆 탐지 목록에 표시할 대상", "항목 설정", () => SetDetectOpen(true));
            ActionRow("첫 접속 안내", "이 캐릭터의 단계 안내를 처음부터 다시 보여 줍니다", "안내 다시 보기", () =>
            {
                var boot = PrototypeBootstrap.Instance;
                if (boot == null) return;
                boot.Tutorial.Replay();
                SetOpen(false);
            });

            // ---------- 전투 ----------
            BeginTab("전투");
            Segmented("자동 물약", "HP가 기준 아래로 내려가면 HP 물약을 마십니다", OnOff,
                () => GameSettings.AutoPotion ? 0 : 1, v => GameSettings.AutoPotion = v == 0);
            Stepper("자동 물약 기준", "이 HP 이하에서 마십니다",
                () => $"HP <color=#FFD25A>{GameSettings.AutoPotionHpPercent}%</color> 이하",
                d => GameSettings.AutoPotionHpPercent += d * GameSettings.AutoPotionHpStep);
            Segmented("자동 분해", "주운 장비 중 이 등급 이하를 바로 파편 조각으로 (더 좋은 장비 · 잠금 제외)", GradeChoices(),
                () => GameSettings.AutoDismantleGrade + 1, v => GameSettings.AutoDismantleGrade = v - 1);
            var chase = new string[GameSettings.AutoChaseRanges.Length];
            for (int i = 0; i < chase.Length; i++) chase[i] = $"{GameSettings.AutoChaseRanges[i]}m";
            Segmented("추적 범위", "자동 전투를 시작한 위치에서 이 거리 안의 몬스터만 공격", chase,
                () => Array.IndexOf(GameSettings.AutoChaseRanges, GameSettings.AutoChaseRange),
                v => GameSettings.AutoChaseRange = GameSettings.AutoChaseRanges[v]);
            Segmented("물약 소진 시 귀환", "필드에서 HP 물약이 다 떨어지면 마을로 돌아갑니다", OnOff,
                () => GameSettings.AutoRecallWhenOutOfPotions ? 0 : 1, v => GameSettings.AutoRecallWhenOutOfPotions = v == 0);
            Note("적대 플레이어: 자동 전투는 먼저 공격해 온 플레이어에게만 반격합니다 (침입 경고의 교전 · 귀환 · 무시는 직접).");

            // ---------- 자동 보급 ----------
            BeginTab("자동 보급");
            Segmented("자동 보급", "마을로 귀환하면 잡화상에게 걸어가 판매 · 물약 구매", OnOff,
                () => GameSettings.AutoSupply ? 0 : 1, v => GameSettings.AutoSupply = v == 0);
            Stepper("HP 물약 구매", "이 개수까지 채웁니다",
                () => $"<color=#FFD25A>{GameSettings.AutoSupplyPotions}</color>개",
                d => GameSettings.AutoSupplyPotions += d * GameSettings.SupplyPotionsStep);
            Segmented("자동 판매", "이 등급 이하 장비를 팝니다 (▲ · 잠금 제외)", GradeChoices(),
                () => GameSettings.AutoSellGrade + 1, v => GameSettings.AutoSellGrade = v - 1);
            Segmented("가방 가득 시 귀환", "가방이 가득 차면 마을로 돌아갑니다", OnOff,
                () => GameSettings.AutoRecallWhenBagFull ? 0 : 1, v => GameSettings.AutoRecallWhenBagFull = v == 0);
            Segmented("창고 보관", "판매 후에도 가득하면 창고지기에게 맡깁니다 (▲ · 잠금 제외)", OnOff,
                () => GameSettings.AutoStore ? 0 : 1, v => GameSettings.AutoStore = v == 0);
            Segmented("보급 후 사냥터 복귀", "자동 귀환이었으면 마지막 사냥터로 돌아갑니다", OnOff,
                () => GameSettings.ReturnAfterSupply ? 0 : 1, v => GameSettings.ReturnAfterSupply = v == 0);

            // ---------- 계정 ----------
            var account = BeginTab("계정");
            _status = NewText("Status", account, 26, TextAnchor.UpperLeft);
            var srt = _status.rectTransform;
            srt.anchorMin = srt.anchorMax = new Vector2(0f, 1f);
            srt.pivot = new Vector2(0f, 1f);
            srt.anchoredPosition = new Vector2(RowSide, FirstRowY + 40f);
            srt.sizeDelta = new Vector2(1200f, 320f);
            _status.horizontalOverflow = HorizontalWrapMode.Wrap;
            _status.supportRichText = true;
            var save = NewButton(account, "SaveNow", "지금 저장", 30, new Color(0.25f, 0.55f, 0.95f), () =>
            {
                var boot = PrototypeBootstrap.Instance;
                if (boot != null) boot.SaveNow();
                Refresh();
            });
            Anchor(save.background.rectTransform, new Vector2(0f, 1f), new Vector2(RowSide + 160f, FirstRowY - 330f), new Vector2(320f, 72f));
            var reset = NewButton(account, "ResetData", "데이터 초기화", 30, new Color(0.6f, 0.25f, 0.25f), () =>
            {
                _confirm.transform.SetAsLastSibling();
                _confirm.SetActive(true);
            });
            Anchor(reset.background.rectTransform, new Vector2(0f, 1f), new Vector2(RowSide + 520f, FirstRowY - 330f), new Vector2(320f, 72f));

            // Confirmation overlay.
            var confirm = NewImage("Confirm", _panel, new Color(0.03f, 0.03f, 0.05f, 0.97f));
            Stretch(confirm.rectTransform);
            _confirm = confirm.gameObject;
            var question = NewText("Question", confirm.transform, 32, TextAnchor.MiddleCenter);
            Anchor(question.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(900f, 200f));
            question.horizontalOverflow = HorizontalWrapMode.Wrap;
            question.supportRichText = true;
            question.text = GameSession.Active
                ? "이 캐릭터의 레벨·장비·가방·창고·재화가 초기화됩니다.\n<size=22><color=#AAAAAA>외형 보관함은 유지 · 기존 저장 파일은 백업(.bak)으로 남습니다.</color></size>"
                : "모든 직업의 레벨·장비·가방·재화가 초기화됩니다.\n<size=22><color=#AAAAAA>기존 저장 파일은 백업(.bak)으로 남습니다.</color></size>";
            var yes = NewButton(confirm.transform, "ConfirmReset", "초기화", 30, new Color(0.7f, 0.25f, 0.25f), () =>
            {
                var boot = PrototypeBootstrap.Instance;
                if (boot != null) boot.ResetSave();
            });
            Anchor(yes.background.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-170f, -120f), new Vector2(280f, 72f));
            var no = NewButton(confirm.transform, "CancelReset", "취소", 30, new Color(0.3f, 0.3f, 0.35f), () => _confirm.SetActive(false));
            Anchor(no.background.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(170f, -120f), new Vector2(280f, 72f));
            _confirm.SetActive(false);

            // 탐지 항목 overlay: one toggle per kind (ON = listed).
            var detectBg = NewImage("DetectFilter", _panel, new Color(0.04f, 0.05f, 0.07f, 1f));
            Stretch(detectBg.rectTransform);
            _detectRoot = detectBg.gameObject;
            var detectTitle = NewText("Title", detectBg.transform, 34, TextAnchor.MiddleCenter);
            Anchor(detectTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(900f, 60f));
            detectTitle.text = "근처 탐지 항목";
            var detectHint = NewText("Hint", detectBg.transform, 22, TextAnchor.MiddleCenter);
            Anchor(detectHint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(1100f, 40f));
            detectHint.text = "OFF로 둔 항목은 탐지 목록(미니맵 옆)에 나오지 않습니다";
            detectHint.color = new Color(1f, 1f, 1f, 0.6f);
            var kinds = Core.Detection.DetectRules.AllKinds;
            for (int i = 0; i < kinds.Length; i++)
            {
                var kind = kinds[i];
                int col = i % 2, row = i / 2;
                var b = NewButton(detectBg.transform, "Detect" + kind, "", 28, Color.white, () =>
                {
                    GameSettings.SetDetectEnabled(kind, !GameSettings.DetectEnabled(kind));
                    RefreshDetect();
                });
                Anchor(b.background.rectTransform, new Vector2(0.5f, 1f), new Vector2(col == 0 ? -220f : 220f, -230f - row * 100f), new Vector2(400f, 76f));
                b.label.supportRichText = true;
                _detectBgs[i] = b.background;
                _detectLabels[i] = b.label;
            }
            var detectClose = NewButton(detectBg.transform, "DetectFilterClose", "확인", 30, new Color(0.25f, 0.55f, 0.95f), () => SetDetectOpen(false));
            Anchor(detectClose.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(280f, 72f));
            _detectRoot.SetActive(false);

            ShowTab(0);
            _root.SetActive(false);
        }

        private static string[] GradeChoices() => new[]
        {
            "끔", ItemGrades.DisplayName(ItemGrade.Normal), $"{ItemGrades.DisplayName(ItemGrade.Magic)} 이하", $"{ItemGrades.DisplayName(ItemGrade.Rare)} 이하",
        };

        // ---------- building ----------

        private RectTransform BeginTab(string name)
        {
            int index = _tabs.Count;
            var content = NewRect($"Tab{index}", _panel);
            Stretch(content);
            _tabs.Add(content);
            _rowY = FirstRowY;

            const float w = 240f;
            var b = NewButton(_panel, $"SettingsTab{index}", name, 32, OffColor, () => ShowTab(index));
            Anchor(b.background.rectTransform, new Vector2(0f, 1f), new Vector2(RowSide + w * 0.5f + index * (w + 12f), -150f), new Vector2(w, 70f));
            var line = NewImage("Underline", b.background.transform, new Color(1f, 0.75f, 0.35f));
            Anchor(line.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(w, 4f));
            line.raycastTarget = false;
            _tabButtons.Add((b.background, b.label, line));
            return content;
        }

        private RectTransform Current => _tabs[_tabs.Count - 1];

        /// <summary>Row frame: name + hint on the left, a thin line under it. Returns the row (controls anchor to its right edge).</summary>
        private RectTransform Row(string label, string hint)
        {
            var row = NewImage("Row", Current, new Color(0.1f, 0.11f, 0.15f, 1f)).rectTransform;
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.offsetMin = new Vector2(RowSide - 20f, 0f);
            row.offsetMax = new Vector2(-RowSide + 20f, 0f);
            row.anchoredPosition = new Vector2(row.anchoredPosition.x, _rowY);
            row.sizeDelta = new Vector2(row.sizeDelta.x, RowHeight - 8f);
            _rowY -= RowHeight;
            var name = NewText("Label", row, 30, TextAnchor.MiddleLeft);
            var nrt = name.rectTransform;
            nrt.anchorMin = nrt.anchorMax = new Vector2(0f, 0.5f);
            nrt.pivot = new Vector2(0f, 0.5f);
            nrt.anchoredPosition = new Vector2(24f, 12f);
            nrt.sizeDelta = new Vector2(700f, 40f);
            name.text = label;
            var sub = NewText("Hint", row, 20, TextAnchor.MiddleLeft);
            var hrt = sub.rectTransform;
            hrt.anchorMin = hrt.anchorMax = new Vector2(0f, 0.5f);
            hrt.pivot = new Vector2(0f, 0.5f);
            hrt.anchoredPosition = new Vector2(24f, -20f);
            hrt.sizeDelta = new Vector2(760f, 30f);
            sub.text = hint;
            sub.color = new Color(1f, 1f, 1f, 0.5f);
            return row;
        }

        private void Segmented(string label, string hint, string[] options, Func<int> get, Action<int> set)
        {
            var row = Row(label, hint);
            float w = options.Length > 4 ? 150f : 170f;
            var bgs = new Image[options.Length];
            var labels = new Text[options.Length];
            for (int i = 0; i < options.Length; i++)
            {
                int value = i;
                var b = NewButton(row, $"Option{i}", options[i], 24, OffColor, () =>
                {
                    set(value);
                    RefreshAll();
                });
                Anchor(b.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(-16f - w * 0.5f - (options.Length - 1 - i) * w, 0f), new Vector2(w - 4f, 64f));
                bgs[i] = b.background;
                labels[i] = b.label;
            }
            _refreshers.Add(() =>
            {
                int current = get();
                for (int i = 0; i < bgs.Length; i++)
                {
                    bgs[i].color = i == current ? OnColor : OffColor;
                    labels[i].color = i == current ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                }
            });
        }

        private void Stepper(string label, string hint, Func<string> value, Action<int> step)
        {
            var row = Row(label, hint);
            var minus = NewButton(row, "Down", "−", 36, OffColor, () =>
            {
                step(-1);
                RefreshAll();
            });
            Anchor(minus.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(-16f - 300f - 40f, 0f), new Vector2(80f, 64f));
            var plus = NewButton(row, "Up", "+", 36, OffColor, () =>
            {
                step(1);
                RefreshAll();
            });
            Anchor(plus.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(-16f - 40f, 0f), new Vector2(80f, 64f));
            var text = NewText("Value", row, 28, TextAnchor.MiddleCenter);
            Anchor(text.rectTransform, new Vector2(1f, 0.5f), new Vector2(-16f - 80f - 110f, 0f), new Vector2(220f, 64f));
            text.supportRichText = true;
            _refreshers.Add(() => text.text = value());
        }

        private void ActionRow(string label, string hint, string button, Action act)
        {
            var row = Row(label, hint);
            var b = NewButton(row, "Action", button, 26, new Color(0.3f, 0.45f, 0.6f, 0.95f), act);
            Anchor(b.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(-16f - 150f, 0f), new Vector2(300f, 64f));
        }

        private void Note(string text)
        {
            var t = NewText("Note", Current, 22, TextAnchor.UpperLeft);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(RowSide, _rowY - 10f);
            rt.sizeDelta = new Vector2(1400f, 60f);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.color = new Color(1f, 1f, 1f, 0.5f);
            t.text = text;
        }

        // ---------- state ----------

        private void ShowTab(int index)
        {
            _tab = index;
            for (int i = 0; i < _tabs.Count; i++)
            {
                bool on = i == index;
                _tabs[i].gameObject.SetActive(on);
                var (bg, label, line) = _tabButtons[i];
                bg.color = on ? new Color(0.14f, 0.16f, 0.22f, 1f) : new Color(0f, 0f, 0f, 0f);
                label.color = on ? new Color(1f, 0.85f, 0.55f) : new Color(1f, 1f, 1f, 0.55f);
                line.enabled = on;
            }
            RefreshAll();
        }

        private void RefreshAll()
        {
            foreach (var r in _refreshers) r();
            Refresh();
        }

        private void SetDetectOpen(bool open)
        {
            _detectRoot.SetActive(open);
            if (open)
            {
                _detectRoot.transform.SetAsLastSibling();
                RefreshDetect();
            }
        }

        private void RefreshDetect()
        {
            var kinds = Core.Detection.DetectRules.AllKinds;
            for (int i = 0; i < kinds.Length; i++)
            {
                bool on = GameSettings.DetectEnabled(kinds[i]);
                var c = DetectionPanel.KindColor(kinds[i]);
                _detectBgs[i].color = on ? new Color(c.r * 0.55f, c.g * 0.55f, c.b * 0.55f, 0.95f) : new Color(0.2f, 0.2f, 0.24f, 0.9f);
                _detectLabels[i].text = $"{Core.Detection.DetectRules.KindName(kinds[i])}  {(on ? "<color=#FFFFFF>ON</color>" : "<color=#888888>OFF</color>")}";
            }
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            _confirm.SetActive(false);
            if (_detectRoot != null) _detectRoot.SetActive(false);
            if (!open) return;
            _root.transform.SetAsLastSibling();
            RefreshAll();
        }

        public void Refresh()
        {
            if (!IsOpen || _status == null) return;
            var boot = PrototypeBootstrap.Instance;
            if (boot == null) return;

            string saved = boot.LastSavedAt.HasValue ? boot.LastSavedAt.Value.ToString("HH:mm:ss") : "아직 없음";
            string mode = boot.UseSaveFile ? "켜짐 (변경 후 2초 뒤 · 앱 전환/종료 시)" : "<color=#FF8C78>꺼짐 (테스트 모드)</color>";
            string load;
            switch (boot.LoadStatus)
            {
                case SaveLoadStatus.Loaded: load = "저장 데이터를 불러왔습니다"; break;
                case SaveLoadStatus.RecoveredFromCorrupt: load = "<color=#FF8C78>저장 파일이 손상되어 새로 시작했습니다 (백업 보관)</color>"; break;
                case SaveLoadStatus.NewerVersion: load = "<color=#FF8C78>더 새로운 버전의 저장 파일이라 불러오지 않았습니다 (이번 실행은 저장하지 않음)</color>"; break;
                default: load = "새 계정"; break;
            }
            _status.text =
                $"자동 저장: {mode}\n마지막 저장: {saved}\n시작 상태: {load}\n\n" +
                $"<color=#AAAAAA>버전 {Application.version} · 저장 형식 v{SaveData.CurrentVersion}\n" +
                $"{(boot.Saves != null ? boot.Saves.Path : "-")}\n" +
                "한글 글꼴: 나눔고딕 (SIL Open Font License 1.1)</color>";
        }
    }
}
