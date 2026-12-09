namespace ManagerOfDungeon
{
    /// <summary>
    /// 함정·지형 구매·철거·재설치 (5.5, 10.5 + Beta 결정 2026-11-27).
    /// - 미발동 철거 환불 = 그 설치물에 마지막으로 낸 금액(lastPaidAmount).
    ///   최초 설치분 = 구매가 100%, 재설치 후 철거 = 그때 낸 재설치비(구매가 10%)만.
    /// - 발동한 소모형 함정은 전투 후 실루엣(used)으로 남고, 재설치 비용은 구매가의 10%.
    ///   자동 재설치 ON이면 정산 때 복구하고, 솔이 부족하면 실행하지 않고 실패를 알린다.
    /// - 원령의 한·지뢰는 방당 최대 1개. 벽의 '길 막힘 금지'는 배치 좌표가 필요해 GameDirector가 먼저 검사한다.
    /// </summary>
    public static class TrapService
    {
        /// <summary>지금 보고 있는 방에 이 종류를 더 놓을 수 있는가 (방당 제한, 방마다 따로 센다).</summary>
        public static bool UnderRoomLimit(GameState state, TrapDef def)
        {
            if (state == null || def == null || def.MaxPerRoom <= 0)
                return true;

            int count = 0;
            for (int i = 0; i < state.traps.Count; i++)
            {
                if (state.traps[i].trapId == def.Id && state.RoomOf(state.traps[i]) == state.activeRoom)
                    count++;
            }

            return count < def.MaxPerRoom;
        }

        /// <summary>설치 전 검사(솔·방당 제한). 통과하면 true.</summary>
        public static bool CanBuy(GameState state, string trapId, out string message)
        {
            var def = GameDefs.GetTrap(trapId);
            if (def == null)
            {
                message = "알 수 없는 함정입니다.";
                return false;
            }

            if (!UnderRoomLimit(state, def))
            {
                message = $"{Josa.Eun(def.DisplayName)} 방마다 {def.MaxPerRoom}개까지만 설치할 수 있습니다.";
                return false;
            }

            if (state.sol < def.BuyPrice)
            {
                message = $"솔이 부족합니다. ({def.DisplayName} {def.BuyPrice}솔 · 부족 {def.BuyPrice - state.sol}솔)";
                return false;
            }

            message = string.Empty;
            return true;
        }

        public static bool TryBuy(GameState state, string trapId, float viewportX, float viewportY, out string message)
        {
            return TryBuy(state, trapId, viewportX, viewportY, false, out message);
        }

        /// <summary>vertical: 벽을 세로로 세운다 (벽 말고는 무시).</summary>
        public static bool TryBuy(GameState state, string trapId, float viewportX, float viewportY, bool vertical, out string message)
        {
            if (!CanBuy(state, trapId, out message))
                return false;

            var def = GameDefs.GetTrap(trapId);
            state.sol -= def.BuyPrice;
            var trap = new TrapState();
            trap.id = state.NewId("trap");
            trap.trapId = trapId;
            trap.posX = viewportX;
            trap.posY = viewportY;
            trap.vertical = vertical && trapId == GameDefs.Wall;
            trap.room = state.activeRoom;   // 지금 보고 있는 방에 설치
            trap.used = false;
            trap.autoReinstall = false;
            trap.originalPrice = def.BuyPrice;
            trap.lastPaidAmount = def.BuyPrice;
            state.traps.Add(trap);
            message = $"{def.DisplayName} 설치 (-{def.BuyPrice}솔)";
            return true;
        }

        /// <summary>미발동 상태에서 철거하면 돌려받을 금액.</summary>
        public static int RefundFor(TrapState trap)
        {
            if (trap == null || trap.used)
                return 0;
            return trap.lastPaidAmount > 0 ? trap.lastPaidAmount : 0;
        }

        public static bool TryRemove(GameState state, string trapStateId, out string message)
        {
            var trap = state.FindTrap(trapStateId);
            if (trap == null)
            {
                message = "함정을 찾을 수 없습니다.";
                return false;
            }

            int refund = RefundFor(trap);
            state.sol += refund;
            state.traps.Remove(trap);
            var def = GameDefs.GetTrap(trap.trapId);
            string name = def != null ? def.DisplayName : "함정";
            message = refund > 0 ? $"{name} 철거 (+{refund}솔 환불)" : $"사용된 {name} 흔적을 치웠습니다.";
            return true;
        }

        /// <summary>
        /// 그 방의 함정(지형 제외)을 센다: 개수와 모두 치우면 돌려받을 솔 (2026-12-08 일괄 제거).
        /// </summary>
        public static int CountTrapsInRoom(GameState state, int room, out int refund)
        {
            refund = 0;
            int count = 0;
            if (state == null)
                return 0;
            for (int i = 0; i < state.traps.Count; i++)
            {
                var trap = state.traps[i];
                if (!IsRemovableTrap(state, trap, room))
                    continue;
                count++;
                refund += RefundFor(trap);
            }

            return count;
        }

        /// <summary>
        /// 일괄 제거: 그 방의 함정을 모두 철거한다(벽 · 끈끈이 같은 지형은 그대로).
        /// 환불은 하나씩 철거할 때와 같다 — 미발동 = 마지막으로 낸 금액, 발동한 흔적 = 0.
        /// </summary>
        public static int RemoveAllTrapsInRoom(GameState state, int room, out int refund)
        {
            refund = 0;
            int removed = 0;
            if (state == null)
                return 0;
            for (int i = state.traps.Count - 1; i >= 0; i--)
            {
                var trap = state.traps[i];
                if (!IsRemovableTrap(state, trap, room))
                    continue;
                refund += RefundFor(trap);
                state.traps.RemoveAt(i);
                removed++;
            }

            state.sol += refund;
            return removed;
        }

        static bool IsRemovableTrap(GameState state, TrapState trap, int room)
        {
            if (trap == null || state.RoomOf(trap) != room)
                return false;
            var def = GameDefs.GetTrap(trap.trapId);
            return def == null || !def.Terrain;
        }

        public static bool TryReinstall(GameState state, string trapStateId, out string message)
        {
            var trap = state.FindTrap(trapStateId);
            var def = trap != null ? GameDefs.GetTrap(trap.trapId) : null;
            if (trap == null || def == null)
            {
                message = "함정을 찾을 수 없습니다.";
                return false;
            }

            if (!trap.used)
            {
                message = "이미 작동 가능한 함정입니다.";
                return false;
            }

            int price = def.ReinstallPrice;
            if (state.sol < price)
            {
                message = $"솔이 부족합니다. (재설치 {price}솔 · 부족 {price - state.sol}솔)";
                return false;
            }

            PayReinstall(state, trap, price);
            message = $"{def.DisplayName} 재설치 (-{price}솔)";
            return true;
        }

        public static void ToggleAuto(GameState state, string trapStateId)
        {
            var trap = state.FindTrap(trapStateId);
            if (trap != null)
                trap.autoReinstall = !trap.autoReinstall;
        }

        /// <summary>정산 단계에서 자동 재설치 처리. 복구한 개수를 돌려주고, 솔 부족으로 못 한 개수는 failed.</summary>
        public static int AutoReinstall(GameState state, out int failed)
        {
            int count = 0;
            failed = 0;
            for (int i = 0; i < state.traps.Count; i++)
            {
                var trap = state.traps[i];
                if (!trap.used || !trap.autoReinstall)
                    continue;
                var def = GameDefs.GetTrap(trap.trapId);
                if (def == null)
                    continue;
                if (state.sol < def.ReinstallPrice)
                {
                    failed++;
                    continue;
                }

                PayReinstall(state, trap, def.ReinstallPrice);
                count++;
            }

            return count;
        }

        static void PayReinstall(GameState state, TrapState trap, int price)
        {
            state.sol -= price;
            trap.used = false;
            trap.lastPaidAmount = price;
        }
    }
}
