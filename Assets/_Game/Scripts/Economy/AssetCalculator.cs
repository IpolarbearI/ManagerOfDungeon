using UnityEngine;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 자산가치 (11-10 개정 · 2026-12-03 유대감전략 v1.1 반영). 두 값을 구분한다.
    /// - 방어 전투력 가치 = 몬스터 + 장착 장비 + 설치(미사용) 함정 → 침입 강도 기준
    /// - 총자산가치 = 코어 100 + 방 100 + 방어 전투력 + 보유 솔 (+ 미장착 장비)
    /// 몬스터 1마리 = 종족 가치 + 장착 장비 + 유대감 자동 스탯 가치(소수) + ON 전략 가치.
    /// 내부 계산은 소수, 밖으로 내보내는 정수 값(HUD · 용사 예산)은 반올림.
    /// </summary>
    public static class AssetCalculator
    {
        public static int Total(GameState state)
        {
            return Mathf.RoundToInt(TotalExact(state));
        }

        public static float TotalExact(GameState state)
        {
            if (state == null)
                return 0f;

            float total = BalanceConfig.CoreValue + RoomsValue(state) + DefensePowerExact(state) + state.sol;
            if (BalanceConfig.InventoryCountsAsAsset)
                total += InventoryValue(state);
            // 보유 음식은 총자산에 들어간다 (음식시스템 §1). 종류별 수치 미확정 → 지금은 0.
            total += FoodService.AssetValue(state);
            return total;
        }

        /// <summary>방 가치 = 기본 방 100 + 산 방마다 100 (10.2).</summary>
        public static int RoomsValue(GameState state)
        {
            return BalanceConfig.RoomValue * (state != null ? state.RoomCount : 1);
        }

        /// <summary>방어 전투력 가치: 실제 침입 강도에 반영되는 값 (반올림).</summary>
        public static int DefensePower(GameState state)
        {
            return Mathf.RoundToInt(DefensePowerExact(state));
        }

        public static float DefensePowerExact(GameState state)
        {
            if (state == null)
                return 0f;

            float total = 0f;
            for (int i = 0; i < state.monsters.Count; i++)
                total += MonsterValueExact(state.monsters[i], state);

            for (int i = 0; i < state.traps.Count; i++)
            {
                var trap = state.traps[i];
                if (trap.used)
                    continue;
                var def = GameDefs.GetTrap(trap.trapId);
                if (def != null)
                    total += def.AssetValue;
            }

            return total;
        }

        /// <summary>
        /// 전투에 실제 배치된 자산(승리 보상 15% 대상) = 코어 + 방 + 방어 전투력.
        /// [결정 필요] 코어·방 포함 여부 — 기존안대로 포함.
        /// </summary>
        public static int Deployed(GameState state)
        {
            if (state == null)
                return 0;
            return Mathf.RoundToInt(BalanceConfig.CoreValue + RoomsValue(state) + DefensePowerExact(state));
        }

        /// <summary>몬스터 1마리 (반올림).</summary>
        public static int MonsterValue(MonsterState monster)
        {
            return Mathf.RoundToInt(MonsterValueExact(monster, GameSession.Current));
        }

        /// <summary>몬스터 1마리 = 종족 가치 + 장착 장비 + 유대감 자동 스탯 가치 + ON 전략 가치.</summary>
        public static float MonsterValueExact(MonsterState monster, GameState state)
        {
            if (monster == null)
                return 0f;

            float value = SpeciesValue(monster);
            value += EquipmentValue(monster.weaponId);
            value += EquipmentValue(monster.armorId);
            value += BondStatValue(monster);
            value += StrategyValue(monster, state);
            return value;
        }

        static int SpeciesValue(MonsterState monster)
        {
            var def = GameDefs.GetMonster(monster.speciesId);
            return def != null ? def.AssetValue : 0;
        }

        /// <summary>
        /// 유대감 자동 스탯 가치 (v1.1 5.3): 종족 가치 × [(1 + HP 보너스) × (1 + 공격력 보너스) − 1].
        /// 전략 ON/OFF와 관계없이 들어간다. 예: 고블린 Lv.4 ≈ +2.09
        /// </summary>
        public static float BondStatValue(MonsterState monster)
        {
            if (monster == null)
                return 0f;
            float hp = BondRules.HpBonus(monster.bondLevel);
            float atk = BondRules.AtkBonus(monster.bondLevel);
            return SpeciesValue(monster) * ((1f + hp) * (1f + atk) - 1f);
        }

        /// <summary>ON · 해금 · 지금 형태에 맞는 전략들의 가치 합 (배타 그룹은 고른 하나만).</summary>
        public static float StrategyValue(MonsterState monster, GameState state)
        {
            float total = 0f;
            foreach (var id in StrategyRules.ActiveSet(monster))
                total += StrategyValue(monster, state, id);
            return total;
        }

        /// <summary>전략 하나가 지금 총자산에 더하는 값 (정보 창의 '+N' 표시에도 쓴다).</summary>
        public static float StrategyValue(MonsterState monster, GameState state, string id)
        {
            var info = StrategyCatalog.Get(id);
            if (info == null || monster == null)
                return 0f;

            switch (id)
            {
                case StrategyCatalog.MeleeEquip:
                    // 0.6 × 장착 장비의 '증폭 가능한 스탯 가치'. 장비가 없으면 0.
                    return StrategyCatalog.EquipAmplifyValueRate
                        * (AmplifiableValue(monster.weaponId) + AmplifiableValue(monster.armorId));
                case StrategyCatalog.MeleeLure:
                    // 그 방에 쓸 수 있는(미사용) 함정이 없으면 발동 불가 → 0
                    return HasUsableTrap(state, monster) ? info.Value : 0f;
                default:
                    return info.Value;
            }
        }

        /// <summary>
        /// 장비 가치 중 능력치(수치) 효과 몫. 순수 능력치 장비 = 장비 가치 전부, 능력치가 없는 장비 = 0.
        /// [임시] 능력치 + 특수효과(상태이상 · 공격 무시 · HP 조건 · 원거리 전환)가 섞인 장비는 장비 가치의 50%로 본다.
        /// 장비별로 수치 몫이 확정되면 EquipmentDef에 값을 두고 바꾼다.
        /// </summary>
        public static float AmplifiableValue(string equipmentId)
        {
            var def = GameDefs.GetEquipment(equipmentId);
            if (def == null)
                return 0f;
            bool hasStat = def.HpPercent > 0f || def.AtkPercent > 0f || def.AtkSpeedPercent > 0f || def.MoveSpeedPercent > 0f;
            if (!hasStat)
                return 0f;
            bool hasSpecial = def.Status != StatusEffect.None || def.IgnoreHits > 0 || def.TriggerHpPercent > 0f || def.Ranged;
            return hasSpecial ? def.FixedValue * 0.5f : def.FixedValue;
        }

        static bool HasUsableTrap(GameState state, MonsterState monster)
        {
            if (state == null || monster == null)
                return false;
            int room = state.RoomOf(monster);
            for (int i = 0; i < state.traps.Count; i++)
            {
                var trap = state.traps[i];
                if (trap == null || trap.used || state.RoomOf(trap) != room)
                    continue;
                var def = GameDefs.GetTrap(trap.trapId);
                if (def != null && !def.Terrain)
                    return true;
            }
            return false;
        }

        public static int InventoryValue(GameState state)
        {
            int total = 0;
            for (int i = 0; i < state.inventory.Count; i++)
                total += EquipmentValue(state.inventory[i]);
            return total;
        }

        public static int EquipmentValue(string equipmentId)
        {
            var def = GameDefs.GetEquipment(equipmentId);
            return def != null ? def.FixedValue : 0;
        }
    }
}
