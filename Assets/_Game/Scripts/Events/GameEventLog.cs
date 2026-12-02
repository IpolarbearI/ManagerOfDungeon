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
