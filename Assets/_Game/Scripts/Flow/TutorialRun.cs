using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>튜토리얼 진행 신호 (GameDirector · MonsterScreen이 알려 준다).</summary>
    public enum TutorialSignal
    {
        MonsterSelected,
        WorryResolved,
        TrapPlaced,
        BattleFinished,
        ResultConfirmed
    }

    /// <summary>
    /// 튜토리얼 (2026-12-08): 메인 메뉴 '튜토리얼' → 방 1개 · 고블린 1마리 · 전사 1명.
    /// 순서: 고블린 선택 → 고민 ? → 교감(정해 둔 대사, LLM 없음) → 유대감 Lv.2 · 전략 해금
    ///       → 설계 → 가시 바닥 설치 → 용사 부르기 → 자동전투 관찰 → 결과 → 메인 메뉴.
    /// 본편 씬(Living · Monster · Design · Dungeon)을 그대로 쓰고, 이 오브젝트가 씬을 넘어 다니며 안내 창을 띄운다.
    /// 튜토리얼 동안 게임 시계는 멈춰 있고 저장하지 않는다 (GameSession.Tutorial).
    /// </summary>
    public sealed class TutorialRun : MonoBehaviour
    {
        enum Step
        {
            Welcome,
            SelectGoblin,
            GoblinInfo,
            OpenWorry,
            ListenWorry,
            BackToLiving,
            OpenDesign,
            PlaceTrap,
            CallHeroes,
            WatchBattle,
            Result,
            Done
        }

        const int StepCount = (int)Step.Done + 1;
        const string LobbyScene = "Lobby";
        const string MonsterScene = "Monster";

        static TutorialRun _instance;

        Step _step;
        string _goblinId;
        bool _invasionRequested;
        bool _battleWon;

        // 안내 창
        Font _font;
        Text _counter;
        Text _title;
        Text _body;
        GameObject _nextGo;
        Text _nextLabel;
        RectTransform _arrow;
        GameDirector _director;

        public static bool Active => _instance != null;

        /// <summary>고민 하나(+20)로 딱 Lv.2가 되도록 시작 EXP를 맞춘다 → 교감 직후 전략 해금 팝업.</summary>
        public static int StartBondExp => Mathf.Max(0, BondRules.ExpToNextLevel(BondRules.MinLevel) - BondRules.WorryExp);

        // ───────────── 시작 · 끝 ─────────────

        public static void Begin(string goblinId)
        {
            End();
            var go = new GameObject("TutorialRun");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<TutorialRun>();
            _instance._goblinId = goblinId ?? string.Empty;
            _instance.BuildUi();
            _instance.Go(Step.Welcome);
        }

        public static void End()
        {
            if (_instance == null)
                return;
            var go = _instance.gameObject;
            _instance = null;
            Destroy(go);
        }

        void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        // ───────────── 다른 코드가 묻는 것 ─────────────

        /// <summary>'설계' 버튼: 안내가 설계 단계에 오기 전에는 막는다.</summary>
        public static bool AllowsDesign => _instance == null || _instance._step >= Step.OpenDesign;

        /// <summary>교감 화면: 고민 단계에서만 연다 (그 밖에는 막는다).</summary>
        public static bool AllowsCommunion => _instance == null
            || (_instance._step >= Step.OpenWorry && _instance._step <= Step.BackToLiving);

        public const string BlockedMessage = "튜토리얼 안내를 먼저 따라 주세요.";

        /// <summary>'용사 부르기'를 눌렀으면 한 번 true (GameDirector가 침입을 시작한다).</summary>
        public static bool ConsumeInvasionRequest()
        {
            if (_instance == null || !_instance._invasionRequested)
                return false;
            _instance._invasionRequested = false;
            return true;
        }

        public static void NotifyBattle(bool defendersWon)
        {
            if (_instance == null)
                return;
            _instance._battleWon = defendersWon;
            Notify(TutorialSignal.BattleFinished);
        }

        /// <summary>침입 파티가 비어 있으면 전사 1명(강화 없음)으로 채운다. (보통은 Day 1 고정 침입이 이미 만들어 둔다)</summary>
        public static void EnsureParty(GameState state)
        {
            if (state == null)
                return;
            var party = state.invasion.party;
            if (party != null && party.heroes.Count > 0)
                return;

            party = new HeroPartyState();
            var warrior = new HeroState();
            warrior.jobId = GameDefs.Warrior;
            party.heroes.Add(warrior);
            party.totalValue = warrior.Value();
            party.targetValue = state.defenseSnapshot;
            state.invasion.party = party;
        }

        public static void Notify(TutorialSignal signal)
        {
            if (_instance != null)
                _instance.OnSignal(signal);
        }

        // ───────────── 진행 ─────────────

        void OnSignal(TutorialSignal signal)
        {
            switch (signal)
            {
                case TutorialSignal.MonsterSelected:
                    if (_step == Step.SelectGoblin)
                        Go(Step.GoblinInfo);
                    break;
                case TutorialSignal.WorryResolved:
                    if (_step == Step.OpenWorry || _step == Step.ListenWorry)
                        Go(Step.BackToLiving);
                    break;
                case TutorialSignal.TrapPlaced:
                    if (_step == Step.OpenDesign || _step == Step.PlaceTrap)
                        Go(Step.CallHeroes);
                    break;
                case TutorialSignal.BattleFinished:
                    if (_step <= Step.WatchBattle)
                        Go(Step.Result);
                    break;
                case TutorialSignal.ResultConfirmed:
                    Go(Step.Done);
                    break;
            }
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _director = null;
            string name = scene.name;
            if (name == LobbyScene)
            {
                // 메인 메뉴로 나갔으면(ESC → 메인 메뉴 등) 튜토리얼도 끝
                End();
                return;
            }

            if (name == MonsterScene && _step == Step.OpenWorry)
                Go(Step.ListenWorry);
            else if (name == GameSession.LivingScene && _step == Step.BackToLiving)
                Go(Step.OpenDesign);
            else if (name == GameSession.DesignScene && _step == Step.OpenDesign)
                Go(Step.PlaceTrap);
            else
                Refresh();   // 같은 단계라도 씬에 맞게 문구를 바꾼다
        }

        void Go(Step step)
        {
            _step = step;
            if (step == Step.OpenWorry)
                StartScriptedWorry();
            Refresh();
        }

        void OnNext()
        {
            switch (_step)
            {
                case Step.Welcome:
                    Go(Step.SelectGoblin);
                    break;
                case Step.GoblinInfo:
                    Go(Step.OpenWorry);
                    break;
                case Step.CallHeroes:
                    _invasionRequested = true;
                    Go(Step.WatchBattle);
                    break;
                case Step.Done:
                    ExitToLobby();
                    break;
            }
        }

        static void ExitToLobby()
        {
            Time.timeScale = 1f;
            GameSession.Clear();   // 튜토리얼 판을 버린다 (저장하지 않았다)
            SceneManager.LoadScene(LobbyScene);
        }

        /// <summary>고민 4 '전투 중 다치는 것은 아프다'를 정해 둔 대사로 띄운다 (LLM을 부르지 않아 기다림이 없다).</summary>
        void StartScriptedWorry()
        {
            var state = GameSession.Current;
            var m = state != null ? state.FindMonster(_goblinId) : null;
            if (m == null || m.hasWorry)
                return;

            string who = m.name;
            var lines = new[]
            {
                new DialogueLine(who, "마왕님… 저 요즘 걱정이 하나 있어요."),
                new DialogueLine(who, "용사가 쳐들어오면 맞을 때마다 너무 아파요. 혼자 싸우는 게 무서워요."),
                new DialogueLine(who, "그래도 마왕님이 제 얘기를 들어 주시니까 힘이 나요!"),
                new DialogueLine(who, "다음 전투에선 동료랑 같은 용사를 노려 볼게요. 그럼 빨리 끝나겠죠?")
            };
            WorryPrefetch.BeginScripted(state, m, WorryCatalog.Worry04, lines, "고블린이 전투에서 다치는 게 무섭다고 털어놓았다.");
        }

        // ───────────── 문구 ─────────────

        void Refresh()
        {
            if (_body == null)
                return;

            string scene = SceneManager.GetActiveScene().name;
            var state = GameSession.Current;
            var m = state != null ? state.FindMonster(_goblinId) : null;
            string name = m != null ? m.name : "고블린";

            string title;
            string body;
            string next = null;
            switch (_step)
            {
                case Step.Welcome:
                    title = "던전에 오신 걸 환영해요, 마왕님!";
                    body = "몬스터를 돌보고, 던전을 꾸미고, 쳐들어오는 용사를 막는 게 마왕님의 일이에요.\n하나씩 해 볼까요?";
                    next = "시작하기";
                    break;
                case Step.SelectGoblin:
                    title = "몬스터 살펴보기";
                    body = $"방 안을 돌아다니는 {Josa.Eul(name)} 클릭해 보세요.";
                    break;
                case Step.GoblinInfo:
                    title = "몬스터 정보";
                    body = "정보 카드에서 체력 · 유대감 · 장비를 볼 수 있어요.\n유대감은 몬스터와 대화하고 고민을 들어 주면 올라요.";
                    next = "다음";
                    break;
                case Step.OpenWorry:
                    title = "고민이 생겼어요";
                    body = scene == GameSession.LivingScene
                        ? $"{name} 머리 위에 <color=#FFD040>?</color> 가 떴어요. 눌러서 고민을 들어 주세요."
                        : "생활 화면으로 돌아가 고블린 머리 위 <color=#FFD040>?</color> 를 눌러 주세요.";
                    break;
                case Step.ListenWorry:
                    title = "교감";
                    body = scene == MonsterScene
                        ? "대화창을 눌러 고민을 끝까지 들어 주세요.\n고민을 해결하면 유대감 EXP를 많이 받아요."
                        : $"고민을 아직 다 듣지 않았어요. {name} 머리 위 <color=#FFD040>?</color> 를 다시 눌러 주세요.";
                    break;
                case Step.BackToLiving:
                    title = "대화가 전투를 바꿔요";
                    body = (m != null && m.bondLevel >= 2
                            ? $"{name}의 유대감이 Lv.{m.bondLevel}이 되어 새 전투 전략이 열렸어요!\n"
                            : "유대감이 올랐어요! 유대감 레벨이 오르면 새 전투 전략이 열려요.\n")
                        + "왼쪽 위 <b><</b> 버튼으로 던전에 돌아가세요.";
                    break;
                case Step.OpenDesign:
                    title = "던전 준비";
                    body = scene == GameSession.DesignScene
                        ? "설계 화면이에요. 이제 함정을 놓아 볼게요."
                        : "용사가 오기 전에 던전을 꾸며요. 아래 <b>▦ 설계</b> 버튼을 누르세요.";
                    break;
                case Step.PlaceTrap:
                    title = "함정 설치";
                    body = scene == GameSession.DesignScene
                        ? "<b>▲ 함정</b> → <b>가시 바닥</b>을 고른 뒤, 방 안 원하는 곳을 클릭하세요.\n가시 바닥은 밟은 용사에게 피해를 줘요."
                        : "아래 <b>▦ 설계</b> 버튼을 눌러 설계 화면으로 가 주세요.";
                    break;
                case Step.CallHeroes:
                    title = "준비 완료";
                    body = "용사가 오면 몬스터는 스스로 싸워요. 마왕님은 직접 조종하지 않고 지켜봐요.\n준비가 되면 용사를 불러 보세요.";
                    next = "용사 부르기";
                    break;
                case Step.WatchBattle:
                    title = "자동 전투";
                    body = scene == GameSession.BattleScene
                        ? "전투 중이에요! 용사나 몬스터를 클릭하면 정보를 볼 수 있어요.\n가시 바닥을 밟는 용사도 지켜보세요."
                        : "용사가 침입합니다!";
                    break;
                case Step.Result:
                    title = _battleWon ? "방어 성공!" : "이번엔 막지 못했어요";
                    body = (_battleWon
                            ? "던전을 지켜 냈어요. 이기면 유대감 EXP도 받아요.\n"
                            : "본 게임에서는 방어에 실패하면 코인을 잃고, 코인이 0이 되면 끝나요.\n")
                        + "결과 창의 <b>확인</b>을 눌러 주세요.";
                    break;
                default:
                    title = "기본 교육을 완료했습니다.";
                    body = "이제 본 게임에서 몬스터와 함께 던전을 지켜 주세요, 마왕님!";
                    next = "메인 메뉴로";
                    break;
            }

            _counter.text = $"튜토리얼 {Mathf.Min((int)_step + 1, StepCount)}/{StepCount}";
            _title.text = title;
            _body.text = body;
            _nextGo.SetActive(next != null);
            if (next != null)
                _nextLabel.text = next;
        }

        // ───────────── 화살표 ─────────────

        void LateUpdate()
        {
            if (_arrow == null)
                return;

            bool shown = TryArrowTarget(out var screen);
            _arrow.gameObject.SetActive(shown);
            if (shown)
            {
                float bob = Mathf.Sin(Time.unscaledTime * 6f) * 8f;
                _arrow.position = new Vector3(screen.x, screen.y + 18f + bob, 0f);
            }
        }

        bool TryArrowTarget(out Vector2 screen)
        {
            screen = Vector2.zero;
            string scene = SceneManager.GetActiveScene().name;
            switch (_step)
            {
                case Step.SelectGoblin:
                    return scene == GameSession.LivingScene && TryGoblinHead(0.15f, out screen);
                case Step.OpenWorry:
                case Step.ListenWorry:
                    return scene == GameSession.LivingScene && TryGoblinHead(0.65f, out screen);
                case Step.OpenDesign:
                case Step.PlaceTrap:
                    if (scene == GameSession.LivingScene)
                        return TryUiTop("DesignDock", "Design/Icon", out screen);
                    if (scene == GameSession.DesignScene && _step == Step.PlaceTrap)
                    {
                        // 가시 바닥 칸이 열려 있으면 그것, 아니면 '함정', 메뉴가 닫혀 있으면 '설계' 아이콘
                        return TryUiTop("DesignDock", "TrapPalette/" + GameDefs.SpikeFloor + "/Icon", out screen)
                            || TryUiTop("DesignDock", "DesignMenu/Trap/Icon", out screen)
                            || TryUiTop("DesignDock", "Design/Icon", out screen);
                    }
                    return false;
                default:
                    return false;
            }
        }

        bool TryGoblinHead(float above, out Vector2 screen)
        {
            screen = Vector2.zero;
            if (_director == null)
                _director = FindAnyObjectByType<GameDirector>();
            var cam = Camera.main;
            var unit = _director != null && _director.Combat != null ? _director.Combat.FindUnit(_goblinId) : null;
            if (unit == null || cam == null)
                return false;

            Vector3 top = unit.transform.position + Vector3.up * 0.8f;
            var sprite = unit.GetComponentInChildren<SpriteRenderer>();
            if (sprite != null && sprite.sprite != null)
                top = new Vector3(sprite.bounds.center.x, sprite.bounds.max.y, 0f);
            top.y += above;
            Vector3 p = cam.WorldToScreenPoint(top);
            if (p.z < 0f)
                return false;
            screen = p;
            return true;
        }

        static bool TryUiTop(string rootName, string childPath, out Vector2 screen)
        {
            screen = Vector2.zero;
            var root = GameObject.Find(rootName);
            var target = root != null ? root.transform.Find(childPath) as RectTransform : null;
            if (target == null || !target.gameObject.activeInHierarchy)
                return false;

            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Vector3 topCenter = (corners[1] + corners[2]) * 0.5f;
            var canvas = target.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            screen = RectTransformUtility.WorldToScreenPoint(cam, topCenter);
            return true;
        }

        // ───────────── 안내 창 만들기 ─────────────

        void BuildUi()
        {
            _font = PackAssets.KoreanFont();
            if (_font == null)
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;   // 게임 UI 위, 화면 전환 검은 막(ScreenFader 32000) 아래
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            // 안내 창: 화면 위쪽 가운데. 창 자체는 클릭을 막지 않는다(버튼만 받는다).
            var panel = NewRect("Panel", transform);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 1f);
            panel.pivot = new Vector2(0.5f, 1f);
            panel.anchoredPosition = new Vector2(0f, -96f);
            panel.sizeDelta = new Vector2(1000f, 200f);
            var bg = panel.gameObject.AddComponent<Image>();
            bg.color = new Color(0.10f, 0.08f, 0.12f, 0.92f);
            bg.raycastTarget = false;
            var outline = panel.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(1f, 0.82f, 0.35f, 0.9f);
            outline.effectDistance = new Vector2(3f, -3f);

            _counter = NewText("Counter", panel, 20, TextAnchor.UpperLeft, new Color(1f, 0.82f, 0.35f, 0.85f));
            Place(_counter.rectTransform, new Vector2(28f, -14f), new Vector2(400f, 28f));

            _title = NewText("Title", panel, 32, TextAnchor.UpperLeft, new Color(1f, 0.9f, 0.6f, 1f));
            _title.fontStyle = FontStyle.Bold;
            Place(_title.rectTransform, new Vector2(28f, -42f), new Vector2(940f, 44f));

            _body = NewText("Body", panel, 25, TextAnchor.UpperLeft, Color.white);
            Place(_body.rectTransform, new Vector2(28f, -92f), new Vector2(720f, 100f));

            var next = NewButton("Next", panel, "다음", new Color(0.95f, 0.72f, 0.22f, 1f), new Color(0.12f, 0.08f, 0.04f, 1f), 26, OnNext);
            var nextRect = (RectTransform)next.transform;
            nextRect.anchorMin = nextRect.anchorMax = new Vector2(1f, 0f);
            nextRect.pivot = new Vector2(1f, 0f);
            nextRect.anchoredPosition = new Vector2(-24f, 20f);
            nextRect.sizeDelta = new Vector2(200f, 58f);
            _nextGo = next;
            _nextLabel = next.GetComponentInChildren<Text>();

            var skip = NewButton("Skip", panel, "튜토리얼 끝내기", new Color(1f, 1f, 1f, 0.12f), new Color(1f, 1f, 1f, 0.8f), 19, ExitToLobby);
            var skipRect = (RectTransform)skip.transform;
            skipRect.anchorMin = skipRect.anchorMax = new Vector2(1f, 1f);
            skipRect.pivot = new Vector2(1f, 1f);
            skipRect.anchoredPosition = new Vector2(-16f, -12f);
            skipRect.sizeDelta = new Vector2(170f, 36f);

            // 가리키는 화살표 (몬스터 · 버튼 위에서 위아래로 흔들린다)
            var arrowText = NewText("Arrow", transform, 64, TextAnchor.LowerCenter, new Color(1f, 0.82f, 0.25f, 1f));
            var arrowShadow = arrowText.gameObject.AddComponent<Outline>();
            arrowShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            arrowShadow.effectDistance = new Vector2(2f, -2f);
            arrowText.text = "▼";
            _arrow = arrowText.rectTransform;
            _arrow.anchorMin = _arrow.anchorMax = Vector2.zero;
            _arrow.pivot = new Vector2(0.5f, 0f);
            _arrow.sizeDelta = new Vector2(80f, 80f);
            _arrow.gameObject.SetActive(false);
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Place(RectTransform rect, Vector2 topLeft, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = topLeft;
            rect.sizeDelta = size;
        }

        Text NewText(string name, Transform parent, int size, TextAnchor anchor, Color color)
        {
            var rect = NewRect(name, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = color;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        GameObject NewButton(string name, Transform parent, string label, Color fill, Color textColor, int size,
            UnityEngine.Events.UnityAction onClick)
        {
            var rect = NewRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = fill;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);

            var text = NewText("Label", rect, size, TextAnchor.MiddleCenter, textColor);
            text.fontStyle = FontStyle.Bold;
            text.text = label;
            var tr = text.rectTransform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = Vector2.zero;
            tr.offsetMax = Vector2.zero;
            return rect.gameObject;
        }
    }
}
