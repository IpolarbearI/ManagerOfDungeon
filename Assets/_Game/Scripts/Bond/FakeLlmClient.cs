using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 준비된 대사 클라이언트. 쓰는 곳:
    /// - AI 대화 꺼짐/LLM 서버 사용 불가 상태(정상 교감으로 처리, EXP 지급)
    /// - 실제 LLM 요청 실패 시 표시할 폴백 대사(대사만 이것으로 바뀌고 EXP · 기억은 정상과 같이 준다, 2026-12-04)
    /// - 테스트(SimulatedDelayMs로 지연 흉내)
    /// </summary>
    public sealed class FakeLlmClient : ILlmClient
    {
        public int SimulatedDelayMs { get; set; }

        public async Task<LlmResponse> CompleteAsync(LlmPrompt prompt, CancellationToken ct)
        {
            if (SimulatedDelayMs > 0)
            {
                try
                {
                    await Task.Delay(SimulatedDelayMs, ct);
                }
                catch (TaskCanceledException)
                {
                    return LlmResponse.Failure("취소됨");
                }
            }

            string topicId = ReadTopicId(prompt != null ? prompt.User : string.Empty);
            string species = ReadSpecies(prompt != null ? prompt.System : string.Empty);
            return LlmResponse.Success(BuildJson(topicId, species), SimulatedDelayMs, scripted: true);
        }

        static string ReadTopicId(string user)
        {
            int i = user.IndexOf(CommunionPromptBuilder.TopicIdMarker, System.StringComparison.Ordinal);
            if (i < 0)
                return string.Empty;

            int start = i + CommunionPromptBuilder.TopicIdMarker.Length;
            int end = user.IndexOf('\n', start);
            if (end < 0)
                end = user.Length;
            return user.Substring(start, end - start).Trim();
        }

        const string SpeciesMarker = "종족: ";

        /// <summary>시스템 프롬프트의 "종족: ..." 줄을 읽는다 (CommunionPromptBuilder가 넣는 값).</summary>
        static string ReadSpecies(string system)
        {
            if (string.IsNullOrEmpty(system))
                return string.Empty;
            int i = system.IndexOf(SpeciesMarker, System.StringComparison.Ordinal);
            if (i < 0)
                return string.Empty;

            int start = i + SpeciesMarker.Length;
            int end = system.IndexOf('\n', start);
            if (end < 0)
                end = system.Length;
            return system.Substring(start, end - start).Trim();
        }

        static string BuildJson(string topicId, string species)
        {
            IReadOnlyList<DialogueLine> lines = LinesFor(topicId, species);
            var sb = new StringBuilder();
            sb.Append("{\"lines\":[");
            for (int i = 0; i < lines.Count; i++)
            {
                if (i > 0)
                    sb.Append(',');
                sb.Append("{\"speaker\":");
                MiniJson.AppendQuoted(sb, lines[i].Speaker);
                sb.Append(",\"text\":");
                MiniJson.AppendQuoted(sb, lines[i].Text);
                sb.Append('}');
            }

            sb.Append("],\"memorySummary\":");
            MiniJson.AppendQuoted(sb, SummaryFor(topicId));
            sb.Append('}');
            return sb.ToString();
        }

        /// <summary>
        /// 종족별 준비 대사. 오크는 과묵하고 투박한 존댓말(CommunionPromptBuilder 오크 말투와 같음).
        /// 웨어울프는 자신만만하고 활기찬 존댓말(사냥 · 추격 이야기를 좋아함).
        /// </summary>
        // 음식 선물 (2026-12-04): 주제 ID로 표정(기쁨 · 일반 · 울상)을 넘긴다. 실제 LLM에는 주제 글에 음식 이름 · 반응을 적어 보낸다.
        public const string FoodGiftHappy = "GIFT_FOOD_HAPPY";
        public const string FoodGiftNormal = "GIFT_FOOD_NORMAL";
        public const string FoodGiftSad = "GIFT_FOOD_SAD";

        static IReadOnlyList<DialogueLine> FoodGiftLines(string topicId, string species)
        {
            string me = !string.IsNullOrEmpty(species) && species.Contains("오크") ? "오크"
                : !string.IsNullOrEmpty(species) && species.Contains("웨어울프") ? "웨어울프" : "고블린";
            switch (topicId)
            {
                case FoodGiftHappy:
                    return new[]
                    {
                        new DialogueLine(me, "우와, 이거 제가 제일 좋아하는 거예요!"),
                        new DialogueLine("마왕", "맛있게 먹어."),
                        new DialogueLine(me, "헤헤, 아껴서 먹을게요!")
                    };
                case FoodGiftSad:
                    return new[]
                    {
                        new DialogueLine(me, "아… 이건 좀…"),
                        new DialogueLine("마왕", "입에 안 맞아?"),
                        new DialogueLine(me, "아, 아니에요! 마음만은 정말 고마워요…")
                    };
                default:
                    return new[]
                    {
                        new DialogueLine(me, "선물이에요? 고맙습니다, 마왕님."),
                        new DialogueLine("마왕", "입에 맞으면 좋겠네."),
                        new DialogueLine(me, "잘 먹을게요!")
                    };
            }
        }

        static bool IsFoodGift(string topicId) => topicId == FoodGiftHappy || topicId == FoodGiftNormal || topicId == FoodGiftSad;

        public static IReadOnlyList<DialogueLine> LinesFor(string topicId, string species)
        {
            if (IsFoodGift(topicId))
                return FoodGiftLines(topicId, species);
            if (!string.IsNullOrEmpty(species) && species.Contains("오크"))
                return OrcLinesFor(topicId);
            if (!string.IsNullOrEmpty(species) && species.Contains("웨어울프"))
                return WerewolfLinesFor(topicId);
            return LinesFor(topicId);
        }

        /// <summary>웨어울프 준비 대사. 화자 '웨어울프'는 서비스에서 실제 몬스터 이름으로 바뀐다.</summary>
        static IReadOnlyList<DialogueLine> WerewolfLinesFor(string topicId)
        {
            const string W = "웨어울프";
            switch (topicId)
            {
                case TalkCatalog.Talk01:
                    return new[]
                    {
                        new DialogueLine(W, "오늘은 고블린들이랑 술래잡기를 했어요!"),
                        new DialogueLine(W, "제가 술래였는데, 당연히 한 놈도 못 도망갔죠.")
                    };
                case TalkCatalog.Talk02:
                    return new[]
                    {
                        new DialogueLine(W, "용사들이요? 사냥감이 제 발로 오는 거죠."),
                        new DialogueLine(W, "왜 오든 상관없어요. 냄새만 맡으면 끝입니다.")
                    };
                case TalkCatalog.Talk03:
                    return new[]
                    {
                        new DialogueLine(W, "마계 숲은 밤마다 달리기 좋았어요."),
                        new DialogueLine(W, "그래도 여긴 마왕님이 계시니까 더 좋아요.")
                    };
                case TalkCatalog.Talk04:
                    return new[]
                    {
                        new DialogueLine(W, "달려들어서 한 놈씩 물고 늘어지는 게 최고예요!"),
                        new DialogueLine(W, "뒤에서 쏘는 녀석부터 노리면 더 신나고요.")
                    };
                case TalkCatalog.Talk05:
                    return new[]
                    {
                        new DialogueLine(W, "여기 와서 정말 신나요, 마왕님."),
                        new DialogueLine(W, "매일 사냥감이 찾아오는 던전이라니!")
                    };
                case WorryCatalog.Worry01:
                    return new[]
                    {
                        new DialogueLine(W, "저기, 마왕님… 선물 같은 거 받아 보고 싶어요."),
                        new DialogueLine(W, "뼈다귀여도 괜찮아요. 아니, 뼈다귀면 더 좋아요!")
                    };
                case WorryCatalog.Worry02:
                    return new[]
                    {
                        new DialogueLine(W, "다른 녀석들이 제가 다가가면 움찔해요."),
                        new DialogueLine(W, "장난치려던 건데… 친해지고 싶어요.")
                    };
                case WorryCatalog.Worry03:
                    return new[]
                    {
                        new DialogueLine(W, "다른 몬스터랑 크게 싸웠어요."),
                        new DialogueLine(W, "제가 너무 세게 으르렁댔나 봐요.")
                    };
                case WorryCatalog.Worry04:
                    return new[]
                    {
                        new DialogueLine(W, "싸울 땐 몰랐는데, 끝나고 나면 상처가 욱신거려요."),
                        new DialogueLine(W, "그래도 다음에도 제일 먼저 뛰어들 거예요.")
                    };
                case WorryCatalog.Worry05:
                default:
                    return new[]
                    {
                        new DialogueLine(W, "으르렁… 왠지 모르게 화가 나요."),
                        new DialogueLine("마왕", "갑자기? 무슨 일 있었어?"),
                        new DialogueLine(W, "모르겠어요. 털이 곤두서고 가만히 못 있겠어요."),
                        new DialogueLine("마왕", "그래도 괜찮아. 같이 있어 줄게.")
                    };
            }
        }

        /// <summary>오크 준비 대사. 화자 '오크'는 서비스에서 실제 몬스터 이름으로 바뀐다.</summary>
        static IReadOnlyList<DialogueLine> OrcLinesFor(string topicId)
        {
            const string O = "오크";
            switch (topicId)
            {
                case TalkCatalog.Talk01:
                    return new[]
                    {
                        new DialogueLine(O, "오늘… 고블린들이 제 등에 올라타고 놀았습니다."),
                        new DialogueLine(O, "무겁진 않았습니다. 나쁘지 않았습니다.")
                    };
                case TalkCatalog.Talk02:
                    return new[]
                    {
                        new DialogueLine(O, "용사들이 왜 오는지는 모릅니다."),
                        new DialogueLine(O, "오면 막습니다. 그것만 압니다.")
                    };
                case TalkCatalog.Talk03:
                    return new[]
                    {
                        new DialogueLine(O, "마계는… 시끄럽고 거칩니다."),
                        new DialogueLine(O, "여기가 더 조용해서 좋습니다.")
                    };
                case TalkCatalog.Talk04:
                    return new[]
                    {
                        new DialogueLine(O, "앞에 서서 맞아 주는 게 제 일입니다."),
                        new DialogueLine(O, "뒤에 있는 녀석들이 안 다치면 됩니다.")
                    };
                case TalkCatalog.Talk05:
                    return new[]
                    {
                        new DialogueLine(O, "여기 오길 잘했습니다."),
                        new DialogueLine(O, "지킬 게 생겼으니까요.")
                    };
                case WorryCatalog.Worry01:
                    return new[]
                    {
                        new DialogueLine(O, "…선물 말입니다."),
                        new DialogueLine(O, "받아 본 적이 없어서. 한 번쯤은 받아 보고 싶습니다.")
                    };
                case WorryCatalog.Worry02:
                    return new[]
                    {
                        new DialogueLine(O, "다른 녀석들이 저를 보면 피합니다."),
                        new DialogueLine(O, "덩치 때문인 것 같습니다. 친해지고 싶은데.")
                    };
                case WorryCatalog.Worry03:
                    return new[]
                    {
                        new DialogueLine(O, "다른 몬스터랑 부딪쳤습니다."),
                        new DialogueLine(O, "제가 먼저 사과해야 하는지 모르겠습니다.")
                    };
                case WorryCatalog.Worry04:
                    return new[]
                    {
                        new DialogueLine(O, "맞는 건 괜찮습니다. 버틸 수 있습니다."),
                        new DialogueLine(O, "다만 뒤에 있는 녀석들이 다칠 때가… 더 아픕니다.")
                    };
                case WorryCatalog.Worry05:
                default:
                    return new[]
                    {
                        new DialogueLine(O, "…화가 납니다. 이유는 모르겠습니다."),
                        new DialogueLine("마왕", "갑자기? 무슨 일 있었어?"),
                        new DialogueLine(O, "없습니다. 그냥 가슴이 답답합니다."),
                        new DialogueLine("마왕", "그래도 괜찮아. 같이 있어 줄게.")
                    };
            }
        }

        /// <summary>주제별 준비 대사. 화자 '고블린'은 파서/서비스에서 실제 몬스터 이름으로 바뀐다.</summary>
        public static IReadOnlyList<DialogueLine> LinesFor(string topicId)
        {
            switch (topicId)
            {
                case TalkCatalog.Talk01:
                    return new[]
                    {
                        new DialogueLine("고블린", "오늘 진짜 재밌게 놀았어요."),
                        new DialogueLine("고블린", "마왕님도 같이 있었으면 더 좋았을 텐데.")
                    };
                case TalkCatalog.Talk02:
                    return new[]
                    {
                        new DialogueLine("고블린", "용사는 왜 자꾸 쳐들어와요?"),
                        new DialogueLine("고블린", "우리가 먼저 뭘 한 건 아닌데…")
                    };
                case TalkCatalog.Talk03:
                    return new[]
                    {
                        new DialogueLine("고블린", "마계는 어떤 곳이에요?"),
                        new DialogueLine("고블린", "거기도 이런 던전이 있나요?")
                    };
                case TalkCatalog.Talk04:
                    return new[]
                    {
                        new DialogueLine("고블린", "싸울 때 이렇게 움직이는 게 더 마음이 편해요."),
                        new DialogueLine("고블린", "마왕님이 알려준 대로요.")
                    };
                case TalkCatalog.Talk05:
                    return new[]
                    {
                        new DialogueLine("고블린", "여기에 와서 너무 기뻐요."),
                        new DialogueLine("고블린", "혼자 있는 것보다 나아요.")
                    };
                case WorryCatalog.Worry01:
                    return new[]
                    {
                        new DialogueLine("고블린", "선물을 받고 싶어요."),
                        new DialogueLine("고블린", "작은 거라도 좋아요.")
                    };
                case WorryCatalog.Worry02:
                    return new[]
                    {
                        new DialogueLine("고블린", "다른 녀석이랑 친해지고 싶어요."),
                        new DialogueLine("고블린", "어떻게 말을 걸면 되죠?")
                    };
                case WorryCatalog.Worry03:
                    return new[]
                    {
                        new DialogueLine("고블린", "다른 몬스터랑 다퉜어요."),
                        new DialogueLine("고블린", "아직 마음이 안 풀려요.")
                    };
                case WorryCatalog.Worry04:
                    return new[]
                    {
                        new DialogueLine("고블린", "전투 중에 맞는 건 아파요."),
                        new DialogueLine("고블린", "그래도 던전은 지킬게요.")
                    };
                case WorryCatalog.Worry05:
                default:
                    return new[]
                    {
                        new DialogueLine("고블린", "이유 없이 화가 나요."),
                        new DialogueLine("마왕", "갑자기? 무슨 일 있었어?"),
                        new DialogueLine("고블린", "몰라요. 그냥 답답하고 짜증이 나요."),
                        new DialogueLine("마왕", "그래도 괜찮아. 같이 있어 줄게.")
                    };
            }
        }

        public static string SummaryFor(string topicId)
        {
            if (TalkCatalog.TryGet(topicId, out var talk))
                return talk.Title + "에 대해 이야기했다.";
            if (WorryCatalog.TryGet(topicId, out var worry))
                return "고민을 말했다: " + worry.Title;
            if (topicId == FoodGiftHappy)
                return "마왕에게 좋아하는 음식을 선물 받았다.";
            if (topicId == FoodGiftSad)
                return "마왕에게 입에 안 맞는 음식을 선물 받았다.";
            if (topicId == FoodGiftNormal)
                return "마왕에게 음식을 선물 받았다.";
            return "마왕과 짧게 이야기했다.";
        }
    }
}
