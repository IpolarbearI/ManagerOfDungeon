using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 고민 대사 미리 받기 (2026-12-08).
    /// 정시 판정에서 고민이 정해지면 바로 LLM에 고민 대사를 요청해 두고, 응답이 다 온 뒤에야 고민을 띄운다
    /// (hasWorry · 편지 · 머리 위 ? · 배너). 그래서 교감 화면에 들어가면 기다림 없이 바로 대사가 나온다.
    /// - 요청은 한 번에 하나씩 보낸다(로컬 LLM 서버가 동시에 여러 개를 받으면 서로 느려진다).
    /// - 준비하는 동안 그 몬스터는 고민 판정을 다시 하지 않는다.
    /// - 밤 · 용사 침입(ClearAllWorries) · 새 게임 / 불러오기 때 준비 중인 것은 모두 버린다.
    /// - 미리 받은 대사는 메모리에만 있다. 저장 후 불러온 고민은 예전처럼 교감 화면에서 그때 요청한다.
    /// </summary>
    public static class WorryPrefetch
    {
        sealed class Entry
        {
            public GameState State;
            public string MonsterId;
            public string TopicId;
            public int Day;
            public int Epoch;
            public Task<CommunionResult> Task;
            public bool Announced;            // 고민을 띄웠다 (hasWorry = true)
            public CommunionResult Result;    // 미리 받은 대사 (실패했으면 null → 교감 화면에서 다시 요청)
        }

        static readonly Dictionary<string, Entry> Entries = new Dictionary<string, Entry>();
        static readonly List<MonsterState> ReadyBuffer = new List<MonsterState>();
        static readonly List<string> RemoveBuffer = new List<string>();
        static int _epoch;
        static CancellationTokenSource _cts = new CancellationTokenSource();
        static Task _chain = Task.CompletedTask;

        /// <summary>고민 대사를 받는 중(아직 고민을 띄우지 않음).</summary>
        public static bool IsPreparing(MonsterState m)
        {
            return m != null && Entries.TryGetValue(m.id, out var e) && !e.Announced;
        }

        public static void Begin(GameState state, CommunionService communion, MonsterState m, string topicId)
        {
            if (state == null || communion == null || m == null || string.IsNullOrEmpty(topicId))
                return;

            var request = CreateRequest(state, m, topicId);
            var entry = new Entry
            {
                State = state,
                MonsterId = m.id,
                TopicId = topicId,
                Day = state.day,
                Epoch = _epoch,
            };
            entry.Task = RunAsync(communion, request, _cts.Token);
            Entries[m.id] = entry;
        }

        /// <summary>
        /// 정해 둔 대사로 고민을 준비한다 (튜토리얼, 2026-12-08). LLM을 부르지 않는다.
        /// 다음 Poll에서 평소 고민처럼 뜬다(배너 · 편지 · 머리 위 ?), 교감 화면에서는 이 대사가 바로 나온다.
        /// </summary>
        public static void BeginScripted(GameState state, MonsterState m, string topicId,
            IReadOnlyList<DialogueLine> lines, string memorySummary)
        {
            if (state == null || m == null || string.IsNullOrEmpty(topicId) || lines == null || lines.Count == 0)
                return;

            var result = new CommunionResult(true, string.Empty, lines, memorySummary, BondRules.WorryExp, false);
            Entries[m.id] = new Entry
            {
                State = state,
                MonsterId = m.id,
                TopicId = topicId,
                Day = state.day,
                Epoch = _epoch,
                Task = System.Threading.Tasks.Task.FromResult(result),
            };
        }

        public static CommunionRequest CreateRequest(GameState state, MonsterState m, string topicId)
        {
            var def = GameDefs.GetMonster(m.speciesId);
            var profile = new MonsterProfile(m.id, def != null ? def.DisplayName : m.speciesId, m.name, m.personalityId);
            return new CommunionRequest(profile, m.CreateBond(), CommunionKind.Worry,
                topicId, string.Empty, state.day, state.monsters.Count - 1);
        }

        static async Task<CommunionResult> RunAsync(CommunionService communion, CommunionRequest request, CancellationToken ct)
        {
            // 앞 요청이 끝난 뒤에 보낸다
            var previous = _chain;
            var done = new TaskCompletionSource<bool>();
            _chain = done.Task;
            try
            {
                await previous;
                if (ct.IsCancellationRequested)
                    return null;
                return await communion.PrepareWorryAsync(request, ct);
            }
            catch (System.OperationCanceledException)
            {
                return null;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[LLM] 고민 대사 미리 받기 오류: " + e.Message);
                return null;
            }
            finally
            {
                done.TrySetResult(true);
            }
        }

        /// <summary>
        /// 매 프레임(게임 시간이 흐르는 화면에서) 호출. 대사가 준비된 고민을 띄우고(hasWorry · 편지),
        /// 이번에 새로 띄운 몬스터 목록을 돌려준다(배너 · 머리 위 ? 는 부른 쪽이 처리).
        /// </summary>
        public static IReadOnlyList<MonsterState> Poll(GameState state)
        {
            ReadyBuffer.Clear();
            if (Entries.Count == 0 || state == null)
                return ReadyBuffer;

            RemoveBuffer.Clear();
            foreach (var pair in Entries)
            {
                var e = pair.Value;
                var m = e.State == state ? state.FindMonster(e.MonsterId) : null;

                if (e.Announced)
                {
                    // 고민이 해결 · 소멸되면 미리 받은 대사도 버린다
                    if (m == null || !m.hasWorry || m.worryTopicId != e.TopicId)
                        RemoveBuffer.Add(pair.Key);
                    continue;
                }

                if (m == null || e.Epoch != _epoch)
                {
                    RemoveBuffer.Add(pair.Key);
                    continue;
                }

                if (!e.Task.IsCompleted)
                    continue;

                // 기다리는 사이 상황이 바뀌었으면(날이 바뀜 · 파밍 출발 · 다른 몬스터가 떠남) 고민을 띄우지 않는다
                if (m.hasWorry
                    || state.day != e.Day
                    || FarmingService.IsAway(state, m)
                    || !WorryCatalog.CanOccur(e.TopicId, state.monsters.Count - 1))
                {
                    RemoveBuffer.Add(pair.Key);
                    continue;
                }

                var result = e.Task.Status == TaskStatus.RanToCompletion ? e.Task.Result : null;
                e.Result = result != null && result.Ok ? result : null;
                e.Announced = true;

                m.hasWorry = true;
                m.worryTopicId = e.TopicId;
                GameEventLog.Add(state, GameEventLog.KindWorry, $"{m.name}에게 고민이 생겼습니다", m.id);
                ReadyBuffer.Add(m);

                if (e.Result == null)
                    RemoveBuffer.Add(pair.Key);   // 대사는 교감 화면에서 다시 요청한다
            }

            for (int i = 0; i < RemoveBuffer.Count; i++)
                Entries.Remove(RemoveBuffer[i]);
            return ReadyBuffer;
        }

        /// <summary>교감 화면: 이 몬스터의 지금 고민에 맞는 미리 받은 대사가 있으면 꺼낸다(해결될 때까지 몇 번이든 다시 쓸 수 있다).</summary>
        public static bool TryGet(GameState state, MonsterState m, out CommunionResult result)
        {
            result = null;
            if (state == null || m == null || !m.hasWorry)
                return false;
            if (!Entries.TryGetValue(m.id, out var e) || !e.Announced || e.Result == null)
                return false;
            if (e.State != state || e.TopicId != m.worryTopicId || e.Day != state.day)
                return false;
            result = e.Result;
            return true;
        }

        public static void Forget(string monsterId)
        {
            if (!string.IsNullOrEmpty(monsterId))
                Entries.Remove(monsterId);
        }

        /// <summary>준비 중 · 준비된 것을 모두 버린다 (밤 · 용사 침입 · 새 게임 · 불러오기).</summary>
        public static void CancelAll()
        {
            _epoch++;
            _cts.Cancel();   // Dispose는 하지 않는다: 진행 중인 요청이 아직 토큰을 쓰고 있을 수 있다
            _cts = new CancellationTokenSource();
            Entries.Clear();
        }
    }
}
