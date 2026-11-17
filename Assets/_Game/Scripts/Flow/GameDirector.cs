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
        bool _paused;
        bool _popupOpen;
        readonly List<KeyValuePair<StrategyInfo, string>> _unlockQueue = new List<KeyValuePair<StrategyInfo, string>>();
        string _status = string.Empty;
        SettlementReport _lastReport;
        bool _leavingToLiving;
        bool _goingToBattle;
        bool _battleScene;
        readonly List<GoblinWander> _flock = new List<GoblinWander>();

        public GameState State => _state;
        public GamePhase Phase => _phase;
        public CombatDirector Combat => _combat;
        public string Status => _status;
        public SettlementReport LastReport => _lastReport;
        public MonsterState SelectedMonster => _state != null ? _state.FindMonster(_selectedMonsterId) : null;
        public TrapState SelectedTrap => _state != null ? _state.FindTrap(_selectedTrapId) : null;
        public bool CanEdit => _bound && _phase == GamePhase.Daily && !_paused && !_popupOpen;
        public bool CanSave => _phase == GamePhase.Daily;

        // ───────────── 시작 ─────────────

        /// <summary>DungeonRoomScreen이 준비되면 호출한다(카메라·UI가 먼저 있어야 방 좌표가 맞는다).</summary>
        public void Bind(DungeonRoomScreen screen, CombatDirector combat)
        {
            _screen = screen;
            _combat = combat;
            _battleScene = SceneManager.GetActiveScene().name == GameSession.BattleScene;
            if (_bound)
            {
                Refresh();
                return;
            }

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
            GameMusic.PlayDungeon();
            ApplyTimeScale();
            if (_phase == GamePhase.GameOver)
            {
                _hud.ShowGameOver();
                return;
            }

            // 교감 화면에서 오른 레벨 → 머리 위 표시 + 전략 해금 팝업
            ShowLevelUps(GameSession.PendingLevelUps);
            GameSession.PendingLevelUps.Clear();

            // 생활 씬: 전투가 22:00을 넘겨 끝났으면 여기서 날짜를 넘긴다
            if (!_battleScene && _phase == GamePhase.Daily && _state.clockMinutes >= BalanceConfig.DayEndMinute)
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
                TogglePause();

            if (_paused || _popupOpen)
                return;

            float dt = Time.deltaTime;
            switch (_phase)
            {
                case GamePhase.Daily:
                    TickDaily(dt);
                    if (_phase == GamePhase.Daily)
                        HandleClick();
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
            bool saved = SaveService.Save(_state, SaveService.AutoSlot);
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
            var tick = GameClock.Advance(_state, dt);
            for (int i = 0; i < tick.HoursPassed; i++)
                OnGameHour();

            if (InvasionScheduler.IsDue(_state))
            {
                StartInvasion();
                return;
            }

            if (tick.ReachedDayEnd)
                EndDay();
        }

        void TickBattle(float dt)
        {
            // 11-18: 전투 중에는 게임 시계가 멈춘다 (전투가 끝나면 침입 시각부터 다시 흐른다)
            if (_combat.ConsumeBattleEnd())
                FinishBattle();
        }

        void OnGameHour()
        {
            DailyRules.RollHourlyWorries(_state, _communion, m =>
            {
                _hud.Banner($"{m.name}에게 고민이 생겼습니다");
                var unit = _phase == GamePhase.Daily ? _combat.FindUnit(m.id) : null;
                if (unit != null)
                    unit.SetWorryIcon(true);
            });

            Refresh();
        }

        void EndDay()
        {
            CancelSpikePlacement();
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
            GameClock.StartNewDay(_state);
            BeginDay();
            _phase = GamePhase.Daily;
            ApplyTimeScale();
            RebuildRoom();
        }

        // ───────────── 침입·전투 ─────────────

        void StartInvasion()
        {
            CancelSpikePlacement();
            ClearSelection();
            _screen?.HideDesignMenus();

            if (!_battleScene)
            {
                StartCoroutine(GoToBattle());
                return;
            }

            _state.invasion.todayTriggered = true;

            var party = _state.invasion.party;
            var names = new List<string>();
            for (int i = 0; i < party.heroes.Count; i++)
            {
                var h = party.heroes[i];
                var def = GameDefs.GetHero(h.jobId);
                names.Add((def != null ? def.DisplayName : h.jobId)
                    + $"(AI{h.aiLevel} · HP{h.hpLevel}/공{h.atkLevel}/속{h.asLevel})");
            }

            _state.AddLog($"용사 침입! {string.Join(", ", names)} · 파티 가치 {party.totalValue} (목표 {party.targetValue})");
            _combat.BuildFromState(_state, party);
            _phase = GamePhase.Battle;
            // 상단에는 "용사 침입 중"만 (파티 구성 · AI 단계는 운영 기록에만 남긴다)
            SetStatus("용사 침입 중");
            ShowDefaultBattleInfo();
            StartCoroutine(PlayEntranceThenFight());
        }

        // ───────────── 입장 연출 ─────────────

        const float EntranceSpeed = 3.4f;     // 월드 유닛/초 (달리기)
        const float EntranceStagger = 0.45f;  // 같은 편끼리 들어오는 간격(초)
        const float EntranceTimeout = 9f;     // 혹시 막혀도 이 시간이 지나면 제자리로

        sealed class EntranceWalker
        {
            public CombatUnit Unit;
            public Vector3 Door;
            public Vector3 Home;
            public float Delay;
            public int Stage; // 0: 문까지, 1: 자기 자리까지, 2: 도착
        }

        /// <summary>
        /// 용사 파티는 왼쪽 입구, 몬스터는 오른쪽 입구에서 달려 들어와 각자 자리에 선 뒤 전투를 시작한다.
        /// (방 아트의 좌우 가운데가 입구)
        /// </summary>
        System.Collections.IEnumerator PlayEntranceThenFight()
        {
            GameMusic.PlayBattle();

            var walkers = new List<EntranceWalker>();
            int heroIndex = 0;
            int monsterIndex = 0;
            for (int i = 0; i < _combat.Units.Count; i++)
            {
                var unit = _combat.Units[i];
                if (unit == null)
                    continue;

                bool hero = unit.Team == CombatTeam.Attacker;
                int index = hero ? heroIndex++ : monsterIndex++;
                float lane = 0.5f + ((index % 3) - 1) * 0.035f;   // 입구 폭 안에서 살짝 엇갈리게
                Vector3 outside = _combat.ViewportToWorld(hero ? -0.06f : 1.06f, lane);
                Vector3 door = _combat.ViewportToWorld(hero ? 0.08f : 0.92f, lane);

                unit.transform.position = outside;
                walkers.Add(new EntranceWalker
                {
                    Unit = unit,
                    Door = door,
                    Home = unit.HomePosition,
                    Delay = 0.3f + index * EntranceStagger
                });
            }

            float elapsed = 0f;
            bool allArrived = false;
            while (!allArrived && elapsed < EntranceTimeout)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                allArrived = true;

                for (int i = 0; i < walkers.Count; i++)
                {
                    var w = walkers[i];
                    if (w.Unit == null || w.Stage >= 2)
                        continue;

                    allArrived = false;
                    if (elapsed < w.Delay)
                        continue;

                    Vector3 target = w.Stage == 0 ? w.Door : w.Home;
                    Vector3 pos = w.Unit.transform.position;
                    Vector3 to = target - pos;
                    to.z = 0f;
                    float step = EntranceSpeed * dt;

                    if (to.magnitude <= step)
                    {
                        w.Unit.transform.position = new Vector3(target.x, target.y, pos.z);
                        w.Stage++;
                        if (w.Stage >= 2)
                            w.Unit.EntranceArrive();
                        continue;
                    }

                    w.Unit.transform.position = pos + to.normalized * step;
                    w.Unit.EntranceMove(to);
                }

                yield return null;
            }

            // 시간 초과로 끝났으면 남은 유닛은 제자리로
            for (int i = 0; i < walkers.Count; i++)
            {
                var w = walkers[i];
                if (w.Unit == null || w.Stage >= 2)
                    continue;
                w.Unit.transform.position = w.Home;
                w.Unit.EntranceArrive();
            }

            yield return new WaitForSeconds(0.4f);
            _combat.StartBattle(false);
        }

        void FinishBattle()
        {
            ClearBattleInfo();
            _combat.StopBattle();
            var result = _combat.CollectResult();
            _lastReport = BattleSettlement.Apply(_state, result);
            _phase = GamePhase.BattleResult;
            ApplyTimeScale();
            GameMusic.PlayDungeon();
            _hud.ShowResult(_lastReport);
            Refresh();
        }

        public void ConfirmResult()
        {
            if (_phase != GamePhase.BattleResult)
                return;

            _hud.HideModal();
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
        void ShowLevelUps(List<BondLevelUp> levelUps)
        {
            if (levelUps == null || levelUps.Count == 0)
                return;

            for (int i = 0; i < levelUps.Count; i++)
            {
                var up = levelUps[i];
                var unit = _combat.FindUnit(up.MonsterId);
                if (unit != null)
                    unit.ShowFloatingText($"♥ Lv.{up.ToLevel} ↑", new Color(1f, 0.45f, 0.55f, 1f));

                var unlocked = StrategyCatalog.UnlockedBetween(up.FromLevel, up.ToLevel);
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
            _state.AddLog("마계로 돌아갔다.");
            SaveService.Save(_state, SaveService.ManualSlot);
            ReturnToMenu();
        }

        public void ChooseStay()
        {
            _state.endless = true;
            _state.AddLog("이 던전의 마왕으로 남았다. (엔드리스)");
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

            var cam = Camera.main;
            if (cam == null)
                return;

            Vector2 screen = mouse.position.ReadValue();
            Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10f));
            world.z = 0f;

            // 우클릭: 선택한 몬스터의 전투 시작 위치 지정
            if (right)
            {
                MoveSelectedMonsterTo(world);
                return;
            }

            if (_placement == PlacementMode.Trap)
            {
                PlaceTrapAt(world);
                return;
            }

            var unit = _combat.PickUnit(world, 0.95f);
            if (unit != null && unit.Team == CombatTeam.Defender)
            {
                SelectMonster(unit.ActorId);
                return;
            }

            var spike = _combat.PickSpike(world, 0.8f);
            if (spike != null && !string.IsNullOrEmpty(spike.TrapId))
            {
                SelectTrap(spike.TrapId);
                return;
            }

            ClearSelection();
        }

        void PlaceTrapAt(Vector3 world)
        {
            if (!_combat.IsInTrapZone(world))
            {
                SetStatus("함정은 용사와 고블린 사이 중앙에만 설치할 수 있습니다.");
                return;
            }

            var v = _combat.WorldToViewport(world);
            TrapService.TryBuy(_state, GameDefs.SpikeFloor, v.x, v.y, out var message);
            CancelSpikePlacement();
            RebuildRoom();
            SetStatus(message);
        }

        void MoveSelectedMonsterTo(Vector3 world)
        {
            var m = SelectedMonster;
            if (m == null)
                return;

            if (!_combat.IsInDefenderZone(world))
            {
                SetStatus("전투 시작 위치는 방 오른쪽(코어 쪽)에만 둘 수 있습니다.");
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
                return "빨간 구역을 클릭해 가시 바닥을 설치하세요. (20솔)";
            if (SelectedMonster != null)
                return "우클릭으로 전투 시작 위치를 정합니다. ♥로 교감 화면에 들어갑니다.";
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
                info.CoinSlots = 3;
                info.Room = "방 1/1";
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
            card.Action = $"행동 : {(m.focusFire ? "점사 공격" : "기본 공격")} · 유대 Lv.{m.bondLevel}"
                + (need > 0 ? $" ({m.bondExp}/{need})" : string.Empty)
                + (m.hasWorry ? " · 고민 있음" : string.Empty);
            return card;
        }

        UnitCardView TrapCard(TrapState t)
        {
            var def = GameDefs.GetTrap(t.trapId);
            int price = def != null ? def.BuyPrice : 0;

            var card = new UnitCardView();
            card.Title = $"{(def != null ? def.DisplayName : t.trapId)} - 함정";
            card.ShowHp = false;
            int reinstall = def != null ? def.ReinstallPrice : 0;
            card.PrimaryLabel = t.used ? $"재설치 ({reinstall}솔)" : $"철거 (+{price}솔)";
            card.PrimaryInteractable = CanEdit;
            card.SlotSprite = PackAssets.Or(ItemDatabase.Icon(t.trapId), PackAssets.LoadSprite(PackAssets.SpikeIdle));
            card.SlotFilled = t.autoReinstall;
            card.SlotInteractable = CanEdit;
            card.ShowBond = false;
            card.Action = $"상태 : {(t.used ? "사용됨" : "작동 가능")} · 자동 재설치 {(t.autoReinstall ? "ON" : "OFF")} (칸 클릭)";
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

        public void OnAlertButton()
        {
            if (_state != null)
                _hud.ShowLog(_state.log);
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

        public bool CanOpenTrapPalette(out string reason)
        {
            reason = CanEdit ? string.Empty : "지금은 설계할 수 없습니다.";
            return CanEdit;
        }

        public void BeginSpikePlacement()
        {
            if (!CanEdit)
                return;
            var def = GameDefs.GetTrap(GameDefs.SpikeFloor);
            if (def != null && _state.sol < def.BuyPrice)
            {
                SetStatus($"솔이 부족합니다. (가시 바닥 {def.BuyPrice}솔)");
                return;
            }

            _placement = PlacementMode.Trap;
            _combat.SetTrapZoneHighlight(true);
            SetStatus("용사와 고블린 사이 빨간 구역에 가시 바닥을 설치하세요.");
        }

        public void CancelSpikePlacement()
        {
            _placement = PlacementMode.None;
            if (_combat != null)
                _combat.SetTrapZoneHighlight(false);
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

        /// <summary>기존 교감 화면(Monster 씬)으로 이동. 그동안 게임 시간은 멈춰 있다.</summary>
        void OpenMonsterScreen(string monsterId)
        {
            if (!CanEdit)
                return;

            GameSession.InteractionMonsterId = monsterId;

            // 돌아왔을 때 원래 자리에서 이어서 돌아다니도록 지금 위치를 기억해 둔다
            GameSession.LivingPositions.Clear();
            if (!_battleScene && _combat != null)
            {
                for (int i = 0; i < _combat.Units.Count; i++)
                {
                    var u = _combat.Units[i];
                    if (u != null && u.Team == CombatTeam.Defender)
                        GameSession.LivingPositions[u.ActorId] = u.transform.position;
                }
            }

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

        public void SaveManual()
        {
            if (!CanSave)
            {
                SetStatus("전투 중에는 저장할 수 없습니다.");
                return;
            }

            bool ok = SaveService.Save(_state, SaveService.ManualSlot);
            SetStatus(ok ? "저장했습니다." : "저장에 실패했습니다.");
        }

        public void LoadManual()
        {
            if (!GameSession.LoadSlot(SaveService.ManualSlot))
            {
                SetStatus("수동 저장 파일이 없습니다.");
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

            // 생활 씬: 다시 만들어도 돌아다니던 자리를 유지한다
            Dictionary<string, Vector3> positions = null;
            if (!_battleScene)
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
            if (!_battleScene && GameSession.LivingPositions.Count > 0)
            {
                positions = new Dictionary<string, Vector3>(GameSession.LivingPositions);
                GameSession.LivingPositions.Clear();
            }

            _combat.BuildFromState(_state, null);
            if (!_battleScene)
                AttachWanderers(positions);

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
        }

        void Refresh()
        {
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
