namespace ManagerOfDungeon
{
    /// <summary>
    /// 유대감 규칙 (2026-11-10 개정).
    /// - 최대 레벨 제한 없음. 필요 EXP 70 / 80 / 100 / 160 / 210 / 280 / 370 / 480 / 610 …
    /// - HP·공격력 누적 보너스 (7.2): HP 12% · ATK 6%에 점근, Lv.2 = HP +1% · ATK +0.5%
    /// - 전투 사망 −10 (레벨 하락 없음, 현재 레벨 EXP 최소 0)
    /// - 방어 성공 시 전투 참여 몬스터 각각 +30
    /// - 교감하지 않은 날 감소 없음
    /// </summary>
    public static class BondRules
    {
        public const int MinLevel = 1;
        /// <summary>사실상 무제한(안전 상한).</summary>
        public const int MaxLevel = 999;
        public const int TalkExp = 5;
        public const int WorryExp = 20;
        public const int GiftExp = 10;
        public const int DeathExpPenalty = 10;
        public const int DefenseWinExp = 30;
        public const int GiftBonusTalksMax = 1;
        public const int TalksPerDay = 1;
        // 2026-12-02: 해결 직후 0% → 정시마다 +3%p (첫 판정 3%, 다음 6% …), 최대 99%
        public const int WorryChanceStepPercent = 3;
        public const int WorryChanceMaxPercent = 99;
        public const int MemoryKeepCount = 8;
        public const int MeleeFocusFireLevel = 2;

        /// <summary>HP_bonus(L) = 0.12 × [1 − (11/12)^(L−1)] (7.2).</summary>
        public static float HpBonus(int level)
        {
            return Bonus(BalanceConfig.BondHpBonusMax, level);
        }

        /// <summary>ATK_bonus(L) = 0.06 × [1 − (11/12)^(L−1)] (7.2).</summary>
        public static float AtkBonus(int level)
        {
            return Bonus(BalanceConfig.BondAtkBonusMax, level);
        }

        static float Bonus(float max, int level)
        {
            int steps = level - MinLevel;
            if (steps <= 0)
                return 0f;
            return max * (1f - (float)System.Math.Pow(BalanceConfig.BondBonusRatio, steps));
        }

        /// <summary>Lv.1→2부터 Lv.9→10까지 확정값.</summary>
        static readonly int[] ExpTable = { 70, 80, 100, 160, 210, 280, 370, 480, 610 };

        /// <summary>
        /// level → level+1 에 필요한 EXP.
        /// [결정 필요] 610 이후는 기획서에 '…'만 있어, 증가폭이 20씩 커지는 기존 흐름으로 이어 붙였다
        /// (610 → 760 → 930 → 1120 …).
        /// </summary>
        public static int ExpToNextLevel(int level)
        {
            if (level < MinLevel || level >= MaxLevel)
                return 0;

            int index = level - MinLevel;
            if (index < ExpTable.Length)
                return ExpTable[index];

            int value = ExpTable[ExpTable.Length - 1];
            int step = ExpTable[ExpTable.Length - 1] - ExpTable[ExpTable.Length - 2];
            for (int i = ExpTable.Length; i <= index; i++)
            {
                step += 20;
                value += step;
            }

            return value;
        }
    }
}
