using System.Collections.Generic;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 상인 (11.1 · 5.4 · 10.1).
    /// - 06:00: 마지막 방문 이후 일수로 오늘 올지 판정(다음 날 0% / 2일째 50% / 3일째 75% / 4일째 100%), 10:00~18:00 중 도착 시각.
    /// - 도착하면 3게임시간 머문다. 용사가 침입하면 서둘러 떠난다(전투와 동시 체류 없음). 22:00에도 떠난다.
    /// - 몬스터 수레: 구매 철창 4칸, 순서 고정(고블린 · 고블린 · 오크 · 웨어울프) · 판매는 방문당 1마리.
    /// - 장비·음식 수레: 무기 5 / 방어구 5 / 음식 12. 현재 효과가 구현된 장비(고철 검·고목 활)만 들여온다.
    ///   음식(2026-12-09, 음식시스템 v1.2): 20종 중 서로 다른 12종을 한 칸에 1개씩. 보유 50개면 살 수 없다.
    ///   음식 되팔기 = 구매가 50% 버림 (상인 취급품 규칙과 같음).
    /// - 되팔기: 상인이 파는 장비 = 장비의 상인 매입가(SellPrice, 판매가 × 50%) · 상인이 팔지 않는 장비 = 자산가치 100%.
    /// - 몬스터 추방: 언제나 가능, 보상 없음, 장착 장비도 함께 사라진다(기존안). 마지막 1마리는 팔거나 추방할 수 없다.
    /// </summary>
    public static class MerchantService
    {
        public const string CatMonster = "monster";
        public const string CatWeapon = "weapon";
        public const string CatArmor = "armor";
        public const string CatFood = "food";

        public enum TickEvent
        {
            None,
            Arrived,
            Left
        }

        static MerchantState M(GameState state)
        {
            if (state.merchant == null)
                state.merchant = new MerchantState();
            return state.merchant;
        }

        public static bool IsPresent(GameState state)
        {
            return state != null && state.merchant != null && state.merchant.present;
        }

        public static int ChanceForToday(GameState state)
        {
            if (GameSession.TestMode && GameSession.TestMerchantEveryDay)
                return 100;   // 던전 테스트: 매일 온다
            int daysSince = state.day - M(state).lastVisitDay;
            if (daysSince < 1)
                return 0;
            var table = BalanceConfig.MerchantChanceByDaysSince;
            int index = daysSince - 1;
            if (index >= table.Length)
                index = table.Length - 1;
            return table[index];
        }

        /// <summary>06:00 처리: 오늘 상인이 올지 · 몇 시에 올지.</summary>
        public static void RollToday(GameState state)
        {
            var m = M(state);
            m.present = false;
            m.doneToday = false;
            m.soldMonster = false;
            m.stock.Clear();
            m.todayScheduled = state.rng.Percent(ChanceForToday(state));
            m.arriveMinute = 0f;
            m.leaveMinute = 0f;
            if (!m.todayScheduled)
                return;

            m.arriveMinute = state.rng.Range(BalanceConfig.MerchantArriveStart, BalanceConfig.MerchantArriveEnd);
            m.leaveMinute = System.Math.Min(m.arriveMinute + BalanceConfig.MerchantStayMinutes, BalanceConfig.DayEndMinute);
        }

        /// <summary>낮 시간마다 호출. 도착·떠남이 일어나면 알려 준다.</summary>
        public static TickEvent Tick(GameState state)
        {
            var m = M(state);
            if (m.present)
            {
                if (state.clockMinutes >= m.leaveMinute)
                {
                    Leave(state, "상인이 떠났습니다.");
                    return TickEvent.Left;
                }

                return TickEvent.None;
            }

            if (!m.todayScheduled || m.doneToday || state.clockMinutes < m.arriveMinute)
                return TickEvent.None;

            Arrive(state);
            return TickEvent.Arrived;
        }

        static void Arrive(GameState state)
        {
            var m = M(state);
            m.present = true;
            m.soldMonster = false;
            m.lastVisitDay = state.day;
            // 늦게 도착한 경우(전투 뒤 등)에도 3시간은 머문다
            m.leaveMinute = System.Math.Min(System.Math.Max(m.leaveMinute, state.clockMinutes + BalanceConfig.MerchantStayMinutes), BalanceConfig.DayEndMinute);
            BuildStock(state);
            OpsLog.BeginMerchant(state);
            state.AddLog($"떠돌이 상인이 찾아왔습니다. {GameClock.Format(m.leaveMinute)}까지 머뭅니다.");
        }

        public static void Leave(GameState state, string reason)
        {
            var m = M(state);
            if (!m.present && m.doneToday)
                return;
            m.present = false;
            m.doneToday = true;
            m.stock.Clear();
            OpsLog.EndMerchant(state);
            if (!string.IsNullOrEmpty(reason))
                state.AddLog(reason);
        }

        static void BuildStock(GameState state)
        {
            var m = M(state);
            m.stock.Clear();
            // 철창 순서 고정: 고블린 · 원거리 고블린 · 오크 · 웨어울프 (GameDefs.MerchantMonsterLineup)
            var lineup = GameDefs.MerchantMonsterLineup;
            for (int i = 0; i < BalanceConfig.MerchantMonsterCages && i < lineup.Length; i++)
            {
                string id = lineup[i];
                var def = GameDefs.GetMonster(id);
                m.stock.Add(new MerchantSlot { category = CatMonster, itemId = id, price = def != null ? def.MerchantPrice : 0 });
            }

            AddItems(state, CatWeapon, GameDefs.MerchantWeapons, BalanceConfig.MerchantWeaponSlots);
            AddItems(state, CatArmor, GameDefs.MerchantArmors, BalanceConfig.MerchantArmorSlots);
            AddFoods(state, BalanceConfig.MerchantFoodSlots);
        }

        /// <summary>음식 칸: 가격이 있는 음식 중 서로 다른 종류를 count개 (한 칸 = 1개).</summary>
        static void AddFoods(GameState state, int count)
        {
            var pool = new List<FoodDef>();
            var all = FoodCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].BuyPrice > 0)
                    pool.Add(all[i]);
            }

            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                int pick = state.rng.Range(0, pool.Count);
                var food = pool[pick];
                pool.RemoveAt(pick);
                M(state).stock.Add(new MerchantSlot { category = CatFood, itemId = food.Id, price = food.BuyPrice });
            }

            // 진열은 음식 번호 순
            var stock = M(state).stock;
            int first = stock.FindIndex(x => x.category == CatFood);
            if (first >= 0)
            {
                int n = 0;
                for (int i = first; i < stock.Count && stock[i].category == CatFood; i++)
                    n++;
                stock.Sort(first, n, Comparer<MerchantSlot>.Create((a, b) => string.CompareOrdinal(a.itemId, b.itemId)));
            }
        }

        static void AddItems(GameState state, string category, string[] pool, int count)
        {
            if (pool == null || pool.Length == 0)
                return;
            for (int i = 0; i < count; i++)
            {
                string id = pool[state.rng.Range(0, pool.Length)];
                var def = GameDefs.GetEquipment(id);
                if (def == null)
                    continue;
                M(state).stock.Add(new MerchantSlot { category = category, itemId = id, price = def.BuyPrice });
            }
        }

        // ───────── 사기 ─────────

        public static bool Buy(GameState state, int stockIndex, out string message)
        {
            var m = M(state);
            if (!m.present)
            {
                message = "상인이 없습니다.";
                return false;
            }

            if (stockIndex < 0 || stockIndex >= m.stock.Count || m.stock[stockIndex].sold)
            {
                message = "이미 팔린 물건입니다.";
                return false;
            }

            var slot = m.stock[stockIndex];

            // 몬스터: 방마다 9마리 · 전체 27마리 (2026-12-02)
            int room = -1;
            if (slot.category == CatMonster)
            {
                room = state.RoomForNewMonster();
                if (room < 0)
                {
                    message = state.monsters.Count >= BalanceConfig.MaxMonstersTotal
                        ? $"더는 몬스터를 데리고 있을 수 없습니다. ({state.monsters.Count}/{BalanceConfig.MaxMonstersTotal}마리)"
                        : $"모든 방이 가득 찼습니다. (방마다 {BalanceConfig.MaxMonstersPerRoom}마리 · 방을 사면 더 데려올 수 있습니다)";
                    return false;
                }
            }

            if (slot.category == CatFood && FoodService.FreeSpace(state) <= 0)
            {
                message = $"음식 보관함이 가득 찼습니다. ({FoodService.TotalCount(state)}/{FoodService.MaxFoodHeld}개)";
                return false;
            }

            if (state.sol < slot.price)
            {
                message = $"솔이 부족합니다. ({slot.price}솔 · 부족 {slot.price - state.sol}솔)";
                return false;
            }

            state.sol -= slot.price;
            OpsLog.Merchant(state, 0, slot.price);
            slot.sold = true;
            if (slot.category == CatMonster)
            {
                var monster = AddMonster(state, slot.itemId, room);
                message = room == state.activeRoom
                    ? $"{Josa.Ga(monster.name)} 던전에 들어왔습니다 (-{slot.price}솔)"
                    : $"{Josa.Ga(monster.name)} 방 {room + 1}에 들어왔습니다 · 방 {state.activeRoom + 1}이 가득 참 (-{slot.price}솔)";
            }
            else if (slot.category == CatFood)
            {
                FoodService.Add(state, slot.itemId, 1);
                var food = FoodCatalog.Get(slot.itemId);
                message = $"{(food != null ? food.DisplayName : slot.itemId)} 구매 (-{slot.price}솔) · 음식 {FoodService.TotalCount(state)}/{FoodService.MaxFoodHeld}";
            }
            else
            {
                state.inventory.Add(slot.itemId);
                var def = GameDefs.GetEquipment(slot.itemId);
                message = $"{(def != null ? def.DisplayName : slot.itemId)} 구매 (-{slot.price}솔) · 보관함에 넣었습니다";
            }

            state.AddLog(message);
            return true;
        }

        static readonly float[][] FreeSpots =
        {
            new[] { 0.70f, 0.66f }, new[] { 0.70f, 0.47f }, new[] { 0.70f, 0.28f },
            new[] { 0.86f, 0.70f }, new[] { 0.88f, 0.50f }, new[] { 0.86f, 0.30f },
            new[] { 0.62f, 0.56f }, new[] { 0.62f, 0.38f }, new[] { 0.78f, 0.78f }, new[] { 0.78f, 0.20f }
        };

        /// <summary>몬스터를 그 방에 들인다 (이름 · 빈 자리 · 원거리 고블린 고목 활). 던전 테스트 패널도 쓴다.</summary>
        public static MonsterState AddMonster(GameState state, string speciesId, int room)
        {
            var def = GameDefs.GetMonster(speciesId);
            var m = new MonsterState();
            m.id = state.NewId("mon");
            m.speciesId = speciesId;
            m.name = UniqueName(state, def != null ? def.DisplayName : speciesId);
            // 원거리 고블린은 고목 활을 끼고 온다 (장비라 뺄 수 있고 장비 가치도 붙는다)
            m.weaponId = speciesId == GameDefs.GoblinRanged ? GameDefs.OldWoodBow : string.Empty;
            m.armorId = string.Empty;
            m.room = room;   // 상인 씬에 들어온 방. 가득 찼으면 GameState.RoomForNewMonster가 고른 다음 방

            // 전투 시작 위치: 방 오른쪽에서 다른 몬스터와 겹치지 않는 자리
            float[] spot = FreeSpots[0];
            for (int i = 0; i < FreeSpots.Length; i++)
            {
                bool taken = false;
                for (int k = 0; k < state.monsters.Count; k++)
                {
                    if (state.RoomOf(state.monsters[k]) != m.room)
                        continue;
                    float dx = state.monsters[k].posX - FreeSpots[i][0];
                    float dy = state.monsters[k].posY - FreeSpots[i][1];
                    if (dx * dx + dy * dy < 0.06f * 0.06f)
                    {
                        taken = true;
                        break;
                    }
                }

                if (!taken)
                {
                    spot = FreeSpots[i];
                    break;
                }
            }

            m.posX = spot[0];
            m.posY = spot[1];
            state.monsters.Add(m);
            return m;
        }

        static string UniqueName(GameState state, string baseName)
        {
            for (int i = 0; i < 26; i++)
            {
                string candidate = baseName + " " + (char)('A' + i);
                bool used = false;
                for (int k = 0; k < state.monsters.Count; k++)
                {
                    if (state.monsters[k].name == candidate)
                    {
                        used = true;
                        break;
                    }
                }

                if (!used)
                    return candidate;
            }

            return baseName + " " + state.nextId;
        }

        // ───────── 팔기 ─────────

        /// <summary>몬스터를 상인에게 팔 때 받는 값 [임시: 상인가 × 50%].</summary>
        public static int MonsterBuyback(MonsterState monster)
        {
            var def = monster != null ? GameDefs.GetMonster(monster.speciesId) : null;
            return def != null ? (int)(def.MerchantPrice * BalanceConfig.MerchantMonsterBuybackRate) : 0;
        }

        /// <summary>장비를 상인에게 팔 때 받는 값 (5.4): 상인 취급품 = SellPrice, 아니면 자산가치 100%.</summary>
        public static int ItemBuyback(string equipmentId)
        {
            var def = GameDefs.GetEquipment(equipmentId);
            if (def == null)
                return 0;
            return Sold(equipmentId) ? def.SellPrice : def.FixedValue;
        }

        static bool Sold(string equipmentId)
        {
            return System.Array.IndexOf(GameDefs.MerchantWeapons, equipmentId) >= 0
                || System.Array.IndexOf(GameDefs.MerchantArmors, equipmentId) >= 0;
        }

        public static bool CanSellMonster(GameState state, MonsterState monster, out string reason)
        {
            reason = string.Empty;
            if (!IsPresent(state))
            {
                reason = "상인이 없습니다.";
                return false;
            }

            if (M(state).soldMonster)
            {
                reason = "몬스터는 방문당 1마리만 팔 수 있습니다.";
                return false;
            }

            if (state.monsters.Count <= 1)
            {
                reason = "마지막 몬스터는 팔 수 없습니다.";
                return false;
            }

            if (FarmingService.IsAway(state, monster))
            {
                reason = "파밍 원정 중인 몬스터는 팔 수 없습니다.";
                return false;
            }

            return monster != null;
        }

        /// <summary>몬스터 판매. [미정] 장착 장비는 보관함으로 돌려준다(추방과 달리 사라지지 않음).</summary>
        public static bool SellMonster(GameState state, string monsterId, out string message)
        {
            var monster = state.FindMonster(monsterId);
            if (!CanSellMonster(state, monster, out message))
                return false;

            int price = MonsterBuyback(monster);
            ReturnEquipment(state, monster);
            state.monsters.Remove(monster);
            state.sol += price;
            OpsLog.Merchant(state, price, 0);
            M(state).soldMonster = true;
            message = $"{Josa.Eul(monster.name)} 상인에게 보냈습니다 (+{price}솔)";
            state.AddLog(message);
            return true;
        }

        public static bool SellItem(GameState state, int inventoryIndex, out string message)
        {
            if (!IsPresent(state))
            {
                message = "상인이 없습니다.";
                return false;
            }

            if (inventoryIndex < 0 || inventoryIndex >= state.inventory.Count)
            {
                message = "보관함에 없는 물건입니다.";
                return false;
            }

            string id = state.inventory[inventoryIndex];
            int price = ItemBuyback(id);
            state.inventory.RemoveAt(inventoryIndex);
            state.sol += price;
            OpsLog.Merchant(state, price, 0);
            var def = GameDefs.GetEquipment(id);
            message = $"{(def != null ? def.DisplayName : id)} 판매 (+{price}솔)";
            state.AddLog(message);
            return true;
        }

        /// <summary>음식을 상인에게 팔 때 받는 값: 구매가 50% 버림 (상인 취급품 = 판매가 50% 규칙과 같음).</summary>
        public static int FoodBuyback(string foodId)
        {
            var food = FoodCatalog.Get(foodId);
            return food != null ? food.BuyPrice / 2 : 0;
        }

        /// <summary>보유 음식 count개를 판다. 실제로 판 개수를 돌려준다.</summary>
        public static int SellFood(GameState state, string foodId, int count, out string message)
        {
            if (!IsPresent(state))
            {
                message = "상인이 없습니다.";
                return 0;
            }

            int have = FoodService.CountOf(state, foodId);
            int sold = System.Math.Min(System.Math.Max(0, count), have);
            if (sold <= 0 || !FoodService.Remove(state, foodId, sold))
            {
                message = "보관함에 없는 음식입니다.";
                return 0;
            }

            int price = FoodBuyback(foodId) * sold;
            state.sol += price;
            OpsLog.Merchant(state, price, 0);
            var food = FoodCatalog.Get(foodId);
            message = $"{(food != null ? food.DisplayName : foodId)} {sold}개 판매 (+{price}솔)";
            state.AddLog(message);
            return sold;
        }

        /// <summary>추방 (기존안): 보상 없음, 장착 장비도 함께 사라진다. 상인 유무와 관계없이 가능.</summary>
        public static bool Evict(GameState state, string monsterId, out string message)
        {
            var monster = state.FindMonster(monsterId);
            if (monster == null)
            {
                message = "몬스터를 찾을 수 없습니다.";
                return false;
            }

            if (state.monsters.Count <= 1)
            {
                message = "마지막 몬스터는 추방할 수 없습니다.";
                return false;
            }

            if (FarmingService.IsAway(state, monster))
            {
                message = "파밍 원정 중인 몬스터는 추방할 수 없습니다.";
                return false;
            }

            state.monsters.Remove(monster);
            message = $"{Josa.Eul(monster.name)} 던전에서 내보냈습니다. 장비도 함께 사라졌습니다.";
            state.AddLog(message);
            return true;
        }

        static void ReturnEquipment(GameState state, MonsterState monster)
        {
            if (!string.IsNullOrEmpty(monster.weaponId))
                state.inventory.Add(monster.weaponId);
            if (!string.IsNullOrEmpty(monster.armorId))
                state.inventory.Add(monster.armorId);
            monster.weaponId = string.Empty;
            monster.armorId = string.Empty;
        }

        public static List<int> StockIndices(GameState state, string category)
        {
            var list = new List<int>();
            var m = M(state);
            for (int i = 0; i < m.stock.Count; i++)
            {
                if (m.stock[i].category == category)
                    list.Add(i);
            }

            return list;
        }
    }
}
