namespace ManagerOfDungeon
{
    public sealed class BondProgress
    {
        public int Level { get; private set; } = BondRules.MinLevel;
        public int Exp { get; private set; }

        public BondProgress()
        {
        }

        /// <summary>저장된 값에서 복원.</summary>
        public BondProgress(int level, int exp)
        {
            Level = level < BondRules.MinLevel ? BondRules.MinLevel : (level > BondRules.MaxLevel ? BondRules.MaxLevel : level);
            Exp = exp < 0 ? 0 : exp;
        }

        public int ExpToNext => BondRules.ExpToNextLevel(Level);

        /// <summary>
        /// 지난 대화를 시작할 때의 레벨 (MonsterState.bondTalkLevel, 0 = 기록 없음). 2026-12-09
        /// 지금 레벨이 이보다 높으면 "그 사이에 가까워졌다" → 이번 대화에서 한 번 표현한다.
        /// </summary>
        public int LastTalkLevel { get; set; }

        /// <summary>지난 대화 이후 새 전투 전략이 열렸는가 (대사에는 전략 이름 대신 각오로만).</summary>
        public bool StrategyUnlockedSinceTalk { get; set; }

        public bool LeveledUpSinceTalk => LastTalkLevel > 0 && Level > LastTalkLevel;

        public bool CanUnlockMeleeFocusFire => Level >= BondRules.MeleeFocusFireLevel;

        public int AddExp(int amount)
        {
            if (amount <= 0)
                return 0;

            int gained = amount;
            Exp += amount;
            while (Level < BondRules.MaxLevel)
            {
                int need = BondRules.ExpToNextLevel(Level);
                if (need <= 0 || Exp < need)
                    break;

                Exp -= need;
                Level++;
            }

            if (Level >= BondRules.MaxLevel)
                Exp = 0;

            return gained;
        }

        public int ApplyDeathPenalty()
        {
            int before = Exp;
            Exp -= BondRules.DeathExpPenalty;
            if (Exp < 0)
                Exp = 0;
            return before - Exp;
        }
    }
}
