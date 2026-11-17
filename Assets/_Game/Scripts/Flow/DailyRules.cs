namespace ManagerOfDungeon
{
    /// <summary>생활 씬과 전투 씬이 함께 쓰는 하루 진행 규칙.</summary>
    public static class DailyRules
    {
        /// <summary>정시마다 몬스터 고민 발생 판정. 새로 고민이 생긴 몬스터마다 onWorry를 부른다.</summary>
        public static void RollHourlyWorries(GameState state, CommunionService communion, System.Action<MonsterState> onWorry)
        {
            for (int i = 0; i < state.monsters.Count; i++)
            {
                var m = state.monsters[i];
                if (m.hasWorry)
                    continue;

                communion.TickWorryHour(m.id);
                string topic = BalanceConfig.AlphaWorryTopic;
                if (!communion.CanWorry(topic, state.monsters.Count - 1))
                    continue;
                if (!state.rng.Percent(m.worryChance))
                    continue;

                m.hasWorry = true;
                m.worryTopicId = topic;
                state.AddLog($"{m.name}에게 고민이 생겼다.");
                onWorry?.Invoke(m);
            }
        }
    }
}
