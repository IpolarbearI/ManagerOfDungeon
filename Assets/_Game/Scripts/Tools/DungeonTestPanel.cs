using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 던전 테스트 패널 (개발용, 2026-12-09). DungeonTestBootstrap이 만들고 테스트 판 동안 씬을 넘어 유지된다.
    /// F2 또는 오른쪽 아래 '테스트' 버튼으로 연다.
    ///  - 몬스터마다 유대감(호감도) 레벨을 바로 바꾼다 (전투 보너스 · 전략 해금 · 대사 말투가 함께 바뀜)
    ///  - '다음 대화'를 평소 / 레벨업 후 첫 대화로 정한다 (가까워졌다는 말 · 새 전략 각오 한마디 확인)
    ///  - 일상 대화(주제 고르기) · 고민 대화를 골라 바로 교감 장면으로 들어간다 (하루 대화 횟수 제한 무시)
    /// 테스트 판이 끝나면(새 게임 · 불러오기 · 메뉴) 스스로 사라진다.
    /// </summary>
    public sealed class DungeonTestPanel : MonoBehaviour
    {
        const float RefWidth = 1920f;
        const float RefHeight = 1080f;
        const float PanelWidth = 500f;

        static DungeonTestPanel _instance;
        static Rect _blockRect;          // 화면 좌표(GUI 기준, 위가 0). 이 안의 클릭은 게임에 넘기지 않는다
        static bool _blocking;

        static readonly int[] LevelPresets = { 1, 2, 4, 6, 8, 10 };
        static readonly string[] StageNames = { "경계", "익숙", "친근", "신뢰", "가족" };

        bool _open;
        int _selected;
        int _talkTopic = -1;   // -1 = 무작위 (게임과 같음)
        int _worryTopic;
        bool _leveledUpNext;   // 다음 대화를 '레벨업 후 첫 대화'로
        string _message = string.Empty;
        Vector2 _scroll;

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

            // 몬스터 고르기
            _selected = Mathf.Clamp(_selected, 0, state.monsters.Count - 1);
            for (int i = 0; i < state.monsters.Count; i++)
            {
                var each = state.monsters[i];
                if (each == null)
                    continue;
                string label = $"{each.name} · ♥Lv.{each.bondLevel}" + (each.hasWorry ? " · 고민" : string.Empty);
                if (GUILayout.Toggle(_selected == i, label, "Button"))
                    _selected = i;
            }

            var m = state.monsters[_selected];
            if (m == null)
                return;

            GUILayout.Space(8f);
            DrawBond(m);
            GUILayout.Space(8f);
            DrawTalk(state, m);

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
            bool inLiving = SceneManager.GetActiveScene().name == GameSession.LivingScene;
            bool canOpen = inLiving && director != null && director.CanEdit;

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
            if (GUILayout.Button("일상 대화 보기", GUILayout.Height(34f)))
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
            if (GUILayout.Button("고민 대화 보기", GUILayout.Height(34f)))
                OpenWorry(state, m, director);
            GUI.enabled = true;

            if (!canOpen)
                GUILayout.Label(inLiving ? "전투 · 팝업 · 일시정지 중에는 열 수 없습니다." : "대화는 생활 씬에서 열 수 있습니다.", _wrap);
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
            director.OpenCommunionForTest(m.id);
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
            director.OpenCommunionForTest(m.id);
        }

        static void ResetTalkCount(GameState state, MonsterState m)
        {
            // 하루 대화 횟수 제한 무시: 오늘 쓴 횟수를 0으로
            m.talkDay = state.day;
            m.talkCount = 0;
        }
    }
}
