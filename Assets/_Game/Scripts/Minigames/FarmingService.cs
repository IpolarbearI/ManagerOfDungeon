using System.Collections.Generic;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 몬스터 파밍 (미니게임_파밍 기획서 v1.2 §5 · §6, 음식시스템 §4).
    /// [확정] 던전 전체 하루 1마리 · 06:00~12:00 출발 · 당일 20:00 귀환 · 성공 80% · 성공 시 100솔 + 음식 1개(50%) / 2개(50%) ·
    ///        음식 20종 균등 · 중복 허용 · 실패 시 0 · 항상 살아 돌아옴 · 원정 중 방어전 불참 · 음식 보관 50개 초과분은 솔로 자동 변환
    /// [임시] 출발 가능 = 06:00 이상 12:00 미만 · 원정 중 교감 불가 · 원정 중 고민 안 생김 · 원정 중인 몬스터는 팔거나 추방할 수 없음 ·
    ///        결과는 20:00에 판정(출발할 때 정하지 않음) · 초과 음식 변환 단가 = 음식 구매가 50% 버림(지금 구매가 0 → 0솔)
    /// </summary>
    public static class FarmingService
    {
        public const float DepartFromMinute = 6 * 60f;
        public const float DepartUntilMinute = 12 * 60f;
        public const float ReturnMinute = 20 * 60f;
        public const int SuccessPercent = 80;
        public const int SuccessSol = 100;
        public const int TwoFoodPercent = 50;

        public const int StatusNone = 0;
        public const int StatusAway = 1;
        public const int StatusReturned = 2;

        public sealed class Result
        {
            public string MonsterName = string.Empty;
            public bool Success;
            public int Sol;
            public readonly List<string> Foods = new List<string>();      // 보관함에 들어간 음식
            public readonly List<string> Overflow = new List<string>();   // 보관함이 가득 차 솔로 바뀐 음식
            public int OverflowSol;
        }

        static FarmingState F(GameState state)
        {
            if (state.farming == null)
                state.farming = new FarmingState();
            return state.farming;
        }

        public static bool IsAway(GameState state, MonsterState monster)
        {
            if (state == null || monster == null || state.farming == null)
                return false;
            return state.farming.status == StatusAway && state.farming.monsterId == monster.id;
        }

        public static MonsterState AwayMonster(GameState state)
        {
            if (state == null || state.farming == null || state.farming.status != StatusAway)
                return null;
            return state.FindMonster(state.farming.monsterId);
        }

        /// <summary>오늘 이미 보냈나 (원정 중이거나 이미 돌아옴).</summary>
        public static bool DispatchedToday(GameState state)
        {
            return state != null && state.farming != null && state.farming.status != StatusNone && state.farming.day == state.day;
        }

        public static bool InDepartWindow(GameState state)
        {
            return state != null && state.clockMinutes >= DepartFromMinute && state.clockMinutes < DepartUntilMinute;
        }

        /// <summary>지금 누군가를 보낼 수 있나 (몬스터와 무관한 조건).</summary>
        public static bool CanDispatchNow(GameState state, out string reason)
        {
            reason = string.Empty;
            if (state == null)
                return false;
            if (AwayMonster(state) != null)
            {
                reason = $"{AwayMonster(state).name} 원정 중 · {GameClock.Format(ReturnMinute)} 귀환";
                return false;
            }
            if (DispatchedToday(state))
            {
                reason = "오늘은 이미 파견했습니다 · 내일 06:00부터 다시 보낼 수 있습니다";
                return false;
            }
            if (!InDepartWindow(state))
            {
                reason = $"출발은 {GameClock.Format(DepartFromMinute)}~{GameClock.Format(DepartUntilMinute)}에만 할 수 있습니다";
                return false;
            }
            return true;
        }

        public static bool Dispatch(GameState state, string monsterId, out string message)
        {
            message = string.Empty;
            if (!CanDispatchNow(state, out message))
                return false;
            var monster = state.FindMonster(monsterId);
            if (monster == null)
            {
                message = "몬스터를 찾을 수 없습니다.";
                return false;
            }

            var f = F(state);
            f.status = StatusAway;
            f.day = state.day;
            f.monsterId = monster.id;
            f.monsterName = monster.name;
            f.departMinute = state.clockMinutes;
            f.resultShown = true;
            message = $"{Josa.Eul(monster.name)} 파밍에 보냈습니다 · {GameClock.Format(ReturnMinute)} 귀환";
            return true;
        }

        /// <summary>귀환 시각(20:00)이 됐거나 날이 바뀌었으면 돌아온다.</summary>
        public static bool ShouldReturn(GameState state)
        {
            if (state == null || state.farming == null || state.farming.status != StatusAway)
                return false;
            return state.day > state.farming.day || state.clockMinutes >= ReturnMinute;
        }

        /// <summary>
        /// 귀환 처리 1회: 성공 판정 → 솔 · 음식 지급(보관 초과분은 솔 변환) → 결과를 저장(결과 창용).
        /// 몬스터가 그사이 사라졌어도 결과는 지급한다.
        /// </summary>
        public static Result Return(GameState state)
        {
            if (!ShouldReturn(state))
                return null;
            var f = F(state);
            var result = new Result { MonsterName = f.monsterName ?? string.Empty };

            result.Success = state.rng.Percent(SuccessPercent);
            if (result.Success)
            {
                result.Sol = SuccessSol;
                int count = state.rng.Percent(TwoFoodPercent) ? 2 : 1;
                var all = FoodCatalog.All;
                for (int i = 0; i < count; i++)
                {
                    var food = all[state.rng.Range(0, all.Count)];
                    if (FoodService.Add(state, food.Id, 1) == 0)
                    {
                        result.Foods.Add(food.Id);
                    }
                    else
                    {
                        result.Overflow.Add(food.Id);
                        result.OverflowSol += OverflowValue(food);
                    }
                }
                state.sol += result.Sol + result.OverflowSol;
            }

            f.status = StatusReturned;
            f.lastSuccess = result.Success;
            f.lastSol = result.Sol;
            f.lastOverflowSol = result.OverflowSol;
            f.lastFoods = new List<string>(result.Foods);
            f.lastOverflow = new List<string>(result.Overflow);
            f.resultShown = false;
            return result;
        }

        /// <summary>보관함이 가득 차 솔로 바꿀 때 한 개 값 (제안: 상인 재판매가 = 구매가 50% 버림). 구매가 미정 → 지금 0.</summary>
        public static int OverflowValue(FoodDef food)
        {
            return food != null ? food.BuyPrice / 2 : 0;
        }

        /// <summary>아직 보여 주지 않은 귀환 결과 (설계 씬에서 귀환했으면 생활 화면으로 돌아올 때 띄운다).</summary>
        public static Result PendingResult(GameState state)
        {
            if (state == null || state.farming == null || state.farming.status != StatusReturned || state.farming.resultShown)
                return null;
            var f = state.farming;
            var result = new Result
            {
                MonsterName = f.monsterName ?? string.Empty,
                Success = f.lastSuccess,
                Sol = f.lastSol,
                OverflowSol = f.lastOverflowSol
            };
            if (f.lastFoods != null) result.Foods.AddRange(f.lastFoods);
            if (f.lastOverflow != null) result.Overflow.AddRange(f.lastOverflow);
            return result;
        }

        public static void MarkResultShown(GameState state)
        {
            if (state != null && state.farming != null)
                state.farming.resultShown = true;
        }

        public static void Repair(GameState state)
        {
            if (state == null)
                return;
            var f = F(state);
            if (f.lastFoods == null) f.lastFoods = new List<string>();
            if (f.lastOverflow == null) f.lastOverflow = new List<string>();
            // 원정 중인 몬스터가 없어졌으면(예전 저장 등) 그냥 돌아온 것으로 본다
            if (f.status == StatusAway && state.FindMonster(f.monsterId) == null)
            {
                f.status = StatusReturned;
                f.resultShown = true;
            }
        }
    }
}
