using System.Collections.Generic;

namespace ManagerOfDungeon
{
    /// <summary>생활 씬과 전투 씬이 함께 쓰는 하루 진행 규칙.</summary>
    public static class DailyRules
    {
        static readonly List<string> TopicPool = new List<string>();

        /// <summary>
        /// 정시마다 몬스터 고민 발생 판정. 새로 고민이 생긴 몬스터마다 onWorry를 부른다.
        /// 주제 (2026-12-02, 기획 v3.2 6.4 · 시스템 10): 고민 5종 중 지금 생길 수 있는 것에서 같은 확률로 무작위.
        /// WORRY_02 · 03(친해지고 싶다 · 다퉜다)은 다른 몬스터가 있어야 생긴다.
        /// </summary>
        // 2026-12-08: 고민이 정해지면 바로 띄우지 않고 LLM 고민 대사를 먼저 받는다(WorryPrefetch).
        // 대사가 준비되면 WorryPrefetch.Poll이 고민을 띄운다(hasWorry · 편지). 그래서 여기서는 콜백이 없다.
        public static void RollHourlyWorries(GameState state, CommunionService communion)
        {
            int others = state.monsters.Count - 1;
            for (int i = 0; i < state.monsters.Count; i++)
            {
                var m = state.monsters[i];
                if (m.hasWorry)
                {
                    // 다른 몬스터가 모두 떠나 더는 성립하지 않는 고민(친해지고 싶다 · 다퉜다)은 거둔다
                    if (!WorryCatalog.CanOccur(m.worryTopicId, others))
                    {
                        m.hasWorry = false;
                        m.worryTopicId = string.Empty;
                    }
                    continue;
                }

                // [임시] 파밍 원정 중에는 고민이 생기지 않는다 (교감할 수 없으므로)
                if (FarmingService.IsAway(state, m))
                    continue;

                // 고민 대사를 받는 중이면 다시 판정하지 않는다
                if (WorryPrefetch.IsPreparing(m))
                    continue;

                communion.TickWorryHour(m.id);
                if (!state.rng.Percent(m.worryChance))
                    continue;

                string topic = PickTopic(state, others);
                if (string.IsNullOrEmpty(topic))
                    continue;

                WorryPrefetch.Begin(state, communion, m, topic);
            }
        }

        /// <summary>지금 생길 수 있는 고민 주제 중 하나를 같은 확률로 고른다.</summary>
        static string PickTopic(GameState state, int otherMonsterCount)
        {
            TopicPool.Clear();
            var all = WorryCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (WorryCatalog.CanOccur(all[i].Id, otherMonsterCount))
                    TopicPool.Add(all[i].Id);
            }
            if (TopicPool.Count == 0)
                return null;
            return TopicPool[state.rng.Range(0, TopicPool.Count)];
        }

        /// <summary>
        /// 고민 소멸 (시스템 10 '유지'): 고민은 하루 동안만 유지되고, 밤에 잠들 때(날이 바뀔 때) · 용사가 침입할 때 사라진다.
        /// 사라진 몬스터는 고민 확률도 0%부터 다시 오른다. 사라진 수를 돌려준다.
        /// 운영 기록에는 남기지 않는다(운영 기록은 용사 침입 · 상인 방문만).
        /// </summary>
        public static int ClearAllWorries(GameState state)
        {
            WorryPrefetch.CancelAll();   // 대사를 받는 중이던 고민도 함께 사라진다
            if (state == null)
                return 0;
            int cleared = 0;
            for (int i = 0; i < state.monsters.Count; i++)
            {
                var m = state.monsters[i];
                if (m == null || !m.hasWorry)
                    continue;
                m.hasWorry = false;
                m.worryTopicId = string.Empty;
                m.worryChance = 0;
                cleared++;
            }
            GameEventLog.PruneResolved(state);
            return cleared;
        }
    }
}
