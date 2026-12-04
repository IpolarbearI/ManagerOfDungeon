using System.Collections.Generic;
using UnityEngine;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 음식 정의 (음식시스템_확정기획 2026-12-02 §3). 20종 F001~F020, 맛 4종(단 · 신 · 쓴 · 짠) 각 0~10.
    /// 자산가치: 종류별 수치 미확정 → 일단 0 (2026-12-04 결정).
    /// 구매가: 미확정 → 0. 0인 동안 상인 음식 수레에 들여오지 않는다.
    /// </summary>
    public sealed class FoodDef
    {
        public string Id;
        public int No;
        public string DisplayName;
        public int Sweet;
        public int Sour;
        public int Bitter;
        public int Salty;
        public int AssetValue;
        public int BuyPrice;
        /// <summary>InternalAssets/food 아이콘 경로 (PackAssets 상수)</summary>
        public string IconPath = string.Empty;

        /// <summary>보관함 · 선물 창에 띄울 맛 한 줄. 예: "단 1 · 신 1 · 쓴 2 · 짠 2"</summary>
        public string TasteSummary => $"단 {Sweet} · 신 {Sour} · 쓴 {Bitter} · 짠 {Salty}";
    }

    /// <summary>음식 20종 조회. 음식 아이템 id = "F001" ~ "F020".</summary>
    public static class FoodCatalog
    {
        public const string BlackBread = "F001";       // 검은 빵
        public const string PotatoSoup = "F002";       // 감자 수프
        public const string MushroomSoup = "F003";     // 버섯 수프
        public const string Cheese = "F004";           // 치즈
        public const string BoiledEgg = "F005";        // 삶은 달걀
        public const string RoastDrumstick = "F006";   // 구운 닭다리
        public const string RoastMeat = "F007";        // 통구이 고기
        public const string Sausage = "F008";          // 소시지
        public const string SmokedMeat = "F009";       // 훈제 고기
        public const string MeatStew = "F010";         // 고기 스튜
        public const string GrilledFish = "F011";      // 생선구이
        public const string FishSoup = "F012";         // 생선 수프
        public const string MushroomSkewer = "F013";   // 버섯 꼬치
        public const string BakedPotato = "F014";      // 구운 감자
        public const string ApplePie = "F015";         // 사과 파이
        public const string HoneyCookie = "F016";      // 꿀 쿠키
        public const string ChocolateCake = "F017";    // 초콜릿 케이크
        public const string SlimeJelly = "F018";       // 슬라임 젤리
        public const string ManaMushroomStew = "F019"; // 마력 버섯 스튜
        public const string LavaSpicyStew = "F020";    // 용암 매운탕

        static readonly FoodDef[] Defs =
        {
            F(1, BlackBread, "검은 빵", 1, 1, 2, 2, PackAssets.FoodBlackBread),
            F(2, PotatoSoup, "감자 수프", 1, 0, 0, 4, PackAssets.FoodPotatoSoup),
            F(3, MushroomSoup, "버섯 수프", 0, 0, 3, 4, PackAssets.FoodMushroomSoup),
            F(4, Cheese, "치즈", 1, 3, 1, 6, PackAssets.FoodCheese),
            F(5, BoiledEgg, "삶은 달걀", 0, 0, 0, 2, PackAssets.FoodBoiledEgg),
            F(6, RoastDrumstick, "구운 닭다리", 1, 0, 1, 6, PackAssets.FoodRoastDrumstick),
            F(7, RoastMeat, "통구이 고기", 2, 0, 2, 8, PackAssets.FoodRoastMeat),
            F(8, Sausage, "소시지", 1, 1, 1, 8, PackAssets.FoodSausage),
            F(9, SmokedMeat, "훈제 고기", 1, 0, 3, 9, PackAssets.FoodSmokedMeat),
            // 고기 스튜 전용 그림이 없어 닭다리 그림을 쓴다 (2026-12-04)
            F(10, MeatStew, "고기 스튜", 2, 1, 1, 6, PackAssets.FoodMeatStew),
            F(11, GrilledFish, "생선구이", 0, 1, 2, 7, PackAssets.FoodGrilledFish),
            F(12, FishSoup, "생선 수프", 0, 2, 2, 5, PackAssets.FoodFishSoup),
            F(13, MushroomSkewer, "버섯 꼬치", 1, 0, 5, 3, PackAssets.FoodMushroomSkewer),
            F(14, BakedPotato, "구운 감자", 2, 0, 0, 3, PackAssets.FoodBakedPotato),
            F(15, ApplePie, "사과 파이", 8, 4, 0, 1, PackAssets.FoodApplePie),
            F(16, HoneyCookie, "꿀 쿠키", 9, 0, 0, 1, PackAssets.FoodHoneyCookie),
            F(17, ChocolateCake, "초콜릿 케이크", 9, 0, 3, 1, PackAssets.FoodChocolateCake),
            F(18, SlimeJelly, "슬라임 젤리", 7, 7, 0, 0, PackAssets.FoodSlimeJelly),
            F(19, ManaMushroomStew, "마력 버섯 스튜", 1, 2, 8, 4, PackAssets.FoodManaMushroomStew),
            F(20, LavaSpicyStew, "용암 매운탕", 0, 6, 4, 8, PackAssets.FoodLavaSpicyStew),
        };

        static Dictionary<string, FoodDef> _byId;
        static readonly Dictionary<string, Sprite> _icons = new Dictionary<string, Sprite>();

        static FoodDef F(int no, string id, string name, int sweet, int sour, int bitter, int salty, string icon)
        {
            return new FoodDef
            {
                No = no, Id = id, DisplayName = name,
                Sweet = sweet, Sour = sour, Bitter = bitter, Salty = salty,
                AssetValue = 0, BuyPrice = 0, IconPath = icon
            };
        }

        /// <summary>음식 20종 (번호 순).</summary>
        public static IReadOnlyList<FoodDef> All => Defs;

        public static FoodDef Get(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            if (_byId == null)
            {
                _byId = new Dictionary<string, FoodDef>();
                for (int i = 0; i < Defs.Length; i++)
                    _byId[Defs[i].Id] = Defs[i];
            }
            return _byId.TryGetValue(id, out var def) ? def : null;
        }

        public static bool IsFood(string id) => Get(id) != null;

        public static Sprite Icon(string id)
        {
            var def = Get(id);
            if (def == null || string.IsNullOrEmpty(def.IconPath))
                return null;
            if (_icons.TryGetValue(id, out var cached) && cached != null)
                return cached;
            var sprite = PackAssets.TitleSprite(def.IconPath);
            if (sprite != null)
                _icons[id] = sprite;
            return sprite;
        }
    }
}
