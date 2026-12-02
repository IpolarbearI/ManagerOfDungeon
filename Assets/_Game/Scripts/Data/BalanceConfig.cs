namespace ManagerOfDungeon
{
    /// <summary>
    /// 밸런스 초기 기준값. 기준 문서: 현행 전체시스템명세서 v3.2 + Beta 결정기록(2026-11-27).
    /// QA 후 조정할 값은 모두 여기에 모은다.
    /// </summary>
    public static class BalanceConfig
    {
        // 버전 (16-2)
        public const string GameVersion = "Beta 1.01";

        // 기간·실패 (2.3): Beta = 30일 / 코인 3개
        public const int TargetDays = 30;
        public const int StartCoins = 3;
        public const int StartSol = 20;

        // 시간 (3.1): 명세는 06:00~22:00 = 실제 5분. 2026-11-27 결정: QA 동안 테스트용 1분 유지.
        public const float DayStartMinute = 6 * 60f;
        public const float DayEndMinute = 22 * 60f;
        public const float NoonMinute = 12 * 60f;
        public const float RealSecondsPerDay = 120f;   // 2026-12-02: 하루 2분 (QA용 1분에서 늘림, 명세는 5분)
        public static float GameMinutesPerRealSecond => (DayEndMinute - DayStartMinute) / RealSecondsPerDay;

        // 침입 (3.2): 이틀 연속 전투 금지가 우선 → 마지막 침입 다음 날 0%, 2일 뒤 66%, 3일 뒤 99%, 4일 뒤 100%
        public static readonly int[] InvasionChanceByDaysSince = { 0, 66, 99, 100 };
        public const int MorningInvasionPercent = 30;
        public const float MorningWindowStart = 6 * 60f + 30f;
        public const float AfternoonWindowEnd = 21 * 60f;
        public const int InitialLastInvasionDay = 0;
        // Day 1 고정 침입 (11-17): 12:00에 전사 1명, 강화 없음 · AI 0.
        public const bool Day1FixedInvasion = true;
        public const float Day1InvasionMinute = 12 * 60f;

        // 자산 (10.2 · 10.3)
        // 총자산가치 = 코어 + 방 + 방어 전투가치 + 보유 솔 (+ 미장착 장비)
        // 방어 전투가치 = 몬스터 + 장착 장비 + 설치(미사용) 함정 → 침입 예산 (2026-11-27: 방어 전투가치 유지)
        public const int CoreValue = 100;
        public const int RoomValue = 100;
        // [미정 🔴3] 보관 장비의 자산가치 포함 여부
        public const bool InventoryCountsAsAsset = true;

        // 유대감 보너스 (7.2): bonus(L) = max × [1 − ratio^(L−1)]
        // 테스트 벤치에서 실시간으로 바꿀 수 있도록 static 필드.
        public static float BondHpBonusMax = 0.12f;
        public static float BondAtkBonusMax = 0.06f;
        public static float BondBonusRatio = 11f / 12f;

        // 용사 파티 (9.2~9.5)
        // HP(n) = base × (1 + 0.10n) · ATK(n) = base × (1 + 0.10n) · ASPD(n) = base × (1 + 0.05n)  (가산식)
        // 스탯 강화 1회 = 파티 가치 +50. AI k단계 비용 = 50 + 25(k−1) → 누적 25k(k+3)/2 = 50/125/225/350
        public const int PartyValueTolerance = 50;
        public static float HeroHpStepRate = 0.10f;
        public static float HeroAtkStepRate = 0.10f;
        public static float HeroAsStepRate = 0.05f;
        public static int HeroStatStepValue = 50;
        public static int HeroAiBaseCost = 50;
        public static int HeroAiCostStep = 25;
        public const int HeroUpgradeStatCount = 4;
        public const int MaxPartySize = 4;
        public const int MaxHeroStatLevel = 4;
        // Beta 1.01에서 실제로 구현된 용사 AI: 0(기본공격) · 1(가까운 적) · 2(처치 가능 → 낮은 HP).
        // AI 3·4는 Beta 후속 버전. 그전까지 파티 생성도 2단계까지만 올린다.
        public const int MaxHeroAiLevel = 2;

        // 함정 (5.5): 소모형 재설치 = 최초 구매가의 10%
        public const float TrapReinstallRate = 0.10f;

        // 보상 (10.4)
        public const float RewardConsumedTrapRate = 0.10f;
        public const float RewardDeployedRate = 0.15f;

        // 교감 (6.3)
        /// <summary>[사용 안 함] Alpha 시연 때 고민 주제를 하나로 고정하던 값. 2026-12-02부터 DailyRules가 5종 중 무작위로 고른다.</summary>
        public const string AlphaWorryTopic = "WORRY_05";
        public const int MaxLogLines = 40;

        // 상인 (11.1)
        // 정상 방문 다음 날 0%, 2일째 50%, 3일째 75%, 4일째 100% · 10:00~18:00 도착 · 3게임시간 체류
        public static readonly int[] MerchantChanceByDaysSince = { 0, 50, 75, 100 };
        public const float MerchantArriveStart = 10 * 60f;
        public const float MerchantArriveEnd = 18 * 60f;
        public const float MerchantStayMinutes = 180f;
        public const int MerchantMonsterCages = 4;
        public const int MerchantWeaponSlots = 5;
        public const int MerchantArmorSlots = 5;
        public const int MerchantFoodSlots = 12;
        // [미정] 몬스터를 상인에게 팔 때 받는 값. 명세에 없어 장비 규칙(상인가 × 50%)을 그대로 쓴다.
        public const float MerchantMonsterBuybackRate = 0.5f;
        // 하루 1분 테스트 설정에서 3게임시간은 실제 약 11초라, 거래 창이 열려 있는 동안은 시계를 멈춘다.
        // 하루 5분으로 돌아가면 false로 두고 체류 시간 압박을 그대로 주는 것을 검토.
        public const bool MerchantWindowPausesClock = true;

        // 방 구매 (4.1 · 10.2): 첫 번째 · 두 번째 추가 방 가격. v3.2 검토 숫자 120 / 160 (2026-11-29 사용자 선택).
        // 2026-11-30: 구매 열림. 산 방(_2 · _3 그림)은 방마다 몬스터 · 함정이 따로이고, 침입하면 가진 방을 1번부터 차례로 지나가는 연속 전투.
        public static readonly int[] RoomBuyPrices = { 120, 160 };

        // 몬스터 수 (2026-12-02): 방마다 최대 9마리, 전체 최대 27마리(방 3개 × 9). 방이 1개면 사실상 9마리.
        public const int MaxMonstersPerRoom = 9;
        public const int MaxMonstersTotal = 27;
        public static readonly bool RoomPurchaseEnabled = true;

        // QA용: 새 게임에 오크·웨어울프를 1마리씩 더 넣는다. 상인(몬스터 구매)이 들어오기 전까지 확인용.
        // 출시 빌드에서는 false.
        public static bool BetaQaStarterRoster = false;
    }
}
