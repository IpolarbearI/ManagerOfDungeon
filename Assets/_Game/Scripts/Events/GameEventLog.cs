using System.Collections.Generic;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 상단 편지 아이콘(편지함)에 쌓이는 이벤트 (2026-12-02).
    /// 상인 도착 · 상인 떠남 · 용사 침입 · 몬스터 고민처럼 '무슨 일이 생겼다'만 모은다.
    /// 자세한 운영 기록은 설계 메뉴의 '기록'(GameState.log)에 그대로 남는다.
    /// </summary>
    public static class GameEventLog
    {
        public const string KindMerchant = "merchant";
        public const string KindMerchantLeft = "merchant_left";
        public const string KindInvasion = "invasion";
        public const string KindWorry = "worry";

        /// <summary>편지함에 남겨 두는 최대 개수 (오래된 것부터 지운다).</summary>
        public const int MaxEntries = 30;

        static List<GameEventEntry> Events(GameState state)
        {
            if (state.events == null)
                state.events = new List<GameEventEntry>();
            return state.events;
        }

        public static GameEventEntry Add(GameState state, string kind, string text, string targetId = null)
        {
            if (state == null || string.IsNullOrEmpty(text))
                return null;

            var list = Events(state);
            var entry = new GameEventEntry
            {
                kind = kind,
                day = state.day,
                minute = state.clockMinutes,
                text = text,
                targetId = targetId ?? string.Empty,
                read = false,
            };
            list.Add(entry);
            while (list.Count > MaxEntries)
                list.RemoveAt(0);
            return entry;
        }

        /// <summary>
        /// 해결된 편지를 지운다 (2026-12-02):
        ///  - 고민: 그 몬스터의 고민이 풀렸거나(교감에서 해결) 몬스터가 없어졌으면
        ///  - 상인 도착: 그 상인이 떠났으면 (오늘 와서 아직 머무는 상인만 남긴다)
        /// 용사 침입 · 상인 떠남 같은 알림은 해결할 게 없어 그대로 둔다.
        /// </summary>
        public static void PruneResolved(GameState state)
        {
            if (state == null || state.events == null || state.events.Count == 0)
                return;
            for (int i = state.events.Count - 1; i >= 0; i--)
            {
                var e = state.events[i];
                if (e == null || IsResolved(state, e))
                    state.events.RemoveAt(i);
            }
        }

        static bool IsResolved(GameState state, GameEventEntry e)
        {
            switch (e.kind)
            {
                case KindWorry:
                    var m = state.FindMonster(e.targetId);
                    return m == null || !m.hasWorry;
                case KindMerchant:
                    var merchant = state.merchant;
                    return merchant == null || !merchant.present || e.day != state.day;
                default:
                    return false;
            }
        }

        public static int UnreadCount(GameState state)
        {
            if (state == null || state.events == null)
                return 0;
            int n = 0;
            for (int i = 0; i < state.events.Count; i++)
            {
                if (state.events[i] != null && !state.events[i].read)
                    n++;
            }
            return n;
        }

        public static void MarkAllRead(GameState state)
        {
            if (state == null || state.events == null)
                return;
            for (int i = 0; i < state.events.Count; i++)
            {
                if (state.events[i] != null)
                    state.events[i].read = true;
            }
        }

        public static string Stamp(GameEventEntry entry)
        {
            return entry == null ? string.Empty : $"D{entry.day} {GameClock.Format(entry.minute)}";
        }
    }
}
