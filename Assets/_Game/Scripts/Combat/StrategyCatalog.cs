using System.Collections.Generic;

namespace ManagerOfDungeon
{
    public sealed class StrategyInfo
    {
        public string Id;
        public string Name;
        public string Description;
        public int UnlockLevel;
        /// <summary>근거리형(false) / 원거리형(true) 전략. 몬스터의 지금 무기 형태에 맞는 쪽만 쓴다.</summary>
        public bool Ranged;
        /// <summary>배타 그룹 (M-STANCE · R-STANCE). 비어 있으면 호환 전략(여러 개 함께 ON).</summary>
        public string Group = string.Empty;
        /// <summary>ON일 때 총자산에 더해지는 잠정 가치 (장비 활용 패시브는 장비에 따라 다시 계산).</summary>
        public int Value;
        /// <summary>전투 동작이 들어간 전략. false = 2단계(AI 이동 전략) 예정 → 목록에 '준비 중'으로만 보이고 켤 수 없다.</summary>
        public bool Implemented;
    }

    /// <summary>
    /// 유대감 전략 목록 (유대감전략_자산가치_수정본 v1.1, 2026-11-17 기준 · 2026-12-03 반영).
    /// 근거리 Lv.1~10 · 원거리 Lv.1~10. 같은 그룹(M-STANCE · R-STANCE)은 하나만 ON, 나머지는 함께 ON 가능.
    /// 해금만 하고 OFF면 총자산 +0, ON이면 Value만큼 총자산에 더한다(AssetCalculator).
    /// </summary>
    public static class StrategyCatalog
    {
        public const string MeleeStance = "M-STANCE";
        public const string RangedStance = "R-STANCE";

        // 근거리
        public const string MeleeFight = "m_fight";
        public const string MeleeGuard = "m_guard";
        public const string MeleeFocus = "m_focus";
        public const string MeleeEquip = "m_equip";
        public const string MeleeLure = "m_lure";
        public const string MeleeRetreat = "m_retreat";
        public const string MeleeBody = "m_body";
        public const string MeleeVanguard = "m_vanguard";
        public const string MeleeLastShield = "m_lastshield";
        public const string MeleeCommand = "m_command";
        public const string MeleeTenacity = "m_tenacity";
        public const string MeleeCharge = "m_charge";

        // 원거리
        public const string RangedFight = "r_fight";
        public const string RangedSurvive = "r_survive";
        public const string RangedRetreat1 = "r_retreat1";
        public const string RangedRetreat2 = "r_retreat2";
        public const string RangedCover = "r_cover";
        public const string RangedRapid = "r_rapid";
        public const string RangedRegroup = "r_regroup";
        public const string RangedAim = "r_aim";
        public const string RangedShare = "r_share";
        public const string RangedSafe = "r_safe";
        public const string RangedBarrage = "r_barrage";

        /// <summary>장비 활용 패시브: 장비가 올려 주는 능력치 수치만 ×1.6</summary>
        public const float EquipAmplify = 1.6f;
        /// <summary>장비 활용 패시브의 총자산 가치 = 0.6 × 장비의 증폭 가능한 스탯 가치</summary>
        public const float EquipAmplifyValueRate = 0.6f;
        /// <summary>파티 지원 전략(전선 지휘 · 결전 선봉)의 반경 — 기획서 '반경 12'를 월드 단위로 그대로 (QA)</summary>
        public const float SupportRadius = 12f;

        public static readonly StrategyInfo[] All =
        {
            // ── 근거리 ──
            new StrategyInfo { Id = MeleeFight, Name = "전투 우선", UnlockLevel = 1, Group = MeleeStance, Value = 0, Implemented = true,
                Description = "가장 가까운 용사와 교전합니다. (기본 성향)" },
            new StrategyInfo { Id = MeleeGuard, Name = "원거리 보호", UnlockLevel = 1, Group = MeleeStance, Value = 2, Implemented = true,
                Description = "같은 편 원거리 몬스터를 노리는 용사를 먼저 막아섭니다." },
            new StrategyInfo { Id = MeleeFocus, Name = "점사", UnlockLevel = 2, Value = 4, Implemented = true,
                Description = "같은 편 원거리 몬스터가 노리는 용사를 함께 공격합니다." },
            new StrategyInfo { Id = MeleeEquip, Name = "장비 활용 패시브", UnlockLevel = 3, Value = 6, Implemented = true,
                Description = "장비가 올려 주는 능력치만 1.6배로 받습니다. (특수효과 · 무기 형태 제외)" },
            new StrategyInfo { Id = MeleeLure, Name = "함정 유도", UnlockLevel = 3, Value = 7, Implemented = true,
                Description = "자신을 노리는 용사를 사용 가능한 함정 쪽으로 끌어들입니다." },
            new StrategyInfo { Id = MeleeRetreat, Name = "전략적 후퇴", UnlockLevel = 4, Value = 9, Implemented = true,
                Description = "원거리 아군이 후퇴하면 함께 물러나며 보호합니다." },
            new StrategyInfo { Id = MeleeBody, Name = "강건한 육체", UnlockLevel = 5, Value = 10, Implemented = true,
                Description = "최대 HP +12%, 공격력 +8%." },
            new StrategyInfo { Id = MeleeVanguard, Name = "선봉 방어", UnlockLevel = 6, Value = 12, Implemented = true,
                Description = "용사 2명 이상에게 노려지면 받는 피해 -25%." },
            new StrategyInfo { Id = MeleeLastShield, Name = "최후의 방패", UnlockLevel = 7, Value = 14, Implemented = true,
                Description = "HP 40% 이하가 되면 최대 HP 25% 보호막 5초. (전투당 1회)" },
            new StrategyInfo { Id = MeleeCommand, Name = "전선 지휘", UnlockLevel = 8, Value = 16, Implemented = true,
                Description = "가까운 아군 2명의 공격속도 +12%." },
            new StrategyInfo { Id = MeleeTenacity, Name = "끈질긴 생존", UnlockLevel = 9, Value = 18, Implemented = true,
                Description = "HP 30% 이하가 되면 최대 HP 30% 회복. (전투당 1회)" },
            new StrategyInfo { Id = MeleeCharge, Name = "결전 선봉", UnlockLevel = 10, Value = 20, Implemented = true,
                Description = "처음 교전할 때 자신과 가까운 아군 2명에게 HP 15% 보호막 5초." },

            // ── 원거리 ──
            new StrategyInfo { Id = RangedFight, Name = "전투 우선", UnlockLevel = 1, Ranged = true, Group = RangedStance, Value = 0, Implemented = true,
                Description = "기본 공격을 우선합니다. (기본 성향)" },
            new StrategyInfo { Id = RangedSurvive, Name = "생존 우선", UnlockLevel = 1, Ranged = true, Group = RangedStance, Value = 2, Implemented = true,
                Description = "자신을 노리는 용사를 먼저 공격합니다." },
            new StrategyInfo { Id = RangedRetreat1, Name = "후퇴 1", UnlockLevel = 2, Ranged = true, Value = 4, Implemented = true,
                Description = "HP 50% 이하에서 노려지면 물러납니다." },
            new StrategyInfo { Id = RangedRetreat2, Name = "후퇴 2 · 거리 벌리기", UnlockLevel = 3, Ranged = true, Value = 7, Implemented = true,
                Description = "사거리가 짧은 적에게서 바로 거리를 벌립니다." },
            new StrategyInfo { Id = RangedCover, Name = "지형전 · 엄폐", UnlockLevel = 4, Ranged = true, Value = 9, Implemented = true,
                Description = "적 투사체가 날아오면 가까운 벽 뒤로 숨었다가 돌아옵니다." },
            new StrategyInfo { Id = RangedRapid, Name = "정밀 연사", UnlockLevel = 5, Ranged = true, Value = 10, Implemented = true,
                Description = "공격력 +8%, 공격속도 +12%." },
            new StrategyInfo { Id = RangedRegroup, Name = "후퇴 재정비", UnlockLevel = 6, Ranged = true, Value = 12, Implemented = true,
                Description = "후퇴를 마친 뒤 4초간 공격속도 +20%. (재발동 대기 8초)" },
            new StrategyInfo { Id = RangedAim, Name = "집중 조준", UnlockLevel = 7, Ranged = true, Value = 14, Implemented = true,
                Description = "같은 대상을 3번 연속 맞히면 그 대상에게 주는 피해 +20%." },
            new StrategyInfo { Id = RangedShare, Name = "화력 공유", UnlockLevel = 8, Ranged = true, Value = 16, Implemented = true,
                Description = "같은 대상을 공격하는 아군 2명의 공격력 +10%." },
            new StrategyInfo { Id = RangedSafe, Name = "안전 사격", UnlockLevel = 9, Ranged = true, Value = 18, Implemented = true,
                Description = "3초간 노려지지 않으면 공격속도 +30%. (노려지면 해제)" },
            new StrategyInfo { Id = RangedBarrage, Name = "집중포화 지휘", UnlockLevel = 10, Ranged = true, Value = 20, Implemented = true,
                Description = "자신 포함 아군 3명이 같은 적을 공격하면 셋의 공격속도 +15%." },
        };

        public static StrategyInfo Get(string id)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Id == id)
                    return All[i];
            }
            return null;
        }

        /// <summary>근거리(false) · 원거리(true) 전략 목록 (레벨 순).</summary>
        public static List<StrategyInfo> ForType(bool ranged)
        {
            var list = new List<StrategyInfo>();
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Ranged == ranged)
                    list.Add(All[i]);
            }
            return list;
        }

        /// <summary>
        /// fromLevel 초과 ~ toLevel 이하에서 새로 열린 (구현된) 전략. ranged = 몬스터의 지금 형태.
        /// Lv.1 기본 성향(전투 우선 · 원거리 보호 · 생존 우선)은 처음부터 열려 있어 팝업이 없다.
        /// </summary>
        public static List<StrategyInfo> UnlockedBetween(int fromLevel, int toLevel, bool ranged)
        {
            var list = new List<StrategyInfo>();
            for (int i = 0; i < All.Length; i++)
            {
                var info = All[i];
                if (info.Ranged == ranged && info.Implemented && info.UnlockLevel > fromLevel && info.UnlockLevel <= toLevel)
                    list.Add(info);
            }

            return list;
        }
    }
}
