using System;
using System.Collections.Generic;

namespace ManagerOfDungeon
{
    /// <summary>운영 기록 한 줄: 날짜 · 이벤트 · 획득 솔 · 손실 솔 (2026-12-04).</summary>
    [Serializable]
    public sealed class OpsLogEntry
    {
        public int day;
        /// <summary>OpsLog.KindInvasion / KindMerchant</summary>
        public string kind;
        public int gained;
        public int lost;
        /// <summary>상인이 아직 머무는 중(이 줄에 사고판 금액이 더해진다)</summary>
        public bool open;
    }

    /// <summary>
    /// 운영 기록 (설계 메뉴 '기록' 창): 용사 침입 · 상인 방문만 한 줄씩 남긴다.
    /// - 용사 침입: 전투 정산 때 한 줄. 획득 = 승리 전리품, 손실 = 함정 자동 재설치비.
    /// - 상인 방문: 도착할 때 한 줄을 열고, 떠날 때까지 산 금액은 손실 · 판 금액은 획득에 더한다.
    /// - 최대 MaxEntries줄. 넘으면 가장 오래된 줄(창의 맨 아래)부터 지운다. 창에는 최신이 맨 위.
    /// </summary>
    public static class OpsLog
    {
        public const int MaxEntries = 30;
        public const string KindInvasion = "invasion";
        public const string KindMerchant = "merchant";

        static List<OpsLogEntry> L(GameState state)
        {
            if (state.opsLog == null)
                state.opsLog = new List<OpsLogEntry>();
            return state.opsLog;
        }

        public static OpsLogEntry Add(GameState state, string kind, int gained, int lost)
        {
            if (state == null)
                return null;
            var list = L(state);
            var entry = new OpsLogEntry
            {
                day = state.day,
                kind = kind,
                gained = Math.Max(0, gained),
                lost = Math.Max(0, lost)
            };
            list.Add(entry);
            while (list.Count > MaxEntries)
                list.RemoveAt(0);   // 가장 오래된 기록부터
            return entry;
        }

        /// <summary>상인 도착: 이번 방문 줄을 연다.</summary>
        public static void BeginMerchant(GameState state)
        {
            if (state == null)
                return;
            EndMerchant(state);
            var entry = Add(state, KindMerchant, 0, 0);
            if (entry != null)
                entry.open = true;
        }

        /// <summary>상인과 거래: 판 금액(gained) · 산 금액(lost)을 이번 방문 줄에 더한다.</summary>
        public static void Merchant(GameState state, int gained, int lost)
        {
            if (state == null)
                return;
            var list = L(state);
            OpsLogEntry entry = null;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i] != null && list[i].open && list[i].kind == KindMerchant)
                {
                    entry = list[i];
                    break;
                }
            }
            if (entry == null)
            {
                entry = Add(state, KindMerchant, 0, 0);
                entry.open = true;
            }
            entry.gained += Math.Max(0, gained);
            entry.lost += Math.Max(0, lost);
        }

        /// <summary>상인이 떠남: 열린 줄을 닫는다.</summary>
        public static void EndMerchant(GameState state)
        {
            if (state == null || state.opsLog == null)
                return;
            for (int i = 0; i < state.opsLog.Count; i++)
            {
                if (state.opsLog[i] != null)
                    state.opsLog[i].open = false;
            }
        }

        public static string KindLabel(OpsLogEntry entry)
        {
            if (entry == null)
                return string.Empty;
            switch (entry.kind)
            {
                case KindInvasion: return "용사 침입";
                case KindMerchant: return entry.open ? "상인 방문 (머무는 중)" : "상인 방문";
                default: return entry.kind ?? string.Empty;
            }
        }

        public static void Repair(GameState state)
        {
            if (state == null)
                return;
            var list = L(state);
            list.RemoveAll(e => e == null);
            while (list.Count > MaxEntries)
                list.RemoveAt(0);
            // 저장할 때 상인이 없었으면 열린 줄은 닫는다
            if (state.merchant == null || !state.merchant.present)
                EndMerchant(state);
        }
    }
}
