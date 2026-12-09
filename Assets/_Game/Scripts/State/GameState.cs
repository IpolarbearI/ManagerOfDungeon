using System;
using System.Collections.Generic;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 한 판의 모든 런타임 데이터. 저장 단위이며 JsonUtility로 직렬화된다.
    /// 규칙: 게임의 진실은 여기에만 있다. MonoBehaviour는 이 값을 읽어 그리고, 서비스를 통해서만 바꾼다.
    /// (JsonUtility 제약: public 필드, List, [Serializable] 클래스만 사용. Dictionary·프로퍼티 금지)
    /// </summary>
    [Serializable]
    public sealed class GameState
    {
        /// <summary>Beta 저장 스키마. A2(1)와 호환하지 않는다(2026-11-27 결정): 100 미만은 불러오지 않는다.</summary>
        public const int CurrentSaveVersion = 100;
        public const string BetaSchema = "beta";

        public int saveVersion = CurrentSaveVersion;
        public string schema = BetaSchema;
        public string gameVersion = BalanceConfig.GameVersion;
        /// <summary>이 판이 쓰는 저장 슬롯 1~3. 자동저장도 여기에 쓴다.</summary>
        public int slotId = 1;
        public string savedAtUtc = string.Empty;
        public int day = 1;
        public float clockMinutes = BalanceConfig.DayStartMinute;
        public bool dayStarted;
        public int sol;
        public int coins;
        public bool endless;
        public bool gameOver;
        public GameRng rng = new GameRng(1);
        public int nextId = 1;
        public int assetSnapshot;      // 06:00 총자산가치
        public int defenseSnapshot;    // 06:00 방어 전투력 가치 → 침입 강도 기준
        public List<MonsterState> monsters = new List<MonsterState>();
        public List<TrapState> traps = new List<TrapState>();
        public List<string> inventory = new List<string>();
        /// <summary>보유 음식 (종류별 수량, 합계 최대 50). FoodService로만 바꾼다. (음식시스템 2026-12-02)</summary>
        public List<FoodStack> foods = new List<FoodStack>();
        /// <summary>미니게임 하루 이용 기록 (코인 발굴 · 룬 해독). MinigameService로만 바꾼다. (2026-12-04)</summary>
        public MinigameState minigame = new MinigameState();
        /// <summary>몬스터 파밍(하루 1마리 파견). FarmingService로만 바꾼다. (2026-12-04)</summary>
        public FarmingState farming = new FarmingState();
        public InvasionState invasion = new InvasionState();
        public MerchantState merchant = new MerchantState();
        public List<string> log = new List<string>();
        /// <summary>운영 기록 창(용사 침입 · 상인 방문, 최대 30줄). OpsLog로만 바꾼다. (2026-12-04)</summary>
        public List<OpsLogEntry> opsLog = new List<OpsLogEntry>();
        /// <summary>편지함(상단 편지 아이콘)에 뜨는 이벤트. GameEventLog로만 넣는다.</summary>
        public List<GameEventEntry> events = new List<GameEventEntry>();
        /// <summary>지금 쓰는 방: 0 = 기본 방(_1) · 1 = _2 방 · 2 = _3 방 (RoomLayout).</summary>
        public int activeRoom;
        /// <summary>설계에서 산 방 번호(1 · 2). 기본 방 0은 늘 가지고 있어 넣지 않는다.</summary>
        public List<int> ownedRooms = new List<int>();

        // 이 저장의 사운드 설정 (0~1). -1이면 예전 저장 → 기본값(0.6)으로.
        public float soundMaster = -1f;
        public float soundMusic = -1f;
        public float soundSfx = -1f;

        public bool OwnsRoom(int room)
        {
            return room == 0 || (ownedRooms != null && ownedRooms.Contains(room));
        }

        /// <summary>몬스터 · 함정이 놓인 방. 안 가진 방 번호면 기본 방으로 본다.</summary>
        public int RoomOf(MonsterState m) => m != null && OwnsRoom(m.room) ? m.room : 0;
        public int RoomOf(TrapState t) => t != null && OwnsRoom(t.room) ? t.room : 0;

        /// <summary>가진 방 번호 (방 순서 = 번호 순: 기본 방 → 방 2 → 방 3). 전투도 이 순서로 지나간다.</summary>
        public List<int> OwnedRoomsInOrder()
        {
            var rooms = new List<int>();
            for (int r = 0; r < RoomLayout.RoomCount; r++)
            {
                if (OwnsRoom(r))
                    rooms.Add(r);
            }
            return rooms;
        }

        /// <summary>그 방에 배치된 몬스터 수 (방마다 최대 BalanceConfig.MaxMonstersPerRoom).</summary>
        public int MonstersInRoom(int room)
        {
            int n = 0;
            for (int i = 0; i < monsters.Count; i++)
            {
                if (monsters[i] != null && RoomOf(monsters[i]) == room)
                    n++;
            }
            return n;
        }

        /// <summary>
        /// 새 몬스터가 들어갈 방: 지금 방(상인 씬에 들어온 방)부터, 가득 찼으면 뒷번호 방 → 마지막 방 다음은 1번 방으로 돌아가며
        /// 빈 자리가 있는 첫 방. 전체 27마리이거나 모든 방이 가득 찼으면 -1.
        /// </summary>
        public int RoomForNewMonster()
        {
            if (monsters.Count >= BalanceConfig.MaxMonstersTotal)
                return -1;
            var rooms = OwnedRoomsInOrder();
            if (rooms.Count == 0)
                return -1;
            int start = Math.Max(0, rooms.IndexOf(OwnsRoom(activeRoom) ? activeRoom : 0));
            for (int k = 0; k < rooms.Count; k++)
            {
                int room = rooms[(start + k) % rooms.Count];
                if (MonstersInRoom(room) < BalanceConfig.MaxMonstersPerRoom)
                    return room;
            }
            return -1;
        }

        /// <summary>가진 방 수(기본 방 포함).</summary>
        public int RoomCount => 1 + (ownedRooms != null ? ownedRooms.Count : 0);

        public string NewId(string prefix)
        {
            string id = prefix + "_" + nextId;
            nextId++;
            return id;
        }

        public MonsterState FindMonster(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            for (int i = 0; i < monsters.Count; i++)
            {
                if (monsters[i].id == id)
                    return monsters[i];
            }

            return null;
        }

        public TrapState FindTrap(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            for (int i = 0; i < traps.Count; i++)
            {
                if (traps[i].id == id)
                    return traps[i];
            }

            return null;
        }

        public void AddLog(string line)
        {
            if (string.IsNullOrEmpty(line))
                return;
            log.Add("[D" + day + " " + GameClock.Format(clockMinutes) + "] " + line);
            while (log.Count > BalanceConfig.MaxLogLines)
                log.RemoveAt(0);
        }
    }

    [Serializable]
    public sealed class MonsterState
    {
        public string id;
        public string speciesId;
        public string name;
        public string personalityId;
        public string weaponId;
        public string armorId;

        // 유대감 (04-5)
        public int bondLevel = BondRules.MinLevel;
        public int bondExp;
        /// <summary>지난 교감 대화를 시작할 때의 유대감 레벨 (0 = 기록 없음). 레벨업 후 첫 대화 표현용 (2026-12-09)</summary>
        public int bondTalkLevel;

        // 전략 (04-6). A2: 기본 공격 전략 / 근거리 점사
        /// <summary>[예전 저장 호환] 점사 ON. 지금은 strategies에 m_focus가 있으면 true (StrategyRules가 맞춰 둔다).</summary>
        public bool focusFire;
        /// <summary>
        /// 켜 둔 유대감 전략 id (StrategyCatalog). 근거리 · 원거리 설정을 함께 기억한다.
        /// 기본 성향(전투 우선 등)은 StrategyRules.EnsureDefaults가 채운다. (2026-12-03)
        /// </summary>
        public List<string> strategies = new List<string>();

        // 전투 시작 위치: 화면 비율 좌표(0~1). 카메라 크기가 달라도 같은 자리.
        public float posX;
        public float posY;
        /// <summary>배치된 방 (0 = 기본 방). 위치(posX/posY)는 그 방 기준 비율.</summary>
        public int room;

        // 교감 장부
        public int talkDay;
        public int talkCount;
        public int giftBonus;
        public int worryChance;
        public bool hasWorry;
        public string worryTopicId;
        public List<MemoryState> memories = new List<MemoryState>();

        // 음식 취향 (음식시스템 2026-12-02): 단 · 신 · 쓴 · 짠 0~10, 처음 필요할 때 FoodService.EnsureTaste가 만든다
        public bool tasteSet;
        public int tasteSweet;
        public int tasteSour;
        public int tasteBitter;
        public int tasteSalty;
        /// <summary>마지막으로 음식 선물을 받은 게임일 (하루 1회). 0 = 받은 적 없음.</summary>
        public int foodGiftDay;
        /// <summary>공개된 선호 음식 id (선물해 본 음식 중 선호도 50 이상).</summary>
        public List<string> likedFoods = new List<string>();

        public BondProgress CreateBond()
        {
            var bond = new BondProgress(bondLevel, bondExp) { LastTalkLevel = bondTalkLevel };
            if (bond.LeveledUpSinceTalk)
            {
                var def = GameDefs.GetMonster(speciesId);
                bool ranged = def != null && def.Ranged;
                bond.StrategyUnlockedSinceTalk = StrategyCatalog.UnlockedBetween(bondTalkLevel, bondLevel, ranged).Count > 0;
            }
            return bond;
        }

        public void StoreBond(BondProgress bond)
        {
            if (bond == null)
                return;
            bondLevel = bond.Level;
            bondExp = bond.Exp;
        }
    }

    [Serializable]
    public sealed class MemoryState
    {
        public int day;
        public string topicId;
        public string playerChoice;
        public string summary;
    }

    [Serializable]
    public sealed class TrapState
    {
        public string id;
        public string trapId;
        public float posX;
        public float posY;
        /// <summary>설치된 방 (0 = 기본 방). 위치(posX/posY)는 그 방 기준 비율.</summary>
        public int room;
        public bool used;
        public bool autoReinstall;
        /// <summary>벽 방향: true = 세로 벽 (2026-12-09). 예전 저장은 false = 가로.</summary>
        public bool vertical;

        // 철거 환불 (Beta 결정 2026-11-27)
        // 최초 설치: lastPaidAmount = originalPrice / 재설치: lastPaidAmount = originalPrice × 10%
        // 미발동 철거 환불 = lastPaidAmount → 재설치 후 철거로 원가를 돌려받는 악용을 막는다.
        public int originalPrice;
        public int lastPaidAmount;
    }

    /// <summary>상인 방문 (11.1). 06:00에 오늘 올지 정하고, 도착하면 재고를 만든다.</summary>
    [Serializable]
    public sealed class MerchantState
    {
        /// <summary>마지막으로 실제 도착한 날. 0 = 아직 온 적 없음.</summary>
        public int lastVisitDay = 0;
        public bool todayScheduled;
        public float arriveMinute;
        public float leaveMinute;
        public bool present;
        /// <summary>오늘 방문이 끝났다(떠났거나 침입으로 서둘러 떠남).</summary>
        public bool doneToday;
        /// <summary>이번 방문에서 몬스터를 이미 팔았다(방문당 1마리).</summary>
        public bool soldMonster;
        /// <summary>이번 방문에서 도착 화면(수레 고르기)을 이미 띄웠다. 설계 씬에서 도착했으면 생활 화면으로 돌아올 때 띄운다.</summary>
        public bool greeted;
        public List<MerchantSlot> stock = new List<MerchantSlot>();
    }

    /// <summary>편지함 한 줄 (GameEventLog).</summary>
    [Serializable]
    public sealed class GameEventEntry
    {
        public string kind;
        public int day;
        public float minute;
        public string text;
        /// <summary>고민: 몬스터 id</summary>
        public string targetId;
        public bool read;
    }

    /// <summary>미니게임 하루 이용 기록.</summary>
    [Serializable]
    public sealed class MinigameState
    {
        /// <summary>코인 발굴을 마친(끝까지 한) 게임일. 0 = 아직 안 함.</summary>
        public int coinDigDay;
        /// <summary>마지막 코인 발굴에서 얻은 솔 (결과 표시용).</summary>
        public int coinDigLastSol;
    }

    /// <summary>몬스터 파밍 상태 (FarmingService). status: 0 없음 · 1 원정 중 · 2 돌아옴.</summary>
    [Serializable]
    public sealed class FarmingState
    {
        public int status;
        /// <summary>보낸 게임일</summary>
        public int day;
        public string monsterId = string.Empty;
        public string monsterName = string.Empty;
        public float departMinute;
        // 마지막 귀환 결과 (결과 창용)
        public bool lastSuccess;
        public int lastSol;
        public int lastOverflowSol;
        public List<string> lastFoods = new List<string>();
        public List<string> lastOverflow = new List<string>();
        /// <summary>귀환 결과 창을 이미 보여 줬나</summary>
        public bool resultShown = true;
    }

    /// <summary>보유 음식 한 종류 (id = FoodCatalog "F001"~"F020").</summary>
    [Serializable]
    public sealed class FoodStack
    {
        public string id;
        public int count;
    }

    [Serializable]
    public sealed class MerchantSlot
    {
        public string category;   // monster / weapon / armor / food
        public string itemId;
        public int price;
        public bool sold;
    }

    [Serializable]
    public sealed class InvasionState
    {
        public int lastInvasionDay = BalanceConfig.InitialLastInvasionDay;
        public bool todayHasInvasion;
        public float todayMinute;
        public bool todayTriggered;
        public HeroPartyState party = new HeroPartyState();
    }

    [Serializable]
    public sealed class HeroPartyState
    {
        public int totalValue;
        public int targetValue;
        public List<HeroState> heroes = new List<HeroState>();
    }

    [Serializable]
    public sealed class HeroState
    {
        public string jobId;
        // 강화 후보 4종: HP · 공격력 · 공격속도 · AI (11-10 개정: AI도 같은 후보, 후순위 규칙 폐지)
        public int hpLevel;
        public int atkLevel;
        public int asLevel;
        public int aiLevel; // 0 = 기본공격만

        public int StatSteps => hpLevel + atkLevel + asLevel + aiLevel;

        /// <summary>HeroValue (9.4) = 직업 기본가치 + 50 × (HP·ATK·ASPD 강화 횟수) + AI 누적 가치.</summary>
        public int Value()
        {
            var def = GameDefs.GetHero(jobId);
            int baseValue = def != null ? def.BaseValue : 0;
            return baseValue
                + (hpLevel + atkLevel + asLevel) * BalanceConfig.HeroStatStepValue
                + GameDefs.HeroAiCumulativeValue(aiLevel);
        }

        // 9.2 가산식: 10% 강화 3회 = +30% (1.1³ 아님)
        public float MaxHealth()
        {
            var def = GameDefs.GetHero(jobId);
            return def == null ? 1f : def.MaxHealth * (1f + BalanceConfig.HeroHpStepRate * Clamp(hpLevel));
        }

        public float AttackPower()
        {
            var def = GameDefs.GetHero(jobId);
            return def == null ? 0f : def.AttackPower * (1f + BalanceConfig.HeroAtkStepRate * Clamp(atkLevel));
        }

        public float AttackSpeed()
        {
            var def = GameDefs.GetHero(jobId);
            return def == null ? 1f : def.AttackSpeed * (1f + BalanceConfig.HeroAsStepRate * Clamp(asLevel));
        }

        public float MaxMana()
        {
            var def = GameDefs.GetHero(jobId);
            return def == null ? 0f : def.Mana;
        }

        static int Clamp(int level)
        {
            if (level < 0)
                return 0;
            return level > BalanceConfig.MaxHeroStatLevel ? BalanceConfig.MaxHeroStatLevel : level;
        }
    }
}
