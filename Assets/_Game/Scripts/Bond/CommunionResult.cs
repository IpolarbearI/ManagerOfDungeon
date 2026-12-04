using System.Collections.Generic;

namespace ManagerOfDungeon
{
    public sealed class CommunionResult
    {
        /// <summary>false면 대화 자체를 시작할 수 없음(횟수 초과 등). Error 표시.</summary>
        public bool Ok { get; }
        public string Error { get; }
        public IReadOnlyList<DialogueLine> Lines { get; }
        public string MemorySummary { get; }
        /// <summary>대화를 끝까지 보면 지급될 EXP. 준비 대사(폴백)여도 같은 값.</summary>
        public int ExpGranted { get; }
        /// <summary>
        /// true = LLM 요청이 실패해서 준비된 대사를 보여주는 중.
        /// 대사만 준비된 것이고 EXP · 기억 · 횟수는 정상과 똑같이 반영한다 (2026-12-04, 명세 6.1의 미지급 규칙 대체).
        /// </summary>
        public bool UsedFallback { get; }
        public string FallbackReason { get; }

        public CommunionResult(
            bool ok,
            string error,
            IReadOnlyList<DialogueLine> lines,
            string memorySummary,
            int expGranted,
            bool usedFallback,
            string fallbackReason = null)
        {
            Ok = ok;
            Error = error ?? string.Empty;
            Lines = lines ?? System.Array.Empty<DialogueLine>();
            MemorySummary = memorySummary ?? string.Empty;
            ExpGranted = expGranted;
            UsedFallback = usedFallback;
            FallbackReason = fallbackReason ?? string.Empty;
        }

        public static CommunionResult Fail(string error)
        {
            return new CommunionResult(false, error, System.Array.Empty<DialogueLine>(), string.Empty, 0, false);
        }
    }
}
