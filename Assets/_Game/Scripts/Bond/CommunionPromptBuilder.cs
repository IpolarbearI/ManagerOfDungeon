using System.Collections.Generic;
using System.Text;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 교감 프롬프트 (명세 6.1: 종족·성격·유대감 레벨·주제·최근 기억 최대 8개).
    /// 시스템 프롬프트 앞부분(StaticSystemPrompt)은 항상 같게 유지해야 llama-server 프롬프트 캐시가 먹는다.
    /// 몬스터별 정보는 그 뒤에 붙인다.
    /// </summary>
    public sealed class CommunionPromptBuilder
    {
        public const string TopicIdMarker = "주제 ID: ";
        public const int MaxLines = 4;
        public const int MaxLineChars = 60;
        public const int MaxSummaryChars = 50;
        public const string PlayerSpeaker = "마왕";

        public static readonly string StaticSystemPrompt =
            "너는 던전 운영 게임 'Manager of Dungeon'에 나오는 몬스터 한 마리다.\n" +
            "플레이어는 직접 싸우지 못하는 약한 마왕이고, 너는 그 마왕의 던전에서 함께 지낸다.\n" +
            "마왕과 1:1로 짧게 이야기한다.\n" +
            "\n" +
            "[규칙]\n" +
            "- 한국어로만 말한다. 이모지, 영어, 괄호 속 행동 묘사를 쓰지 않는다.\n" +
            "- 마왕을 '마왕님'이라고 부른다.\n" +
            "- 대사는 2~4줄. 한 줄은 " + MaxLineChars + "자 이내의 자연스러운 구어체.\n" +
            "- 대부분 몬스터가 말한다. 마왕 대사는 넣더라도 1줄, 짧은 맞장구만.\n" +
            "- 숫자, 레벨, 경험치, 유대감 수치, 스탯, 전략 이름 같은 게임 시스템 용어를 말하지 않는다.\n" +
            "- 공격·이동·함정 설치 같은 명령을 받거나 내리지 않는다. 그런 말이 나오면 감정으로만 반응한다.\n" +
            "- [최근 기억]에 있는 일만 기억한다. 기억에 없는 과거 사건을 지어내지 않는다.\n" +
            "- 주제와 관련된 기억이 있으면 한 번쯤 자연스럽게 떠올려도 된다.\n" +
            "- memorySummary는 이번 대화를 몬스터 입장에서 한 문장으로 요약한다(" + MaxSummaryChars + "자 이내, '~했다' 체).\n" +
            "\n" +
            "[출력 예시]\n" +
            "{\"lines\":[{\"speaker\":\"몬스터\",\"text\":\"마왕님, 오늘 던전이 조용해서 좋았어요.\"}," +
            "{\"speaker\":\"몬스터\",\"text\":\"내일도 이렇게 평화로웠으면 좋겠어요.\"}]," +
            "\"memorySummary\":\"조용한 하루가 좋았다고 마왕에게 말했다.\"}\n" +
            "('몬스터' 자리에는 실제 이름을 쓴다.)\n";

        public LlmPrompt Build(CommunionRequest request, IReadOnlyList<MemoryEntry> memories, string topicTitle)
        {
            var profile = request.Profile;
            int level = request.Bond != null ? request.Bond.Level : 1;

            var system = new StringBuilder(StaticSystemPrompt.Length + 512);
            system.Append(StaticSystemPrompt);
            system.AppendLine();
            system.AppendLine("[너의 정보]");
            system.Append("이름: ").AppendLine(profile.Name);
            system.Append("종족: ").AppendLine(profile.Species);
            system.Append("말투·성격: ").AppendLine(PersonaFor(profile));
            // 유대감 단계 (2026-12-09): 분위기 설명이 아니라 호칭 · 말끝 · 대화 태도 규칙 + 예시 한 줄로 준다
            // (작은 모델은 설명보다 예시를 따른다). 존댓말은 모든 단계에서 지킨다.
            var stage = BondTone.StageFor(level);
            system.Append("마왕과의 사이: ").AppendLine(BondTone.Relation(stage));
            system.Append("이 단계 말투 규칙: ").AppendLine(BondTone.Rules(stage));
            system.Append("이 단계 말투 예: ").AppendLine(BondTone.Example(stage));
            system.AppendLine("(종족 말투를 바탕으로 하되, 위 단계 규칙이 대사에 분명히 드러나게 한다.)");

            var user = new StringBuilder(512);
            user.Append("대화 종류: ").AppendLine(KindLabel(request.Kind));
            user.Append(TopicIdMarker).AppendLine(request.TopicId);
            user.Append("주제: ").AppendLine(topicTitle);
            if (!string.IsNullOrEmpty(request.PlayerChoice))
                user.Append("마왕이 고른 대답: ").AppendLine(request.PlayerChoice);

            // 지난 대화 이후 유대감이 올랐으면 이번 대화에서 한 번 표현한다 (2026-12-09)
            if (request.Bond != null && request.Bond.LeveledUpSinceTalk)
            {
                user.AppendLine("[최근 변화]");
                user.AppendLine("- 요즘 마왕님과 전보다 가까워졌다고 느낀다. 이번 대화에서 그 마음을 한 번 자연스럽게 말한다.");
                if (request.Bond.StrategyUnlockedSinceTalk)
                    user.AppendLine("- 마왕님을 위해 다음 전투에서 동료들과 더 잘 싸워 보고 싶은 각오가 생겼다. 한 번 짧게 말한다(전략 이름 · 숫자는 말하지 않는다).");
            }

            user.AppendLine("[최근 기억]");
            if (memories != null && memories.Count > 0)
            {
                int start = memories.Count > BondRules.MemoryKeepCount ? memories.Count - BondRules.MemoryKeepCount : 0;
                for (int i = start; i < memories.Count; i++)
                {
                    var m = memories[i];
                    if (string.IsNullOrEmpty(m.Summary))
                        continue;
                    user.Append("- ").Append(m.DayIndex).Append("일째: ").AppendLine(m.Summary);
                }
            }
            else
            {
                user.AppendLine("- 없음");
            }

            user.AppendLine();
            user.Append("위 주제로 ").Append(profile.Name).Append("(으)로서 마왕님에게 말을 건다.");

            return new LlmPrompt(system.ToString(), user.ToString(), BuildSchema(profile.Name));
        }

        /// <summary>llama-server 문법으로 강제할 출력 스키마. 화자는 몬스터 이름 또는 '마왕'만 허용.</summary>
        public static string BuildSchema(string monsterName)
        {
            var sb = new StringBuilder(512);
            sb.Append("{\"type\":\"object\",\"properties\":{");
            sb.Append("\"lines\":{\"type\":\"array\",\"minItems\":2,\"maxItems\":").Append(MaxLines).Append(',');
            sb.Append("\"items\":{\"type\":\"object\",\"properties\":{");
            sb.Append("\"speaker\":{\"type\":\"string\",\"enum\":[");
            MiniJson.AppendQuoted(sb, monsterName);
            sb.Append(',');
            MiniJson.AppendQuoted(sb, PlayerSpeaker);
            sb.Append("]},");
            sb.Append("\"text\":{\"type\":\"string\",\"minLength\":1,\"maxLength\":").Append(MaxLineChars).Append('}');
            sb.Append("},\"required\":[\"speaker\",\"text\"],\"additionalProperties\":false}},");
            sb.Append("\"memorySummary\":{\"type\":\"string\",\"minLength\":1,\"maxLength\":").Append(MaxSummaryChars).Append('}');
            sb.Append("},\"required\":[\"lines\",\"memorySummary\"],\"additionalProperties\":false}");
            return sb.ToString();
        }

        static string KindLabel(CommunionKind kind)
        {
            switch (kind)
            {
                case CommunionKind.Worry: return "고민 상담(몬스터가 마왕에게 고민을 털어놓는다)";
                case CommunionKind.Gift: return "선물(마왕에게 선물을 받았다)";
                default: return "일상 대화";
            }
        }

        /// <summary>
        /// 성격 ID별 말투. 아직 성격 데이터가 없어서 종족 기본값을 쓴다.
        /// [결정 필요] 성격 목록이 확정되면 personalityId → 설명 표를 여기에 추가.
        /// </summary>
        static string PersonaFor(MonsterProfile profile)
        {
            string species = profile.Species ?? string.Empty;
            string persona;
            if (species.Contains("오크"))
                persona = "과묵하고 듬직하다. 짧고 투박한 존댓말. 동료를 지키는 걸 중요하게 여긴다.";
            else if (species.Contains("웨어울프"))
                persona = "자신만만하고 활기차다. 사냥과 추격 이야기를 좋아한다. 거침없지만 마왕님에게는 존댓말.";
            else
                persona = "작고 겁이 조금 많지만 호기심이 많다. 마왕님을 잘 따른다. 부드러운 '~요' 존댓말.";

            if (!string.IsNullOrEmpty(profile.PersonalityId))
                persona += " (성격: " + profile.PersonalityId + ")";
            return persona;
        }

    }

    /// <summary>
    /// 유대감 단계별 말투 (2026-12-09). 존댓말은 끝까지 유지하고, 호칭 · 말끝 · 대화 태도로 차이를 낸다.
    /// 경계 Lv.1 / 익숙 Lv.2~3 / 친근 Lv.4~5 / 신뢰 Lv.6~7 / 가족 Lv.8~10. 화면에는 단계를 표시하지 않는다.
    /// LLM 프롬프트(규칙 + 예시)와 준비 대사(첫 인사 · 레벨업 후 한마디)에 함께 쓴다.
    /// </summary>
    public static class BondTone
    {
        public enum Stage { Wary, Familiar, Friendly, Trusting, Family }

        public static Stage StageFor(int level)
        {
            if (level <= 1) return Stage.Wary;
            if (level <= 3) return Stage.Familiar;
            if (level <= 5) return Stage.Friendly;
            if (level <= 7) return Stage.Trusting;
            return Stage.Family;
        }

        public static string Relation(Stage stage)
        {
            switch (stage)
            {
                case Stage.Wary: return "만난 지 얼마 안 돼 어색하고 긴장해 있다.";
                case Stage.Familiar: return "조금 익숙해져서 편하게 말을 걸기 시작했다.";
                case Stage.Friendly: return "꽤 친해져서 장난도 치는 사이다.";
                case Stage.Trusting: return "마왕님을 깊이 믿고 속마음을 털어놓는 사이다.";
                default: return "마왕님을 가족처럼 여긴다.";
            }
        }

        public static string Rules(Stage stage)
        {
            switch (stage)
            {
                case Stage.Wary:
                    return "딱딱한 '~습니다 / ~습니까' 체만 쓴다. '저…', '그…'처럼 머뭇거린다. 짧게 대답만 하고 마왕님에게 먼저 질문하지 않는다.";
                case Stage.Familiar:
                    return "부드러운 '~요' 존댓말. 자기 하루 이야기를 한 가지 꺼낸다. 장난은 아직 치지 않는다.";
                case Stage.Friendly:
                    return "밝은 '~요' 존댓말. '마왕님~'처럼 말끝을 늘이거나 '헤헤', '와!' 같은 감탄을 섞는다. 마왕님에게 먼저 질문을 하나 하고 가벼운 장난을 친다.";
                case Stage.Trusting:
                    return "차분하고 다정한 '~요' 존댓말. 속마음이나 약한 모습을 솔직하게 털어놓고 마왕님을 걱정해 준다. [최근 기억]이 있으면 그중 하나를 꼭 떠올린다.";
                default:
                    return "다정한 '~요' 존댓말(반말은 쓰지 않는다). 마왕님을 '우리 마왕님'이라고 한 번 이상 부른다. 함께 지낸 날을 돌아보고 앞으로도 곁에 있겠다고 말한다. [최근 기억]이 있으면 그중 하나를 꼭 떠올린다.";
            }
        }

        public static string Example(Stage stage)
        {
            switch (stage)
            {
                case Stage.Wary: return "\"저… 별일 없었습니다, 마왕님.\"";
                case Stage.Familiar: return "\"마왕님, 오늘은 함정 옆에서 낮잠을 잤어요.\"";
                case Stage.Friendly: return "\"마왕님~ 오늘 저 좀 멋있지 않았어요? 헤헤.\"";
                case Stage.Trusting: return "\"마왕님도 요즘 힘드시죠? 제가 더 버틸게요.\"";
                default: return "\"우리 마왕님 옆이면 어디든 괜찮아요.\"";
            }
        }

        enum Voice { Goblin, Orc, Werewolf }

        static Voice VoiceFor(string species)
        {
            species = species ?? string.Empty;
            if (species.Contains("오크")) return Voice.Orc;
            if (species.Contains("웨어울프")) return Voice.Werewolf;
            return Voice.Goblin;
        }

        /// <summary>준비 대사 첫 줄: 단계별 첫 인사 (LLM이 꺼져 있거나 실패해도 단계 차이가 보이게).</summary>
        public static string Opener(Stage stage, string species)
        {
            switch (VoiceFor(species))
            {
                case Voice.Orc:
                    switch (stage)
                    {
                        case Stage.Wary: return "…마왕님. 할 말이… 있습니다.";
                        case Stage.Familiar: return "마왕님. 잠깐 얘기해도 됩니까.";
                        case Stage.Friendly: return "마왕님! 마침 찾고 있었습니다. 하하.";
                        case Stage.Trusting: return "마왕님. 오늘도 제 얘기, 들어 주시겠습니까.";
                        default: return "우리 마왕님. 기다리고 있었습니다.";
                    }
                case Voice.Werewolf:
                    switch (stage)
                    {
                        case Stage.Wary: return "어… 마왕님. 잠시 말씀드려도 되겠습니까.";
                        case Stage.Familiar: return "마왕님, 잠깐 얘기해요!";
                        case Stage.Friendly: return "마왕님~ 오늘도 제가 제일 먼저 왔죠? 헤헤.";
                        case Stage.Trusting: return "마왕님, 오늘은 좀 진지한 얘기 해도 돼요?";
                        default: return "우리 마왕님! 오늘도 같이 있어서 좋아요.";
                    }
                default:
                    switch (stage)
                    {
                        case Stage.Wary: return "저… 마왕님, 말씀드려도 될까요…?";
                        case Stage.Familiar: return "마왕님, 잠깐 얘기해도 돼요?";
                        case Stage.Friendly: return "마왕님~ 저 왔어요! 헤헤.";
                        case Stage.Trusting: return "마왕님, 오늘도 제 얘기 들어 주실 거죠?";
                        default: return "우리 마왕님, 기다리고 있었어요.";
                    }
            }
        }

        /// <summary>준비 대사: 지난 대화 이후 유대감이 올랐을 때 끝에 붙이는 한마디.</summary>
        public static string CloserLine(string species)
        {
            switch (VoiceFor(species))
            {
                case Voice.Orc: return "…요즘 마왕님 곁이 편합니다.";
                case Voice.Werewolf: return "요즘 마왕님이랑 손발이 척척 맞는 것 같아요!";
                default: return "요즘 마왕님이랑 더 가까워진 것 같아요.";
            }
        }

        /// <summary>준비 대사: 새 전투 전략이 열렸을 때의 각오 (전략 이름은 말하지 않는다).</summary>
        public static string ResolveLine(string species)
        {
            switch (VoiceFor(species))
            {
                case Voice.Orc: return "다음 싸움에선 동료들을 더 잘 지키겠습니다.";
                case Voice.Werewolf: return "다음 사냥… 아니 전투에선 동료들이랑 더 멋지게 싸울게요!";
                default: return "다음 전투에선 동료들이랑 더 잘 싸워 볼게요.";
            }
        }
    }
}
