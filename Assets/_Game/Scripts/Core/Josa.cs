namespace ManagerOfDungeon
{
    /// <summary>
    /// 이름 뒤 조사 고르기: "고철 검을" / "고목 활을" / "고블린 A를" / "오크 B와".
    /// "을(를)" 같은 표기 대신 받침에 맞는 조사를 붙인다.
    /// 마지막 글자가 한글이면 받침으로, 영문·숫자면 한국어로 읽은 소리로 판단한다.
    /// </summary>
    public static class Josa
    {
        /// <summary>을/를</summary>
        public static string Eul(string word) => word + (HasBatchim(word) ? "을" : "를");

        /// <summary>은/는</summary>
        public static string Eun(string word) => word + (HasBatchim(word) ? "은" : "는");

        /// <summary>이/가</summary>
        public static string Ga(string word) => word + (HasBatchim(word) ? "이" : "가");

        /// <summary>과/와</summary>
        public static string Wa(string word) => word + (HasBatchim(word) ? "과" : "와");

        static bool HasBatchim(string word)
        {
            if (string.IsNullOrEmpty(word))
                return false;

            char c = word[word.Length - 1];
            if (c >= 0xAC00 && c <= 0xD7A3)
                return (c - 0xAC00) % 28 != 0;

            // 영문: 엘 · 엠 · 엔 · 알 은 받침으로 끝난다
            switch (char.ToUpperInvariant(c))
            {
                case 'L':
                case 'M':
                case 'N':
                case 'R':
                    return true;
            }

            // 숫자: 영 · 일 · 삼 · 육 · 칠 · 팔 은 받침으로 끝난다
            switch (c)
            {
                case '0':
                case '1':
                case '3':
                case '6':
                case '7':
                case '8':
                    return true;
            }

            return false;
        }
    }
}
