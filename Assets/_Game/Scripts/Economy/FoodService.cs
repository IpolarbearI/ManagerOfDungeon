using System;
using System.Collections.Generic;

namespace ManagerOfDungeon
{
    /// <summary>선물 후 몬스터 표정 (음식시스템 §2). EXP와 따로 판정한다.</summary>
    public enum FoodMood
    {
        Normal,
        Happy,
        Sad
    }

    /// <summary>음식 선물 판정 결과. Evaluate는 아무것도 바꾸지 않고, Commit이 실제로 반영한다.</summary>
    public sealed class FoodGiftResult
    {
        public bool Ok;
        public string Error = string.Empty;
        public string FoodId = string.Empty;
        /// <summary>선호도 S (0~100, 소수)</summary>
        public float Preference;
        /// <summary>취향 보너스 +3 / +2 / +1 / 0</summary>
        public int Bonus;
        /// <summary>최종 EXP = 기본 +10 + 취향 보너스</summary>
        public int Exp;
        public FoodMood Mood;
        /// <summary>이번 선물로 이 몬스터의 선호 음식이 새로 공개되었다 (S ≥ 50).</summary>
        public bool NewlyDiscovered;

        public static FoodGiftResult Fail(string error) => new FoodGiftResult { Ok = false, Error = error ?? string.Empty };
    }

    /// <summary>
    /// 음식 보유 · 몬스터 취향 · 음식 선물 (음식시스템_확정기획 2026-12-02).
    /// - 보유: 종류와 관계없이 합계 최대 50개 (GameState.foods)
    /// - 취향: 몬스터마다 단 · 신 · 쓴 · 짠 0~10, 처음 필요할 때 만들어 저장 (같은 종족도 다름)
    /// - 선호도 S = 100 − 2.5 × (네 맛 차이의 절댓값 합), 0~100
    /// - 선물: 몬스터당 게임일 하루 1회, 정상 완료 시 음식 1개 소비 + EXP (10 + 보너스)
    /// EXP 지급은 교감(대화) 정상 완료 쪽에서 한다 — 이 서비스는 결과 값만 준다.
    /// </summary>
    public static class FoodService
    {
        public const int MaxFoodHeld = 50;
        public const int TasteMax = 10;
        public const float PreferenceStep = 2.5f;

        public const float HappyThreshold = 90f;
        public const float Bonus2Threshold = 75f;
        public const float DiscoverThreshold = 50f;
        public const float SadBelow = 25f;

        // ───────────── 보유 ─────────────

        /// <summary>보유 음식 합계.</summary>
        public static int TotalCount(GameState state)
        {
            if (state == null || state.foods == null)
                return 0;
            int total = 0;
            for (int i = 0; i < state.foods.Count; i++)
            {
                if (state.foods[i] != null && state.foods[i].count > 0)
                    total += state.foods[i].count;
            }
            return total;
        }

        public static int CountOf(GameState state, string foodId)
        {
            var stack = Find(state, foodId);
            return stack != null ? stack.count : 0;
        }

        public static int FreeSpace(GameState state) => Math.Max(0, MaxFoodHeld - TotalCount(state));

        /// <summary>
        /// 음식을 넣는다. 50개 상한을 넘는 몫은 넣지 않고 그 개수를 돌려준다(초과분).
        /// 초과분 → 솔 자동 변환은 변환 단가가 정해지면 호출하는 쪽(파밍 등)에서 처리한다.
        /// </summary>
        public static int Add(GameState state, string foodId, int amount = 1)
        {
            if (state == null || amount <= 0 || !FoodCatalog.IsFood(foodId))
                return Math.Max(0, amount);
            EnsureList(state);

            int stored = Math.Min(amount, FreeSpace(state));
            if (stored > 0)
            {
                var stack = Find(state, foodId);
                if (stack == null)
                {
                    stack = new FoodStack { id = foodId, count = 0 };
                    state.foods.Add(stack);
                    SortStacks(state);
                }
                stack.count += stored;
            }
            return amount - stored;
        }

        /// <summary>음식 1개(또는 amount개)를 뺀다. 모자라면 아무것도 빼지 않고 false.</summary>
        public static bool Remove(GameState state, string foodId, int amount = 1)
        {
            var stack = Find(state, foodId);
            if (stack == null || amount <= 0 || stack.count < amount)
                return false;
            stack.count -= amount;
            if (stack.count <= 0)
                state.foods.Remove(stack);
            return true;
        }

        /// <summary>보유 음식 자산가치 합 (종류별 수치 미확정 → 지금은 모두 0).</summary>
        public static int AssetValue(GameState state)
        {
            if (state == null || state.foods == null)
                return 0;
            int total = 0;
            for (int i = 0; i < state.foods.Count; i++)
            {
                var stack = state.foods[i];
                var def = stack != null ? FoodCatalog.Get(stack.id) : null;
                if (def != null && stack.count > 0)
                    total += def.AssetValue * stack.count;
            }
            return total;
        }

        static FoodStack Find(GameState state, string foodId)
        {
            if (state == null || state.foods == null || string.IsNullOrEmpty(foodId))
                return null;
            for (int i = 0; i < state.foods.Count; i++)
            {
                if (state.foods[i] != null && state.foods[i].id == foodId)
                    return state.foods[i];
            }
            return null;
        }

        static void EnsureList(GameState state)
        {
            if (state.foods == null)
                state.foods = new List<FoodStack>();
        }

        /// <summary>보관함에서 F001 → F020 순서로 보이도록 정렬.</summary>
        static void SortStacks(GameState state)
        {
            state.foods.Sort((a, b) => string.CompareOrdinal(a != null ? a.id : string.Empty, b != null ? b.id : string.Empty));
        }

        // ───────────── 취향 ─────────────

        /// <summary>
        /// 몬스터 취향이 없으면 만든다: 네 맛 각각 0~10 균등 랜덤 (GameState 난수 → 저장 · 재현).
        /// [임시] 기획서는 '개체별 생성'만 정해 두어 분포는 균등으로 둔다.
        /// </summary>
        public static void EnsureTaste(GameState state, MonsterState monster)
        {
            if (monster == null || monster.tasteSet)
                return;
            var rng = state != null && state.rng != null ? state.rng : new GameRng(Environment.TickCount);
            monster.tasteSweet = rng.Range(0, TasteMax + 1);
            monster.tasteSour = rng.Range(0, TasteMax + 1);
            monster.tasteBitter = rng.Range(0, TasteMax + 1);
            monster.tasteSalty = rng.Range(0, TasteMax + 1);
            monster.tasteSet = true;
        }

        /// <summary>선호도 S = 100 − 2.5 × Σ|음식 맛 − 몬스터 맛|, 0~100.</summary>
        public static float Preference(FoodDef food, MonsterState monster)
        {
            if (food == null || monster == null)
                return 0f;
            int diff = Math.Abs(food.Sweet - monster.tasteSweet)
                + Math.Abs(food.Sour - monster.tasteSour)
                + Math.Abs(food.Bitter - monster.tasteBitter)
                + Math.Abs(food.Salty - monster.tasteSalty);
            float s = 100f - PreferenceStep * diff;
            return s < 0f ? 0f : s > 100f ? 100f : s;
        }

        /// <summary>취향 보너스: 90↑ +3 / 75↑ +2 / 50↑ +1 / 그 아래 0.</summary>
        public static int BonusFor(float preference)
        {
            if (preference >= HappyThreshold) return 3;
            if (preference >= Bonus2Threshold) return 2;
            if (preference >= DiscoverThreshold) return 1;
            return 0;
        }

        /// <summary>표정: 90↑ 기쁨 / 25 미만 울상 / 그 사이 일반.</summary>
        public static FoodMood MoodFor(float preference)
        {
            if (preference >= HappyThreshold) return FoodMood.Happy;
            if (preference < SadBelow) return FoodMood.Sad;
            return FoodMood.Normal;
        }

        /// <summary>이 몬스터의 공개된 선호 음식인가 (선물해 본 음식 중 S ≥ 50).</summary>
        public static bool IsDiscovered(MonsterState monster, string foodId)
        {
            return monster != null && monster.likedFoods != null && monster.likedFoods.Contains(foodId);
        }

        // ───────────── 선물 ─────────────

        /// <summary>오늘 이 몬스터에게 음식을 줄 수 있나 (몬스터당 게임일 하루 1회).</summary>
        public static bool CanGiftToday(GameState state, MonsterState monster)
        {
            return state != null && monster != null && monster.foodGiftDay != state.day;
        }

        /// <summary>선물 판정만 한다(아무것도 바꾸지 않음). 대화 시작 전에 EXP · 표정을 미리 알 때 쓴다.</summary>
        public static FoodGiftResult Evaluate(GameState state, MonsterState monster, string foodId)
        {
            if (state == null || monster == null)
                return FoodGiftResult.Fail("선물 대상이 없습니다.");
            var food = FoodCatalog.Get(foodId);
            if (food == null)
                return FoodGiftResult.Fail("알 수 없는 음식입니다.");
            if (!CanGiftToday(state, monster))
                return FoodGiftResult.Fail("오늘은 이미 음식을 선물했습니다.");
            if (CountOf(state, foodId) <= 0)
                return FoodGiftResult.Fail("보관함에 그 음식이 없습니다.");

            EnsureTaste(state, monster);
            float s = Preference(food, monster);
            int bonus = BonusFor(s);
            return new FoodGiftResult
            {
                Ok = true,
                FoodId = foodId,
                Preference = s,
                Bonus = bonus,
                Exp = BondRules.GiftExp + bonus,
                Mood = MoodFor(s),
                NewlyDiscovered = s >= DiscoverThreshold && !IsDiscovered(monster, foodId)
            };
        }

        /// <summary>
        /// 선물이 정상 완료되었을 때 1회 호출 (§5 ④ · ⑥ · ⑦): 음식 1개 소비 · 선호 음식 기록 · 오늘 선물 완료 표시.
        /// EXP는 돌려준 결과의 Exp를 교감 정산에서 지급한다.
        /// </summary>
        public static FoodGiftResult Commit(GameState state, MonsterState monster, string foodId)
        {
            var result = Evaluate(state, monster, foodId);
            if (!result.Ok)
                return result;

            Remove(state, foodId);
            if (result.Preference >= DiscoverThreshold)
            {
                if (monster.likedFoods == null)
                    monster.likedFoods = new List<string>();
                if (!monster.likedFoods.Contains(foodId))
                    monster.likedFoods.Add(foodId);
            }
            monster.foodGiftDay = state.day;
            return result;
        }

        // ───────────── 저장 보정 ─────────────

        /// <summary>예전 저장(음식 필드 없음)을 불러올 때 빈 목록을 채운다.</summary>
        public static void Repair(GameState state)
        {
            if (state == null)
                return;
            EnsureList(state);
            state.foods.RemoveAll(s => s == null || s.count <= 0 || !FoodCatalog.IsFood(s.id));
            for (int i = 0; i < state.monsters.Count; i++)
            {
                var m = state.monsters[i];
                if (m != null && m.likedFoods == null)
                    m.likedFoods = new List<string>();
            }
        }
    }
}
