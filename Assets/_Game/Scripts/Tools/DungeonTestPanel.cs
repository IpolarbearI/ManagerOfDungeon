using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 던전 테스트 패널 (개발용, 2026-12-09). DungeonTestBootstrap이 만들고 테스트 판 동안 씬을 넘어 유지된다.
    /// F2 또는 오른쪽 아래 '테스트' 버튼으로 연다.
    ///  - 몬스터마다 유대감(호감도) 레벨을 바로 바꾼다 (전투 보너스 · 전략 해금 · 대사 말투가 함께 바뀜)
    ///  - '다음 대화'를 평소 / 레벨업 후 첫 대화로 정한다 (가까워졌다는 말 · 새 전략 각오 한마디 확인)
    ///  - 일상 대화(주제 고르기) · 고민 대화를 골라 바로 교감 장면으로 들어간다 (하루 대화 횟수 제한 무시)
    ///  - (2026-12-18) 교감(상호작용) 씬에서도 열린다: 지금 대화 중인 몬스터를 골라 두고, 레벨을 바꾼 뒤 '다시 대화'
    ///  - (2026-12-18) 무기 · 방어구를 상인 · 보관함 없이 바로 바꾼다 (원거리 무기는 원거리 몬스터만, 게임 규칙과 같음)
    ///  - (2026-12-18) 몬스터 파티 구성: 종족 추가 · 빼기 (방마다 9마리 · 전체 27마리, 게임 규칙 그대로)
    ///  - (2026-12-18) 용사 침입: 지금 구성(몬스터 · 장비 · 유대감 · 함정)의 방어 전투력으로 파티를 뽑아 바로 침입
    ///  - 패널 아래에 투명한 UGUI 판을 깔아 패널 위 클릭이 게임 UI 버튼에 새지 않게 한다
    /// 테스트 판이 끝나면(새 게임 · 불러오기 · 메뉴) 스스로 사라진다.
    /// </summary>
    public sealed class DungeonTestPanel : MonoBehaviour
    {
        const float RefWidth = 1920f;
        const float RefHeight = 1080f;
        const float PanelWidth = 500f;
        const string MonsterScene = "Monster";

        static DungeonTestPanel _instance;
        static Rect _blockRect;          // 화면 좌표(GUI 기준, 위가 0). 이 안의 클릭은 게임에 넘기지 않는다
        static bool _blocking;

        static readonly int[] LevelPresets = { 1, 2, 4, 6, 8, 10 };
        static readonly string[] AddSpecies = { GameDefs.Goblin, GameDefs.GoblinRanged, GameDefs.Orc, GameDefs.Werewolf };
        static readonly string[] StageNames = { "경계", "익숙", "친근", "신뢰", "가족" };

        bool _open;
        int _selected;
        int _talkTopic = -1;   // -1 = 무작위 (게임과 같음)
        int _worryTopic;
        bool _leveledUpNext;   // 다음 대화를 '레벨업 후 첫 대화'로
        string _message = string.Empty;
        Vector2 _scroll;
        string _lastScene = string.Empty;
        RectTransform _blocker;

        Font _font;
        GUIStyle _box;
        GUIStyle _title;
        GUIStyle _wrap;

        public static void Ensure()
        {
            if (_instance != null)
                return;
            var go = new GameObject("[DungeonTestPanel]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<DungeonTestPanel>();
        }

        /// <summary>마우스(입력 시스템 화면 좌표, 아래가 0)가 테스트 패널 위인가. GameDirector가 클릭을 무시하는 데 쓴다.</summary>
        public static bool BlocksPointer(Vector2 screenPosition)
        {
            if (_instance == null || !_blocking)
                return false;
            var gui = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
            return _blockRect.Contains(gui);
        }

        void Start()
        {
            _font = PackAssets.KoreanFont();
            BuildBlocker();
        }

        /// <summary>패널 자리를 덮는 투명 UGUI 판: 그 아래 게임 버튼(교감 화면 등)이 같이 눌리지 않게 한다.</summary>
        void BuildBlocker()
        {
            var canvasGo = new GameObject("TestPanelBlocker");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            canvasGo.AddComponent<GraphicRaycaster>();

            var blockGo = new GameObject("Block");
            blockGo.transform.SetParent(canvasGo.transform, false);
            var image = blockGo.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
            image.raycastTarget = true;
            _blocker = image.rectTransform;
            _blocker.anchorMin = Vector2.zero;
            _blocker.anchorMax = Vector2.zero;
            _blocker.pivot = Vector2.zero;
            _blocker.sizeDelta = Vector2.zero;
        }

        void UpdateBlocker()
        {
            if (_blocker == null)
                return;
            // _blockRect는 GUI 좌표(위가 0) 픽셀. 오버레이 캔버스(스케일러 없음)는 아래가 0인 픽셀 좌표
            var canvas = _blocker.GetComponentInParent<Canvas>();
            float k = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            _blocker.anchoredPosition = new Vector2(_blockRect.x, Screen.height - _blockRect.yMax) / k;
            _blocker.sizeDelta = _blocker.gameObject.activeSelf ? new Vector2(_blockRect.width, _blockRect.height) / k : Vector2.zero;
        }

        void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
                _blocking = false;
            }
        }

        void Update()
        {
            if (!GameSession.TestMode || GameSession.Current == null)
            {
                Destroy(gameObject);
                return;
            }

            if (Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame)
                _open = !_open;

            if (_deferred != null)
            {
                var action = _deferred;
                _deferred = null;
                action();
            }

            // 교감 씬에 들어오면 지금 대화 중인 몬스터를 골라 둔다
            string scene = SceneManager.GetActiveScene().name;
            if (scene != _lastScene)
            {
                _lastScene = scene;
                if (scene == MonsterScene)
                    SelectMonster(GameSession.Current, GameSession.InteractionMonsterId);
            }
        }

        void SelectMonster(GameState state, string monsterId)
        {
            if (state == null || string.IsNullOrEmpty(monsterId))
                return;
            for (int i = 0; i < state.monsters.Count; i++)
            {
                if (state.monsters[i] != null && state.monsters[i].id == monsterId)
                {
                    _selected = i;
                    return;
                }
            }
        }

        // ───────────── 화면 ─────────────

        void OnGUI()
        {
            var state = GameSession.Current;
            if (state == null)
                return;
            if (_font != null)
                GUI.skin.font = _font;
            EnsureStyles();

            float scale = Mathf.Min(Screen.width / RefWidth, Screen.height / RefHeight);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;

            Rect rect;
            if (!_open)
            {
                rect = new Rect(width - 170f, height - 46f, 160f, 36f);
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.6f);
                if (GUI.Button(rect, "테스트 (F2)"))
                    _open = true;
                GUI.color = old;
            }
            else
            {
                rect = new Rect(width - PanelWidth - 10f, 90f, PanelWidth, height - 180f);
                GUILayout.BeginArea(rect, _box);
                _scroll = GUILayout.BeginScrollView(_scroll);
                DrawPanel(state);
                GUILayout.EndScrollView();
                GUILayout.EndArea();
            }

            _blockRect = new Rect(rect.x * scale, rect.y * scale, rect.width * scale, rect.height * scale);
            _blocking = true;
            if (Event.current.type == EventType.Repaint)
                UpdateBlocker();
        }

        void EnsureStyles()
        {
            if (_box != null)
                return;
            _box = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, padding = new RectOffset(10, 10, 10, 10) };
            _title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 18 };
            _wrap = new GUIStyle(GUI.skin.label) { wordWrap = true };
        }

        void DrawPanel(GameState state)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("던전 테스트 · 유대감 / 대화", _title);
            if (GUILayout.Button("닫기 (F2)", GUILayout.Width(90f)))
                _open = false;
            GUILayout.EndHorizontal();

            if (state.monsters.Count == 0)
            {
                GUILayout.Label("몬스터가 없습니다.");
                return;
            }

            var director = FindAnyObjectByType<GameDirector>();
            bool canEdit = director != null && director.CanEdit;

            // 몬스터 파티: 고르기 · 빼기
            GUILayout.Label($"몬스터 파티 {state.monsters.Count}/{BalanceConfig.MaxMonstersTotal} (방마다 {BalanceConfig.MaxMonstersPerRoom}마리)", _title);
            _selected = Mathf.Clamp(_selected, 0, state.monsters.Count - 1);
            for (int i = 0; i < state.monsters.Count; i++)
            {
                var each = state.monsters[i];
                if (each == null)
                    continue;
                var weapon = GameDefs.GetEquipment(each.weaponId);
                string label = $"방{state.RoomOf(each) + 1} · {each.name} · ♥Lv.{each.bondLevel} · {(weapon != null ? weapon.DisplayName : "맨손")}"
                    + (each.hasWorry ? " · 고민" : string.Empty);
                GUILayout.BeginHorizontal();
                if (GUILayout.Toggle(_selected == i, label, "Button"))
                    _selected = i;
                GUI.enabled = canEdit && state.monsters.Count > 1;
                if (GUILayout.Button("빼기", GUILayout.Width(52f)))
                {
                    var target = each;
                    _deferred = () => RemoveMonster(state, target);
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }

            // 추가: 지금 보는 방부터 빈 방으로 (MerchantService와 같은 규칙)
            GUILayout.BeginHorizontal();
            GUILayout.Label("추가", GUILayout.Width(36f));
            GUI.enabled = canEdit;
            for (int i = 0; i < AddSpecies.Length; i++)
            {
                var def = GameDefs.GetMonster(AddSpecies[i]);
                if (GUILayout.Button(def != null ? def.DisplayName : AddSpecies[i]))
                {
                    string species = AddSpecies[i];
                    _deferred = () => AddMonster(state, species);
                }
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (!canEdit)
                GUILayout.Label("파티 · 침입은 생활 · 설계 씬 평소 상태에서 바꿀 수 있습니다.", _wrap);

            GUILayout.Space(6f);
            DrawInvasion(state, director, canEdit);

            var m = state.monsters[_selected];
            if (m == null)
                return;

            GUILayout.Space(8f);
            DrawBond(m);
            GUILayout.Space(8f);
            DrawTalk(state, m);
            GUILayout.Space(8f);
            DrawEquipment(m);

            if (!string.IsNullOrEmpty(_message))
            {
                GUILayout.Space(6f);
                GUILayout.Label(_message, _wrap);
            }
        }

        void DrawBond(MonsterState m)
        {
            var stage = BondTone.StageFor(m.bondLevel);
            GUILayout.Label($"유대감 Lv.{m.bondLevel} ({StageNames[Mathf.Clamp((int)stage, 0, StageNames.Length - 1)]})", _title);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("-", GUILayout.Width(32f)))
                SetLevel(m, m.bondLevel - 1);
            if (GUILayout.Button("+", GUILayout.Width(32f)))
                SetLevel(m, m.bondLevel + 1);
            for (int i = 0; i < LevelPresets.Length; i++)
            {
                if (GUILayout.Button("Lv." + LevelPresets[i], GUILayout.Width(56f)))
                    SetLevel(m, LevelPresets[i]);
            }
            GUILayout.EndHorizontal();

            GUILayout.Label($"전투 보너스: HP +{BondRules.HpBonus(m.bondLevel) * 100f:0.#}% · 공격력 +{BondRules.AtkBonus(m.bondLevel) * 100f:0.#}%");

            GUILayout.BeginHorizontal();
            GUILayout.Label("다음 대화", GUILayout.Width(70f));
            if (GUILayout.Toggle(!_leveledUpNext, "평소", "Button", GUILayout.Width(80f)) && _leveledUpNext)
            {
                _leveledUpNext = false;
                ApplyTalkMode(m);
            }
            if (GUILayout.Toggle(_leveledUpNext, "레벨업 후 첫 대화", "Button", GUILayout.Width(150f)) && !_leveledUpNext)
            {
                _leveledUpNext = true;
                ApplyTalkMode(m);
            }
            GUILayout.EndHorizontal();

            var bond = m.CreateBond();
            GUILayout.Label(bond.LeveledUpSinceTalk
                ? (bond.StrategyUnlockedSinceTalk
                    ? $"지난 대화 Lv.{bond.LastTalkLevel} → 가까워졌다는 말 + 새 전략 각오 한마디가 붙습니다."
                    : $"지난 대화 Lv.{bond.LastTalkLevel} → 가까워졌다는 말이 붙습니다.")
                : "레벨 변화 없음 → 평소 대화", _wrap);
        }

        void SetLevel(MonsterState m, int level)
        {
            m.bondLevel = Mathf.Clamp(level, BondRules.MinLevel, BondRules.MaxLevel);
            m.bondExp = 0;
            StrategyRules.EnsureDefaults(m);
            ApplyTalkMode(m);
            _message = $"{m.name}: 유대감 Lv.{m.bondLevel}";
            _partyRolled = false;
            RefreshDirector();
        }

        void ApplyTalkMode(MonsterState m)
        {
            // 평소 = 지난 대화도 지금 레벨 / 레벨업 후 첫 대화 = 지난 대화를 한 단계 아래로
            m.bondTalkLevel = _leveledUpNext ? Mathf.Max(1, m.bondLevel - 1) : m.bondLevel;
            if (_leveledUpNext && m.bondLevel <= 1)
                _message = "Lv.1에서는 '레벨업 후 첫 대화'가 생기지 않습니다. 레벨을 올려 주세요.";
        }

        void DrawTalk(GameState state, MonsterState m)
        {
            var director = FindAnyObjectByType<GameDirector>();
            string scene = SceneManager.GetActiveScene().name;
            bool inLiving = scene == GameSession.LivingScene;
            bool inMonster = scene == MonsterScene;
            bool canOpen = inMonster || (inLiving && director != null && director.CanEdit);
            if (inMonster)
                GUILayout.Label("교감 씬: 레벨을 바꾼 뒤 아래 버튼을 누르면 그 레벨로 대화를 처음부터 다시 봅니다. (보던 대화의 보상은 받지 않음)", _wrap);

            GUILayout.Label("일상 대화", _title);
            if (GUILayout.Toggle(_talkTopic < 0, "무작위 (게임과 같음)", "Button"))
                _talkTopic = -1;
            for (int i = 0; i < TalkCatalog.All.Count; i++)
            {
                var t = TalkCatalog.All[i];
                if (GUILayout.Toggle(_talkTopic == i, $"{t.Id} {t.Title}", "Button"))
                    _talkTopic = i;
            }
            GUI.enabled = canOpen;
            if (GUILayout.Button(inMonster ? "일상 대화 다시 보기" : "일상 대화 보기", GUILayout.Height(34f)))
                OpenTalk(state, m, director);
            GUI.enabled = true;

            GUILayout.Space(8f);
            GUILayout.Label("고민 대화", _title);
            for (int i = 0; i < WorryCatalog.All.Count; i++)
            {
                var t = WorryCatalog.All[i];
                if (GUILayout.Toggle(_worryTopic == i, $"{t.Id} {t.Title}", "Button"))
                    _worryTopic = i;
            }
            GUI.enabled = canOpen;
            if (GUILayout.Button(inMonster ? "고민 대화 다시 보기" : "고민 대화 보기", GUILayout.Height(34f)))
                OpenWorry(state, m, director);
            GUI.enabled = true;

            if (!canOpen)
                GUILayout.Label(inLiving ? "전투 · 팝업 · 일시정지 중에는 열 수 없습니다." : "대화는 생활 씬 · 교감 씬에서 열 수 있습니다.", _wrap);
        }

        void OpenTalk(GameState state, MonsterState m, GameDirector director)
        {
            // 고민이 걸려 있으면 교감 화면이 고민부터 보여 주므로 지운다
            m.hasWorry = false;
            m.worryTopicId = string.Empty;
            WorryPrefetch.Forget(m.id);
            ResetTalkCount(state, m);
            GameSession.TestTalkTopicId = _talkTopic >= 0 ? TalkCatalog.All[_talkTopic].Id : string.Empty;
            _open = false;
            Open(m, director);
        }

        void OpenWorry(GameState state, MonsterState m, GameDirector director)
        {
            var topic = WorryCatalog.All[_worryTopic];
            m.hasWorry = true;
            m.worryTopicId = topic.Id;
            WorryPrefetch.Forget(m.id);   // 미리 받아 둔 다른 고민 대사는 버리고 지금 주제로 새로 만든다
            ResetTalkCount(state, m);
            GameSession.TestTalkTopicId = string.Empty;
            _open = false;
            Open(m, director);
        }

        /// <summary>생활 씬이면 게임 흐름대로 교감 화면으로, 교감 씬이면 그 몬스터로 교감 씬을 다시 연다.</summary>
        static void Open(MonsterState m, GameDirector director)
        {
            if (SceneManager.GetActiveScene().name == MonsterScene)
            {
                GameSession.InteractionMonsterId = m.id;
                Time.timeScale = 1f;
                SceneManager.LoadScene(MonsterScene);
                return;
            }
            if (director != null)
                director.OpenCommunionForTest(m.id);
        }

        // ───────────── 파티 · 침입 ─────────────

        void AddMonster(GameState state, string speciesId)
        {
            int room = state.RoomForNewMonster();
            if (room < 0)
            {
                _message = state.monsters.Count >= BalanceConfig.MaxMonstersTotal
                    ? $"더는 데리고 있을 수 없습니다. ({state.monsters.Count}/{BalanceConfig.MaxMonstersTotal}마리)"
                    : $"모든 방이 가득 찼습니다. (방마다 {BalanceConfig.MaxMonstersPerRoom}마리)";
                return;
            }
            var m = MerchantService.AddMonster(state, speciesId, room);
            m.bondLevel = BondRules.MinLevel;
            m.bondTalkLevel = m.bondLevel;
            StrategyRules.EnsureDefaults(m);
            _selected = state.monsters.IndexOf(m);
            _partyRolled = false;
            _message = $"{m.name} 추가 (방 {room + 1})";
            RefreshDirector();
        }

        void RemoveMonster(GameState state, MonsterState m)
        {
            WorryPrefetch.Forget(m.id);
            state.monsters.Remove(m);   // 테스트: 장비도 같이 사라진다
            _selected = Mathf.Clamp(_selected, 0, state.monsters.Count - 1);
            _partyRolled = false;
            _message = $"{m.name} 뺌";
            RefreshDirector();
        }

        bool _partyRolled;   // 패널에서 미리 뽑은 파티가 있으면 침입 때 그대로 쓴다
        System.Action _deferred;   // 목록을 바꾸는 동작은 OnGUI 밖(Update)에서 한다 (IMGUI 레이아웃 어긋남 방지)

        void DrawInvasion(GameState state, GameDirector director, bool canEdit)
        {
            GUILayout.Label("용사 침입", _title);
            GUILayout.Label($"총자산 {AssetCalculator.Total(state)} · 방어 전투력 {AssetCalculator.DefensePower(state)} (몬스터 · 장비 · 유대감 · 전략 · 함정 반영)", _wrap);

            var party = state.invasion != null ? state.invasion.party : null;
            if (_partyRolled && party != null)
            {
                GUILayout.Label($"뽑은 파티 (목표 {party.targetValue} · 합계 {party.totalValue})", _wrap);
                for (int i = 0; i < party.heroes.Count; i++)
                {
                    var h = party.heroes[i];
                    var def = GameDefs.GetHero(h.jobId);
                    GUILayout.Label($"  {(def != null ? def.DisplayName : h.jobId)} · HP+{h.hpLevel} 공+{h.atkLevel} 속+{h.asLevel} AI {h.aiLevel}");
                }
            }

            GUILayout.BeginHorizontal();
            GUI.enabled = canEdit;
            if (GUILayout.Button(_partyRolled ? "파티 다시 뽑기" : "파티 미리 뽑기", GUILayout.Height(32f)))
            {
                director.RollInvasionPartyForTest();
                _partyRolled = true;
                _message = "지금 방어 전투력으로 용사 파티를 뽑았습니다.";
            }
            if (GUILayout.Button("지금 침입!", GUILayout.Height(32f)))
            {
                bool keep = _partyRolled;
                _deferred = () =>
                {
                    var d = FindAnyObjectByType<GameDirector>();
                    string msg = string.Empty;
                    if (d != null && d.ForceInvasionForTest(keep, out msg))
                    {
                        _partyRolled = false;
                        _open = false;
                        _message = "용사 침입!";
                    }
                    else
                    {
                        _message = string.IsNullOrEmpty(msg) ? "지금은 침입시킬 수 없습니다." : msg;
                    }
                };
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        // ───────────── 장비 ─────────────

        static List<EquipmentDef> _weapons;
        static List<EquipmentDef> _armors;

        static void EnsureEquipmentLists()
        {
            if (_weapons != null)
                return;
            _weapons = new List<EquipmentDef>();
            _armors = new List<EquipmentDef>();
            foreach (var def in GameDefs.AllEquipment)
            {
                if (def == null)
                    continue;
                if (def.Slot == EquipmentSlot.Weapon)
                    _weapons.Add(def);
                else
                    _armors.Add(def);
            }
        }

        /// <summary>무기 · 방어구 바로 바꾸기 (상인 · 보관함 거치지 않음). 원거리 무기는 원거리 몬스터만.</summary>
        void DrawEquipment(MonsterState m)
        {
            EnsureEquipmentLists();
            bool ranged = GameDefs.IsRangedSpecies(m.speciesId);

            GUILayout.Label("무기", _title);
            int col = 0;
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(string.IsNullOrEmpty(m.weaponId), "맨손", "Button", GUILayout.Width(150f)) && !string.IsNullOrEmpty(m.weaponId))
                SetWeapon(m, string.Empty);
            col++;
            for (int i = 0; i < _weapons.Count; i++)
            {
                var def = _weapons[i];
                if (def.Ranged && !ranged)
                    continue;   // 근거리 몬스터는 원거리 무기를 못 든다
                if (col % 3 == 0)
                {
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }
                bool on = m.weaponId == def.Id;
                if (GUILayout.Toggle(on, def.DisplayName, "Button", GUILayout.Width(150f)) && !on)
                    SetWeapon(m, def.Id);
                col++;
            }
            GUILayout.EndHorizontal();

            GUILayout.Label("방어구", _title);
            col = 0;
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(string.IsNullOrEmpty(m.armorId), "없음", "Button", GUILayout.Width(150f)) && !string.IsNullOrEmpty(m.armorId))
                SetArmor(m, string.Empty);
            col++;
            for (int i = 0; i < _armors.Count; i++)
            {
                var def = _armors[i];
                if (col % 3 == 0)
                {
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }
                bool on = m.armorId == def.Id;
                if (GUILayout.Toggle(on, def.DisplayName, "Button", GUILayout.Width(150f)) && !on)
                    SetArmor(m, def.Id);
                col++;
            }
            GUILayout.EndHorizontal();
        }

        void SetWeapon(MonsterState m, string id)
        {
            m.weaponId = id ?? string.Empty;
            var def = GameDefs.GetEquipment(m.weaponId);
            _message = $"{m.name}: 무기 {(def != null ? def.DisplayName : "맨손")}";
            _partyRolled = false;
            RefreshDirector();
        }

        void SetArmor(MonsterState m, string id)
        {
            m.armorId = id ?? string.Empty;
            var def = GameDefs.GetEquipment(m.armorId);
            _message = $"{m.name}: 방어구 {(def != null ? def.DisplayName : "없음")}";
            _partyRolled = false;
            RefreshDirector();
        }

        /// <summary>생활 · 설계 씬이면 화면(몬스터 손에 든 무기 · 정보 창)을 새로 그린다.</summary>
        static void RefreshDirector()
        {
            var director = FindAnyObjectByType<GameDirector>();
            if (director != null)
                director.RefreshForTest();
        }

        static void ResetTalkCount(GameState state, MonsterState m)
        {
            // 하루 대화 횟수 제한 무시: 오늘 쓴 횟수를 0으로
            m.talkDay = state.day;
            m.talkCount = 0;
        }
    }
}
