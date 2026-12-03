using System.Collections.Generic;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 몬스터 전략 ON/OFF 규칙 (유대감전략_자산가치_수정본 v1.1).
    ///  - 해금: 유대감 레벨 ≥ 전략 레벨. 해금만으로는 아무 효과 · 총자산 가치 없음.
    ///  - ON: 플레이어가 켠 전략. 호환 전략은 여러 개 함께 ON.
    ///  - 배타 그룹(M-STANCE · R-STANCE): 하나만 ON, 반드시 하나는 ON(기본 성향). 다른 쪽을 켜면 기존 것은 자동 OFF.
    ///  - 근거리/원거리는 몬스터 종류로 정한다 (2026-12-03, 예전: 무기 형태).
    ///  - 기본 공격(타겟팅 · 접근 · 평타)은 전략과 관계없이 항상 동작한다.
    /// </summary>
    public static class StrategyRules
    {
        public const string BlockedMessage = "기본 성향은 하나를 반드시 골라야 합니다. 다른 성향을 켜면 바뀝니다.";

        /// <summary>원거리형 몬스터인가: 종족 정의로 정한다 (원거리 고블린 등).</summary>
        public static bool IsRanged(MonsterState monster)
        {
            return monster != null && GameDefs.IsRangedSpecies(monster.speciesId);
        }

        /// <summary>목록이 없거나 기본 성향이 비어 있으면 채운다. 예전 저장의 점사(focusFire)는 근거리 점사로 옮긴다.</summary>
        public static void EnsureDefaults(MonsterState monster)
        {
            if (monster == null)
                return;
            if (monster.strategies == null)
                monster.strategies = new List<string>();

            // 점사는 예전 필드(focusFire)와 늘 같게 맞춘다 (TryToggle이 둘 다 바꾸고, 전투 테스트 벤치는 focusFire만 바꾼다)
            bool listed = monster.strategies.Contains(StrategyCatalog.MeleeFocus);
            if (monster.focusFire && !listed)
                monster.strategies.Add(StrategyCatalog.MeleeFocus);
            else if (!monster.focusFire && listed)
                monster.strategies.Remove(StrategyCatalog.MeleeFocus);
            if (!HasGroupMember(monster, StrategyCatalog.MeleeStance))
                monster.strategies.Add(StrategyCatalog.MeleeFight);
            if (!HasGroupMember(monster, StrategyCatalog.RangedStance))
                monster.strategies.Add(StrategyCatalog.RangedFight);
        }

        static bool HasGroupMember(MonsterState monster, string group)
        {
            for (int i = 0; i < monster.strategies.Count; i++)
            {
                var info = StrategyCatalog.Get(monster.strategies[i]);
                if (info != null && info.Group == group)
                    return true;
            }
            return false;
        }

        public static bool IsUnlocked(MonsterState monster, StrategyInfo info)
        {
            return monster != null && info != null && monster.bondLevel >= info.UnlockLevel;
        }

        /// <summary>플레이어가 ON으로 켜 둔 전략인가 (해금 · 형태와 무관한 설정값).</summary>
        public static bool IsOn(MonsterState monster, string id)
        {
            if (monster == null)
                return false;
            EnsureDefaults(monster);
            return monster.strategies.Contains(id);
        }

        /// <summary>전투에 실제로 쓰이는 전략: ON · 해금 · 지금 형태 · 구현됨.</summary>
        public static bool IsActive(MonsterState monster, string id)
        {
            var info = StrategyCatalog.Get(id);
            return info != null && info.Implemented && info.Ranged == IsRanged(monster)
                && IsUnlocked(monster, info) && IsOn(monster, id);
        }

        /// <summary>전투에 쓰이는 전략 id 목록.</summary>
        public static HashSet<string> ActiveSet(MonsterState monster)
        {
            var set = new HashSet<string>();
            if (monster == null)
                return set;
            EnsureDefaults(monster);
            for (int i = 0; i < monster.strategies.Count; i++)
            {
                if (IsActive(monster, monster.strategies[i]))
                    set.Add(monster.strategies[i]);
            }
            return set;
        }

        /// <summary>목록에서 한 줄을 눌렀을 때: 잠김 · 준비 중이면 안내만, 기본 성향은 그 성향으로 바꾸기, 나머지는 ON/OFF 뒤집기.</summary>
        public static bool TryToggle(MonsterState monster, string id, out string message)
        {
            message = string.Empty;
            var info = StrategyCatalog.Get(id);
            if (monster == null || info == null)
                return false;
            EnsureDefaults(monster);

            if (!IsUnlocked(monster, info))
            {
                message = $"{info.Name}: 유대감 Lv.{info.UnlockLevel}에서 해금됩니다.";
                return false;
            }
            if (!info.Implemented)
            {
                message = $"{info.Name}: 아직 준비 중인 전략입니다.";
                return false;
            }

            if (!string.IsNullOrEmpty(info.Group))
            {
                if (monster.strategies.Contains(id))
                {
                    message = BlockedMessage;
                    return false;
                }
                // 같은 그룹의 기존 ON을 끄고 이것을 켠다 (가치는 대체, 누적 아님)
                for (int i = monster.strategies.Count - 1; i >= 0; i--)
                {
                    var other = StrategyCatalog.Get(monster.strategies[i]);
                    if (other != null && other.Group == info.Group)
                        monster.strategies.RemoveAt(i);
                }
                monster.strategies.Add(id);
                message = $"{monster.name}: {info.Name} ON (같은 그룹의 다른 성향은 자동 OFF)";
            }
            else if (monster.strategies.Remove(id))
            {
                message = $"{monster.name}: {info.Name} OFF";
            }
            else
            {
                monster.strategies.Add(id);
                message = $"{monster.name}: {info.Name} ON";
            }

            monster.focusFire = monster.strategies.Contains(StrategyCatalog.MeleeFocus);
            return true;
        }

        /// <summary>
        /// 능력치형 전략을 몬스터 능력치에 반영한다: 장비 활용 패시브(장비 증가분 ×1.6), 강건한 육체, 정밀 연사.
        /// 전투 유닛 · 교감 정보 창이 같은 값을 쓰도록 둘 다 여기서 부른다.
        /// </summary>
        public static void ApplyStatStrategies(Monster monster, MonsterState state)
        {
            if (monster == null)
                return;
            var active = ActiveSet(state);
            float equipAmp = active.Contains(StrategyCatalog.MeleeEquip) ? StrategyCatalog.EquipAmplify : 1f;
            float hp = 0f, atk = 0f, aspd = 0f;
            if (active.Contains(StrategyCatalog.MeleeBody)) { hp += 0.12f; atk += 0.08f; }
            if (active.Contains(StrategyCatalog.RangedRapid)) { atk += 0.08f; aspd += 0.12f; }
            monster.SetStrategyModifiers(equipAmp, hp, atk, aspd);
        }

        /// <summary>정보 창 드롭다운에 쓰는 한 줄 요약: 기본 성향 + 켠 전략 수.</summary>
        public static string Describe(MonsterState monster)
        {
            if (monster == null)
                return string.Empty;
            bool ranged = IsRanged(monster);
            string stance = string.Empty;
            int extra = 0;
            foreach (var id in ActiveSet(monster))
            {
                var info = StrategyCatalog.Get(id);
                if (info == null)
                    continue;
                if (!string.IsNullOrEmpty(info.Group))
                    stance = info.Name;
                else
                    extra++;
            }
            string type = ranged ? "원거리" : "근거리";
            if (string.IsNullOrEmpty(stance))
                stance = "전투 우선";
            return extra > 0 ? $"{type} · {stance} 외 {extra}개" : $"{type} · {stance}";
        }

        // ── 예전 API (점사 하나만 있던 시절). 교감 화면의 점사 버튼이 쓴다. ──

        public static bool FocusFireUnlocked(MonsterState monster)
        {
            return monster != null && !IsRanged(monster) && monster.bondLevel >= BondRules.MeleeFocusFireLevel;
        }

        public static bool DefaultStrategyOn(MonsterState monster)
        {
            return monster == null || !IsActive(monster, StrategyCatalog.MeleeFocus);
        }

        public static bool TrySetFocusFire(MonsterState monster, bool enabled, out string message)
        {
            message = string.Empty;
            if (monster == null)
                return false;
            if (IsOn(monster, StrategyCatalog.MeleeFocus) == enabled)
                return true;
            return TryToggle(monster, StrategyCatalog.MeleeFocus, out message);
        }

        public static bool TrySetDefault(MonsterState monster, bool enabled, out string message)
        {
            message = string.Empty;
            if (monster == null || !enabled)
                return false;
            if (!IsOn(monster, StrategyCatalog.MeleeFocus))
                return true;
            return TryToggle(monster, StrategyCatalog.MeleeFocus, out message);
        }
    }
}
