namespace ManagerOfDungeon
{
    public enum SessionMode
    {
        None,
        /// <summary>A1.01 고정 시연(AlphaDemoDirector). 발표용으로 보존.</summary>
        Showcase,
        /// <summary>A2 본 게임(GameDirector).</summary>
        Game
    }

    /// <summary>
    /// 씬 사이에 살아남는 현재 판. 로비에서 모드를 정하고 Dungeon 씬이 이를 읽는다.
    /// </summary>
    public static class GameSession
    {
        public static SessionMode Mode { get; private set; } = SessionMode.None;
        public static GameState Current { get; private set; }

        public static bool IsGame => Mode == SessionMode.Game && Current != null;

        /// <summary>
        /// 던전 테스트 (Scenes/Test/DungeonTest, 2026-12-02): 솔 무한 · 코인(목숨) 무한 · 저장하지 않음.
        /// 기능 확인용. 새 게임 · 불러오기 · 메뉴로 나가면 꺼진다.
        /// </summary>
        public static bool TestMode { get; private set; }
        /// <summary>테스트 중 솔이 이 값 아래로 내려가면 다시 채운다.</summary>
        public const int TestSol = 99999;
        /// <summary>테스트: 상인이 매일 온다.</summary>
        public static bool TestMerchantEveryDay { get; private set; }

        /// <summary>던전 테스트 판을 시작한다 (저장 슬롯은 쓰지 않는다).</summary>
        public static void StartTestGame(int seed, bool merchantEveryDay)
        {
            Mode = SessionMode.Game;
            Current = CreateNewState(seed);
            Current.slotId = SaveService.FirstSlot;
            Current.sol = TestSol;
            // 테스트: 음식 20종을 1개씩 넣어 둔다 (보관함 · 선물 확인용, 2026-12-04)
            foreach (var food in FoodCatalog.All)
                FoodService.Add(Current, food.Id, 1);
            TestMode = true;
            TestMerchantEveryDay = merchantEveryDay;
            PendingLevelUps.Clear();
            LivingPositions.Clear();
            PendingInvasion = false;
        }

        /// <summary>평소 생활 씬(본 게임 기본 씬).</summary>
        public const string LivingScene = "Living";
        /// <summary>설계 씬: 생활 씬에서 '설계'를 누르면 넘어온다. 함정 · 지형 설치와 몬스터 배치를 한다.</summary>
        public const string DesignScene = "Design";
        /// <summary>용사 침입 전투 씬.</summary>
        public const string BattleScene = "Dungeon";

        /// <summary>Living에서 용사 침입이 발생해 Dungeon으로 넘어갈 때 true. Dungeon이 읽고 바로 전투를 시작한다.</summary>
        public static bool PendingInvasion { get; set; }

        /// <summary>던전 → 교감(Monster) 씬으로 넘어갈 때 대상 몬스터 id.</summary>
        public static string InteractionMonsterId { get; set; } = string.Empty;

        /// <summary>씬을 오간 뒤 던전 화면 하단에 띄울 메시지.</summary>
        public static string PendingStatus { get; set; } = string.Empty;

        /// <summary>교감 화면에서 오른 레벨. 던전에 돌아오면 머리 위 '♥ Lv.N ↑'와 전략 해금 팝업으로 보여준다.</summary>
        public static readonly System.Collections.Generic.List<BondLevelUp> PendingLevelUps =
            new System.Collections.Generic.List<BondLevelUp>();

        /// <summary>Living → 교감(Monster) 씬으로 갈 때 몬스터들이 서 있던 자리. 돌아오면 그 자리에서 다시 돌아다닌다.</summary>
        public static readonly System.Collections.Generic.Dictionary<string, UnityEngine.Vector3> LivingPositions =
            new System.Collections.Generic.Dictionary<string, UnityEngine.Vector3>();

        /// <summary>불러온 저장 데이터의 사운드 설정을 적용한다(예전 저장이면 기본값).</summary>
        static void ApplySavedSound(GameState state)
        {
            AudioPrefs.SetAll(state.soundMaster, state.soundMusic, state.soundSfx);
            AudioPrefs.Save();
        }

        public static void StartShowcase()
        {
            Mode = SessionMode.Showcase;
            Current = null;
            DemoSession.ResetCurrent();
        }

        /// <summary>새 게임을 slot(1~3)에 시작한다. 그 슬롯의 이전 저장은 첫 자동저장(Day 1 06:00) 때 덮어쓴다.</summary>
        public static void StartNewGame(int seed, int slot = SaveService.FirstSlot)
        {
            Mode = SessionMode.Game;
            TestMode = false;
            Current = CreateNewState(seed);
            Current.slotId = SaveService.IsValidSlot(slot) ? slot : SaveService.FirstSlot;
            AudioPrefs.ResetAll();   // 새 게임: 사운드 설정 기본값(60 / 60 / 60)
        }

        /// <summary>현재 판이 쓰는 저장 슬롯(1~3).</summary>
        public static int ActiveSlot => Current != null && SaveService.IsValidSlot(Current.slotId) ? Current.slotId : SaveService.FirstSlot;

        public static bool Continue()
        {
            int slot = SaveService.LatestSlot();
            return slot > 0 && LoadSlot(slot);
        }

        public static bool LoadSlot(int slot)
        {
            var state = SaveService.Load(slot);
            if (state == null)
                return false;
            Mode = SessionMode.Game;
            TestMode = false;
            Current = state;
            ApplySavedSound(state);
            return true;
        }

        public static void Clear()
        {
            PendingLevelUps.Clear();
            LivingPositions.Clear();
            PendingInvasion = false;
            TestMode = false;
            Mode = SessionMode.None;
            Current = null;
        }

        /// <summary>
        /// 시작 상태 (2026-12-02): 20솔, 코인 3, 코어·방 1개, 고블린 1마리 · 장비 없음 · 보관함 비어 있음.
        /// (예전 Beta 1.01: 고블린 2 · 고철 검 장착 · 고목 활 보관함)
        /// </summary>
        public static GameState CreateNewState(int seed)
        {
            var state = new GameState();
            state.rng = new GameRng(seed);
            state.day = 1;
            state.clockMinutes = BalanceConfig.DayStartMinute;
            state.dayStarted = false;
            state.sol = BalanceConfig.StartSol;
            state.coins = BalanceConfig.StartCoins;

            // 고블린 1마리, 무기 · 방어구 없이 시작
            var a = new MonsterState();
            a.id = state.NewId("mon");
            a.speciesId = GameDefs.Goblin;
            a.name = "고블린 A";
            a.weaponId = string.Empty;
            a.armorId = string.Empty;
            a.posX = 0.78f;
            a.posY = 0.5f;
            state.monsters.Add(a);

            if (BalanceConfig.BetaQaStarterRoster)
            {
                AddStarter(state, GameDefs.Orc, "오크 A", 0.70f, 0.66f);
                AddStarter(state, GameDefs.Werewolf, "웨어울프 A", 0.70f, 0.28f);
            }

            // 운영 기록은 용사 침입 · 상인 방문만 남긴다 (2026-12-02)
            return state;
        }

        static void AddStarter(GameState state, string speciesId, string name, float x, float y)
        {
            var m = new MonsterState();
            m.id = state.NewId("mon");
            m.speciesId = speciesId;
            m.name = name;
            m.weaponId = string.Empty;
            m.posX = x;
            m.posY = y;
            state.monsters.Add(m);
        }
    }
}
