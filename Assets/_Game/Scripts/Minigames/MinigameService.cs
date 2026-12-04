namespace ManagerOfDungeon
{
    public enum MinigameKind
    {
        CoinDig,
        RuneDecode
    }

    /// <summary>
    /// 미니게임 하루 이용 · 보상 (미니게임_파밍 기획서 v1.2 §2 · §3).
    /// - 코인 발굴: 게임일 하루 1회. 판이 끝났을 때(코인 모두 발견 · 지반 붕괴)만 1회로 센다.
    ///   중도에 그만두면 횟수를 쓰지 않고 보상도 없다.
    /// - 플레이 중 시간 정지는 GameDirector가 한다(_popupOpen).
    /// - 던전 테스트 판(GameSession.TestMode)에서는 횟수 제한 없이 할 수 있다.
    /// </summary>
    public static class MinigameService
    {
        public const int CoinDigPerDay = 1;

        static MinigameState M(GameState state)
        {
            if (state.minigame == null)
                state.minigame = new MinigameState();
            return state.minigame;
        }

        public static bool CanCoinDigToday(GameState state)
        {
            if (state == null)
                return false;
            if (GameSession.TestMode)
                return true;
            return M(state).coinDigDay != state.day;
        }

        /// <summary>판이 끝났다: 발견한 코인 솔 지급 + 오늘 이용 처리. 같은 판에서 두 번 부르지 않는다.</summary>
        public static void CompleteCoinDig(GameState state, int sol)
        {
            if (state == null)
                return;
            if (sol > 0)
                state.sol += sol;
            var m = M(state);
            m.coinDigDay = state.day;
            m.coinDigLastSol = sol;
        }

        public static void Repair(GameState state)
        {
            if (state != null && state.minigame == null)
                state.minigame = new MinigameState();
        }
    }
}
