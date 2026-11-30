using System.Collections.Generic;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 침입 용사 파티 생성 (9.4 · 9.5). 후보 전수 나열(가지치기) → 필터 → 추첨.
    /// - 목표: 06:00 '방어 전투가치' ±50 (2026-11-27 결정). 없으면 가장 가까운 후보.
    /// - HeroValue = 직업 기본가치 + 50 × (HP·ATK·ASPD 강화 횟수) + AI 누적 가치(50/125/225/350).
    /// - 강화 분배: 스탯 강화는 상한(4)에 닿지 않은 스탯 중 동일 확률로 고른다(9.5 최신, '낮은 것 우선' 폐지).
    /// - 직업: 부족한 역할 우선 → 서로 다른 직업 min(인원, 직업 수)개는 반드시 포함, 이후 중복 허용.
    /// - 구성원 간 강화 총횟수(스탯+AI) 격차 ≤ 4 (평균 강화 단계 격차 ≤ 1).
    /// - 추첨: 인원수를 먼저 균등 추첨 → 그 인원 안에서 균등 추첨('인원 증가 vs 개체 강화' 변주).
    /// - Beta 1.01은 AI 2단계까지 구현 → maxAiLevel = BalanceConfig.MaxHeroAiLevel.
    /// </summary>
    public static class PartyGenerator
    {
        const int StatKinds = 3;
        const int MaxSpread = BalanceConfig.HeroUpgradeStatCount;

        /// <summary>한 용사의 강화 조합 (스탯 강화 합 s, AI 단계 k).</summary>
        struct Option
        {
            public int Stats;
            public int Ai;
            public int Value;
        }

        sealed class Choice
        {
            public string[] Jobs;
            public Option[] Options;
            public int Value;
        }

        sealed class Search
        {
            public int Target;
            public GameRng Rng;
            public string[] Jobs;
            public Option[][] OptionsByHero;
            public int[] Picked;
            public Choice Chosen;
            public int Count;
            public Choice Nearest;
            public int NearestDiff = int.MaxValue;
        }

        public static HeroPartyState Generate(int targetValue, GameRng rng)
        {
            return Generate(targetValue, rng, GameDefs.BetaHeroJobs, BalanceConfig.MaxHeroAiLevel);
        }

        public static HeroPartyState Generate(int targetValue, GameRng rng, string[] jobPool, int maxAiLevel)
        {
            if (maxAiLevel < 0)
                maxAiLevel = 0;
            if (maxAiLevel > 4)
                maxAiLevel = 4;

            int maxSize = BalanceConfig.MaxPartySize;
            var chosenBySize = new Choice[maxSize + 1];
            var countBySize = new int[maxSize + 1];
            Choice nearest = null;
            int nearestDiff = int.MaxValue;

            for (int n = 1; n <= maxSize; n++)
            {
                var multisets = JobMultisets(jobPool, n);
                var search = new Search();
                search.Target = targetValue;
                search.Rng = rng;
                search.Picked = new int[n];

                for (int m = 0; m < multisets.Count; m++)
                {
                    search.Jobs = multisets[m];
                    search.OptionsByHero = new Option[n][];
                    for (int i = 0; i < n; i++)
                        search.OptionsByHero[i] = OptionsFor(search.Jobs[i], maxAiLevel);
                    Enumerate(search, 0, 0);
                }

                chosenBySize[n] = search.Chosen;
                countBySize[n] = search.Count;
                if (search.Nearest != null && search.NearestDiff < nearestDiff)
                {
                    nearest = search.Nearest;
                    nearestDiff = search.NearestDiff;
                }
            }

            var sizes = new List<int>();
            for (int n = 1; n <= maxSize; n++)
            {
                if (countBySize[n] > 0)
                    sizes.Add(n);
            }

            Choice chosen = sizes.Count > 0 ? chosenBySize[sizes[rng.Range(0, sizes.Count)]] : nearest;
            if (chosen == null)
                chosen = Extreme(jobPool, maxAiLevel, targetValue);
            return Build(chosen, targetValue, rng);
        }

        /// <summary>직업별 가능한 (스탯 합, AI) 조합을 가치 오름차순으로.</summary>
        static Option[] OptionsFor(string jobId, int maxAiLevel)
        {
            var def = GameDefs.GetHero(jobId);
            int baseValue = def != null ? def.BaseValue : 0;
            int maxStats = StatKinds * BalanceConfig.MaxHeroStatLevel;
            var list = new List<Option>();
            for (int s = 0; s <= maxStats; s++)
            {
                for (int k = 0; k <= maxAiLevel; k++)
                {
                    list.Add(new Option
                    {
                        Stats = s,
                        Ai = k,
                        Value = baseValue + s * BalanceConfig.HeroStatStepValue + GameDefs.HeroAiCumulativeValue(k)
                    });
                }
            }

            list.Sort((a, b) => a.Value != b.Value ? a.Value.CompareTo(b.Value) : (a.Stats + a.Ai).CompareTo(b.Stats + b.Ai));
            return list.ToArray();
        }

        static void Enumerate(Search s, int index, int partial)
        {
            int n = s.Picked.Length;
            if (index == n)
            {
                Evaluate(s, partial);
                return;
            }

            // 가지치기: 남은 용사를 최소/최대로 채워도 목표 ±오차에 못 들면 더 보지 않는다.
            // (가장 가까운 후보를 놓치지 않도록 범위를 목표의 오차 2배까지 넓혀 둔다)
            int restMin = 0;
            int restMax = 0;
            for (int i = index + 1; i < n; i++)
            {
                var rest = s.OptionsByHero[i];
                restMin += rest[0].Value;
                restMax += rest[rest.Length - 1].Value;
            }

            var options = s.OptionsByHero[index];
            // 같은 직업끼리는 순서만 다른 중복 조합을 건너뛴다
            bool sameAsPrev = index > 0 && s.Jobs[index] == s.Jobs[index - 1];
            int start = sameAsPrev ? s.Picked[index - 1] : 0;
            int slack = BalanceConfig.PartyValueTolerance * 2;
            int high = s.Target + slack;
            int low = s.Target - slack;
            for (int o = start; o < options.Length; o++)
            {
                int value = partial + options[o].Value;
                if (value + restMin > high)
                    break;   // 오름차순이므로 뒤는 모두 초과
                if (value + restMax < low)
                    continue;
                s.Picked[index] = o;
                Enumerate(s, index + 1, value);
            }
        }

        static void Evaluate(Search s, int value)
        {
            int n = s.Picked.Length;
            int minT = int.MaxValue;
            int maxT = int.MinValue;
            for (int i = 0; i < n; i++)
            {
                var opt = s.OptionsByHero[i][s.Picked[i]];
                int t = opt.Stats + opt.Ai;
                if (t < minT)
                    minT = t;
                if (t > maxT)
                    maxT = t;
            }

            if (maxT - minT > MaxSpread)
                return;

            int diff = value > s.Target ? value - s.Target : s.Target - value;
            if (diff < s.NearestDiff)
            {
                s.NearestDiff = diff;
                s.Nearest = Snapshot(s, value);
            }

            if (diff > BalanceConfig.PartyValueTolerance)
                return;

            s.Count++;
            if (s.Rng.Range(0, s.Count) == 0)
                s.Chosen = Snapshot(s, value);
        }

        static Choice Snapshot(Search s, int value)
        {
            int n = s.Picked.Length;
            var c = new Choice();
            c.Jobs = (string[])s.Jobs.Clone();
            c.Options = new Option[n];
            for (int i = 0; i < n; i++)
                c.Options[i] = s.OptionsByHero[i][s.Picked[i]];
            c.Value = value;
            return c;
        }

        /// <summary>인원 size의 직업 조합(중복 조합). 서로 다른 직업이 min(size, 직업 수)개 이상이어야 한다.</summary>
        static List<string[]> JobMultisets(string[] pool, int size)
        {
            var result = new List<string[]>();
            if (pool == null || pool.Length == 0)
                return result;

            var indices = new int[size];
            Fill(pool, indices, 0, 0, result);
            return result;
        }

        static void Fill(string[] pool, int[] indices, int position, int start, List<string[]> result)
        {
            if (position == indices.Length)
            {
                int need = indices.Length < pool.Length ? indices.Length : pool.Length;
                int distinct = 0;
                for (int i = 0; i < indices.Length; i++)
                {
                    if (i == 0 || indices[i] != indices[i - 1])
                        distinct++;
                }

                if (distinct < need)
                    return;

                var jobs = new string[indices.Length];
                for (int i = 0; i < indices.Length; i++)
                    jobs[i] = pool[indices[i]];
                result.Add(jobs);
                return;
            }

            for (int i = start; i < pool.Length; i++)
            {
                indices[position] = i;
                Fill(pool, indices, position + 1, i, result);
            }
        }

        /// <summary>목표가 범위를 완전히 벗어날 때: 목표가 크면 최대 파티, 작으면 강화 없는 1인.</summary>
        static Choice Extreme(string[] jobPool, int maxAiLevel, int target)
        {
            if (jobPool == null || jobPool.Length == 0)
                return null;

            bool high = target > 0;
            int n = high ? BalanceConfig.MaxPartySize : 1;
            var c = new Choice();
            c.Jobs = new string[n];
            c.Options = new Option[n];
            for (int i = 0; i < n; i++)
            {
                c.Jobs[i] = jobPool[i % jobPool.Length];
                var opts = OptionsFor(c.Jobs[i], maxAiLevel);
                c.Options[i] = high ? opts[opts.Length - 1] : opts[0];
                c.Value += c.Options[i].Value;
            }

            return c;
        }

        static HeroPartyState Build(Choice choice, int target, GameRng rng)
        {
            var party = new HeroPartyState();
            party.targetValue = target;
            if (choice == null)
                return party;

            var candidates = new List<int>(StatKinds);
            for (int i = 0; i < choice.Jobs.Length; i++)
            {
                // levels: 0 HP / 1 공격력 / 2 공격속도 — 상한에 닿지 않은 스탯 중 동일 확률
                var levels = new int[StatKinds];
                for (int step = 0; step < choice.Options[i].Stats; step++)
                {
                    candidates.Clear();
                    for (int k = 0; k < StatKinds; k++)
                    {
                        if (levels[k] < BalanceConfig.MaxHeroStatLevel)
                            candidates.Add(k);
                    }

                    if (candidates.Count == 0)
                        break;
                    levels[candidates[rng.Range(0, candidates.Count)]]++;
                }

                var hero = new HeroState();
                hero.jobId = choice.Jobs[i];
                hero.hpLevel = levels[0];
                hero.atkLevel = levels[1];
                hero.asLevel = levels[2];
                hero.aiLevel = choice.Options[i].Ai;
                party.heroes.Add(hero);
                party.totalValue += hero.Value();
            }

            return party;
        }
    }
}
