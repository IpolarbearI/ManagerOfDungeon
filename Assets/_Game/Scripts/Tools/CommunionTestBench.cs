using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 교감(상호작용) 테스트 벤치 (개발용, 2026-12-09). 메뉴 "Manager of Dungeon/Communion Test Scene"으로 씬을 만들고 Play.
    /// 본 게임과 같은 CommunionService · CommunionPromptBuilder로 대사를 만들어 화면에 보여 준다.
    ///  - 몬스터: 종족 · 이름 · 유대감 레벨 · 지난 대화 때 레벨(레벨업 후 첫 대화 / 새 전략 해금 확인)
    ///  - 대화: 일상 대화(TALK) · 고민(WORRY) · 음식 선물(기쁨 · 보통 · 울상)
    ///  - LLM: 실제 로컬 LLM(LlmRuntime, 꺼져 있거나 실패하면 게임처럼 준비 대사) / 준비 대사만(Fake)
    ///  - 보내는 프롬프트(시스템 · 사용자)와 받은 대사, 폴백 여부, 걸린 시간을 함께 본다
    ///  - '단계별 비교': 같은 주제를 유대감 단계 5개(Lv.1 · 2 · 4 · 6 · 8)로 차례로 만들어 나란히 본다
    ///  - '대화 완료'를 누르면 게임처럼 기억이 쌓여 다음 대화 프롬프트의 [최근 기억]에 들어간다
    /// 저장 · 게임 상태는 건드리지 않는다 (Play를 멈추면 모두 사라짐).
    /// </summary>
    public sealed class CommunionTestBench : MonoBehaviour
    {
        const float RefWidth = 1920f;
        const float RefHeight = 1080f;
        const string ActorId = "test_monster";

        static readonly string[] SpeciesIds = { GameDefs.Goblin, GameDefs.GoblinRanged, GameDefs.Orc, GameDefs.Werewolf };
        // 단계별 비교에 쓰는 대표 레벨 (BondTone: 경계 1 · 익숙 2~3 · 친근 4~5 · 신뢰 6~7 · 가족 8~10)
        static readonly int[] StageLevels = { 1, 2, 4, 6, 8 };
        static readonly string[] KindLabels = { "일상 대화", "고민", "음식 선물" };
        static readonly string[] MoodTopics = { FakeLlmClient.FoodGiftHappy, FakeLlmClient.FoodGiftNormal, FakeLlmClient.FoodGiftSad };
        static readonly string[] MoodLabels = { "기쁨", "보통", "울상" };
        static readonly string[] MoodReactions =
        {
            "아주 좋아하는 맛이라 크게 기뻐한다",
            "그저 그런 맛이지만 예의 바르게 고마워한다",
            "입에 안 맞아 울상이 되지만 마음은 고마워한다"
        };

        sealed class RunResult
        {
            public string Header;
            public string SystemPrompt;
            public string UserPrompt;
            public CommunionResult Result;
            public float ElapsedMs;
            public CommunionService Service;
        }

        // 설정
        int _speciesIndex;
        string _name = "고블린";
        int _bondLevel = 1;
        int _lastTalkLevel;          // 0 = 지난 대화 기록 없음
        int _kind;                   // 0 일상 · 1 고민 · 2 음식 선물
        int _talkIndex;
        int _worryIndex;
        int _foodIndex;
        int _moodIndex;
        bool _useLlm = true;

        // 상태
        readonly InMemoryMonsterMemoryStore _memory = new InMemoryMonsterMemoryStore();
        readonly List<RunResult> _results = new List<RunResult>();
        CancellationTokenSource _cts;
        bool _busy;
        string _progress = string.Empty;
        int _day = 1;
        bool _showPrompt = true;
        bool _hideUi;

        Font _font;
        GUIStyle _box;
        GUIStyle _title;
        GUIStyle _wrap;
        GUIStyle _line;
        GUIStyle _player;
        GUIStyle _mono;
        Vector2 _leftScroll;
        Vector2 _rightScroll;

        void Start()
        {
            EnsureCamera();
            _font = PackAssets.KoreanFont();
            _name = SpeciesName(SpeciesIds[_speciesIndex]);
        }

        void OnDestroy()
        {
            Cancel();
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
                _hideUi = !_hideUi;   // 설정 UI 숨기기 / 보이기
        }

        // ───────────── 요청 만들기 ─────────────

        MonsterState BuildMonster(int level)
        {
            var m = new MonsterState();
            m.id = ActorId;
            m.speciesId = SpeciesIds[_speciesIndex];
            m.name = string.IsNullOrEmpty(_name) ? SpeciesName(m.speciesId) : _name;
            m.bondLevel = Mathf.Clamp(level, BondRules.MinLevel, BondRules.MaxLevel);
            m.bondTalkLevel = _lastTalkLevel;
            return m;
        }

        CommunionKind Kind => _kind == 1 ? CommunionKind.Worry : _kind == 2 ? CommunionKind.Gift : CommunionKind.Talk;

        string TopicId()
        {
            switch (_kind)
            {
                case 1: return WorryCatalog.All[_worryIndex].Id;
                case 2: return MoodTopics[_moodIndex];
                default: return TalkCatalog.All[_talkIndex].Id;
            }
        }

        string TopicTitle()
        {
            switch (_kind)
            {
                case 1: return WorryCatalog.All[_worryIndex].Title;
                case 2:
                    var food = FoodCatalog.All[_foodIndex];
                    // MonsterScreen.GiveFood와 같은 형식
                    return $"음식 선물: {food.DisplayName} ({MoodReactions[_moodIndex]})";
                default: return TalkCatalog.All[_talkIndex].Title;
            }
        }

        CommunionRequest BuildRequest(MonsterState m)
        {
            var def = GameDefs.GetMonster(m.speciesId);
            var profile = new MonsterProfile(m.id, def != null ? def.DisplayName : m.speciesId, m.name, m.personalityId);
            // 다른 몬스터 수는 3으로 둔다: '다른 몬스터가 있을 때만' 나오는 고민도 시험할 수 있게
            return new CommunionRequest(profile, m.CreateBond(), Kind, TopicId(), string.Empty, _day, 3);
        }

        ILlmClient Client => _useLlm ? LlmRuntime.Client : new FakeLlmClient();

        // ───────────── 실행 ─────────────

        void RunOnce()
        {
            _results.Clear();
            RunLevels(new[] { _bondLevel });
        }

        void RunAllStages()
        {
            _results.Clear();
            RunLevels(StageLevels);
        }

        async void RunLevels(int[] levels)
        {
            if (_busy)
                return;
            Cancel();
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            _busy = true;
            try
            {
                for (int i = 0; i < levels.Length; i++)
                {
                    _progress = levels.Length > 1 ? $"만드는 중... ({i + 1}/{levels.Length}, Lv.{levels[i]})" : "만드는 중...";
                    var monster = BuildMonster(levels[i]);
                    var request = BuildRequest(monster);
                    string title = TopicTitle();

                    // 화면에 보여 줄 프롬프트 (서비스 안에서 만드는 것과 같은 입력)
                    var prompt = new CommunionPromptBuilder().Build(request, _memory.GetRecent(ActorId), title);

                    // 기록(횟수)은 매번 새로 — 하루 대화 횟수 제한에 걸리지 않게. 기억은 벤치가 계속 들고 있는다
                    var service = new CommunionService(Client, _memory, new CommunionPromptBuilder());
                    var watch = Stopwatch.StartNew();
                    CommunionResult result;
                    switch (Kind)
                    {
                        case CommunionKind.Worry:
                            result = await service.StartWorryAsync(request, token);
                            break;
                        case CommunionKind.Gift:
                            result = await service.GiveFoodGiftAsync(request, title, BondRules.GiftExp, token);
                            break;
                        default:
                            result = await service.StartTalkAsync(request, token);
                            break;
                    }
                    watch.Stop();
                    if (token.IsCancellationRequested || this == null)
                        return;

                    var stage = BondTone.StageFor(monster.bondLevel);
                    var bond = request.Bond;
                    string header = $"Lv.{monster.bondLevel} ({StageName(stage)})";
                    if (bond.LeveledUpSinceTalk)
                        header += $" · 지난 대화 Lv.{bond.LastTalkLevel} → 레벨업 후 첫 대화";
                    if (bond.StrategyUnlockedSinceTalk)
                        header += " · 새 전략 해금";

                    _results.Add(new RunResult
                    {
                        Header = header,
                        SystemPrompt = prompt.System,
                        UserPrompt = prompt.User,
                        Result = result,
                        ElapsedMs = (float)watch.Elapsed.TotalMilliseconds,
                        Service = service
                    });
                }
                _progress = string.Empty;
            }
            catch (System.OperationCanceledException)
            {
                _progress = "취소됨";
            }
            catch (System.Exception e)
            {
                UnityEngine.Debug.LogException(e);
                _progress = "오류: " + e.Message;
            }
            finally
            {
                _busy = false;
            }
        }

        void Cancel()
        {
            if (_cts != null)
            {
                _cts.Cancel();
                _cts = null;
            }
            _busy = false;
        }

        /// <summary>게임에서 대화를 끝까지 본 것과 같이 처리: 기억 저장(다음 대화의 [최근 기억]) · 하루 넘김.</summary>
        void CompleteRun(RunResult run)
        {
            if (run == null || run.Service == null || !run.Service.HasPending)
                return;
            if (run.Service.Complete())
            {
                _lastTalkLevel = _bondLevel;   // 게임처럼 '지난 대화 레벨'을 지금 레벨로
                _day++;
                _progress = "대화 완료: 기억을 저장했습니다. (다음 대화부터 [최근 기억]에 들어감)";
            }
        }

        // ───────────── 화면 ─────────────

        void OnGUI()
        {
            if (_font != null)
                GUI.skin.font = _font;
            EnsureStyles();

            float scale = Mathf.Min(Screen.width / RefWidth, Screen.height / RefHeight);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;

            if (_hideUi)
            {
                // 설정 숨김 (2026-12-09): 화면 구석에 흐린 '보기' 버튼만 남긴다. F1로도 다시 연다
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.35f);
                if (GUI.Button(new Rect(10f, 10f, 130f, 30f), "설정 보기 (F1)"))
                    _hideUi = false;
                GUI.color = old;
                return;
            }

            GUILayout.BeginArea(new Rect(10f, 10f, 540f, height - 20f), _box);
            _leftScroll = GUILayout.BeginScrollView(_leftScroll);
            DrawSetup();
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            GUILayout.BeginArea(new Rect(560f, 10f, width - 570f, height - 20f), _box);
            _rightScroll = GUILayout.BeginScrollView(_rightScroll);
            DrawResults();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void EnsureStyles()
        {
            if (_box != null)
                return;
            _box = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, padding = new RectOffset(10, 10, 10, 10) };
            _title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 18 };
            _wrap = new GUIStyle(GUI.skin.label) { wordWrap = true };
            _line = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 18 };
            _line.normal.textColor = new Color(1f, 0.95f, 0.85f);
            _player = new GUIStyle(_line);
            _player.normal.textColor = new Color(0.75f, 0.85f, 1f);
            _mono = new GUIStyle(GUI.skin.textArea) { wordWrap = true, fontSize = 13 };
        }

        void DrawSetup()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("교감 테스트", _title);
            if (GUILayout.Button("설정 숨기기 (F1)", GUILayout.Width(150f)))
                _hideUi = true;
            GUILayout.EndHorizontal();
            DrawLlmStatus();
            GUILayout.Space(8f);

            // 몬스터
            GUILayout.Label("몬스터", _title);
            GUILayout.BeginHorizontal();
            GUILayout.Label("종족", GUILayout.Width(90f));
            for (int i = 0; i < SpeciesIds.Length; i++)
            {
                if (GUILayout.Toggle(_speciesIndex == i, SpeciesName(SpeciesIds[i]), "Button") && _speciesIndex != i)
                {
                    bool defaultName = _name == SpeciesName(SpeciesIds[_speciesIndex]);
                    _speciesIndex = i;
                    if (defaultName)
                        _name = SpeciesName(SpeciesIds[i]);
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("이름", GUILayout.Width(90f));
            _name = GUILayout.TextField(_name ?? string.Empty, 12, GUILayout.Width(200f));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label($"유대감 Lv.{_bondLevel}", GUILayout.Width(90f));
            _bondLevel = Mathf.RoundToInt(GUILayout.HorizontalSlider(_bondLevel, 1, 10, GUILayout.Width(260f)));
            GUILayout.Label(StageName(BondTone.StageFor(_bondLevel)), GUILayout.Width(80f));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label(_lastTalkLevel <= 0 ? "지난 대화 없음" : $"지난 대화 Lv.{_lastTalkLevel}", GUILayout.Width(110f));
            if (GUILayout.Button("-", GUILayout.Width(26f)))
                _lastTalkLevel = Mathf.Max(0, _lastTalkLevel - 1);
            if (GUILayout.Button("+", GUILayout.Width(26f)))
                _lastTalkLevel = Mathf.Min(10, _lastTalkLevel + 1);
            if (GUILayout.Button("지금 레벨과 같게", GUILayout.Width(120f)))
                _lastTalkLevel = _bondLevel;
            if (GUILayout.Button("방금 레벨업", GUILayout.Width(100f)))
                _lastTalkLevel = Mathf.Max(1, _bondLevel - 1);
            GUILayout.EndHorizontal();

            var probe = BuildMonster(_bondLevel).CreateBond();
            GUILayout.Label(probe.LeveledUpSinceTalk
                ? (probe.StrategyUnlockedSinceTalk
                    ? "→ 레벨업 후 첫 대화 + 그 사이 새 전략 해금 (가까워졌다는 말 · 각오 한마디가 붙음)"
                    : "→ 레벨업 후 첫 대화 (가까워졌다는 말이 붙음)")
                : "→ 레벨 변화 없음 (평소 대화)", _wrap);

            GUILayout.Space(8f);

            // 대화 종류 · 주제
            GUILayout.Label("대화", _title);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < KindLabels.Length; i++)
            {
                if (GUILayout.Toggle(_kind == i, KindLabels[i], "Button"))
                    _kind = i;
            }
            GUILayout.EndHorizontal();

            switch (_kind)
            {
                case 1:
                    for (int i = 0; i < WorryCatalog.All.Count; i++)
                    {
                        var t = WorryCatalog.All[i];
                        string label = $"{t.Id} {t.Title}" + (t.NeedsOtherMonster ? " (다른 몬스터 필요)" : string.Empty);
                        if (GUILayout.Toggle(_worryIndex == i, label, "Button"))
                            _worryIndex = i;
                    }
                    break;
                case 2:
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("◀", GUILayout.Width(36f)))
                        _foodIndex = (_foodIndex + FoodCatalog.All.Count - 1) % FoodCatalog.All.Count;
                    GUILayout.Label(FoodCatalog.All[_foodIndex].DisplayName, GUILayout.Width(160f));
                    if (GUILayout.Button("▶", GUILayout.Width(36f)))
                        _foodIndex = (_foodIndex + 1) % FoodCatalog.All.Count;
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("반응", GUILayout.Width(40f));
                    for (int i = 0; i < MoodLabels.Length; i++)
                    {
                        if (GUILayout.Toggle(_moodIndex == i, MoodLabels[i], "Button", GUILayout.Width(70f)))
                            _moodIndex = i;
                    }
                    GUILayout.EndHorizontal();
                    break;
                default:
                    for (int i = 0; i < TalkCatalog.All.Count; i++)
                    {
                        var t = TalkCatalog.All[i];
                        if (GUILayout.Toggle(_talkIndex == i, $"{t.Id} {t.Title}", "Button"))
                            _talkIndex = i;
                    }
                    break;
            }

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("대사", GUILayout.Width(40f));
            if (GUILayout.Toggle(_useLlm, "실제 LLM", "Button", GUILayout.Width(120f)))
                _useLlm = true;
            if (GUILayout.Toggle(!_useLlm, "준비 대사만", "Button", GUILayout.Width(120f)))
                _useLlm = false;
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            GUI.enabled = !_busy;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("대화 만들기", GUILayout.Height(36f)))
                RunOnce();
            if (GUILayout.Button("단계별 비교 (Lv.1·2·4·6·8)", GUILayout.Height(36f)))
                RunAllStages();
            GUILayout.EndHorizontal();
            GUI.enabled = true;
            if (_busy && GUILayout.Button("취소"))
            {
                Cancel();
                _progress = "취소됨";
            }
            if (!string.IsNullOrEmpty(_progress))
                GUILayout.Label(_progress, _wrap);

            GUILayout.Space(8f);
            _showPrompt = GUILayout.Toggle(_showPrompt, " 보낸 프롬프트도 보기");

            // 기억
            GUILayout.Space(8f);
            var memories = _memory.GetRecent(ActorId);
            GUILayout.Label($"기억 {memories.Count}/{BondRules.MemoryKeepCount} · {_day}일째", _title);
            for (int i = 0; i < memories.Count; i++)
                GUILayout.Label($"- {memories[i].DayIndex}일째: {memories[i].Summary}", _wrap);
            if (memories.Count > 0 && GUILayout.Button("기억 지우기"))
            {
                _memory.Clear(ActorId);
                _day = 1;
            }
        }

        void DrawLlmStatus()
        {
            var status = LlmRuntime.Status;
            string text;
            switch (status)
            {
                case LlmStatus.Ready: text = "LLM 준비됨"; break;
                case LlmStatus.Starting:
                case LlmStatus.NotStarted: text = "LLM 시작 중... (끝나기 전에는 준비 대사가 나올 수 있음)"; break;
                case LlmStatus.Disabled: text = "LLM 꺼짐 (설정) → 준비 대사"; break;
                default: text = "LLM 사용 불가 → 준비 대사"; break;
            }
            if (!string.IsNullOrEmpty(LlmRuntime.StatusMessage))
                text += " · " + LlmRuntime.StatusMessage;
            GUILayout.Label(text, _wrap);
        }

        void DrawResults()
        {
            GUILayout.Label("결과", _title);
            if (_results.Count == 0)
            {
                GUILayout.Label("왼쪽에서 몬스터 · 대화를 고르고 '대화 만들기'를 누르세요.", _wrap);
                return;
            }

            if (GUILayout.Button("결과 · 프롬프트 복사 (클립보드)", GUILayout.Width(260f)))
                GUIUtility.systemCopyBuffer = ExportText();

            for (int r = 0; r < _results.Count; r++)
            {
                var run = _results[r];
                var result = run.Result;
                GUILayout.Space(10f);
                GUILayout.Label(run.Header, _title);

                if (result == null || !result.Ok)
                {
                    GUILayout.Label("실패: " + (result != null ? result.Error : "결과 없음"), _wrap);
                    continue;
                }

                string source = result.UsedFallback ? $"준비 대사(폴백: {result.FallbackReason})" : (_useLlm ? "LLM 응답" : "준비 대사");
                GUILayout.Label($"{source} · {run.ElapsedMs:0}ms · EXP {result.ExpGranted}", _wrap);

                for (int i = 0; i < result.Lines.Count; i++)
                {
                    var line = result.Lines[i];
                    bool player = line.Speaker == CommunionPromptBuilder.PlayerSpeaker;
                    GUILayout.Label($"{line.Speaker}: {line.Text}", player ? _player : _line);
                }
                if (!string.IsNullOrEmpty(result.MemorySummary))
                    GUILayout.Label("기억 요약: " + result.MemorySummary, _wrap);

                if (_results.Count == 1 && run.Service != null && run.Service.HasPending)
                {
                    if (GUILayout.Button("대화 완료 (기억 저장 · 다음 날로)", GUILayout.Width(260f)))
                        CompleteRun(run);
                }

                if (_showPrompt)
                {
                    GUILayout.Label("시스템 프롬프트", _wrap);
                    GUILayout.TextArea(run.SystemPrompt, _mono);
                    GUILayout.Label("사용자 프롬프트", _wrap);
                    GUILayout.TextArea(run.UserPrompt, _mono);
                }
            }
        }

        string ExportText()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"// 교감 테스트 · {SpeciesName(SpeciesIds[_speciesIndex])} '{_name}' · {KindLabels[_kind]} · {TopicTitle()}");
            for (int r = 0; r < _results.Count; r++)
            {
                var run = _results[r];
                sb.AppendLine();
                sb.AppendLine("## " + run.Header);
                if (run.Result != null && run.Result.Ok)
                {
                    if (run.Result.UsedFallback)
                        sb.AppendLine("(폴백: " + run.Result.FallbackReason + ")");
                    for (int i = 0; i < run.Result.Lines.Count; i++)
                        sb.AppendLine(run.Result.Lines[i].Speaker + ": " + run.Result.Lines[i].Text);
                    sb.AppendLine("기억 요약: " + run.Result.MemorySummary);
                }
                else
                {
                    sb.AppendLine("실패: " + (run.Result != null ? run.Result.Error : "결과 없음"));
                }
                if (_showPrompt)
                {
                    sb.AppendLine("[system]");
                    sb.AppendLine(run.SystemPrompt);
                    sb.AppendLine("[user]");
                    sb.AppendLine(run.UserPrompt);
                }
            }
            return sb.ToString();
        }

        static readonly string[] StageNames = { "경계", "익숙", "친근", "신뢰", "가족" };

        static string StageName(BondTone.Stage stage)
        {
            int i = (int)stage;
            return i >= 0 && i < StageNames.Length ? StageNames[i] : stage.ToString();
        }

        static string SpeciesName(string speciesId)
        {
            var def = GameDefs.GetMonster(speciesId);
            return def != null ? def.DisplayName : speciesId;
        }

        static void EnsureCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                go.transform.position = new Vector3(0f, 0f, -10f);
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.09f, 0.12f, 1f);
        }
    }
}
