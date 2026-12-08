using System;
using System.Collections.Generic;
using System.IO;
using ProjectJ.Core.Account;
using ProjectJ.Core.Combat;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// Title scene: 로그인 (guest, offline) → 서버 선택 → 캐릭터 선택 (시작 · 삭제) → 캐릭터 생성 (직업 → 외형 · 이름).
    /// Code-built like the HUD. Hands the picked character to the game scene through <see cref="GameSession"/>.
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        private const string GuestKey = "account.guest";
        private const string LastServerKey = "account.lastServer";
        private static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);
        private static readonly Color Panel = new Color(0.08f, 0.09f, 0.12f, 0.94f);
        private static readonly Color Card = new Color(0.14f, 0.15f, 0.2f, 0.95f);
        private static readonly Color CardSelected = new Color(0.26f, 0.36f, 0.6f, 0.98f);
        private static readonly Color Primary = new Color(0.25f, 0.55f, 0.95f);
        private static readonly Color Neutral = new Color(0.28f, 0.3f, 0.36f);
        private static readonly Color Danger = new Color(0.65f, 0.25f, 0.25f);

        [Tooltip("Account root override (tests). Empty = persistentDataPath/servers.")]
        public string AccountRoot;
        [Tooltip("Old single save to split into characters on first start. Empty = persistentDataPath/save.json.")]
        public string LegacySavePath;
        [Tooltip("Scene loaded on 게임 시작. Empty = no scene change (tests).")]
        public string GameSceneName = GameSession.GameScene;

        public enum Step { Login, Servers, Select, CreateClass, CreateLook }

        public Step Current { get; private set; }
        public AccountService Service { get; private set; }
        public string ServerId { get; private set; }
        public ServerAccount Account { get; private set; }
        public string SelectedId { get; private set; }
        public bool DeletePopupOpen => _deletePopup != null && _deletePopup.activeSelf;
        /// <summary>Raised after 게임 시작 handed the character to <see cref="GameSession"/>.</summary>
        public event Action<CharacterEntry> Started;

        private RectTransform _root;
        private bool _loading;
        private float _selectRefreshAt;
        private readonly Dictionary<Step, GameObject> _screens = new Dictionary<Step, GameObject>();
        private ClassData[] _classes;
        private readonly IRandomSource _random = new SystemRandomSource();

        private Text _loginButtonText;
        private GameObject _logoutButton;
        private RectTransform _serverList;
        private Text _selectTitle, _selectInfo;
        private RectTransform _slotList;
        private Image _selectPreview;
        private Button _startButton, _deleteButton;
        private GameObject _deletePopup;
        private Text _deleteText;
        private InputField _deleteInput;
        private Button _deleteConfirm;
        private RectTransform _classList;
        private Text _classInfo;
        private Image _classPreview;
        private int _classIndex;
        private CharacterAppearance _look = CharacterAppearance.Default(0);
        private int _facing;
        private Image _lookPreview;
        private Text _lookSummary;
        private readonly Dictionary<AppearancePart, Text> _partValues = new Dictionary<AppearancePart, Text>();
        private Text _heightValue;
        private InputField _nameInput;
        private Text _nameMessage;
        private Button _createButton;
        private Text _toast;
        private float _toastUntil;
        private GameObject _exitPopup;
        /// <summary>Raised instead of Application.Quit when set (tests).</summary>
        public Action QuitOverride;
        public bool ExitPopupOpen => _exitPopup != null && _exitPopup.activeSelf;

        private void Awake()
        {
            Service = new AccountService(AccountRoot);
            _classes = DefaultContent.CreateAllClasses();
            BuildCanvas();
            BuildLogin();
            BuildServers();
            BuildSelect();
            BuildCreateClass();
            BuildCreateLook();
            BuildDeletePopup();
            BuildExitPopup();
            _toast = NewText("Toast", _root, 30, TextAnchor.MiddleCenter);
            Anchor(_toast.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(1400f, 60f));
            AddOutline(_toast);
            _toast.enabled = false;
        }

        private void Start()
        {
            string legacy = string.IsNullOrEmpty(LegacySavePath) ? Path.Combine(Application.persistentDataPath, SaveService.DefaultFileName) : LegacySavePath;
            try
            {
                if (Service.MigrateLegacy(legacy, ClassName)) Toast("이전 저장 데이터를 캐릭터로 옮겼습니다");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ProjectJ] Legacy save migration failed: {e.Message}");
            }

            if (GameSession.ReturnToSelect && GameServers.Exists(GameSession.ServerId))
            {
                string server = GameSession.ServerId;
                GameSession.ReturnToSelect = false;
                GameSession.End();
                OpenServer(server);
            }
            else
            {
                GameSession.End();
                ShowLogin();
            }
        }

        private void Update()
        {
            if (_toast != null && _toast.enabled && Time.unscaledTime > _toastUntil) _toast.enabled = false;
            // Android 뒤로가기 arrives as Escape.
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Back();
            if (_selectRefreshAt > 0f && Time.unscaledTime >= _selectRefreshAt && Current == Step.Select) RefreshSelect(); // 삭제 대기 countdown
        }

        /// <summary>
        /// 뒤로가기: 타이틀 → 게임 종료 확인, 서버 선택 → 타이틀, 캐릭터 선택 → 서버 선택. Elsewhere it does nothing.
        /// </summary>
        public void Back()
        {
            if (_loading) return;
            switch (Current)
            {
                case Step.Login:
                    if (!ExitPopupOpen)
                    {
                        _exitPopup.transform.SetAsLastSibling();
                        _exitPopup.SetActive(true);
                    }
                    break;
                case Step.Servers:
                    ShowLogin();
                    break;
                case Step.Select:
                    ShowServers();
                    break;
            }
        }

        /// <summary>종료 팝업의 예.</summary>
        public void ConfirmQuit()
        {
            _exitPopup.SetActive(false);
            if (QuitOverride != null)
            {
                QuitOverride();
                return;
            }
#if UNITY_EDITOR
            Debug.Log("[ProjectJ] Quit (ignored in the editor)");
#else
            Application.Quit();
#endif
        }

        // ---------- flow (buttons call these; tests drive them directly) ----------

        public void Login()
        {
            PlayerPrefs.SetInt(GuestKey, 1);
            ShowServers();
        }

        public void Logout()
        {
            PlayerPrefs.DeleteKey(GuestKey);
            ShowLogin();
        }

        public void OpenServer(string serverId)
        {
            if (!GameServers.Exists(serverId)) return;
            ServerId = serverId;
            PlayerPrefs.SetString(LastServerKey, serverId);
            Account = Service.LoadAccount(serverId);
            SelectedId = Account.LastCharacterId;
            ShowSelect();
        }

        public void Select(string characterId)
        {
            if (Account?.Find(characterId) == null) return;
            SelectedId = characterId;
            RefreshSelect();
        }

        public bool StartGame()
        {
            var entry = Account?.Find(SelectedId);
            if (entry == null || entry.PendingDelete || _loading) return false;
            Account.LastCharacterId = entry.Id;
            Service.WriteAccount(ServerId, Account);
            GameSession.Begin(Service, ServerId, Account, entry.Id);
            Started?.Invoke(entry);
            if (!string.IsNullOrEmpty(GameSceneName))
            {
                _loading = true;
                var cls = ClassOf(entry.ClassId);
                LoadingScreen.Begin(GameSceneName, entry, cls != null ? cls.DisplayName : "", cls != null ? cls.Color : Color.gray);
            }
            return true;
        }

        public void OpenDeletePopup()
        {
            var entry = Account?.Find(SelectedId);
            if (entry == null || entry.PendingDelete) return;
            var cls = ClassOf(entry.ClassId);
            bool grace = entry.Level >= CharacterRules.GraceLevel;
            _deleteText.text = $"'{entry.Name}' ({(cls != null ? cls.DisplayName : "")} Lv.{entry.Level}) 캐릭터를 삭제합니다.\n" +
                               (grace
                                   ? $"<size=23><color=#FFD27A>Lv.{CharacterRules.GraceLevel} 이상 캐릭터는 {CharacterRules.Grace.TotalHours:0}시간 동안 삭제 대기 후 삭제됩니다.</color>\n" +
                                     "<color=#FF9A8A>대기 중에는 접속할 수 없고, 삭제를 취소할 수 없습니다.</color>\n"
                                   : "<size=23><color=#FF9A8A>삭제한 캐릭터의 레벨 · 장비 · 가방 · 창고는 되돌릴 수 없습니다.</color>\n") +
                               "<color=#B8BCC8>외형 보관함은 같은 서버의 다른 캐릭터가 계속 씁니다.\n확인을 위해 캐릭터 이름을 입력하세요.</color></size>";
            _deleteInput.text = "";
            _deleteConfirm.interactable = false;
            _deletePopup.SetActive(true);
        }

        /// <summary>Typing the name into the delete popup (the 삭제 button unlocks only on an exact match).</summary>
        public void TypeDeleteName(string name) => _deleteInput.text = name;

        public bool CanConfirmDelete => _deleteConfirm != null && _deleteConfirm.interactable;

        /// <summary>The popup's 삭제 button: only when the typed name matches.</summary>
        public bool ConfirmDelete()
        {
            if (!CanConfirmDelete) return false;
            var entry = Account?.Find(SelectedId);
            if (entry == null) return false;
            var result = Service.DeleteCharacter(ServerId, Account, entry.Id);
            if (result == DeleteResult.Deleted)
            {
                Toast($"'{entry.Name}' 캐릭터를 삭제했습니다");
                SelectedId = Account.LastCharacterId;
            }
            else if (result == DeleteResult.Scheduled) Toast($"'{entry.Name}' 캐릭터는 {CharacterRules.Grace.TotalHours:0}시간 뒤 삭제됩니다 (삭제 대기)");
            else return false;
            ShowSelect();
            return true;
        }

        public void BeginCreate()
        {
            if (Account == null) return;
            if (Account.IsFull)
            {
                Toast($"이 서버의 캐릭터 슬롯({GameServers.SlotsPerServer}개)이 가득 찼습니다");
                return;
            }
            _classIndex = 0;
            _look = CharacterAppearance.Default(0);
            _facing = 0;
            ShowScreen(Step.CreateClass);
            RefreshClassList();
        }

        public void PickClass(int index)
        {
            _classIndex = Mathf.Clamp(index, 0, _classes.Length - 1);
            RefreshClassList();
        }

        public void ToLook()
        {
            ShowScreen(Step.CreateLook);
            _nameInput.text = "";
            RefreshLook();
        }

        public CharacterAppearance Look => _look;
        public ClassId PickedClass => _classes[_classIndex].Id;
        public bool CanCreate => _createButton != null && _createButton.interactable;
        public string NameMessage => _nameMessage != null ? _nameMessage.text : "";

        public void StepPart(AppearancePart part, int delta)
        {
            _look.Step(part, delta);
            if (part == AppearancePart.Body)
            {
                // Switching body type starts from that body's default hair and face, keeping colours and height.
                var d = CharacterAppearance.Default(_look.Body);
                _look.HairStyle = d.HairStyle;
                _look.Face = d.Face;
            }
            RefreshLook();
        }

        public void StepHeight(int delta)
        {
            _look.Height = Mathf.Clamp((float)Math.Round(_look.Height + delta * 0.02f, 2), CharacterAppearance.MinHeight, CharacterAppearance.MaxHeight);
            RefreshLook();
        }

        public void RandomizeLook()
        {
            _look.Randomize(_random);
            RefreshLook();
        }

        public void SetName(string name)
        {
            _nameInput.text = name;
            RefreshName();
        }

        public CreateResult Create()
        {
            var result = Service.CreateCharacter(ServerId, Account, _nameInput.text, (int)PickedClass, _look,
                id => Enum.IsDefined(typeof(ClassId), id), out var entry);
            if (result == CreateResult.Ok)
            {
                SelectedId = entry.Id;
                Toast($"'{entry.Name}' 캐릭터를 만들었습니다");
                ShowSelect();
            }
            else if (result == CreateResult.SlotsFull) Toast("캐릭터 슬롯이 가득 찼습니다");
            else RefreshName();
            return result;
        }

        // ---------- screens ----------

        private void ShowScreen(Step s)
        {
            Current = s;
            foreach (var pair in _screens) pair.Value.SetActive(pair.Key == s);
            if (_deletePopup != null) _deletePopup.SetActive(false);
            if (_exitPopup != null) _exitPopup.SetActive(false);
        }

        private void ShowLogin()
        {
            ShowScreen(Step.Login);
            bool guest = PlayerPrefs.GetInt(GuestKey, 0) == 1;
            _loginButtonText.text = guest ? "시작하기" : "게스트로 시작";
            _logoutButton.SetActive(guest);
        }

        private void ShowServers()
        {
            ShowScreen(Step.Servers);
            Clear(_serverList);
            string last = PlayerPrefs.GetString(LastServerKey, "");
            for (int i = 0; i < GameServers.All.Length; i++)
            {
                var server = GameServers.All[i];
                int count = Service.LoadAccount(server.Id).Characters.Count;
                var card = NewButton(_serverList, $"Server_{server.Id}", "", 34, server.Id == last ? CardSelected : Card, () => OpenServer(server.Id));
                Anchor(card.background.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -110f - i * 180f), new Vector2(900f, 150f));
                card.label.supportRichText = true;
                card.label.alignment = TextAnchor.MiddleLeft;
                card.label.rectTransform.offsetMin = new Vector2(50f, 0f);
                string state = i == 0 ? "<color=#7CE08A>원활</color>" : "<color=#E8D27C>보통</color>";
                string recent = server.Id == last ? "  <size=22><color=#9EC8FF>최근 접속</color></size>" : "";
                card.label.text = $"{server.Name}{recent}\n<size=23><color=#B8BCC8>상태 {state}   ·   내 캐릭터 {count}/{GameServers.SlotsPerServer}</color></size>";
            }
        }

        private void ShowSelect()
        {
            ShowScreen(Step.Select);
            if (Account.Find(SelectedId) == null) SelectedId = (Account.FirstPlayable() ?? (Account.Characters.Count > 0 ? Account.Characters[0] : null))?.Id ?? "";
            RefreshSelect();
        }

        private void RefreshSelect()
        {
            int idx = GameServers.IndexOf(ServerId);
            _selectTitle.text = $"캐릭터 선택  <size=25><color=#9EC8FF>{(idx >= 0 ? GameServers.All[idx].Name : "")} 서버</color></size>";
            Clear(_slotList);
            for (int i = 0; i < GameServers.SlotsPerServer; i++)
            {
                float y = -110f - i * 190f;
                if (i < Account.Characters.Count)
                {
                    var c = Account.Characters[i];
                    var cls = ClassOf(c.ClassId);
                    var card = NewButton(_slotList, $"Slot{i}", "", 32, c.Id == SelectedId ? CardSelected : Card, () => Select(c.Id));
                    Anchor(card.background.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(640f, 170f));
                    card.label.supportRichText = true;
                    card.label.alignment = TextAnchor.MiddleLeft;
                    card.label.rectTransform.offsetMin = new Vector2(170f, 0f);
                    card.label.text = $"{c.Name}\n<size=22><color=#B8BCC8>{(cls != null ? cls.DisplayName : "?")} · Lv.{c.Level}</color></size>" +
                                      (c.PendingDelete ? $"\n<size=20><color=#FF9A8A>삭제 대기 · {Remaining(c)}</color></size>" : "");
                    if (c.PendingDelete) card.background.color = Color.Lerp(card.background.color, new Color(0.35f, 0.12f, 0.12f), 0.5f);
                    var face = NewImage("Face", card.background.transform, Color.white, Portrait(c.Appearance, cls, 0));
                    face.preserveAspect = true;
                    face.raycastTarget = false;
                    Anchor(face.rectTransform, new Vector2(0f, 0.5f), new Vector2(85f, 0f), new Vector2(120f, 160f));
                }
                else
                {
                    var empty = NewButton(_slotList, $"Slot{i}", "+  캐릭터 생성", 30, new Color(0.12f, 0.13f, 0.16f, 0.8f), BeginCreate);
                    Anchor(empty.background.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(640f, 170f));
                    empty.label.color = new Color(0.7f, 0.75f, 0.85f);
                }
            }

            var entry = Account.Find(SelectedId);
            bool has = entry != null;
            _startButton.interactable = has && !entry.PendingDelete;
            _deleteButton.interactable = has && !entry.PendingDelete;
            _selectRefreshAt = Account.Characters.Exists(c => c.PendingDelete) ? Time.unscaledTime + 30f : 0f;
            _selectPreview.enabled = has;
            if (has)
            {
                var cls = ClassOf(entry.ClassId);
                _selectPreview.sprite = Portrait(entry.Appearance, cls, 0);
                var a = entry.Appearance;
                _selectInfo.text = $"<size=41>{entry.Name}</size>\n{(cls != null ? $"{cls.DisplayName} ({cls.Role})" : "")} · Lv.{entry.Level}\n" +
                                   $"<size=22><color=#9AA0AE>{CharacterAppearance.BodyNames[a.Body]} · {a.HeightCm}cm · {CharacterAppearance.HairStyleNames[a.HairStyle]}" +
                                   $"{LastPlayed(entry)}</color></size>" +
                                   (entry.PendingDelete ? $"\n<size=25><color=#FF9A8A>삭제 대기 중 · {Remaining(entry)} 뒤 삭제</color></size>" : "");
            }
            else
            {
                _selectInfo.text = "캐릭터가 없습니다.\n<size=23><color=#9AA0AE>왼쪽 빈 슬롯을 눌러 캐릭터를 만드세요.</color></size>";
            }
        }

        private static string Remaining(CharacterEntry e)
        {
            var at = e.DeleteAt;
            if (at == null) return "곧";
            var left = at.Value - DateTime.UtcNow;
            if (left.TotalMinutes < 1) return "곧";
            return left.TotalHours >= 1 ? $"{(int)left.TotalHours}시간 {left.Minutes}분" : $"{left.Minutes}분";
        }

        private static string LastPlayed(CharacterEntry e)
        {
            if (!DateTime.TryParse(e.LastPlayedUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t)) return "";
            return $"\n최근 접속 {t.ToLocalTime():yyyy.MM.dd HH:mm}";
        }

        private void RefreshClassList()
        {
            Clear(_classList);
            for (int i = 0; i < _classes.Length; i++)
            {
                int index = i;
                var cls = _classes[i];
                var card = NewButton(_classList, $"Class_{cls.Id}", "", 30, i == _classIndex ? CardSelected : Card, () => PickClass(index));
                Anchor(card.background.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -80f - i * 140f), new Vector2(560f, 124f));
                card.label.supportRichText = true;
                card.label.text = $"{cls.DisplayName}\n<size=20><color=#B8BCC8>{cls.Role}</color></size>";
                var swatch = NewImage("Color", card.background.transform, cls.Color);
                swatch.raycastTarget = false;
                Anchor(swatch.rectTransform, new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(16f, 84f));
            }
            var picked = _classes[_classIndex];
            _classPreview.sprite = Portrait(_look, picked, 0);
            _classInfo.text = $"<size=45>{picked.DisplayName}</size>\n<color=#9EC8FF>{picked.Role}</color>\n\n{ClassBlurb(picked.Id)}";
        }

        private void RefreshLook()
        {
            var cls = _classes[_classIndex];
            int row = _facing <= 4 ? _facing : 8 - _facing; // 5–7 mirror rows 3–1
            _lookPreview.sprite = Portrait(_look, cls, row);
            _lookPreview.rectTransform.localScale = new Vector3(_facing > 4 ? -1f : 1f, 1f, 1f);
            float scale = Mathf.Lerp(0.88f, 1.12f, Mathf.InverseLerp(CharacterAppearance.MinHeight, CharacterAppearance.MaxHeight, _look.Height));
            _lookPreview.rectTransform.sizeDelta = new Vector2(420f, 630f) * scale;
            foreach (var pair in _partValues) pair.Value.text = CharacterAppearance.OptionName(pair.Key, _look.Get(pair.Key));
            _heightValue.text = $"{_look.HeightCm}cm";
            _lookSummary.text = $"{cls.DisplayName}  <size=22><color=#9AA0AE>{cls.Role}</color></size>";
            RefreshName();
        }

        private void RefreshName()
        {
            var check = CharacterRules.CheckName(_nameInput.text?.Trim(), Account);
            _nameMessage.text = CharacterRules.Message(check);
            _nameMessage.color = check == NameCheck.Ok ? new Color(0.5f, 0.9f, 0.55f) : new Color(1f, 0.65f, 0.55f);
            _createButton.interactable = check == NameCheck.Ok;
        }

        private void Turn(int delta)
        {
            _facing = ((_facing + delta) % 8 + 8) % 8;
            RefreshLook();
        }

        // ---------- construction ----------

        private void BuildCanvas()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            var go = new GameObject("Title Canvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();

            var bg = NewImage("Background", go.transform, new Color(0.09f, 0.08f, 0.15f));
            Stretch(bg.rectTransform);
            var glow = NewImage("Glow", go.transform, new Color(0.35f, 0.45f, 0.9f, 0.16f), PlaceholderSprites.SoftCircle);
            glow.raycastTarget = false;
            Anchor(glow.rectTransform, new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(1600f, 1600f));

            _root = NewRect("SafeArea", go.transform);
            Stretch(_root);
            _root.gameObject.AddComponent<SafeAreaFitter>();
        }

        private RectTransform NewScreen(Step s)
        {
            var rt = NewRect($"Screen_{s}", _root);
            Stretch(rt);
            _screens[s] = rt.gameObject;
            return rt;
        }

        private static Text Title(RectTransform parent, string text)
        {
            var t = NewText("Title", parent, 48, TextAnchor.MiddleCenter);
            Anchor(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1400f, 80f));
            t.supportRichText = true;
            t.text = text;
            AddOutline(t);
            return t;
        }

        private static void Back(RectTransform parent, string text, Action onClick)
        {
            var b = NewButton(parent, "Back", text, 28, Neutral, onClick);
            Anchor(b.background.rectTransform, new Vector2(0f, 1f), new Vector2(150f, -70f), new Vector2(240f, 70f));
        }

        private static Text Note(RectTransform parent, string text, Vector2 anchor, Vector2 position, int size = 24)
        {
            var t = NewText("Note", parent, size, TextAnchor.MiddleCenter);
            Anchor(t.rectTransform, anchor, position, new Vector2(1600f, 40f));
            t.text = text;
            t.color = new Color(0.62f, 0.65f, 0.74f);
            return t;
        }

        private void BuildLogin()
        {
            var s = NewScreen(Step.Login);
            var logo = NewText("Logo", s, 140, TextAnchor.MiddleCenter);
            Anchor(logo.rectTransform, new Vector2(0.5f, 0.66f), Vector2.zero, new Vector2(1400f, 200f));
            logo.text = "에일라: 하늘샘 순례";
            AddOutline(logo);
            Note(s, "균열의 땅에서 다섯 갈래의 길을 걷다", new Vector2(0.5f, 0.52f), Vector2.zero, 34).color = new Color(0.75f, 0.8f, 0.95f);

            var login = NewButton(s, "LoginButton", "게스트로 시작", 36, Primary, Login);
            Anchor(login.background.rectTransform, new Vector2(0.5f, 0.3f), Vector2.zero, new Vector2(520f, 100f));
            _loginButtonText = login.label;
            var logout = NewButton(s, "LogoutButton", "로그아웃", 26, Neutral, Logout);
            Anchor(logout.background.rectTransform, new Vector2(0.5f, 0.3f), new Vector2(0f, -100f), new Vector2(220f, 60f));
            _logoutButton = logout.background.gameObject;
            Note(s, "오프라인 빌드 · 계정 연동(구글 · 애플)은 온라인 서비스에서 지원됩니다", new Vector2(0.5f, 0f), new Vector2(0f, 150f));
        }

        private void BuildServers()
        {
            var s = NewScreen(Step.Servers);
            Title(s, "서버 선택");
            Back(s, "◀ 처음으로", ShowLogin);
            var frame = NewImage("Frame", s, Panel).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(1000f, 540f));
            _serverList = NewRect("List", frame);
            Stretch(_serverList);
            Note(s, $"서버마다 캐릭터 {GameServers.SlotsPerServer}명 · 외형 보관함은 같은 서버의 캐릭터끼리 함께 씁니다", new Vector2(0.5f, 0f), new Vector2(0f, 150f));
        }

        private void BuildSelect()
        {
            var s = NewScreen(Step.Select);
            _selectTitle = Title(s, "캐릭터 선택");
            Back(s, "◀ 서버 변경", ShowServers);

            var left = NewImage("Slots", s, Panel).rectTransform;
            Anchor(left, new Vector2(0f, 0.5f), new Vector2(420f, -40f), new Vector2(700f, 660f));
            _slotList = NewRect("List", left);
            Stretch(_slotList);

            var right = NewImage("Detail", s, Panel).rectTransform;
            Anchor(right, new Vector2(1f, 0.5f), new Vector2(-600f, -40f), new Vector2(1060f, 820f));
            _selectPreview = NewImage("Preview", right, Color.white);
            _selectPreview.preserveAspect = true;
            _selectPreview.raycastTarget = false;
            Anchor(_selectPreview.rectTransform, new Vector2(0.27f, 0.58f), Vector2.zero, new Vector2(380f, 570f));
            _selectInfo = NewText("Info", right, 32, TextAnchor.MiddleLeft);
            Anchor(_selectInfo.rectTransform, new Vector2(0.72f, 0.6f), Vector2.zero, new Vector2(520f, 420f));
            _selectInfo.supportRichText = true;
            _selectInfo.horizontalOverflow = HorizontalWrapMode.Wrap;

            var start = NewButton(right, "StartButton", "게임 시작", 38, Primary, () => StartGame());
            Anchor(start.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(160f, 90f), new Vector2(480f, 100f));
            _startButton = start.button;
            var delete = NewButton(right, "DeleteButton", "캐릭터 삭제", 28, Danger, OpenDeletePopup);
            Anchor(delete.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(-300f, 90f), new Vector2(280f, 80f));
            _deleteButton = delete.button;
        }

        private void BuildCreateClass()
        {
            var s = NewScreen(Step.CreateClass);
            Title(s, "캐릭터 생성  <size=25><color=#9EC8FF>1 / 2  직업 선택</color></size>");
            Back(s, "◀ 취소", ShowSelect);

            var left = NewImage("Classes", s, Panel).rectTransform;
            Anchor(left, new Vector2(0f, 0.5f), new Vector2(380f, -40f), new Vector2(620f, 820f));
            _classList = NewRect("List", left);
            Stretch(_classList);

            var right = NewImage("Detail", s, Panel).rectTransform;
            Anchor(right, new Vector2(1f, 0.5f), new Vector2(-640f, -40f), new Vector2(1140f, 820f));
            _classPreview = NewImage("Preview", right, Color.white);
            _classPreview.preserveAspect = true;
            _classPreview.raycastTarget = false;
            Anchor(_classPreview.rectTransform, new Vector2(0.24f, 0.56f), Vector2.zero, new Vector2(360f, 540f));
            _classInfo = NewText("Info", right, 30, TextAnchor.UpperLeft);
            Anchor(_classInfo.rectTransform, new Vector2(0.69f, 0.56f), Vector2.zero, new Vector2(620f, 560f));
            _classInfo.supportRichText = true;
            _classInfo.horizontalOverflow = HorizontalWrapMode.Wrap;

            var next = NewButton(right, "NextButton", "다음  ▶", 36, Primary, ToLook);
            Anchor(next.background.rectTransform, new Vector2(1f, 0f), new Vector2(-230f, 90f), new Vector2(360f, 96f));
            var note = NewText("Note", right, 24, TextAnchor.MiddleLeft);
            Anchor(note.rectTransform, new Vector2(0f, 0f), new Vector2(330f, 90f), new Vector2(560f, 60f));
            note.text = "직업은 생성 후 바꿀 수 없습니다";
            note.color = new Color(0.65f, 0.68f, 0.78f);
        }

        private void BuildCreateLook()
        {
            var s = NewScreen(Step.CreateLook);
            Title(s, "캐릭터 생성  <size=25><color=#9EC8FF>2 / 2  외형 · 이름</color></size>");
            Back(s, "◀ 직업 선택", () =>
            {
                ShowScreen(Step.CreateClass);
                RefreshClassList();
            });

            var left = NewImage("Stage", s, Panel).rectTransform;
            Anchor(left, new Vector2(0f, 0.5f), new Vector2(430f, -40f), new Vector2(720f, 820f));
            var floor = NewImage("Floor", left, new Color(0f, 0f, 0f, 0.35f), PlaceholderSprites.SoftCircle);
            floor.raycastTarget = false;
            Anchor(floor.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -290f), new Vector2(380f, 110f));
            _lookPreview = NewImage("Preview", left, Color.white);
            _lookPreview.preserveAspect = true;
            _lookPreview.raycastTarget = false;
            var prt = _lookPreview.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0f);
            prt.anchoredPosition = new Vector2(0f, -300f);
            prt.sizeDelta = new Vector2(420f, 630f);
            _lookSummary = NewText("Summary", left, 32, TextAnchor.MiddleCenter);
            Anchor(_lookSummary.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -45f), new Vector2(680f, 60f));
            _lookSummary.supportRichText = true;
            var turnL = NewButton(left, "TurnLeft", "◀ 회전", 26, Neutral, () => Turn(-1));
            Anchor(turnL.background.rectTransform, new Vector2(0f, 0f), new Vector2(110f, 55f), new Vector2(170f, 70f));
            var turnR = NewButton(left, "TurnRight", "회전 ▶", 26, Neutral, () => Turn(1));
            Anchor(turnR.background.rectTransform, new Vector2(1f, 0f), new Vector2(-110f, 55f), new Vector2(170f, 70f));

            var right = NewImage("Options", s, Panel).rectTransform;
            Anchor(right, new Vector2(1f, 0.5f), new Vector2(-560f, -40f), new Vector2(1000f, 820f));
            float y = -60f;
            foreach (AppearancePart part in Enum.GetValues(typeof(AppearancePart)))
            {
                var p = part;
                _partValues[part] = OptionRow(right, CharacterAppearance.PartName(part), y, () => StepPart(p, -1), () => StepPart(p, 1));
                y -= 78f;
            }
            _heightValue = OptionRow(right, "키", y, () => StepHeight(-1), () => StepHeight(1));

            var random = NewButton(right, "RandomLook", "무작위", 26, Neutral, RandomizeLook);
            Anchor(random.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -60f), new Vector2(150f, 64f));

            y -= 100f;
            var nameLabel = NewText("NameLabel", right, 30, TextAnchor.MiddleLeft);
            Anchor(nameLabel.rectTransform, new Vector2(0f, 1f), new Vector2(150f, y), new Vector2(200f, 64f));
            nameLabel.text = "이름";
            _nameInput = NewInput(right, $"{CharacterRules.NameMin}~{CharacterRules.NameMax}자 · 한글 · 영문 · 숫자", 30);
            Anchor((RectTransform)_nameInput.transform, new Vector2(0f, 1f), new Vector2(560f, y), new Vector2(560f, 72f));
            _nameInput.characterLimit = CharacterRules.NameMax;
            _nameInput.onValueChanged.AddListener(_ => RefreshName());
            _nameMessage = NewText("NameMessage", right, 24, TextAnchor.MiddleLeft);
            Anchor(_nameMessage.rectTransform, new Vector2(0f, 1f), new Vector2(560f, y - 60f), new Vector2(560f, 40f));

            var create = NewButton(right, "CreateButton", "캐릭터 생성", 36, Primary, () => Create());
            Anchor(create.background.rectTransform, new Vector2(1f, 0f), new Vector2(-230f, 80f), new Vector2(380f, 96f));
            _createButton = create.button;
        }

        private static Text OptionRow(RectTransform parent, string label, float y, Action prev, Action next)
        {
            var name = NewText($"{label}Label", parent, 30, TextAnchor.MiddleLeft);
            Anchor(name.rectTransform, new Vector2(0f, 1f), new Vector2(150f, y), new Vector2(200f, 64f));
            name.text = label;
            var l = NewButton(parent, $"{label}Prev", "◀", 30, Neutral, prev);
            Anchor(l.background.rectTransform, new Vector2(0f, 1f), new Vector2(330f, y), new Vector2(80f, 64f));
            var value = NewText($"{label}Value", parent, 30, TextAnchor.MiddleCenter);
            Anchor(value.rectTransform, new Vector2(0f, 1f), new Vector2(530f, y), new Vector2(300f, 64f));
            var r = NewButton(parent, $"{label}Next", "▶", 30, Neutral, next);
            Anchor(r.background.rectTransform, new Vector2(0f, 1f), new Vector2(730f, y), new Vector2(80f, 64f));
            return value;
        }

        private void BuildDeletePopup()
        {
            var dim = NewImage("DeletePopup", _root, new Color(0f, 0f, 0f, 0.6f));
            Stretch(dim.rectTransform);
            _deletePopup = dim.gameObject;
            var frame = NewImage("Frame", dim.transform, new Color(0.1f, 0.08f, 0.1f, 0.98f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 600f));
            _deleteText = NewText("Text", frame, 32, TextAnchor.MiddleCenter);
            Anchor(_deleteText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1000f, 240f));
            _deleteText.supportRichText = true;
            _deleteText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _deleteInput = NewInput(frame, "캐릭터 이름", 32);
            Anchor((RectTransform)_deleteInput.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(560f, 76f));
            var yes = NewButton(frame, "ConfirmDelete", "삭제", 32, Danger, () => ConfirmDelete());
            Anchor(yes.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(170f, 80f), new Vector2(280f, 84f));
            _deleteConfirm = yes.button;
            _deleteInput.onValueChanged.AddListener(v => _deleteConfirm.interactable = Account?.Find(SelectedId)?.Name == v.Trim());
            var no = NewButton(frame, "CancelDelete", "취소", 32, Neutral, () => _deletePopup.SetActive(false));
            Anchor(no.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(-170f, 80f), new Vector2(280f, 84f));
            _deletePopup.SetActive(false);
        }

        private void BuildExitPopup()
        {
            var dim = NewImage("ExitPopup", _root, new Color(0f, 0f, 0f, 0.6f));
            Stretch(dim.rectTransform);
            _exitPopup = dim.gameObject;
            var frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.09f, 0.12f, 0.98f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 360f));
            var text = NewText("Text", frame, 38, TextAnchor.MiddleCenter);
            Anchor(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(760f, 120f));
            text.text = "게임을 종료하시겠습니까?";
            var yes = NewButton(frame, "ConfirmQuit", "예", 32, Danger, ConfirmQuit);
            Anchor(yes.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(150f, 75f), new Vector2(240f, 84f));
            var no = NewButton(frame, "CancelQuit", "아니오", 32, Neutral, () => _exitPopup.SetActive(false));
            Anchor(no.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(-150f, 75f), new Vector2(240f, 84f));
            _exitPopup.SetActive(false);
        }

        private static InputField NewInput(Transform parent, string placeholder, int size)
        {
            var bg = NewImage("Input", parent, new Color(0.16f, 0.17f, 0.22f));
            var text = NewText("Text", bg.transform, size, TextAnchor.MiddleLeft);
            Stretch(text.rectTransform, 18f);
            text.supportRichText = false;
            var ph = NewText("Placeholder", bg.transform, size - 4, TextAnchor.MiddleLeft);
            Stretch(ph.rectTransform, 18f);
            ph.text = placeholder;
            ph.color = new Color(1f, 1f, 1f, 0.35f);
            var field = bg.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;
            field.textComponent = text;
            field.placeholder = ph;
            field.lineType = InputField.LineType.SingleLine;
            return field;
        }

        // ---------- helpers ----------

        private ClassData ClassOf(int id)
        {
            foreach (var c in _classes) if ((int)c.Id == id) return c;
            return null;
        }

        private string ClassName(int id) => ClassOf(id)?.DisplayName ?? "모험가";

        private static Sprite Portrait(CharacterAppearance look, ClassData cls, int row) =>
            CharacterLook.Preview(look, cls != null ? cls.Id : ClassId.BladeDancer, cls != null ? cls.Color : Color.gray, row);

        private static string ClassBlurb(ClassId id)
        {
            switch (id)
            {
                case ClassId.Bulwark: return "근접 탱커. 받은 피해로 보호막 게이지를 채우고, 보호막을 소모해 반격하거나 적을 도발합니다.\n\n주 스탯: 체력 · 방어";
                case ClassId.BladeDancer: return "근접 딜러. 빠른 공격과 기동으로 적 사이를 누비며 강력한 단일 · 광역 피해를 줍니다.\n\n주 스탯: 힘 · 민첩";
                case ClassId.Astromancer: return "원거리 마법 딜러. 별빛 마법을 지정한 지점에 떨어뜨리고 직선으로 꿰뚫어 광역 피해를 줍니다.\n\n주 스탯: 지능";
                case ClassId.Tracker: return "원거리 물리 딜러. 약점 표식으로 치명타를 높이고 함정으로 적의 움직임을 묶습니다.\n\n주 스탯: 민첩 · 행운";
                case ClassId.Wellkeeper: return "힐러 · 버퍼. 치유 샘을 설치해 그 안의 아군을 회복하고 강화합니다.\n\n주 스탯: 지능 · 정신";
                default: return "";
            }
        }

        private static void Clear(RectTransform rt)
        {
            for (int i = rt.childCount - 1; i >= 0; i--)
            {
                var child = rt.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        private void Toast(string message)
        {
            if (_toast == null) return;
            _toast.text = message;
            _toast.enabled = true;
            _toastUntil = Time.unscaledTime + 3f;
        }
    }

    /// <summary>
    /// 로딩 화면: survives the scene change, shows the scene load (0–80%) and then the world build of the game
    /// scene (until the player spawns), so 게임 시작 never looks frozen.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        private static readonly string[] Tips =
        {
            "Lv.30 이상 캐릭터는 삭제 요청 후 24시간 동안 삭제 대기 상태가 됩니다.",
            "오늘의 제작은 계정의 모든 캐릭터가 하루 5장을 함께 씁니다.",
            "레이드 패턴 장판은 피하는 것이 기본! 장비가 충분히 강하면 패턴 피해가 크게 줄어듭니다.",
            "외형 보관함은 같은 서버의 캐릭터끼리 함께 씁니다.",
            "강화 실패가 쌓일수록 다음 강화 확률이 올라갑니다.",
        };

        private Image _fill;
        private Text _percent;
        private AsyncOperation _op;
        private bool _spawned;
        private float _shown;

        public static LoadingScreen Begin(string scene, CharacterEntry entry, string className, Color classColor)
        {
            var go = new GameObject("LoadingScreen");
            DontDestroyOnLoad(go);
            var screen = go.AddComponent<LoadingScreen>();
            screen.Build(entry, className, classColor);
            screen.StartCoroutine(screen.Load(scene));
            return screen;
        }

        private void Build(CharacterEntry entry, string className, Color classColor)
        {
            var canvasGo = new GameObject("Loading Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            canvasGo.AddComponent<GraphicRaycaster>(); // swallow taps while loading
            var root = (RectTransform)canvasGo.transform;

            var bg = NewImage("Background", root, new Color(0.06f, 0.06f, 0.1f));
            Stretch(bg.rectTransform);
            var glow = NewImage("Glow", root, new Color(classColor.r, classColor.g, classColor.b, 0.18f), PlaceholderSprites.SoftCircle);
            glow.raycastTarget = false;
            Anchor(glow.rectTransform, new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(1100f, 1100f));
            if (entry != null)
            {
                var hero = NewImage("Hero", root, Color.white, CharacterLook.Preview(entry.Appearance, (ClassId)entry.ClassId, classColor, 0));
                hero.preserveAspect = true;
                hero.raycastTarget = false;
                Anchor(hero.rectTransform, new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(320f, 480f));
                var name = NewText("Name", root, 40, TextAnchor.MiddleCenter);
                Anchor(name.rectTransform, new Vector2(0.5f, 0.3f), Vector2.zero, new Vector2(1200f, 60f));
                name.supportRichText = true;
                name.text = $"{entry.Name}  <size=25><color=#9EC8FF>{className} Lv.{entry.Level}</color></size>";
                AddOutline(name);
            }

            var barBg = NewImage("Bar", root, new Color(1f, 1f, 1f, 0.12f));
            Anchor(barBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 170f), new Vector2(1200f, 18f));
            _fill = NewImage("Fill", barBg.transform, new Color(0.45f, 0.7f, 1f));
            var frt = _fill.rectTransform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = new Vector2(0f, 1f);
            frt.offsetMin = frt.offsetMax = Vector2.zero;
            _percent = NewText("Percent", root, 26, TextAnchor.MiddleRight);
            Anchor(_percent.rectTransform, new Vector2(0.5f, 0f), new Vector2(500f, 210f), new Vector2(200f, 40f));
            var tip = NewText("Tip", root, 26, TextAnchor.MiddleCenter);
            Anchor(tip.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(1600f, 40f));
            tip.text = "TIP  " + Tips[UnityEngine.Random.Range(0, Tips.Length)];
            tip.color = new Color(0.7f, 0.74f, 0.84f);
            SetProgress(0f, "불러오는 중");
        }

        private void SetProgress(float t, string what)
        {
            t = Mathf.Clamp01(t);
            _fill.rectTransform.anchorMax = new Vector2(t, 1f);
            _percent.text = $"{what}  {t * 100f:0}%";
        }

        private System.Collections.IEnumerator Load(string scene)
        {
            _shown = Time.unscaledTime;
            PrototypeBootstrap.PlayerSpawned += OnSpawned;
            yield return null; // draw the loading screen before the heavy work starts
            _op = SceneManager.LoadSceneAsync(scene);
            while (_op != null && !_op.isDone)
            {
                SetProgress(_op.progress / 0.9f * 0.8f, "불러오는 중");
                yield return null;
            }
            SetProgress(0.9f, "월드 생성 중");
            float timeout = Time.unscaledTime + 30f;
            while (!_spawned && Time.unscaledTime < timeout) yield return null;
            SetProgress(1f, "완료");
            yield return null;
            while (Time.unscaledTime < _shown + 0.6f) yield return null; // no one-frame flash
            Destroy(gameObject);
        }

        private void OnSpawned(PlayerController _) => _spawned = true;

        private void OnDestroy() => PrototypeBootstrap.PlayerSpawned -= OnSpawned;
    }
}
