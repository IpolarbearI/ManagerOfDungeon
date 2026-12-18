using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ManagerOfDungeon
{
    /// <summary>GameFlow 상태 (설계 문서의 상태 전이도).</summary>
    public enum GamePhase
    {
        Daily,
        Battle,
        BattleResult,
        Ending,
        GameOver
    }

    public enum PlacementMode
    {
        None,
        Trap
    }

    /// <summary>
    /// A2 본 게임 진행자. Dungeon 씬에서 GameSession.IsGame일 때 DungeonMap이 붙인다.
    /// 화면은 기존 DungeonRoomScreen(상단 바·설계 메뉴·유닛 카드·하단 바)을 그대로 쓰고,
    /// 교감은 기존 Monster 씬을 쓴다. 이 클래스는 IDungeonScreenHost로 그 화면에 값을 공급한다.
    /// 하는 일: 시계 진행 → 정시 처리(고민) → 침입 → 전투 → 정산 → 22:00 → 다음 날/엔딩.
    ///
    /// 11-17 구조 변경: 두 씬에서 역할이 다르다.
    ///  - Living 씬(평소): 하루 진행 + 관리(상단 바 · 설계 메뉴 · 유닛 카드 · 교감). 고블린은 방을 돌아다닌다.
    ///    침입 시각이 되면 GameSession.PendingInvasion을 켜고 Dungeon 씬으로 넘어간다.
    ///  - Dungeon 씬(전투 전용): 넘어오자마자 전투, 정산 확인 후 Living으로 돌아간다.
    /// </summary>
    public sealed class GameDirector : MonoBehaviour, IDungeonScreenHost, IGameFlowHost
    {
        GameState _state;
        CombatDirector _combat;
        DungeonRoomScreen _screen;
        GameHud _hud;
        CommunionService _communion;
        bool _bound;

        GamePhase _phase = GamePhase.Daily;
        PlacementMode _placement = PlacementMode.None;
        string _selectedMonsterId = string.Empty;
        string _selectedTrapId = string.Empty;
        string _placingTrapId = GameDefs.SpikeFloor;
        bool _paused;
        bool _popupOpen;
        readonly List<KeyValuePair<StrategyInfo, string>> _unlockQueue = new List<KeyValuePair<StrategyInfo, string>>();
        string _status = string.Empty;
        SettlementReport _lastReport;
        bool _leavingToLiving;
        bool _goingToBattle;
        bool _battleScene;
        // 설계 씬(Design): 시간이 멈춘 채 함정 · 지형 설치와 몬스터 배치를 한다
        bool _designScene;
        bool _placingMonsters;
        CombatUnit _dragUnit;
        Vector3 _dragOffset;
        // 설계 씬: 몬스터를 바로 끌어서 전투 시작 위치를 바꾼다 (2026-12-02). 끌지 않고 떼면 선택.
        Vector2 _dragStartScreen;
        bool _dragMoved;
        // 설계 씬: 몬스터를 끈 채 화면 양옆 방 화살표 위에 3초 머무르면 그 몬스터를 데리고 옆 방으로 (2026-12-02)
        const float RoomCarrySeconds = 3f;
        int _carryStep;
        float _carryTime;
        bool _carryArmed = true;   // 방을 넘긴 직후에는 화살표에서 한 번 벗어나야 다시 잰다
        const float DragThresholdPixels = 8f;
        /// <summary>평소 생활 씬(Living)인가: 하루 진행 · 몬스터 돌아다님 · 상인.</summary>
        bool IsLivingScene => !_battleScene && !_designScene;
        readonly List<GoblinWander> _flock = new List<GoblinWander>();
        MerchantWindow _merchantWindow;
        MerchantShopView _merchantShop;
        // 상인 씬 입구(수레 고르기). 상인이 처음 왔을 때와 편지함에서만 연다 (2026-12-02)
        MerchantArrivalView _merchantArrival;
        bool _merchantChanged;
        bool _merchantClosingAll;
        EventMailView _mail;
        // 미니게임 (2026-12-04): 생활 화면 '미니게임' 아이콘 → 고르기 → 코인 발굴. 열린 동안 시계 정지
        MinigameLauncher _minigameLauncher;
        MinigameHubView _minigameHub;
        CoinDigView _coinDig;
        // 몬스터 파밍 (2026-12-04): 생활 화면 '파밍' 아이콘 → 몬스터 고르기 → 20:00 귀환 결과 창
        FarmingView _farming;
        FarmingResultView _farmingResult;
        GoblinView _merchantNpc;
        bool _dropLivingPositions;

        public GameState State => _state;
        public GamePhase Phase => _phase;
        public CombatDirector Combat => _combat;
        public string Status => _status;
        public SettlementReport LastReport => _lastReport;
        public MonsterState SelectedMonster => _state != null ? _state.FindMonster(_selectedMonsterId) : null;
        public TrapState SelectedTrap => _state != null ? _state.FindTrap(_selectedTrapId) : null;
        public bool CanEdit => _bound && _phase == GamePhase.Daily && !_paused && !_popupOpen;
        public bool CanSave => _phase == GamePhase.Daily && !GameSession.TestMode && !GameSession.Tutorial;

        // ───────────── 시작 ─────────────

        /// <summary>DungeonRoomScreen이 준비되면 호출한다(카메라·UI가 먼저 있어야 방 좌표가 맞는다).</summary>
        public void Bind(DungeonRoomScreen screen, CombatDirector combat)
        {
            _screen = screen;
            _combat = combat;
            _battleScene = SceneManager.GetActiveScene().name == GameSession.BattleScene;
            _designScene = SceneManager.GetActiveScene().name == GameSession.DesignScene;
            if (_bound)
            {
                Refresh();
                return;
            }

            RoomLayout.CoreRoomActive = false;   // 코어 방 배경은 전투 연출 중에만 (씬이 바뀌면 끈다)
            _state = GameSession.Current;
            if (_state == null)
            {
                GameSession.StartNewGame(System.Environment.TickCount);
                _state = GameSession.Current;
            }

            _communion = CommunionService.ForGame(_state);
            _hud = GetComponent<GameHud>();
            if (_hud == null)
                _hud = gameObject.AddComponent<GameHud>();
            _hud.Bind(this);
            _bound = true;

            if (IsLivingScene)
            {
                _minigameLauncher = GetComponent<MinigameLauncher>();
                if (_minigameLauncher == null)
                    _minigameLauncher = gameObject.AddComponent<MinigameLauncher>();
                _minigameLauncher.Bind(this, _hud.UiFont);
            }

            if (!_state.dayStarted)
                BeginDay();

            if (!string.IsNullOrEmpty(GameSession.PendingStatus))
            {
                _status = GameSession.PendingStatus;
                GameSession.PendingStatus = string.Empty;
                if (_hud != null && !string.IsNullOrEmpty(_status))
                    _hud.Banner(_status);
            }

            _phase = _state.gameOver ? GamePhase.GameOver : GamePhase.Daily;
            RebuildRoom();
            // 전투로 넘어가다 검은 막이 남았으면(전투 씬이 아닌 곳에 도착) 걷어 낸다. 전투 씬은 입장 연출이 걷는다.
            if (!_battleScene && ScreenFader.Alpha > 0f)
                ScreenFader.FadeTo(0f, 0.4f);
            // 전투 씬은 입장 연출이 전투 곡을 튼다(여기서 일상 곡을 잠깐 틀지 않는다)
            if (!_battleScene)
                GameMusic.PlayDungeon();
            ApplyTimeScale();
            if (_phase == GamePhase.GameOver)
            {
                _hud.ShowGameOver();
                return;
            }

            // 교감 화면에서 오른 레벨 → 머리 위 표시 + 전략 해금 팝업
            ShowLevelUps(GameSession.PendingLevelUps, false);   // 교감에서 온 레벨업: 전략 팝업은 교감 화면에서 이미 띄웠다
            GameSession.PendingLevelUps.Clear();

            // 생활 씬: 전투가 22:00을 넘겨 끝났으면 여기서 날짜를 넘긴다
            if (IsLivingScene && _phase == GamePhase.Daily && _state.clockMinutes >= BalanceConfig.DayEndMinute)
                EndDay();

            // Dungeon은 전투 전용: 침입으로 넘어왔으면 바로 전투, 아니면 생활 씬으로 돌려보낸다
            if (_battleScene && _phase == GamePhase.Daily)
            {
                if (GameSession.PendingInvasion)
                {
                    GameSession.PendingInvasion = false;
                    StartInvasion();
                }
                else
                {
                    GoToLiving();
                }
            }

            // (2026-12-18) 상인이 와 있어도 자동으로 상인 씬을 띄우지 않는다: 편지함 '만나기'로 원할 때 들어간다
        }

        void GoToLiving()
        {
            _leavingToLiving = true;
            Time.timeScale = 1f;
            SceneManager.LoadScene(GameSession.LivingScene);
        }

        /// <summary>생활 씬에서 침입 발생: 배너를 잠깐 보여 주고 전투 씬으로.</summary>
        System.Collections.IEnumerator GoToBattle()
        {
            _goingToBattle = true;
            SetStatus("용사 침입 중");   // 상단 배너도 이 문구 하나만
            yield return new WaitForSecondsRealtime(1.6f);
            yield return ScreenFader.FadeTo(1f, BattleFadeOutSeconds);   // 검게 → 전투 씬에서 서서히 밝아진다

            GameSession.PendingInvasion = true;
            Time.timeScale = 1f;
            SceneManager.LoadScene(GameSession.BattleScene);
        }

        System.Collections.IEnumerator GoToLivingAfter(float realSeconds)
        {
            _leavingToLiving = true;
            yield return new WaitForSecondsRealtime(realSeconds);
            GoToLiving();
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
        }

        void Update()
        {
            if (!_bound || _state == null || _leavingToLiving || _goingToBattle)
                return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (_farmingResult != null && _farmingResult.IsOpen)
                    _farmingResult.Close();
                else if (_farming != null && _farming.IsOpen)
                    _farming.HandleEscape();
                else if (_coinDig != null && _coinDig.IsOpen)
                    _coinDig.HandleEscape();       // 그만두기 확인 · 결과 창 닫기
                else if (_minigameHub != null && _minigameHub.IsOpen)
                    _minigameHub.Close();
                else if (_merchantWindow != null && _merchantWindow.IsOpen)
                    _merchantWindow.Close();
                else if (_placingMonsters)
                    CancelMonsterPlacement();
                else if (_placement == PlacementMode.Trap)
                {
                    CancelSpikePlacement();     // 함정 · 지형 설치 취소 (2026-12-09)
                    SetStatus("설치를 취소했습니다.");
                    Refresh();
                }
                else if (_merchantShop != null && _merchantShop.IsOpen)
                    _merchantShop.HandleEscape();   // 확인 상자가 떠 있으면 그것만 닫는다(아니면 수레 고르기로)
                else if (_merchantArrival != null && _merchantArrival.IsOpen)
                    _merchantArrival.Close();       // 던전으로 돌아가기
                else if (_mail != null && _mail.IsOpen)
                    _mail.Close();
                else if (_designScene && !_paused && !_popupOpen && _phase == GamePhase.Daily)
                    OnDesignExit();                 // 설계 씬: ESC = '이전' (생활 씬으로, 2026-12-09)
                else
                    TogglePause();
            }

            if (GameSession.TestMode && _state.sol < GameSession.TestSol)
                _state.sol = GameSession.TestSol;   // 던전 테스트: 솔 무한

            _merchantShop?.Tick();   // 남은 체류 · 솔 표시
            _merchantArrival?.Tick();

            if (_paused || _popupOpen)
                return;

            float dt = Time.deltaTime;
            switch (_phase)
            {
                case GamePhase.Daily:
                    TickDaily(dt);
                    if (_phase == GamePhase.Daily && !_goingToBattle)
                    {
                        UpdatePlacementGhost();
                        HandleClick();
                        if (_designScene)
                            HandleMonsterDrag();
                        if (_phase == GamePhase.Daily)
                            HandleRoomKeys();
                    }
                    break;
                case GamePhase.Battle:
                    TickBattle(dt);
                    if (_phase == GamePhase.Battle)
                        HandleBattleClick();
                    break;
            }
        }

        // ───────────── 하루 진행 ─────────────

        void BeginDay()
        {
            DayStartPipeline.Run(_state);
            bool saved = SaveService.Save(_state, GameSession.ActiveSlot);   // 자동저장 = 이 판의 슬롯
            SetStatus($"Day {_state.day} 시작" + (saved ? " · 자동저장 완료" : string.Empty));

            // 생활 씬: "DAY N" 화면을 잠깐 띄우고, 보이는 동안은 시간을 멈춘다
            if (!_battleScene && _hud != null)
            {
                _popupOpen = true;
                ApplyTimeScale();
                _hud.ShowNewDay(_state.day, () =>
                {
                    _popupOpen = false;
                    ApplyTimeScale();
                    if (_unlockQueue.Count > 0)
                        ShowNextUnlock();
                });
            }
        }

        void TickDaily(float dt)
        {
            if (GameSession.Tutorial)
            {
                // 튜토리얼: 시계 · 상인 · 침입 판정은 멈춰 두고, 안내가 띄운 고민과 '용사 부르기'만 처리한다
                PollPreparedWorries();
                if (TutorialRun.ConsumeInvasionRequest())
                {
                    TutorialRun.EnsureParty(_state);
                    StartInvasion();
                }
                return;
            }

            var tick = GameClock.Advance(_state, dt);
            for (int i = 0; i < tick.HoursPassed; i++)
                OnGameHour();
            PollPreparedWorries();

            // 파밍: 20:00 귀환 → 결과 창(생활 화면). 설계 씬에서 돌아왔으면 생활 화면에 오면 띄운다
            CheckFarmingReturn();
            if (IsLivingScene && !_popupOpen)
                ShowFarmingResult();
            if (_popupOpen)
                return;

            if (InvasionScheduler.IsDue(_state))
            {
                StartInvasion();
                return;
            }

            if (!_battleScene)
                TickMerchant();

            if (tick.ReachedDayEnd)
                EndDay();
        }

        // ───────────── 상인 (11.1) ─────────────

        public bool MerchantPresent => IsLivingScene && MerchantService.IsPresent(_state);

        void TickMerchant()
        {
            switch (MerchantService.Tick(_state))
            {
                case MerchantService.TickEvent.Arrived:
                    _state.merchant.greeted = false;
                    GameEventLog.Add(_state, GameEventLog.KindMerchant,
                        $"떠돌이 상인이 찾아왔습니다 · {GameClock.Format(_state.merchant.leaveMinute)}까지");
                    // (2026-12-18) 도착 알림만 준다. 상인 씬은 유저가 원할 때 편지함의 상인 편지 '만나기'로 연다
                    _hud.Banner(_designScene
                        ? $"떠돌이 상인이 도착했습니다 · {GameClock.Format(_state.merchant.leaveMinute)}까지 (생활 화면 편지함에서 만나기)"
                        : $"떠돌이 상인이 도착했습니다 · {GameClock.Format(_state.merchant.leaveMinute)}까지 (편지함에서 만나기)");
                    if (!_designScene)
                        EnsureMerchantNpc();
                    Refresh();
                    break;
                case MerchantService.TickEvent.Left:
                    CloseMerchant();
                    _hud.Banner("상인이 떠났습니다");
                    EnsureMerchantNpc();
                    Refresh();
                    break;
            }
        }

        /// <summary>
        /// 방 왼쪽 위에 서 있던 임시 상인 NPC는 쓰지 않는다 (2026-12-02): 상인은 도착 화면 · 편지함으로만 만난다.
        /// 남아 있으면 치우기만 한다. 다시 세우려면 ShowMerchantNpc를 true로.
        /// </summary>
        const bool ShowMerchantNpc = false;

        void EnsureMerchantNpc()
        {
            bool show = ShowMerchantNpc && MerchantPresent;
            if (!show)
            {
                if (_merchantNpc != null)
                    Destroy(_merchantNpc.gameObject);
                _merchantNpc = null;
                return;
            }

            if (_merchantNpc != null || _combat == null)
                return;
            _merchantNpc = GoblinView.SpawnMerchant(transform, _combat.ViewportToWorld(0.14f, 0.74f));
        }

        /// <summary>침입·해 질 녘에 상인을 보낸다(전투와 동시 체류 없음).</summary>
        void SendMerchantAway(string reason)
        {
            if (!MerchantService.IsPresent(_state))
                return;
            CloseMerchant();
            MerchantService.Leave(_state, reason);
            EnsureMerchantNpc();
        }

        bool MerchantSceneOpen =>
            (_merchantArrival != null && _merchantArrival.IsOpen) || (_merchantShop != null && _merchantShop.IsOpen);

        /// <summary>
        /// 상인 씬: 수레 고르기(MerchantArrivalView) → 수레를 고르면 상인 창(MerchantShopView).
        /// 생활 화면에서 들어가는 길: 편지함의 상인 편지 '만나기' (2026-12-18부터 도착 때 자동으로 열지 않는다).
        /// 열린 동안 시계는 멈춘다.
        /// </summary>
        void OpenMerchantScene()
        {
            if (!CanEdit || !MerchantPresent || _hud == null || _hud.ModalRoot == null)
                return;
            if (MerchantSceneOpen)
                return;

            CancelSpikePlacement();
            ClearSelection();
            _screen?.HideDesignMenus();
            _state.merchant.greeted = true;
            _merchantChanged = false;
            _popupOpen = BalanceConfig.MerchantWindowPausesClock;
            ApplyTimeScale();
            ShowMerchantCarts();
        }

        void ShowMerchantCarts()
        {
            _merchantArrival = MerchantArrivalView.Show(_hud.ModalRoot, _hud.UiFont, _state, OpenMerchantShop, FinishMerchantScene);
        }

        /// <summary>수레를 골랐다: 몬스터 수레 = 몬스터 구매 쪽, 몬스터 장비 수레 = 장비 구매 쪽부터.</summary>
        void OpenMerchantShop(bool equipmentCart)
        {
            _merchantArrival = null;
            if (!MerchantPresent || _hud == null || _hud.ModalRoot == null)
            {
                FinishMerchantScene();
                return;
            }
            // 몬스터 구매 · 판매 · 장비 구매 · 판매가 모두 이 창 안의 탭이다 (2026-11-30)
            _merchantShop = MerchantShopView.Show(_hud.ModalRoot, _hud.UiFont, _state, Refresh, OnMerchantClosed, null, equipmentCart);
        }

        /// <summary>구매창의 '몬스터 판매': 기존 거래 창을 '팔기' 칸으로 띄운다(무기 칸도 여기 있음).</summary>
        void OpenMerchantSellWindow()
        {
            if (_hud == null || _hud.ModalRoot == null || (_merchantWindow != null && _merchantWindow.IsOpen))
                return;
            _merchantWindow = MerchantWindow.ShowSell(_hud.ModalRoot, _hud.UiFont, _state, _ => Refresh(), OnMerchantSellClosed);
        }

        void OnMerchantSellClosed()
        {
            if (_merchantWindow != null && _merchantWindow.Changed)
                _merchantShop?.MarkChanged();
            _merchantWindow = null;
            _merchantShop?.Refresh();
            Refresh();
        }

        /// <summary>다른 씬(교감 · 상인)으로 갈 때 몬스터들이 서 있던 자리를 기억해 둔다. 돌아오면 그 자리에서 다시 돌아다닌다.</summary>
        void RememberLivingPositions()
        {
            if (!IsLivingScene || _combat == null)
                return;
            GameSession.LivingPositions.Clear();
            for (int i = 0; i < _combat.Units.Count; i++)
            {
                var u = _combat.Units[i];
                if (u != null && u.Team == CombatTeam.Defender)
                    GameSession.LivingPositions[u.ActorId] = u.transform.position;
            }
        }

        /// <summary>상인 씬을 통째로 닫는다(상인이 떠남 · 침입 · 해 질 녘).</summary>
        void CloseMerchant()
        {
            _merchantClosingAll = true;
            if (_merchantWindow != null && _merchantWindow.IsOpen)
                _merchantWindow.Close();
            if (_merchantShop != null && _merchantShop.IsOpen)
                _merchantShop.Close();
            if (_merchantArrival != null && _merchantArrival.IsOpen)
                _merchantArrival.Close();
            _merchantClosingAll = false;
        }

        /// <summary>상인 창의 ◀ · ESC: 수레 고르기로 돌아간다(상인이 떠났으면 상인 씬을 닫는다).</summary>
        void OnMerchantClosed()
        {
            _merchantChanged |= (_merchantShop != null && _merchantShop.Changed)
                || (_merchantWindow != null && _merchantWindow.Changed);
            _merchantShop = null;
            if (_merchantWindow != null && _merchantWindow.IsOpen)
                _merchantWindow.Close();
            _merchantWindow = null;

            if (!_merchantClosingAll && MerchantPresent && !_leavingToLiving && !_goingToBattle
                && _hud != null && _hud.ModalRoot != null)
            {
                ShowMerchantCarts();
                return;
            }

            FinishMerchantScene();
        }

        /// <summary>'던전으로 돌아가기': 생활 화면으로. 사고판 몬스터를 방에 반영한다.</summary>
        void FinishMerchantScene()
        {
            _merchantArrival = null;
            bool changed = _merchantChanged;
            _merchantChanged = false;
            _popupOpen = false;
            ApplyTimeScale();
            if (changed)
                RebuildRoom();   // 영입 · 판매 · 추방한 몬스터를 방에 반영
            Refresh();
        }

        void TickBattle(float dt)
        {
            // 11-18: 전투 중에는 게임 시계가 멈춘다 (전투가 끝나면 침입 시각부터 다시 흐른다)
            if (_combat.ConsumeBattleEnd())
            {
                FinishBattle();
                return;
            }

            if (_combat.RoomExitReady && !_changingRoom)
            {
                // 다음 방이 있으면 다음 방으로, 마지막 방까지 뚫렸으면 코어 방 · 코어 파괴 연출 (2026-12-04)
                if (_combat.RoomsAhead > 0)
                    StartCoroutine(AdvanceBattleRoom());
                else
                    StartCoroutine(PlayCoreBreach());
            }
        }

        /// <summary>
        /// 연속 전투: 지금 방 수비대가 전멸했고 용사들이 오른쪽 출구로 나갔다 → 다음 방.
        /// 화면을 잠깐 검게 → 다음 방 배경 · 배치 → 살아남은 용사가 왼쪽 입구로 들어오며 다시 싸운다.
        /// </summary>
        System.Collections.IEnumerator AdvanceBattleRoom()
        {
            _changingRoom = true;
            yield return ScreenFader.FadeTo(1f, RoomFadeOutSeconds);

            _battleRoomIndex = Mathf.Min(_battleRoomIndex + 1, _battleRooms.Count - 1);
            int room = _battleRooms[_battleRoomIndex];
            _state.activeRoom = room;
            _screen?.RefreshRoomArt();
            _combat.RoomsAhead = _battleRooms.Count - 1 - _battleRoomIndex;
            _combat.EnterRoom(_state);
            SetStatus(_combat.RoomsAhead > 0 ? $"용사가 방 {room + 1}(으)로 들어옵니다" : $"용사가 방 {room + 1}(코어)로 들어옵니다");
            _state.AddLog($"용사가 방 {room + 1}(으)로 진입");

            yield return null;
            _combat.ResumeBattle();
            ScreenFader.FadeTo(0f, RoomFadeInSeconds);
            _changingRoom = false;
        }

        void OnGameHour()
        {
            // 고민이 정해지면 LLM 대사를 먼저 받고, 다 받으면 PollPreparedWorries가 띄운다 (2026-12-08)
            DailyRules.RollHourlyWorries(_state, _communion);
            Refresh();
        }

        /// <summary>고민 대사가 준비된 몬스터의 고민을 띄운다: 배너 · 머리 위 ? (편지함 편지는 WorryPrefetch가 넣는다).</summary>
        void PollPreparedWorries()
        {
            var ready = WorryPrefetch.Poll(_state);
            if (ready.Count == 0)
                return;
            for (int i = 0; i < ready.Count; i++)
            {
                var m = ready[i];
                _hud.Banner($"{m.name}에게 고민이 생겼습니다");
                // 설계 씬에서는 머리 위 ? 를 띄우지 않는다 (생활 화면으로 돌아가면 보인다)
                var unit = _phase == GamePhase.Daily && !_designScene ? _combat.FindUnit(m.id) : null;
                if (unit != null)
                    unit.SetWorryIcon(true);
            }
            Refresh();
        }

        void EndDay()
        {
            CancelSpikePlacement();
            SendMerchantAway("해가 져서 상인이 떠났습니다.");
            if (_state.day >= BalanceConfig.TargetDays && !_state.endless)
            {
                _phase = GamePhase.Ending;
                ApplyTimeScale();
                _hud.ShowEnding();
                return;
            }

            NextDay();
        }

        void NextDay()
        {
            // 밤에 잠들면 고민이 사라진다 (시스템 10)
            DailyRules.ClearAllWorries(_state);
            // 파밍 몬스터가 아직 안 돌아왔으면(20:00 판정을 놓친 경우) 날이 바뀌기 전에 돌려보낸다
            if (FarmingService.ShouldReturn(_state))
                FarmingService.Return(_state);
            GameClock.StartNewDay(_state);
            BeginDay();
            _phase = GamePhase.Daily;
            ApplyTimeScale();
            RebuildRoom();
        }

        // ───────────── 침입·전투 ─────────────

        void StartInvasion()
        {
            if (_placingMonsters)
                CancelMonsterPlacement();   // 설계 씬에서 저장 안 한 배치는 취소
            EndDrag();
            CancelSpikePlacement();
            SendMerchantAway("용사가 몰려오자 상인이 서둘러 떠났습니다.");
            ClearSelection();
            _screen?.HideDesignMenus();

            if (!_battleScene)
            {
                StartCoroutine(GoToBattle());
                return;
            }

            _state.invasion.todayTriggered = true;
            // 용사가 침입하면 고민이 사라진다 (시스템 10)
            DailyRules.ClearAllWorries(_state);

            var party = _state.invasion.party;
            var names = new List<string>();
            for (int i = 0; i < party.heroes.Count; i++)
            {
                var h = party.heroes[i];
                var def = GameDefs.GetHero(h.jobId);
                int upgrades = h.hpLevel + h.atkLevel + h.asLevel;
                names.Add((def != null ? def.DisplayName : h.jobId)
                    + (h.aiLevel >= 2 ? " ★" : string.Empty)
                    + (upgrades > 0 ? $" (강화 {upgrades})" : string.Empty));
            }

            _state.AddLog($"용사 {party.heroes.Count}명 침입! {string.Join(", ", names)}");

            // 연속 전투: 가진 방을 번호 순으로 지나간다(방1부터). 전투가 끝나면 보던 방으로 돌아간다.
            _viewRoomBeforeBattle = _state.activeRoom;
            _battleRooms = _state.OwnedRoomsInOrder();
            _battleRoomIndex = 0;
            _state.activeRoom = _battleRooms[0];
            _screen?.RefreshRoomArt();
            _combat.BuildFromState(_state, party);
            _combat.RoomsAhead = _battleRooms.Count - 1;
            _phase = GamePhase.Battle;
            // 상단에는 "용사 침입 중"만 (파티 구성 · AI 단계는 운영 기록에만 남긴다)
            SetStatus("용사 침입 중");
            ShowDefaultBattleInfo();
            StartCoroutine(PlayEntranceThenFight());
        }

        // ───────────── 입장 연출 ─────────────

        const float BattleFadeOutSeconds = 0.45f;  // 생활 → 전투: 검게
        const float BattleFadeInSeconds = 1.1f;    // 전투 씬에서 서서히 밝게
        const float RoomFadeOutSeconds = 0.35f;    // 다음 방으로: 검게
        const float RoomFadeInSeconds = 0.6f;      // 다음 방에서 밝게

        int _viewRoomBeforeBattle;
        List<int> _battleRooms = new List<int> { 0 };
        int _battleRoomIndex;
        bool _changingRoom;

        /// <summary>
        /// 침입 연출 (2026-11-30): 검은 화면이 서서히 밝아지는 동안 바로 전투가 시작된다.
        /// 몬스터는 배치한 자리에 그대로 서 있고, 용사 파티는 왼쪽 입구 밖에 한 줄로 서 있다가
        /// 입구를 지나 들어오면서 곧장 싸운다(자기 자리로 걸어가 서는 단계 없음).
        /// </summary>
        System.Collections.IEnumerator PlayEntranceThenFight()
        {
            GameMusic.PlayBattle();
            if (ScreenFader.Alpha < 0.99f)
                ScreenFader.SetAlpha(1f);

            _combat.StageHeroEntrance();   // 몬스터는 배치한 자리, 용사는 왼쪽 입구 밖에 한 줄로

            // 한 프레임 쉬어 위치가 반영된 뒤 전투 시작 → 화면이 밝아지는 동안 이미 들어오고 있다
            yield return null;
            _combat.StartBattle(false);
            ScreenFader.FadeTo(0f, BattleFadeInSeconds);
        }

        // ───────────── 코어 파괴 연출 (2026-12-04) ─────────────
        // 연출 자체(흔들림 · 번쩍임 · 산산조각)는 Scripts/Effects/CoreBreach/CoreBreachEffect. 여기서는 순서만 짠다.

        const float CoreWalkTimeout = 7f;

        /// <summary>
        /// 가진 방을 모두 뚫렸다: 코어 방으로 화면 전환 → 용사들이 코어 앞까지 걸어와 → 코어를 내려치고(CoreBreachEffect)
        /// → 산산조각 → 방어 실패 결과(코인 −1, BattleSettlement).
        /// </summary>
        System.Collections.IEnumerator PlayCoreBreach()
        {
            _changingRoom = true;
            yield return ScreenFader.FadeTo(1f, RoomFadeOutSeconds);

            // 코어 방 배경 (InternalAssets/dungeon/Core_Map.png). 결과 확인(ConfirmResult) · 씬 이동 때 끈다
            RoomLayout.CoreRoomActive = true;
            _screen?.RefreshRoomArt();
            var core = _combat.EnterCoreRoom();
            SetStatus("용사가 코어 방에 들어섰습니다!");
            _state.AddLog("용사가 코어 방으로 진입");
            yield return null;
            ScreenFader.FadeTo(0f, RoomFadeInSeconds);

            var heroes = _combat.LivingHeroes();
            Vector3 corePos = core != null ? core.transform.position : _combat.ViewportToWorld(0.8f, 0.5f);
            float coreHalf = core != null ? core.HalfWidth : 1.2f;

            // 코어 앞 자리: 코어 왼쪽에 위아래로 늘어선다
            var spots = new List<Vector3>();
            for (int i = 0; i < heroes.Count; i++)
            {
                float lane = (i % 3 - 1) * 0.9f;
                float back = (i / 3) * 0.9f;
                spots.Add(new Vector3(corePos.x - coreHalf - 0.6f - back, corePos.y + lane, 0f));
            }

            // 걸어오기
            float t = 0f;
            bool all = heroes.Count == 0;
            while (!all && t < CoreWalkTimeout)
            {
                all = true;
                for (int i = 0; i < heroes.Count; i++)
                {
                    if (heroes[i] != null && !heroes[i].ScriptWalkTo(spots[i], Time.deltaTime))
                        all = false;
                }
                t += Time.deltaTime;
                yield return null;
            }
            for (int i = 0; i < heroes.Count; i++)
            {
                if (heroes[i] != null)
                    heroes[i].ScriptIdle(Vector3.right);
            }

            SetStatus("용사들이 코어를 공격합니다!");
            yield return new WaitForSeconds(0.3f);

            if (core != null)
            {
                // 내려칠 때마다 용사 공격 모션 → 마지막에 산산조각
                yield return core.PlayBreak(hit =>
                {
                    if (hit == core.Hits - 1)
                        SetStatus("코어가 파괴되었습니다!");
                    for (int i = 0; i < heroes.Count; i++)
                    {
                        if (heroes[i] != null)
                            heroes[i].ScriptAttack(corePos - heroes[i].transform.position);
                    }
                });
            }
            yield return new WaitForSeconds(0.7f);

            _combat.FinishCoreBreach();   // 다음 프레임 TickBattle → FinishBattle → 방어 실패 결과
            _changingRoom = false;
        }

        void FinishBattle()
        {
            ClearBattleInfo();
            _combat.StopBattle();
            var result = _combat.CollectResult();
            _lastReport = BattleSettlement.Apply(_state, result);
            if (GameSession.Tutorial)
                TutorialRun.NotifyBattle(result.DefendersWon);
            // 전투가 끝나면 전투 전에 보던 방으로 (배경은 결과 화면 뒤라 그대로 두고, 확인 후 다시 그린다)
            _state.activeRoom = _state.OwnsRoom(_viewRoomBeforeBattle) ? _viewRoomBeforeBattle : 0;
            _phase = GamePhase.BattleResult;
            ApplyTimeScale();
            GameMusic.PlayDungeon();
            _hud.ShowResult(_lastReport);
            Refresh();
            StartCoroutine(AutoConfirmResult(++_resultToken));
        }

        /// <summary>방어 성공 · 실패 화면을 이만큼 보여 준 뒤 자동으로 넘어간다 (2026-12-09). 버튼을 누르면 바로 넘어간다.</summary>
        const float ResultAutoConfirmSeconds = 5f;
        int _resultToken;

        System.Collections.IEnumerator AutoConfirmResult(int token)
        {
            float left = ResultAutoConfirmSeconds;
            while (left > 0f)
            {
                if (token != _resultToken || _phase != GamePhase.BattleResult)
                    yield break;   // 이미 눌러서 넘어갔다
                if (!_paused)
                    left -= Time.unscaledDeltaTime;   // 결과 화면은 시간이 멈춰 있어도 센다 · 일시정지 중에는 멈춘다
                yield return null;
            }

            if (token == _resultToken && _phase == GamePhase.BattleResult)
                ConfirmResult();
        }

        public void ConfirmResult()
        {
            if (_phase != GamePhase.BattleResult)
                return;
            RoomLayout.CoreRoomActive = false;   // 코어 방 배경을 끝낸다

            _hud.HideModal();
            if (GameSession.Tutorial)
            {
                // 튜토리얼: 결과를 봤으면 끝. 안내 창의 '메인 메뉴로'가 판을 버리고 로비로 간다.
                TutorialRun.Notify(TutorialSignal.ResultConfirmed);
                return;
            }
            if (_state.gameOver)
            {
                _phase = GamePhase.GameOver;
                ApplyTimeScale();
                _hud.ShowGameOver();
                return;
            }

            // 전투가 끝나면 평소 생활 씬(Living)으로 돌아간다.
            // 22:00이 지났다면 날짜 넘김/엔딩은 Living이 처리한다.
            _phase = GamePhase.Daily;
            ApplyTimeScale();
            _screen?.RefreshRoomArt();
            RebuildRoom();

            if (_lastReport != null && _lastReport.TrapsReinstallFailed > 0)
                GameSession.PendingStatus = $"자동 재설치 실패 {_lastReport.TrapsReinstallFailed}개 · 솔이 부족합니다";

            // 레벨업 표시 · 전략 해금 팝업을 다 본 뒤 이동.
            // 플래그는 ShowLevelUps 뒤에 켠다: 팝업이 없을 때 ShowNextUnlock이 바로 이동하지 않도록.
            if (_lastReport != null)
                ShowLevelUps(_lastReport.LevelUps);
            _leavingToLiving = true;
            if (!_popupOpen)
                StartCoroutine(GoToLivingAfter(_lastReport != null && _lastReport.LevelUps.Count > 0 ? 1.5f : 0f));
        }

        // ───────────── 유대감 레벨업 표시 (11-10 개정) ─────────────

        /// <summary>일반 레벨업은 머리 위 '♥ Lv.N ↑'만, 전략이 열리면 이름·설명 팝업.</summary>
        void ShowLevelUps(List<BondLevelUp> levelUps, bool unlockPopups = true)
        {
            if (levelUps == null || levelUps.Count == 0)
                return;

            for (int i = 0; i < levelUps.Count; i++)
            {
                var up = levelUps[i];
                var unit = _combat.FindUnit(up.MonsterId);
                if (unit != null)
                    unit.ShowFloatingText($"♥ Lv.{up.ToLevel} ↑", new Color(1f, 0.45f, 0.55f, 1f));

                if (!unlockPopups)
                    continue;
                var unlocked = StrategyCatalog.UnlockedBetween(up.FromLevel, up.ToLevel, StrategyRules.IsRanged(_state.FindMonster(up.MonsterId)));
                for (int k = 0; k < unlocked.Count; k++)
                    _unlockQueue.Add(new KeyValuePair<StrategyInfo, string>(unlocked[k], up.MonsterName));
            }

            if (!_popupOpen)
                ShowNextUnlock();
        }

        void ShowNextUnlock()
        {
            if (_unlockQueue.Count == 0)
            {
                _popupOpen = false;
                ApplyTimeScale();
                if (_leavingToLiving)
                    GoToLiving();
                return;
            }

            var next = _unlockQueue[0];
            _unlockQueue.RemoveAt(0);
            _popupOpen = true;
            ApplyTimeScale();
            _hud.ShowStrategyUnlock(next.Key, next.Value, ShowNextUnlock);
        }

        // ───────────── 엔딩 (03-6 C안) ─────────────

        public void ChooseReturnToDemonRealm()
        {
            SaveService.Save(_state, GameSession.ActiveSlot);
            ReturnToMenu();
        }

        public void ChooseStay()
        {
            _state.endless = true;
            _hud.HideModal();
            NextDay();
        }

        // ───────────── 입력 ─────────────

        // ───────────── 전투 중 유닛 선택 → 정보 창 ─────────────

        CombatUnit _battleSelected;

        void HandleBattleClick()
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
                return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;
            var cam = Camera.main;
            if (cam == null)
                return;

            Vector2 screen = mouse.position.ReadValue();
            Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10f));
            world.z = 0f;
            // 유닛 기준점은 발밑이라 몸통을 눌러도 잡히게 조금 내려서 찾는다
            var unit = _combat.PickUnit(world - new Vector3(0f, 0.4f, 0f), 0.9f);
            SelectBattleUnit(unit);
        }

        /// <summary>클릭한 유닛을 그 편의 정보 창에 띄운다(용사 = 왼쪽 아래, 몬스터 = 오른쪽 아래). 빈 곳 클릭은 무시.</summary>
        void SelectBattleUnit(CombatUnit unit)
        {
            if (unit == null)
                return;
            if (_battleSelected != null)
                _battleSelected.SetSelected(false);
            _battleSelected = unit;
            unit.SetSelected(true);
            if (_hud != null)
                _hud.ShowBattleInfo(unit, BattleTitle(unit));
        }

        /// <summary>전투가 시작되면 양쪽 창에 첫 번째 용사 · 첫 번째 몬스터를 기본으로 띄운다.</summary>
        void ShowDefaultBattleInfo()
        {
            if (_hud == null || _combat == null)
                return;
            bool hero = false;
            bool monster = false;
            for (int i = 0; i < _combat.Units.Count; i++)
            {
                var u = _combat.Units[i];
                if (u == null)
                    continue;
                if (!hero && u.Team == CombatTeam.Attacker)
                {
                    hero = true;
                    _hud.ShowBattleInfo(u, BattleTitle(u));
                }
                else if (!monster && u.Team == CombatTeam.Defender)
                {
                    monster = true;
                    _hud.ShowBattleInfo(u, BattleTitle(u));
                }
            }
        }

        void ClearBattleInfo()
        {
            if (_battleSelected != null)
                _battleSelected.SetSelected(false);
            _battleSelected = null;
            if (_hud != null)
                _hud.HideBattleInfo();
        }

        string BattleTitle(CombatUnit unit)
        {
            if (unit.Team == CombatTeam.Defender)
            {
                var m = _state != null ? _state.FindMonster(unit.ActorId) : null;
                var def = m != null ? GameDefs.GetMonster(m.speciesId) : null;
                string name = m != null ? m.name : unit.UnitName;
                return def != null ? $"{name} · {def.DisplayName}" : name;
            }

            // 용사 A, B, C… (파티 순서) · 직업
            int index = 0;
            for (int i = 0; i < _combat.Units.Count; i++)
            {
                var u = _combat.Units[i];
                if (u == unit)
                    break;
                if (u != null && u.Team == CombatTeam.Attacker)
                    index++;
            }

            var hero = GameDefs.GetHero(unit.HeroJobId);
            string job = hero != null ? hero.DisplayName : unit.UnitName;
            return $"용사 {(char)('A' + index)} · {job}";
        }

        void HandleClick()
        {
            var mouse = Mouse.current;
            if (mouse == null)
                return;

            bool left = mouse.leftButton.wasPressedThisFrame;
            bool right = mouse.rightButton.wasPressedThisFrame;
            if (!left && !right)
                return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;
            if (GameSession.TestMode && DungeonTestPanel.BlocksPointer(mouse.position.ReadValue()))
                return;   // 던전 테스트 패널 위 클릭은 게임에 넘기지 않는다

            var cam = Camera.main;
            if (cam == null)
                return;

            Vector2 screen = mouse.position.ReadValue();
            Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10f));
            world.z = 0f;

            // 몬스터 배치는 설계 씬의 '배치'에서만 (우클릭 배치는 쓰지 않는다)
            // 함정 · 지형 설치 중 우클릭 = 설치 취소 (2026-12-09)
            if (right)
            {
                if (_placement == PlacementMode.Trap)
                {
                    CancelSpikePlacement();
                    SetStatus("설치를 취소했습니다.");
                    Refresh();
                }
                return;
            }


            if (_placement == PlacementMode.Trap)
            {
                PlaceTrapAt(world);
                return;
            }

            // 설계 씬: 몬스터를 누르면 바로 끌어 옮길 수 있다. 놓으면 그 자리가 전투 시작 위치로 저장된다.
            // (끌지 않고 떼면 그 몬스터를 선택 → 정보 카드)
            if (_designScene && !_placingMonsters)
            {
                var grab = _combat.PickUnit(world, 0.95f);
                if (grab != null && grab.Team == CombatTeam.Defender)
                {
                    ClearSelection();
                    _dragUnit = grab;
                    _dragOffset = grab.transform.position - world;
                    _dragStartScreen = screen;
                    _dragMoved = false;
                    grab.SetSelected(true);
                    return;
                }
            }

            // 배치 모드: 몬스터를 눌러서 끌어 옮긴다 (함정 · 지형은 위 설치 모드로 같이 놓을 수 있다)
            if (_placingMonsters)
            {
                var picked = _combat.PickUnit(world, 0.95f);
                if (picked != null && picked.Team == CombatTeam.Defender)
                {
                    _dragUnit = picked;
                    _dragOffset = picked.transform.position - world;
                    picked.SetSelected(true);
                }
                return;
            }

            // 생활 씬: 머리 위 고민 ? 를 누르면 바로 교감 화면으로
            if (IsLivingScene && _phase == GamePhase.Daily)
            {
                for (int i = 0; i < _combat.Units.Count; i++)
                {
                    var u = _combat.Units[i];
                    if (u != null && u.Team == CombatTeam.Defender && u.HitWorryIcon(world))
                    {
                        OpenMonsterScreen(u.ActorId);
                        return;
                    }
                }
            }

            var unit = _combat.PickUnit(world, 0.95f);
            if (unit != null && unit.Team == CombatTeam.Defender)
            {
                SelectMonster(unit.ActorId);
                return;
            }

            string trapId = _combat.PickTrapId(world, 0.8f);
            if (!string.IsNullOrEmpty(trapId))
            {
                SelectTrap(trapId);
                return;
            }

            ClearSelection();
        }

        // 설치 미리보기: 벽은 길 검사(A*)가 있어 마우스가 조금 움직였을 때만 다시 검사한다
        Vector3 _ghostCheckedAt = new Vector3(float.MaxValue, 0f, 0f);
        string _ghostCheckedKind = string.Empty;
        bool _ghostWallOk;
        /// <summary>벽 설치 방향 (2026-12-09): R 키 · 마우스 휠로 가로 ↔ 세로. 다음 벽 설치 때도 기억한다.</summary>
        bool _wallVertical;
        bool _ghostCheckedVertical;

        /// <summary>
        /// 함정 · 지형 설치 모드에서 마우스 자리에 반투명 그림을 띄운다 (2026-12-09).
        /// 클릭했을 때와 같은 검사(테두리 안으로 붙이기 · 겹침 · 벽 길 검사)로 초록 / 빨강을 정한다.
        /// </summary>
        void UpdatePlacementGhost()
        {
            if (_combat == null || _placement != PlacementMode.Trap)
                return;

            var mouse = Mouse.current;
            var cam = Camera.main;
            if (mouse == null || cam == null
                || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
            {
                _combat.HidePlacementGhost();   // 메뉴 · 버튼 위에서는 숨긴다
                return;
            }

            Vector2 screen = mouse.position.ReadValue();
            Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10f));
            world.z = 0f;

            bool wall = _placingTrapId == GameDefs.Wall;
            if (wall && WallRotatePressed(mouse))
            {
                _wallVertical = !_wallVertical;
                SetStatus(_wallVertical ? "세로 벽 (R · 마우스 휠: 방향 바꾸기)" : "가로 벽 (R · 마우스 휠: 방향 바꾸기)");
            }

            bool vertical = wall && _wallVertical;
            bool ok = _combat.CanPlaceTrap(_state, _placingTrapId, vertical, world, out var placed, out _);
            if (ok && wall)
            {
                if (_ghostCheckedKind != _placingTrapId || _ghostCheckedVertical != vertical
                    || (placed - _ghostCheckedAt).sqrMagnitude > 0.05f * 0.05f)
                {
                    _ghostWallOk = _combat.CanPlaceWall(placed, vertical, out _);
                    _ghostCheckedAt = placed;
                    _ghostCheckedKind = _placingTrapId;
                    _ghostCheckedVertical = vertical;
                }
                ok = _ghostWallOk;
            }
            else
            {
                _ghostCheckedKind = string.Empty;
            }

            _combat.ShowPlacementGhost(_placingTrapId, placed, ok, vertical);
        }

        /// <summary>벽 방향 바꾸기 입력: R 키 또는 마우스 휠 한 칸.</summary>
        bool WallRotatePressed(Mouse mouse)
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame && !IsTypingInUi())
                return true;
            return mouse != null && Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f;
        }

        void PlaceTrapAt(Vector3 world)
        {
            // 방 안 어디든 설치 가능: 벽(테두리) 밖으로 나가지 않게 안쪽으로 붙이고, 다른 함정과 겹치면 거절
            bool vertical = _placingTrapId == GameDefs.Wall && _wallVertical;
            if (!_combat.CanPlaceTrap(_state, _placingTrapId, vertical, world, out var placed, out var overlap))
            {
                SetStatus(overlap);   // 설치 모드는 유지: 다른 자리를 고르면 된다
                return;
            }
            world = placed;

            if (_placingTrapId == GameDefs.Wall && !_combat.CanPlaceWall(world, vertical, out var blocked))
            {
                SetStatus(blocked);   // 설치 모드는 유지: 다른 자리를 고르면 된다
                return;
            }

            var v = _combat.WorldToViewport(world);
            bool bought = TrapService.TryBuy(_state, _placingTrapId, v.x, v.y, vertical, out var message);
            CancelSpikePlacement();
            RebuildRoom();
            SetStatus(message);
            if (bought)
                TutorialRun.Notify(TutorialSignal.TrapPlaced);
        }

        void MoveSelectedMonsterTo(Vector3 world)
        {
            var m = SelectedMonster;
            if (m == null)
                return;

            if (!_combat.IsInDefenderZone(world))
            {
                SetStatus("전투 시작 위치는 방 바닥 안에만 둘 수 있습니다.");
                return;
            }

            var v = _combat.WorldToViewport(world);
            m.posX = v.x;
            m.posY = v.y;
            var unit = _combat.FindUnit(m.id);
            var wander = unit != null ? unit.GetComponent<GoblinWander>() : null;
            if (wander != null)
                wander.WalkTo(world);       // 생활 씬: 그 자리로 걸어가서 쉰다(실제 위치는 침입 때 적용)
            else if (unit != null)
                unit.SetHomePosition(world);
            SetStatus($"{m.name}의 전투 시작 위치를 저장했습니다.");
        }

        // ───────────── 선택 ─────────────

        void SelectMonster(string monsterId)
        {
            ClearSelection();
            _selectedMonsterId = monsterId ?? string.Empty;
            var unit = _combat.FindUnit(_selectedMonsterId);
            if (unit != null)
            {
                unit.SetSelected(true);
                SetWanderHold(unit, true); // 살펴보는 동안은 제자리에 멈춘다
            }
            _screen?.HideDesignMenus();
            Refresh();
            TutorialRun.Notify(TutorialSignal.MonsterSelected);
        }

        static void SetWanderHold(CombatUnit unit, bool hold)
        {
            var wander = unit != null ? unit.GetComponent<GoblinWander>() : null;
            if (wander != null)
                wander.Hold = hold;
        }

        void SelectTrap(string trapId)
        {
            ClearSelection();
            _selectedTrapId = trapId ?? string.Empty;
            _screen?.HideDesignMenus();
            Refresh();
        }

        public void ClearSelection()
        {
            var unit = _combat != null ? _combat.FindUnit(_selectedMonsterId) : null;
            if (unit != null)
            {
                unit.SetSelected(false);
                SetWanderHold(unit, false);
            }
            _selectedMonsterId = string.Empty;
            _selectedTrapId = string.Empty;
            Refresh();
        }

        // ───────────── IDungeonScreenHost: 화면 값 ─────────────

        public bool InBattle => _phase == GamePhase.Battle;

        public string Hint()
        {
            if (_phase == GamePhase.Battle)
                return string.Empty; // 전투 중에는 하단 안내 문구를 띄우지 않는다
            if (_placement == PlacementMode.Trap)
            {
                var placing = GameDefs.GetTrap(_placingTrapId);
                return placing != null
                    ? $"방 안 원하는 곳을 클릭해 {Josa.Eul(placing.DisplayName)} 설치하세요. ({placing.BuyPrice}솔) · 다른 함정과 겹칠 수 없습니다."
                    : "방 안 원하는 곳을 클릭해 설치하세요.";
            }
            if (_placingMonsters)
                return "몬스터를 끌어서 방 오른쪽에 놓고, 함정 · 지형도 같이 설치하세요. 다 놓았으면 '배치 완료' · ESC = 몬스터 배치 취소";
            if (_designScene)
                return "설계: 몬스터를 끌어서 위치를 옮기고(옆 방 화살표 위에 3초 = 그 방으로), 함정 · 지형을 설치합니다. '이전' = 생활 화면";
            if (SelectedMonster != null)
                return "♥로 교감 화면에 들어갑니다. 전투 시작 위치는 설계 화면에서 몬스터를 끌어서 정합니다.";
            if (MerchantPresent)
                return $"떠돌이 상인이 와 있습니다 · {GameClock.Format(_state.merchant.leaveMinute)}까지 · 편지함(편지 아이콘)에서 만날 수 있습니다.";
            if (_state != null && _state.day >= BalanceConfig.TargetDays && !_state.endless)
                return $"마지막 날입니다. 22:00까지 버티세요.";
            int defense = _state != null ? AssetCalculator.DefensePower(_state) : 0;
            return $"Day {(_state != null ? _state.day : 1)} / {BalanceConfig.TargetDays} · 방어 전투력 {defense} · 용사는 언제 올지 모릅니다.";
        }

        public DungeonHudInfo HudInfo
        {
            get
            {
                var info = new DungeonHudInfo();
                if (_state == null)
                    return info;
                info.Day = _state.day;
                info.Clock = GameClock.Format(_state.clockMinutes);
                info.Sol = _state.sol;
                info.Asset = AssetCalculator.Total(_state);
                info.Coins = _state.coins;
                info.CoinSlots = BalanceConfig.StartCoins;
                info.Room = $"방 {Mathf.Clamp(_state.activeRoom, 0, RoomLayout.RoomCount - 1) + 1}";
                return info;
            }
        }

        public bool WorryPending
        {
            get
            {
                if (_state == null)
                    return false;
                for (int i = 0; i < _state.monsters.Count; i++)
                {
                    if (_state.monsters[i].hasWorry)
                        return true;
                }

                return false;
            }
        }

        public UnitCardView Card
        {
            get
            {
                var m = SelectedMonster;
                if (m != null)
                    return MonsterCard(m);
                var t = SelectedTrap;
                return t != null ? TrapCard(t) : null;
            }
        }

        UnitCardView MonsterCard(MonsterState m)
        {
            var def = GameDefs.GetMonster(m.speciesId);
            var weapon = GameDefs.GetEquipment(m.weaponId);
            var unit = _combat != null ? _combat.FindUnit(m.id) : null;
            int need = BondRules.ExpToNextLevel(m.bondLevel);

            var card = new UnitCardView();
            card.Title = $"{m.name} - {(def != null ? def.DisplayName : m.speciesId)}";
            card.ShowHp = true;
            card.MaxHp = unit != null ? unit.MaxHealth : (def != null ? def.MaxHealth : 1f);
            card.Hp = unit != null ? unit.Health : card.MaxHp;
            card.PrimaryLabel = weapon != null ? $"{weapon.DisplayName} 착용 중" : "맨손 · 장비 착용";
            card.PrimaryInteractable = CanEdit;
            card.SlotSprite = WeaponIcon(m.weaponId);
            card.SlotFilled = weapon != null;
            card.SlotInteractable = CanEdit;
            card.ShowBond = true;
            card.Action = $"전략 : {StrategyRules.Describe(m)} · 유대 Lv.{m.bondLevel}"
                + (need > 0 ? $" ({m.bondExp}/{need})" : string.Empty)
                + (m.hasWorry ? " · 고민 있음" : string.Empty);

            // 설계 씬: 방이 둘 이상이면 ◀ 방 N ▶ 로 다른 방에 보낸다
            var rooms = OwnedRoomsInOrder();
            card.ShowRoom = _designScene && rooms.Count > 1;
            if (card.ShowRoom)
            {
                int index = Mathf.Max(0, rooms.IndexOf(_state.RoomOf(m)));
                card.RoomLabel = $"방 {rooms[index] + 1}";
                card.RoomPrevEnabled = CanEdit && index > 0;
                card.RoomNextEnabled = CanEdit && index < rooms.Count - 1;
            }
            return card;
        }

        UnitCardView TrapCard(TrapState t)
        {
            var def = GameDefs.GetTrap(t.trapId);
            bool consumable = def != null && def.Consumable;
            int refund = TrapService.RefundFor(t);

            var card = new UnitCardView();
            card.Title = $"{(def != null ? def.DisplayName : t.trapId)} - {(def != null && def.Terrain ? "지형" : "함정")}";
            card.ShowHp = false;
            int reinstall = def != null ? def.ReinstallPrice : 0;
            card.PrimaryLabel = t.used ? $"재설치 ({reinstall}솔)" : $"철거 (+{refund}솔)";
            card.PrimaryInteractable = CanEdit;
            card.SlotSprite = PackAssets.Or(PackAssets.LoadSprite(PackAssets.TrapIconPath(t.trapId)), ItemDatabase.Icon(t.trapId));
            card.SlotFilled = consumable && t.autoReinstall;
            card.SlotInteractable = CanEdit && consumable;
            card.ShowBond = false;
            if (consumable)
            {
                // 재설치한 설치물은 철거해도 재설치비만 돌아온다 (Beta 결정 2026-11-27)
                card.Action = $"상태 : {(t.used ? "사용됨" : "작동 가능")} · 자동 재설치 {(t.autoReinstall ? "ON" : "OFF")} (칸 클릭)";
            }
            else
            {
                card.Action = def != null ? def.Summary : string.Empty;
            }

            return card;
        }

        static Sprite WeaponIcon(string weaponId)
        {
            var icon = ItemDatabase.Icon(weaponId);
            if (icon != null)
                return icon;
            if (weaponId == GameDefs.OldWoodBow)
                return PackAssets.LoadSprite(PackAssets.OldWoodBow);
            if (weaponId == GameDefs.ScrapSword)
                return PackAssets.LoadSprite(PackAssets.ScrapSwordIcon);
            return null;
        }

        public bool StartBattleVisible => false;
        public bool StartBattleInteractable => false;

        public bool TryStartBattle()
        {
            return false; // 본 게임에서 침입은 확률로 온다(04-1).
        }

        // ───────────── IDungeonScreenHost: 버튼 ─────────────

        // ───────────── 편지함 (상단 편지 아이콘) ─────────────

        /// <summary>읽지 않은 편지 수 (편지 아이콘 위 숫자).</summary>
        public int UnreadEvents
        {
            get
            {
                GameEventLog.PruneResolved(_state);   // 해결된 편지는 지운다 (배지 숫자도 같이 줄어든다)
                return GameEventLog.UnreadCount(_state);
            }
        }

        /// <summary>편지 아이콘: 이벤트 목록을 펼친다 / 닫는다.</summary>
        public void OnAlertButton()
        {
            if (_state == null || _hud == null || _hud.ModalRoot == null)
                return;
            if (_mail != null && _mail.IsOpen)
            {
                _mail.Close();
                return;
            }
            if (!_bound || _paused || _popupOpen || _goingToBattle || _leavingToLiving
                || (_phase != GamePhase.Daily && _phase != GamePhase.Battle))
                return;

            CancelSpikePlacement();
            GameEventLog.PruneResolved(_state);
            _popupOpen = true;
            ApplyTimeScale();
            // 편지 아이콘(상단 바 왼쪽) 바로 아래
            _mail = EventMailView.Show(_hud.ModalRoot, _hud.UiFont, _state, new Vector2(170f, 104f),
                MailActionLabel, OnMailAction, OnMailClosed);
            Refresh();
        }

        // ───────────── 미니게임 (미니게임_파밍 기획서 v1.2) ─────────────

        bool MinigameOpen => (_minigameHub != null && _minigameHub.IsOpen) || (_coinDig != null && _coinDig.IsOpen);

        /// <summary>생활 화면 '미니게임' 아이콘을 보일까: 평소(하루 진행 중) 생활 씬에서만.</summary>
        public bool MinigameButtonVisible =>
            _bound && IsLivingScene && _phase == GamePhase.Daily && !_goingToBattle && !_leavingToLiving
            && !GameSession.Tutorial;   // 튜토리얼에서는 미니게임 · 파밍을 가르치지 않는다

        /// <summary>'미니게임' 아이콘: 코인 발굴 / 고대 룬 해독 고르기 창. 열리는 순간부터 시계가 멈춘다.</summary>
        public void OpenMinigameMenu()
        {
            if (!CanEdit || !IsLivingScene || MinigameOpen || MerchantSceneOpen || _hud == null || _hud.ModalRoot == null)
                return;
            if (_mail != null && _mail.IsOpen)
                return;

            CancelSpikePlacement();
            ClearSelection();
            _popupOpen = true;
            ApplyTimeScale();
            GameMusic.PlayMinigame();   // 미니게임 곡 (닫으면 메인 곡이 멈췄던 자리부터)
            _minigameHub = MinigameHubView.Show(_hud.ModalRoot, _hud.UiFont, _state, OnMinigamePicked, OnMinigameClosed);
        }

        void OnMinigamePicked(MinigameKind kind)
        {
            _minigameHub = null;
            switch (kind)
            {
                case MinigameKind.CoinDig:
                    if (!MinigameService.CanCoinDigToday(_state) || _hud == null || _hud.ModalRoot == null)
                    {
                        OnMinigameClosed();
                        return;
                    }
                    _coinDig = CoinDigView.Show(_hud.ModalRoot, _hud.UiFont, _state, OnCoinDigComplete, OnCoinDigClosed);
                    break;
                default:
                    OnMinigameClosed();
                    break;
            }
        }

        /// <summary>발굴 한 판이 끝났다(코인 모두 · 붕괴): 솔 지급 + 오늘 1회 사용.</summary>
        void OnCoinDigComplete(int sol)
        {
            MinigameService.CompleteCoinDig(_state, sol);
            Refresh();
        }

        void OnCoinDigClosed(int sol, bool finished)
        {
            _coinDig = null;
            OnMinigameClosed();
            if (_hud != null)
                _hud.Banner(finished ? $"코인 발굴 · +{sol}솔" : "발굴을 그만두었습니다 · 오늘 기회는 남아 있습니다");
        }

        /// <summary>미니게임 창이 모두 닫혔다: 던전 화면으로 돌아오고 시계를 다시 움직인다.</summary>
        void OnMinigameClosed()
        {
            _minigameHub = null;
            _popupOpen = false;
            ApplyTimeScale();
            GameMusic.PlayDungeon();
            Refresh();
        }

        // ───────────── 몬스터 파밍 (미니게임_파밍 기획서 v1.2 §5) ─────────────

        bool FarmingOpen => (_farming != null && _farming.IsOpen) || (_farmingResult != null && _farmingResult.IsOpen);

        /// <summary>'파밍' 아이콘: 몬스터 고르기 창. 열린 동안 시계가 멈춘다.</summary>
        public void OpenFarming()
        {
            if (!CanEdit || !IsLivingScene || MinigameOpen || FarmingOpen || MerchantSceneOpen || _hud == null || _hud.ModalRoot == null)
                return;
            if (_mail != null && _mail.IsOpen)
                return;

            CancelSpikePlacement();
            ClearSelection();
            _popupOpen = true;
            ApplyTimeScale();
            _farming = FarmingView.Show(_hud.ModalRoot, _hud.UiFont, _state, OnFarmingDispatch, OnFarmingClosed);
        }

        bool OnFarmingDispatch(string monsterId)
        {
            bool ok = FarmingService.Dispatch(_state, monsterId, out string message);
            if (_hud != null && !string.IsNullOrEmpty(message))
                _hud.Banner(message);
            return ok;
        }

        void OnFarmingClosed()
        {
            _farming = null;
            _popupOpen = false;
            ApplyTimeScale();
            RebuildRoom();   // 보낸 몬스터를 방에서 뺀다
        }

        /// <summary>20:00이 되면 원정 몬스터가 돌아온다: 보상 지급 · 방에 다시 세운다.</summary>
        void CheckFarmingReturn()
        {
            if (!FarmingService.ShouldReturn(_state))
                return;
            var result = FarmingService.Return(_state);
            if (result == null)
                return;
            RebuildRoom();
            if (!IsLivingScene && _hud != null)
                _hud.Banner($"{Josa.Ga(result.MonsterName)} 파밍에서 돌아왔습니다 · 생활 화면에서 결과를 볼 수 있습니다");
        }

        /// <summary>아직 보여 주지 않은 파밍 결과가 있으면 결과 창을 띄운다(그동안 시계 정지).</summary>
        void ShowFarmingResult()
        {
            if (!IsLivingScene || _popupOpen || FarmingOpen || MinigameOpen || MerchantSceneOpen || _hud == null || _hud.ModalRoot == null)
                return;
            if (_phase != GamePhase.Daily || _goingToBattle || _leavingToLiving)
                return;
            var result = FarmingService.PendingResult(_state);
            if (result == null)
                return;

            ClearSelection();
            _popupOpen = true;
            ApplyTimeScale();
            _farmingResult = FarmingResultView.Show(_hud.ModalRoot, _hud.UiFont, result, () =>
            {
                _farmingResult = null;
                FarmingService.MarkResultShown(_state);
                _popupOpen = false;
                ApplyTimeScale();
                Refresh();
            });
            Refresh();
        }

        string MailActionLabel(GameEventEntry entry)
        {
            if (entry == null || _phase != GamePhase.Daily)
                return string.Empty;
            switch (entry.kind)
            {
                case GameEventLog.KindMerchant:
                    // 오늘 온 상인이 아직 머무는 동안만
                    return entry.day == _state.day && MerchantPresent ? "만나기" : string.Empty;
                case GameEventLog.KindWorry:
                    var m = _state.FindMonster(entry.targetId);
                    return IsLivingScene && m != null && m.hasWorry ? "교감" : string.Empty;
                default:
                    return string.Empty;
            }
        }

        void OnMailAction(GameEventEntry entry)
        {
            if (entry == null)
                return;
            switch (entry.kind)
            {
                case GameEventLog.KindMerchant:
                    OpenMerchantScene();
                    break;
                case GameEventLog.KindWorry:
                    OpenMonsterScreen(entry.targetId);
                    break;
            }
        }

        void OnMailClosed()
        {
            _mail = null;
            _popupOpen = false;
            ApplyTimeScale();
            Refresh();
        }

        public void OnReportButton()
        {
            if (_state == null)
                return;
            for (int i = 0; i < _state.monsters.Count; i++)
            {
                if (_state.monsters[i].hasWorry)
                {
                    OpenMonsterScreen(_state.monsters[i].id);
                    return;
                }
            }

            SetStatus("지금 고민이 있는 몬스터가 없습니다.");
        }

        public void OnMenuButton()
        {
            TogglePause();
        }

        // ───────────── 설계 씬 · 몬스터 배치 ─────────────

        public bool DesignInSeparateScene => true;
        public bool InDesignScene => _designScene;
        public bool PlacingMonsters => _placingMonsters;

        /// <summary>생활 씬의 '설계': 설계 씬으로 넘어간다. 설계 중에도 게임 시간은 흐른다.</summary>
        public void OnDesignButton()
        {
            if (!IsLivingScene || !CanEdit)
                return;
            if (GameSession.Tutorial && !TutorialRun.AllowsDesign)
            {
                _hud?.Banner(TutorialRun.BlockedMessage);
                return;
            }

            CancelSpikePlacement();
            ClearSelection();
            RememberLivingPositions();   // 돌아오면 원래 자리에서 다시 돌아다닌다
            Time.timeScale = 1f;
            SceneManager.LoadScene(GameSession.DesignScene);
        }

        /// <summary>설계 씬의 '이전': 생활 씬으로. '배치 완료'를 누르지 않은 배치는 취소된다.</summary>
        public void OnDesignExit()
        {
            if (!_designScene)
                return;
            if (_placingMonsters)
                CancelMonsterPlacement();
            CancelSpikePlacement();
            ClearSelection();
            GoToLiving();
        }

        /// <summary>'배치' → 배치 모드 시작 / '배치 완료' → 지금 놓인 자리를 전투 시작 위치로 저장.</summary>
        public void OnPlaceButton()
        {
            if (!_designScene || !CanEdit)
                return;

            if (!_placingMonsters)
            {
                CancelSpikePlacement();
                ClearSelection();
                _placingMonsters = true;
                SetStatus("몬스터를 끌어서 놓고, 함정 · 지형도 설치할 수 있습니다.");
                return;
            }

            EndDrag();
            int saved = 0;
            for (int i = 0; i < _combat.Units.Count; i++)
            {
                var u = _combat.Units[i];
                if (u == null || u.Team != CombatTeam.Defender)
                    continue;
                var m = _state.FindMonster(u.ActorId);
                if (m == null)
                    continue;
                var v = _combat.WorldToViewport(u.transform.position);
                m.posX = v.x;
                m.posY = v.y;
                saved++;
            }

            _placingMonsters = false;
            SetStatus($"배치를 저장했습니다. (몬스터 {saved}마리)");
        }

        /// <summary>
        /// 설계 씬 지형 팔레트의 방 버튼 (room = 1 · 2 → _2 · _3 그림).
        /// 안 산 방: 솔을 내고 사서 그 방으로 옮긴다. 산 방: 그 방으로 옮긴다.
        /// 지금 쓰는 방을 다시 누르면 기본 방(_1)으로 돌아간다.
        /// 몬스터 · 함정의 저장 위치는 방 기준 비율이라 그대로 따라오고, 새 방 바닥 밖이면 안쪽으로 붙인다.
        /// </summary>
        public void OnRoomButton(int room)
        {
            if (!_designScene || !CanEdit || _state == null)
                return;
            if (room < 1 || room >= RoomLayout.RoomCount)
                return;

            int price = BalanceConfig.RoomBuyPrices[Mathf.Clamp(room - 1, 0, BalanceConfig.RoomBuyPrices.Length - 1)];
            string message;
            if (!_state.OwnsRoom(room))
            {
                if (!BalanceConfig.RoomPurchaseEnabled)
                {
                    SetStatus($"{room}번째 방 구매({price}솔)는 아직 준비 중입니다.");
                    return;
                }
                if (_state.sol < price)
                {
                    SetStatus($"솔이 부족합니다. (방 {room + 1} · {price}솔 필요)");
                    return;
                }

                _state.sol -= price;
                if (_state.ownedRooms == null)
                    _state.ownedRooms = new List<int>();
                _state.ownedRooms.Add(room);
                message = $"방 {room + 1}을 샀습니다. (-{price}솔)";
                SwitchRoom(room);
            }
            else if (_state.activeRoom == room)
            {
                SwitchRoom(0);
                message = "기본 방(방 1)으로 옮겼습니다.";
            }
            else
            {
                SwitchRoom(room);
                message = $"방 {room + 1}(으)로 옮겼습니다.";
            }

            SetStatus(message);
        }

        /// <summary>
        /// 방 이동 (12.3 '선형 방 이동'): A / ← = 이전 방, D / → = 다음 방.
        /// 생활 · 설계 씬에서, 가진 방(기본 방 + 산 방)을 번호 순으로 오간다. 끝에서 더 가지는 않는다.
        /// </summary>
        void HandleRoomKeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || _battleScene || !CanEdit)
                return;
            if ((_merchantWindow != null && _merchantWindow.IsOpen) || (_merchantShop != null && _merchantShop.IsOpen))
                return;
            if (IsTypingInUi())
                return;

            int step = 0;
            if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame)
                step = -1;
            else if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame)
                step = 1;
            if (step == 0)
                return;

            StepRoom(step);
        }

        /// <summary>화면 양옆 방 이동 화살표를 보일까: 생활 · 설계 씬의 평소 상태.</summary>
        public bool RoomNavVisible => _bound && !_battleScene && _phase == GamePhase.Daily && !_goingToBattle;

        /// <summary>그 방향(-1 왼쪽 / +1 오른쪽)에 가진 방이 있는가. 화면 양옆 화살표를 흐리게 할지 정한다.</summary>
        public bool HasRoomStep(int step)
        {
            if (_state == null || _battleScene || step == 0)
                return false;
            var rooms = OwnedRoomsInOrder();
            int index = Mathf.Max(0, rooms.IndexOf(Mathf.Clamp(_state.activeRoom, 0, RoomLayout.RoomCount - 1)));
            int next = index + step;
            return next >= 0 && next < rooms.Count;
        }

        /// <summary>화면 양옆 ◀ ▶ 버튼 · A/D: 이전 / 다음 방으로 (생활 · 설계 씬).</summary>
        public void StepRoom(int step)
        {
            if (_battleScene || !CanEdit || step == 0)
                return;
            if (_dragUnit != null)
                return;

            var rooms = OwnedRoomsInOrder();
            if (rooms.Count <= 1)
            {
                SetStatus("다른 방이 없습니다. 설계 메뉴의 지형에서 방을 살 수 있습니다.");
                return;
            }

            int index = Mathf.Max(0, rooms.IndexOf(Mathf.Clamp(_state.activeRoom, 0, RoomLayout.RoomCount - 1)));
            int next = Mathf.Clamp(index + step, 0, rooms.Count - 1);
            if (next == index)
            {
                SetStatus(step < 0 ? "첫 번째 방입니다." : "마지막 방입니다.");
                return;
            }

            SwitchRoom(rooms[next]);
            SetStatus($"방 {rooms[next] + 1}(으)로 옮겼습니다.");
        }

        List<int> OwnedRoomsInOrder() => _state.OwnedRoomsInOrder();

        /// <summary>
        /// 설계 씬 정보 카드의 ◀ 방 ▶: 고른 몬스터를 이전 / 다음 방으로 보낸다.
        /// 위치는 같은 비율로 두되 새 방 바닥 안으로 넣는다. 보고 있는 방은 그대로.
        /// </summary>
        public void OnCardRoom(int step)
        {
            var m = SelectedMonster;
            if (!_designScene || !CanEdit || m == null || step == 0)
                return;

            var rooms = OwnedRoomsInOrder();
            int index = Mathf.Max(0, rooms.IndexOf(_state.RoomOf(m)));
            int next = Mathf.Clamp(index + step, 0, rooms.Count - 1);
            if (next == index)
                return;

            if (_placingMonsters)
            {
                EndDrag();
                _placingMonsters = false;
            }

            int room = rooms[next];
            if (_state.MonstersInRoom(room) >= BalanceConfig.MaxMonstersPerRoom)
            {
                SetStatus($"방 {room + 1}이 가득 찼습니다. (방마다 {BalanceConfig.MaxMonstersPerRoom}마리)");
                return;
            }
            m.room = room;
            var floor = RoomLayout.FloorFraction(room);
            m.posX = Mathf.Clamp(m.posX, floor.xMin, floor.xMax);
            m.posY = Mathf.Clamp(m.posY, floor.yMin, floor.yMax);
            ClearSelection();
            RebuildRoom();
            SetStatus($"{Josa.Eul(m.name)} 방 {room + 1}(으)로 보냈습니다.");
        }

        /// <summary>글자 입력 칸에 커서가 있으면 A/D를 방 이동으로 쓰지 않는다.</summary>
        static bool IsTypingInUi()
        {
            var system = UnityEngine.EventSystems.EventSystem.current;
            var selected = system != null ? system.currentSelectedGameObject : null;
            return selected != null && selected.GetComponent<UnityEngine.UI.InputField>() != null;
        }

        void SwitchRoom(int room)
        {
            if (_placingMonsters)
            {
                EndDrag();
                _placingMonsters = false;
            }
            CancelSpikePlacement();
            ClearSelection();

            _state.activeRoom = room;   // 몬스터 · 함정은 방마다 따로라 위치는 건드리지 않는다
            GameSession.LivingPositions.Clear();   // 예전 방에서 돌아다니던 자리는 버린다

            if (_screen != null)
                _screen.RefreshRoomArt();

            // 생활 씬: 상인 NPC도 새 방 기준 자리로 다시 세운다
            if (_merchantNpc != null)
            {
                Destroy(_merchantNpc.gameObject);
                _merchantNpc = null;
            }

            _dropLivingPositions = true;
            RebuildRoom();
            _dropLivingPositions = false;
        }

        /// <summary>배치 취소: 저장된 전투 시작 위치로 되돌린다.</summary>
        void CancelMonsterPlacement()
        {
            EndDrag();
            _placingMonsters = false;
            RebuildRoom();
            SetStatus("배치를 취소했습니다.");
        }

        /// <summary>배치 모드: 누른 몬스터를 마우스를 따라 옮긴다. 방 오른쪽(방어 구역) 밖으로는 나가지 않는다.</summary>
        void HandleMonsterDrag()
        {
            if (_dragUnit == null || (!_placingMonsters && !_designScene))
                return;

            var mouse = Mouse.current;
            var cam = Camera.main;
            if (mouse == null || cam == null)
                return;

            Vector2 screen = mouse.position.ReadValue();
            if (!_dragMoved && (screen - _dragStartScreen).sqrMagnitude >= DragThresholdPixels * DragThresholdPixels)
                _dragMoved = true;

            if (_placingMonsters || _dragMoved)
            {
                Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10f));
                world.z = 0f;
                Vector3 target = world + _dragOffset;
                target.z = 0f;
                // 바닥 밖(벽 쪽)으로 끌면 바닥 가장자리에 붙인다
                _dragUnit.SetHomePosition(ClampToDefenderZone(target));
            }

            if (mouse.leftButton.isPressed)
            {
                if (_designScene && !_placingMonsters && _dragMoved)
                    TickRoomCarry(screen);
                return;
            }

            ResetRoomCarry();

            // 마우스를 뗐다
            if (_placingMonsters)
            {
                EndDrag();
                return;
            }

            var unit = _dragUnit;
            bool moved = _dragMoved;
            EndDrag();
            var m = _state.FindMonster(unit.ActorId);
            if (m == null)
                return;
            if (!moved)
            {
                SelectMonster(m.id);   // 그냥 눌렀다 뗐다 = 선택
                return;
            }

            // 바로 저장: 전투는 이 자리(방 기준 비율)에서 시작한다
            var v = _combat.WorldToViewport(unit.transform.position);
            m.posX = v.x;
            m.posY = v.y;
            m.room = _state.activeRoom;
            SetStatus($"{m.name}의 전투 시작 위치를 옮겼습니다.");
        }

        /// <summary>전투 시작 위치로 쓸 수 있는 영역(CombatDirector.IsInDefenderZone)의 가장 가까운 점.</summary>
        Vector3 ClampToDefenderZone(Vector3 world)
        {
            if (_combat.IsInDefenderZone(world))
                return world;
            var v = _combat.WorldToViewport(world);
            var zone = CombatDirector.DefenderZoneFraction();
            v.x = Mathf.Clamp(v.x, zone.xMin, zone.xMax);
            v.y = Mathf.Clamp(v.y, zone.yMin, zone.yMax);
            var p = _combat.ViewportToWorld(v.x, v.y);
            p.z = 0f;
            return p;
        }

        /// <summary>
        /// 끌고 있는 몬스터를 화면 양옆 방 화살표 위에 3초 두면: 그 방향 방으로 넘어가며 몬스터도 같이 옮긴다.
        /// 옮긴 뒤에도 마우스를 누르고 있으면 새 방에서 계속 끌 수 있다. 놓는 순간 그 방 · 그 자리가 저장된다.
        /// </summary>
        void TickRoomCarry(Vector2 screen)
        {
            int step = _screen != null ? _screen.RoomNavStepAt(screen) : 0;
            if (step == 0)
            {
                _carryArmed = true;
                ResetRoomCarry();
                return;
            }
            if (!_carryArmed)
                return;

            if (step != _carryStep)
            {
                _carryStep = step;
                _carryTime = 0f;
            }

            var m = _dragUnit != null ? _state.FindMonster(_dragUnit.ActorId) : null;
            if (m == null)
                return;

            var rooms = OwnedRoomsInOrder();
            int index = Mathf.Max(0, rooms.IndexOf(Mathf.Clamp(_state.activeRoom, 0, RoomLayout.RoomCount - 1)));
            int next = index + step;
            if (next < 0 || next >= rooms.Count)
            {
                SetStatus(step < 0 ? "왼쪽에 방이 없습니다." : "오른쪽에 방이 없습니다.");
                _carryArmed = false;
                ResetRoomCarry();
                return;
            }

            int room = rooms[next];
            if (_state.MonstersInRoom(room) >= BalanceConfig.MaxMonstersPerRoom)
            {
                SetStatus($"방 {room + 1}이 가득 찼습니다. (방마다 {BalanceConfig.MaxMonstersPerRoom}마리)");
                _carryArmed = false;
                ResetRoomCarry();
                return;
            }

            _carryTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_carryTime / RoomCarrySeconds);
            _screen?.SetRoomNavCharge(step, t);
            int left = Mathf.CeilToInt(RoomCarrySeconds - _carryTime);
            if (left > 0)
            {
                SetStatus($"{m.name}을(를) 방 {room + 1}(으)로 옮기는 중… {left}");
                return;
            }

            // 넘긴다: 몬스터를 새 방으로 (위치는 같은 비율로 두되 새 방 바닥 안으로)
            var v = _combat.WorldToViewport(_dragUnit.transform.position);
            var floor = RoomLayout.FloorFraction(room);
            m.room = room;
            m.posX = Mathf.Clamp(v.x, floor.xMin, floor.xMax);
            m.posY = Mathf.Clamp(v.y, floor.yMin, floor.yMax);
            string id = m.id;

            ResetRoomCarry();
            _carryArmed = false;
            _dragUnit = null;   // 옛 방의 유닛은 SwitchRoom이 치운다
            SwitchRoom(room);

            // 새 방에서 계속 끌기 (마우스를 아직 누르고 있으므로)
            var unit = _combat.FindUnit(id);
            if (unit != null)
            {
                _dragUnit = unit;
                _dragMoved = true;
                _dragOffset = Vector3.zero;
                unit.SetSelected(true);
            }
            SetStatus($"{m.name}을(를) 방 {room + 1}(으)로 옮겼습니다. 놓을 자리에 내려놓으세요.");
        }

        void ResetRoomCarry()
        {
            if (_carryStep != 0 || _carryTime > 0f)
                _screen?.SetRoomNavCharge(0, 0f);
            _carryStep = 0;
            _carryTime = 0f;
        }

        void EndDrag()
        {
            ResetRoomCarry();
            _carryArmed = true;
            if (_dragUnit != null)
                _dragUnit.SetSelected(false);
            _dragUnit = null;
            _dragMoved = false;
        }

        public bool CanOpenTrapPalette(out string reason)
        {
            reason = CanEdit ? string.Empty : "지금은 설계할 수 없습니다.";
            return CanEdit;
        }

        public void BeginSpikePlacement()
        {
            BeginTrapPlacement(GameDefs.SpikeFloor);
        }

        /// <summary>설계 메뉴에서 함정·지형을 고르면: 솔·방당 제한을 먼저 보고 설치 모드로.</summary>
        public void BeginTrapPlacement(string trapId)
        {
            if (!CanEdit)
                return;
            if (!TrapService.CanBuy(_state, trapId, out var reason))
            {
                SetStatus(reason);
                return;
            }

            var def = GameDefs.GetTrap(trapId);
            _placingTrapId = trapId;
            _placement = PlacementMode.Trap;
            _combat.SetTrapZoneHighlight(true);
            string rotateHint = trapId == GameDefs.Wall
                ? (_wallVertical ? " · 지금 세로 벽 (R · 마우스 휠: 가로로)" : " · 지금 가로 벽 (R · 마우스 휠: 세로로)")
                : string.Empty;
            SetStatus($"방 안 원하는 곳에 {Josa.Eul(def.DisplayName)} 설치하세요. ({def.BuyPrice}솔) · {def.Summary}{rotateHint}");
        }

        public void CancelSpikePlacement()
        {
            _placement = PlacementMode.None;
            if (_combat != null)
            {
                _combat.SetTrapZoneHighlight(false);
                _combat.HidePlacementGhost();
            }
        }

        /// <summary>
        /// 설계 씬 함정 팔레트의 '일괄 제거' (2026-12-08): 지금 보는 방의 함정을 모두 철거한다.
        /// 벽 · 끈끈이 같은 지형은 남긴다. 환불은 하나씩 철거할 때와 같다. 확인 창이 떠 있는 동안 시계는 멈춘다.
        /// </summary>
        public void OnRemoveAllTraps()
        {
            if (!_designScene || !CanEdit || _hud == null)
                return;

            CancelSpikePlacement();
            int room = _state.activeRoom;
            int count = TrapService.CountTrapsInRoom(_state, room, out int refund);
            string where = _state.RoomCount > 1 ? $"방 {room + 1}" : "이 방";
            if (count == 0)
            {
                SetStatus($"{where}에는 치울 함정이 없습니다.");
                return;
            }

            _popupOpen = true;
            ApplyTimeScale();
            _hud.ShowConfirm(
                "함정 일괄 제거",
                $"{where}에 설치된 함정 {count}개를 모두 철거합니다.\n\n" +
                "· 아직 발동하지 않은 함정은 낸 금액을 돌려받습니다.\n" +
                "· 발동하고 남은 흔적은 환불 없이 치웁니다.\n" +
                "· 벽 · 끈끈이 같은 지형은 그대로 둡니다.\n\n" +
                $"환불: +{refund}솔",
                "모두 제거",
                () =>
                {
                    _popupOpen = false;
                    ApplyTimeScale();
                    ClearSelection();
                    int removed = TrapService.RemoveAllTrapsInRoom(_state, room, out int refunded);
                    RebuildRoom();
                    SetStatus(refunded > 0
                        ? $"함정 {removed}개를 철거했습니다. (+{refunded}솔 환불)"
                        : $"함정 {removed}개를 철거했습니다.");
                },
                () =>
                {
                    _popupOpen = false;
                    ApplyTimeScale();
                });
        }

        public void OnCardPrimary()
        {
            if (!CanEdit)
                return;

            if (SelectedMonster != null)
            {
                CycleWeapon();
                return;
            }

            var t = SelectedTrap;
            if (t == null)
                return;

            string message;
            if (t.used)
            {
                TrapService.TryReinstall(_state, t.id, out message);
            }
            else
            {
                TrapService.TryRemove(_state, t.id, out message);
                _selectedTrapId = string.Empty;
            }

            RebuildRoom();
            SetStatus(message);
        }

        public void OnCardSlot()
        {
            if (!CanEdit)
                return;

            if (SelectedMonster != null)
            {
                CycleWeapon();
                return;
            }

            var t = SelectedTrap;
            if (t == null)
                return;
            TrapService.ToggleAuto(_state, t.id);
            SetStatus(t.autoReinstall ? "자동 재설치 ON" : "자동 재설치 OFF");
        }

        public void OnCardBond()
        {
            var m = SelectedMonster;
            if (m != null)
                OpenMonsterScreen(m.id);
        }

        void CycleWeapon()
        {
            var m = SelectedMonster;
            if (m == null)
                return;
            string message = EquipmentService.CycleWeapon(_state, m.id);
            RebuildRoom();
            SetStatus(message);
        }

        /// <summary>던전 테스트 패널: 고른 몬스터와 바로 교감 화면으로 (생활 씬 · 평소 상태에서만).</summary>
        public void OpenCommunionForTest(string monsterId)
        {
            if (!GameSession.TestMode || !IsLivingScene)
                return;
            OpenMonsterScreen(monsterId);
        }

        /// <summary>
        /// 던전 테스트 패널: 지금 바로 용사 침입 (2026-12-18). 파티는 지금 구성(몬스터 · 장비 · 유대감 · 함정)의
        /// 방어 전투력으로 게임과 같은 규칙(PartyGenerator)으로 만든다. keepParty면 패널에서 미리 뽑아 둔 파티를 쓴다.
        /// </summary>
        public bool ForceInvasionForTest(bool keepParty, out string message)
        {
            message = string.Empty;
            if (!GameSession.TestMode || _battleScene)
                return false;
            if (!CanEdit)
            {
                message = "팝업 · 일시정지 · 배치 중에는 침입시킬 수 없습니다.";
                return false;
            }

            var inv = _state.invasion;
            if (!keepParty || inv.party == null || inv.party.heroes.Count == 0)
                RollInvasionPartyForTest();
            inv.todayHasInvasion = true;
            inv.todayTriggered = false;
            inv.todayMinute = _state.clockMinutes;
            StartInvasion();
            return true;
        }

        /// <summary>테스트: 지금 방어 전투력으로 용사 파티를 새로 뽑는다 (아침 06:00 생성과 같은 규칙).</summary>
        public HeroPartyState RollInvasionPartyForTest()
        {
            _state.assetSnapshot = AssetCalculator.Total(_state);
            _state.defenseSnapshot = AssetCalculator.DefensePower(_state);
            _state.invasion.party = PartyGenerator.Generate(_state.defenseSnapshot, _state.rng);
            return _state.invasion.party;
        }

        /// <summary>던전 테스트 패널에서 장비 · 유대감을 바꾼 뒤 방(몬스터 손의 무기 · 이름표 · 정보)을 다시 그린다 (2026-12-18).</summary>
        public void RefreshForTest()
        {
            if (!GameSession.TestMode || !_bound || _phase != GamePhase.Daily)
                return;
            RebuildRoom();
            Refresh();
        }

        /// <summary>기존 교감 화면(Monster 씬)으로 이동. 그동안 게임 시간은 멈춰 있다.</summary>

        void OpenMonsterScreen(string monsterId)
        {
            if (!CanEdit)
                return;
            if (GameSession.Tutorial && !TutorialRun.AllowsCommunion)
            {
                _hud?.Banner(TutorialRun.BlockedMessage);
                return;
            }
            var target = _state.FindMonster(monsterId);
            if (target != null && FarmingService.IsAway(_state, target))
            {
                _hud?.Banner($"{Josa.Eun(target.name)} 파밍 원정 중입니다 · {GameClock.Format(FarmingService.ReturnMinute)} 귀환");
                return;
            }

            GameSession.InteractionMonsterId = monsterId;

            // 돌아왔을 때 원래 자리에서 이어서 돌아다니도록 지금 위치를 기억해 둔다
            RememberLivingPositions();

            Time.timeScale = 1f;
            SceneManager.LoadScene("Monster");
        }

        // ───────────── 시스템 ─────────────

        public void TogglePause()
        {
            if (!_bound || _popupOpen || _phase == GamePhase.BattleResult || _phase == GamePhase.Ending || _phase == GamePhase.GameOver)
                return;

            _paused = !_paused;
            ApplyTimeScale();
            if (_paused)
                _hud.ShowPause();
            else
                _hud.HideModal();
        }

        /// <summary>이 판이 쓰는 저장 슬롯(1~3).</summary>
        public int ActiveSlot => GameSession.ActiveSlot;

        public void SaveManual()
        {
            SaveToSlot(GameSession.ActiveSlot);
        }

        /// <summary>ESC → 저장하기 → 슬롯 선택. 다른 슬롯에 저장하면 이후 자동저장도 그 슬롯으로 옮겨 간다.</summary>
        public void SaveToSlot(int slot)
        {
            if (!CanSave)
            {
                SetStatus(GameSession.Tutorial ? "튜토리얼은 저장하지 않습니다." : "전투 중에는 저장할 수 없습니다.");
                return;
            }

            bool ok = SaveService.Save(_state, slot);
            SetStatus(ok ? $"슬롯 {slot}에 저장했습니다." : "저장에 실패했습니다.");
        }

        public void LoadManual()
        {
            LoadFromSlot(GameSession.ActiveSlot);
        }

        public void LoadFromSlot(int slot)
        {
            if (!GameSession.LoadSlot(slot))
            {
                SetStatus($"슬롯 {slot}에 저장된 게임이 없습니다.");
                return;
            }

            Time.timeScale = 1f;
            SceneManager.LoadScene(GameSession.LivingScene);
        }

        public void ReturnToMenu()
        {
            Time.timeScale = 1f;
            GameSession.Clear();
            SceneManager.LoadScene("Lobby");
        }

        public void SetStatus(string status)
        {
            _status = status ?? string.Empty;
            // 하단 안내창이 없으므로 상태 메시지는 화면 위 배너로 잠깐 띄운다
            if (_hud != null && !string.IsNullOrEmpty(_status))
                _hud.Banner(_status);
            Refresh();
        }

        // ───────────── 내부 ─────────────

        void RebuildRoom()
        {
            string keep = _selectedMonsterId;

            // 생활 씬: 다시 만들어도 돌아다니던 자리를 유지한다 (방을 옮길 때는 버린다)
            Dictionary<string, Vector3> positions = null;
            if (IsLivingScene && !_dropLivingPositions)
            {
                positions = new Dictionary<string, Vector3>();
                for (int i = 0; i < _combat.Units.Count; i++)
                {
                    var u = _combat.Units[i];
                    if (u != null && u.Team == CombatTeam.Defender)
                        positions[u.ActorId] = u.transform.position;
                }
            }

            // 교감 화면에서 막 돌아왔다면 떠나기 전 자리를 쓴다
            if (IsLivingScene && GameSession.LivingPositions.Count > 0)
            {
                positions = new Dictionary<string, Vector3>(GameSession.LivingPositions);
                GameSession.LivingPositions.Clear();
            }

            // 설계 씬 배치 중: 아직 '배치 완료' 전인 몬스터 자리를 기억해 두었다가 다시 놓는다
            Dictionary<string, Vector3> pending = null;
            if (_designScene && _placingMonsters)
            {
                EndDrag();
                pending = new Dictionary<string, Vector3>();
                for (int i = 0; i < _combat.Units.Count; i++)
                {
                    var u = _combat.Units[i];
                    if (u != null && u.Team == CombatTeam.Defender)
                        pending[u.ActorId] = u.transform.position;
                }
            }

            _combat.BuildFromState(_state, null);   // 설계 씬은 저장된 전투 시작 위치 그대로
            if (_designScene)
            {
                // 설계 씬: 고민 ? 표시 숨김
                for (int i = 0; i < _combat.Units.Count; i++)
                {
                    var u = _combat.Units[i];
                    if (u != null && u.Team == CombatTeam.Defender)
                        u.SetWorryIcon(false);
                }
            }
            if (pending != null)
            {
                for (int i = 0; i < _combat.Units.Count; i++)
                {
                    var u = _combat.Units[i];
                    if (u != null && u.Team == CombatTeam.Defender && pending.TryGetValue(u.ActorId, out var p))
                        u.SetHomePosition(p);
                }
            }
            if (IsLivingScene)
                AttachWanderers(positions);
            EnsureMerchantNpc();

            if (!string.IsNullOrEmpty(keep))
            {
                var unit = _combat.FindUnit(keep);
                if (unit != null)
                {
                    unit.SetSelected(true);
                    SetWanderHold(unit, true);
                }
            }

            Refresh();
        }

        /// <summary>생활 씬에서 몬스터 유닛이 방 안을 돌아다니게 한다(전투 시작 위치는 그대로 저장).</summary>
        void AttachWanderers(Dictionary<string, Vector3> positions)
        {
            _flock.Clear();
            var area = LivingScene.FloorArea(Camera.main);
            for (int i = 0; i < _combat.Units.Count; i++)
            {
                var unit = _combat.Units[i];
                if (unit == null || unit.Team != CombatTeam.Defender)
                    continue;

                var view = unit.GetComponentInChildren<GoblinView>();
                if (view == null)
                    continue;

                if (positions != null && positions.TryGetValue(unit.ActorId, out var pos))
                    unit.transform.position = pos;

                var wander = unit.gameObject.AddComponent<GoblinWander>();
                _flock.Add(wander);
                wander.Init(view, area, _flock);
            }

            RefreshLivingNameTags();
        }

        /// <summary>생활 씬: 몬스터 발밑에 유저가 정한 이름을 띄운다 (설계 · 전투 씬에서는 쓰지 않는다).</summary>
        void RefreshLivingNameTags()
        {
            if (_combat == null || _state == null || !IsLivingScene)
                return;
            for (int i = 0; i < _combat.Units.Count; i++)
            {
                var u = _combat.Units[i];
                if (u == null || u.Team != CombatTeam.Defender)
                    continue;
                var m = _state.FindMonster(u.ActorId);
                u.SetNameTag(m != null ? m.name : u.UnitName);
            }
        }

        void Refresh()
        {
            RefreshLivingNameTags();
            if (_screen != null)
                _screen.RefreshDemoUi();
        }

        void ApplyTimeScale()
        {
            bool frozen = _paused
                || _popupOpen
                || _phase == GamePhase.BattleResult
                || _phase == GamePhase.Ending
                || _phase == GamePhase.GameOver;
            Time.timeScale = frozen ? 0f : 1f;
        }
    }
}
