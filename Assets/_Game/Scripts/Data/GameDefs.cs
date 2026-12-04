using System.Collections.Generic;

namespace ManagerOfDungeon
{
    /// <summary>몬스터 종족 정의 (04-4). 본 게임 전투는 이 값으로 몬스터를 만든다(전투 테스트 씬에서 실시간 조정).</summary>
    public sealed class MonsterDef
    {
        public string Id;
        public string DisplayName;
        public int MaxHealth;
        public int AttackPower;
        public float AttackSpeed;
        public float MoveSpeed;
        public int AssetValue;
        /// <summary>Fantasy Mega Pack 그림 폴더 이름(goblin / orc / fireorc …). 비어 있으면 고블린.</summary>
        public string ArtId;
        /// <summary>상인에게서 살 때 가격 (11.1 기존안: 고블린 100 / 오크 200 / 웨어울프 400).</summary>
        public int MerchantPrice;
        /// <summary>원거리형 몬스터 (2026-12-03: 근거리 · 원거리는 무기가 아니라 몬스터 종류로 정한다).</summary>
        public bool Ranged;

        public Monster CreateMonster(string name)
        {
            var monster = new Monster(name, MaxHealth, AttackPower, AttackSpeed, MoveSpeed, AssetValue);
            monster.RangedType = Ranged;
            return monster;
        }
    }

    /// <summary>용사 직업 정의 (04-9).</summary>
    public sealed class HeroJobDef
    {
        public string Id;
        public string DisplayName;
        public int MaxHealth;
        public int AttackPower;
        public float AttackSpeed;
        public float MoveSpeed;
        public bool IsRanged;
        public int Mana;
        public int BaseValue;
    }

    public enum EquipmentSlot
    {
        Weapon,
        Armor
    }

    /// <summary>장비가 거는 상태이상 (장비_수정.xlsx 상태이상 코드 0~5).</summary>
    public enum StatusEffect
    {
        None = 0,
        /// <summary>매 틱(0.25초) 현재 체력 2.5% 감소</summary>
        Poison = 1,
        /// <summary>매 틱(0.25초) 최대 체력 1.25% 감소</summary>
        Burn = 2,
        /// <summary>지속시간 동안 행동 불가</summary>
        Stun = 3,
        /// <summary>지속시간 동안 체력 감소 불가</summary>
        Invincible = 4,
        /// <summary>3초마다 공격 대상 변경 (장착 중 상시)</summary>
        Berserk = 5
    }

    /// <summary>
    /// 장비 정의 (04-15 · 장비_수정.xlsx 2026-11-29, 19종).
    /// 능력치 보정은 비율(0.15 = +15%). 1틱 = 0.25초.
    /// </summary>
    public sealed class EquipmentDef
    {
        public string Id;
        /// <summary>장비_수정.xlsx ID (1~19)</summary>
        public int SpecNo;
        public string DisplayName;
        public EquipmentSlot Slot;
        public int FixedValue;
        public int BuyPrice;
        public int SellPrice;
        /// <summary>InternalAssets/equipicon 아이콘 경로 (PackAssets 상수)</summary>
        public string IconPath = string.Empty;

        // ── 능력치 (비율) ──
        public float HpPercent;
        public float AtkPercent;
        public float AtkSpeedPercent;
        public float MoveSpeedPercent;
        /// <summary>공격유형 1 = 원거리로 전환</summary>
        public bool Ranged;
        /// <summary>원거리 사거리 보정 (궁수의 활 +30%)</summary>
        public float RangeBonus;
        /// <summary>원거리 공격을 화살 그림으로 쏜다</summary>
        public bool ShootsArrow;

        // ── 상태이상 ──
        public StatusEffect Status;
        /// <summary>효과 지속 틱. -1 = 장착 중 상시</summary>
        public int DurationTicks;
        /// <summary>효과 재사용 대기시간(초). -1 = 최초 1회 · 0 = 대기 없음</summary>
        public float Cooldown;
        /// <summary>착용자 HP가 최대 HP의 이 비율 이하일 때 발동 (0.2 = 20%). 0 = 조건 없음</summary>
        public float TriggerHpPercent;
        /// <summary>기본공격 적중 시 발동 확률 (궁수의 활 5%). 1 = 항상</summary>
        public float ProcChance = 1f;
        /// <summary>대상별 최초 적중 시 1회만 (모닝스타)</summary>
        public bool OncePerTarget;
        /// <summary>착용자를 노리고 있는 적에게 건다 (용사의 중갑)</summary>
        public bool AffectsTargeters;
        /// <summary>처음 받는 공격 N회 무시 (가죽 갑옷류)</summary>
        public int IgnoreHits;

        /// <summary>적중한 상대에게 상태이상을 거는 무기 효과인가.</summary>
        public bool AppliesOnHit =>
            (Status == StatusEffect.Poison || Status == StatusEffect.Burn || Status == StatusEffect.Stun)
            && TriggerHpPercent <= 0f && !AffectsTargeters;

        /// <summary>순수 능력치형이 아니면 특수효과형 (구매가 공식이 다르다, 5.4).</summary>
        public bool IsSpecial => Status != StatusEffect.None || IgnoreHits > 0 || RangeBonus > 0f;

        /// <summary>상인 수레 · 보관함 · 장비 고르기에 띄울 한 줄 효과.</summary>
        public string Summary
        {
            get
            {
                var parts = new List<string>();
                if (Ranged) parts.Add("원거리");
                AddPercent(parts, "HP", HpPercent);
                AddPercent(parts, "공격력", AtkPercent);
                AddPercent(parts, "공속", AtkSpeedPercent);
                AddPercent(parts, "이속", MoveSpeedPercent);
                AddPercent(parts, "사거리", RangeBonus);
                string seconds = DurationTicks > 0 ? $"{DurationTicks * 0.25f:0.##}초" : string.Empty;
                switch (Status)
                {
                    case StatusEffect.Poison:
                    case StatusEffect.Burn:
                    case StatusEffect.Stun:
                        string name = Status == StatusEffect.Poison ? "중독" : Status == StatusEffect.Burn ? "발화" : "기절";
                        if (AffectsTargeters)
                            parts.Add($"HP {TriggerHpPercent * 100f:0}% 이하 시 나를 노리는 적 {seconds} {name} (1회)");
                        else if (OncePerTarget)
                            parts.Add($"대상별 첫 적중 시 {seconds} {name}");
                        else if (ProcChance < 1f)
                            parts.Add($"적중 시 {ProcChance * 100f:0}% 확률 {seconds} {name}");
                        else
                            parts.Add($"적중 시 {seconds} {name}" + (Cooldown > 0f ? $" (재사용 {Cooldown:0.#}초)" : string.Empty));
                        break;
                    case StatusEffect.Invincible:
                        parts.Add($"HP {TriggerHpPercent * 100f:0}% 이하 시 {seconds} 무적 (1회)");
                        break;
                    case StatusEffect.Berserk:
                        parts.Add($"광분: {Cooldown:0.#}초마다 공격 대상 변경");
                        break;
                }
                if (IgnoreHits > 0) parts.Add($"처음 받는 공격 {IgnoreHits}회 무시");
                return string.Join(" · ", parts);
            }
        }

        static void AddPercent(List<string> parts, string label, float value)
        {
            if (System.Math.Abs(value) < 0.0001f)
                return;
            parts.Add($"{label} {(value > 0f ? "+" : "-")}{System.Math.Abs(value) * 100f:0}%");
        }

        public Weapon CreateWeapon()
        {
            return Slot == EquipmentSlot.Weapon ? new Weapon(this) : null;
        }

        public Armor CreateArmor()
        {
            return Slot == EquipmentSlot.Armor ? new Armor(this) : null;
        }
    }

    /// <summary>함정 정의 (04-8).</summary>
    public sealed class TrapDef
    {
        public string Id;
        public string DisplayName;
        public int AssetValue;
        public int BuyPrice;
        public bool Consumable;
        /// <summary>지형(벽·끈끈이)이면 true → 설계 메뉴 '지형' 칸에 나온다.</summary>
        public bool Terrain;
        /// <summary>방당 최대 설치 수. 0 = 제한 없음 (원령의 한·지뢰 = 1).</summary>
        public int MaxPerRoom;
        /// <summary>설치 메뉴 한 줄 설명.</summary>
        public string Summary = string.Empty;

        /// <summary>소모형 함정 재설치 비용 = 구매가 × 10% (최소 1솔).</summary>
        public int ReinstallPrice
        {
            get
            {
                int price = (int)System.Math.Round(BuyPrice * BalanceConfig.TrapReinstallRate);
                return price < 1 ? 1 : price;
            }
        }
    }

    /// <summary>
    /// 모든 정의 테이블. 나중에 ScriptableObject로 옮길 때 이 클래스의 조회 API만 유지하면 된다.
    /// </summary>
    public static class GameDefs
    {
        public const string Goblin = "goblin";
        /// <summary>원거리 고블린: 고블린과 같은 수치 · 그림, 원거리형. 상인에게 살 때 고목 활을 끼고 온다.</summary>
        public const string GoblinRanged = "goblin_ranged";
        public const string Orc = "orc";
        public const string Werewolf = "werewolf";

        public const string Warrior = "warrior";
        public const string Archer = "archer";
        public const string Mage = "mage";

        // ── 장비 19종 (장비_수정.xlsx ID 순) ──
        public const string ThiefDagger = "thief_dagger";            // 1 좀도둑의 단검
        public const string PoisonArrow = "poison_arrow";            // 2 독화살
        public const string MoltenSword = "molten_sword";            // 3 쇳물검
        public const string FirePotion = "fire_potion";              // 4 화염포션
        public const string ShortMorningstar = "short_morningstar";  // 5 손잡이가 너무 짧은 모닝스타
        public const string ScrapSword = "scrap_sword";              // 6 고철 검
        public const string OldWoodBow = "old_wood_bow";             // 7 고목 활
        public const string HeroSword = "hero_sword";                // 8 용사의 검
        public const string Crossbow = "crossbow";                   // 9 석궁
        public const string ArcherBow = "archer_bow";                // 10 궁수의 활
        public const string WoodenClub = "wooden_club";              // 11 몽둥이
        public const string InvertedCross = "inverted_cross";        // 12 거꾸로 든 십자가
        public const string BerserkerHelm = "berserker_helm";        // 13 버서커의 투구
        public const string ScrapHeavyArmor = "scrap_heavy_armor";   // 14 고철 중갑
        public const string WornLeatherArmor = "worn_leather_armor"; // 15 낡은 가죽갑옷
        public const string SteelHeavyArmor = "steel_heavy_armor";   // 16 강철중갑
        public const string LeatherArmor = "leather_armor";          // 17 가죽 갑옷
        public const string HeroHeavyArmor = "hero_heavy_armor";     // 18 용사의 중갑
        public const string ArcherLeatherArmor = "archer_leather_armor"; // 19 궁수의 가죽갑옷

        public const string SpikeFloor = "spike_floor";
        public const string SpiritTrap = "spirit_trap";
        public const string Mine = "mine";
        public const string Wall = "wall";
        public const string Sticky = "sticky";

        // Beta 1.01 침입 직업: 전사 · 궁수 · 마법사 (마법사 스킬은 분노·스킬 단계에서 추가)
        public static readonly string[] BetaHeroJobs = { Warrior, Archer, Mage };

        /// <summary>상인이 들여오는 몬스터 종족.</summary>
        public static readonly string[] MerchantMonsters = { Goblin, Orc, Werewolf };
        /// <summary>상인 몬스터 철창 4칸의 고정 순서 (왼쪽부터): 고블린 · 고블린 · 오크 · 웨어울프.</summary>
        public static readonly string[] MerchantMonsterLineup = { Goblin, GoblinRanged, Orc, Werewolf };
        /// <summary>
        /// 상인 무기 수레 (2026-11-30): 장비_수정.xlsx 무기 중 용사의 검만 빼고 전부.
        /// 상인이 안 파는 장비는 되팔 때 자산가치 100% (5.4).
        /// </summary>
        public static readonly string[] MerchantWeapons =
        {
            ThiefDagger, PoisonArrow, MoltenSword, FirePotion, ShortMorningstar,
            ScrapSword, OldWoodBow, Crossbow, ArcherBow, WoodenClub
        };
        /// <summary>상인 방어구 수레: 용사의 중갑만 빼고 전부.</summary>
        public static readonly string[] MerchantArmors =
        {
            InvertedCross, BerserkerHelm, ScrapHeavyArmor, WornLeatherArmor,
            SteelHeavyArmor, LeatherArmor, ArcherLeatherArmor
        };
        /// <summary>음식 수레: 확정된 항목이 없어 비어 있다.</summary>
        public static readonly string[] MerchantFoods = { };

        /// <summary>함정·지형 설치 메뉴 순서.</summary>
        // 원령의 한(마나 감소)은 마나를 쓰는 용사 스킬이 들어온 뒤 다시 넣는다. 지금 팔면 효과 없는 함정이 된다.
        public static readonly string[] TrapPalette = { SpikeFloor, Mine };
        public static readonly string[] TerrainPalette = { Wall, Sticky };

        /// <summary>용사 AI k단계까지의 누적 가치 (9.3): 0 / 50 / 125 / 225 / 350.</summary>
        public static int HeroAiCumulativeValue(int level)
        {
            int total = 0;
            for (int k = 1; k <= level; k++)
                total += BalanceConfig.HeroAiBaseCost + BalanceConfig.HeroAiCostStep * (k - 1);
            return total;
        }

        static readonly Dictionary<string, MonsterDef> Monsters = new Dictionary<string, MonsterDef>
        {
            { Goblin, new MonsterDef { Id = Goblin, DisplayName = "고블린", MaxHealth = 420, AttackPower = 45, AttackSpeed = 1.2f, MoveSpeed = 10f, AssetValue = 50, ArtId = "goblin", MerchantPrice = 100 } },
            { GoblinRanged, new MonsterDef { Id = GoblinRanged, DisplayName = "원거리 고블린", MaxHealth = 420, AttackPower = 45, AttackSpeed = 1.2f, MoveSpeed = 10f, AssetValue = 50, ArtId = "goblin", MerchantPrice = 100, Ranged = true } },
            { Orc, new MonsterDef { Id = Orc, DisplayName = "오크", MaxHealth = 720, AttackPower = 65, AttackSpeed = 0.65f, MoveSpeed = 4f, AssetValue = 70, ArtId = "orc", MerchantPrice = 200 } },
            // 그림: Werewolf Berserker FREE (ExternalAssets, 2026-11-30) · WerewolfArt / GoblinView.SpawnWerewolf
            { Werewolf, new MonsterDef { Id = Werewolf, DisplayName = "웨어울프", MaxHealth = 550, AttackPower = 80, AttackSpeed = 1.0f, MoveSpeed = 6f, AssetValue = 120, ArtId = "werewolf", MerchantPrice = 400 } },
        };

        static readonly Dictionary<string, HeroJobDef> Heroes = new Dictionary<string, HeroJobDef>
        {
            // AI 0 기본 스탯·기본가치 (9.1): 전사 50 / 궁수 60 / 마법사 60.
            // [미정 🔴2] 마나·사거리는 v1.1 값을 임시로 둔다(전사 350 / 궁수 300 / 마법사 400).
            { Warrior, new HeroJobDef { Id = Warrior, DisplayName = "전사", MaxHealth = 470, AttackPower = 45, AttackSpeed = 1.0f, MoveSpeed = 8f, IsRanged = false, Mana = 350, BaseValue = 50 } },
            { Archer, new HeroJobDef { Id = Archer, DisplayName = "궁수", MaxHealth = 360, AttackPower = 23, AttackSpeed = 1.0f, MoveSpeed = 6.5f, IsRanged = true, Mana = 300, BaseValue = 60 } },
            { Mage, new HeroJobDef { Id = Mage, DisplayName = "마법사", MaxHealth = 315, AttackPower = 27, AttackSpeed = 0.7f, MoveSpeed = 5f, IsRanged = true, Mana = 400, BaseValue = 60 } },
        };

        // 장비 19종: 장비_수정.xlsx (2026-11-29) 수치 그대로. 1틱 = 0.25초.
        // 구매가 (5.4): 능력치형 = 자산가치 × 1.2 · 특수효과형 = × 0.8 (반올림), 되팔기 = 구매가 × 50%.
        //               고철 검 · 고목 활의 '구매 60 / 되팔기 30' 예외는 폐지 (2026-12-04) → 공식대로 12/6 · 24/12.
        static readonly Dictionary<string, EquipmentDef> Equipment = BuildEquipment();

        static Dictionary<string, EquipmentDef> BuildEquipment()
        {
            var list = new[]
            {
                // ── 무기 ──
                new EquipmentDef { SpecNo = 1, Id = ThiefDagger, DisplayName = "좀도둑의 단검", Slot = EquipmentSlot.Weapon, FixedValue = 25,
                    Status = StatusEffect.Poison, DurationTicks = 4, Cooldown = 5f, IconPath = PackAssets.EquipThiefDagger },
                new EquipmentDef { SpecNo = 2, Id = PoisonArrow, DisplayName = "독화살", Slot = EquipmentSlot.Weapon, FixedValue = 25,
                    Ranged = true, ShootsArrow = true, Status = StatusEffect.Poison, DurationTicks = 2, Cooldown = 5f, IconPath = PackAssets.EquipPoisonArrow },
                new EquipmentDef { SpecNo = 3, Id = MoltenSword, DisplayName = "쇳물검", Slot = EquipmentSlot.Weapon, FixedValue = 20,
                    Status = StatusEffect.Burn, DurationTicks = 2, Cooldown = 5f, IconPath = PackAssets.EquipMoltenSword },
                new EquipmentDef { SpecNo = 4, Id = FirePotion, DisplayName = "화염포션", Slot = EquipmentSlot.Weapon, FixedValue = 20,
                    Ranged = true, Status = StatusEffect.Burn, DurationTicks = 1, Cooldown = 5f, IconPath = PackAssets.EquipFirePotion },
                new EquipmentDef { SpecNo = 5, Id = ShortMorningstar, DisplayName = "손잡이가 너무 짧은 모닝스타", Slot = EquipmentSlot.Weapon, FixedValue = 15,
                    Status = StatusEffect.Stun, DurationTicks = 4, Cooldown = -1f, OncePerTarget = true, IconPath = PackAssets.EquipShortMorningstar },
                new EquipmentDef { SpecNo = 6, Id = ScrapSword, DisplayName = "고철 검", Slot = EquipmentSlot.Weapon, FixedValue = 10,
                    AtkPercent = 0.15f, IconPath = PackAssets.EquipScrapSword },
                new EquipmentDef { SpecNo = 7, Id = OldWoodBow, DisplayName = "고목 활", Slot = EquipmentSlot.Weapon, FixedValue = 20,
                    AtkPercent = 0.10f, Ranged = true, ShootsArrow = true, IconPath = PackAssets.EquipOldWoodBow },
                new EquipmentDef { SpecNo = 8, Id = HeroSword, DisplayName = "용사의 검", Slot = EquipmentSlot.Weapon, FixedValue = 40,
                    HpPercent = 0.50f, AtkPercent = 0.20f, Status = StatusEffect.Invincible, DurationTicks = 12, Cooldown = -1f, TriggerHpPercent = 0.20f,
                    IconPath = PackAssets.EquipHeroSword },
                new EquipmentDef { SpecNo = 9, Id = Crossbow, DisplayName = "석궁", Slot = EquipmentSlot.Weapon, FixedValue = 30,
                    AtkPercent = 0.20f, AtkSpeedPercent = 0.20f, Ranged = true, ShootsArrow = true, IconPath = PackAssets.EquipCrossbow },
                new EquipmentDef { SpecNo = 10, Id = ArcherBow, DisplayName = "궁수의 활", Slot = EquipmentSlot.Weapon, FixedValue = 45,
                    AtkPercent = 0.20f, AtkSpeedPercent = 0.40f, Ranged = true, ShootsArrow = true, RangeBonus = 0.30f,
                    Status = StatusEffect.Stun, DurationTicks = 4, Cooldown = 0f, ProcChance = 0.05f, IconPath = PackAssets.EquipArcherBow },
                new EquipmentDef { SpecNo = 11, Id = WoodenClub, DisplayName = "몽둥이", Slot = EquipmentSlot.Weapon, FixedValue = 7,
                    AtkPercent = 0.10f, IconPath = PackAssets.EquipWoodenClub },

                // ── 방어구 ──
                new EquipmentDef { SpecNo = 12, Id = InvertedCross, DisplayName = "거꾸로 든 십자가", Slot = EquipmentSlot.Armor, FixedValue = 25,
                    HpPercent = -0.20f, AtkPercent = 0.40f, IconPath = PackAssets.EquipInvertedCross },
                new EquipmentDef { SpecNo = 13, Id = BerserkerHelm, DisplayName = "버서커의 투구", Slot = EquipmentSlot.Armor, FixedValue = 25,
                    Status = StatusEffect.Berserk, DurationTicks = -1, Cooldown = 3f, IconPath = PackAssets.EquipBerserkerHelm },
                new EquipmentDef { SpecNo = 14, Id = ScrapHeavyArmor, DisplayName = "고철 중갑", Slot = EquipmentSlot.Armor, FixedValue = 15,
                    HpPercent = 0.30f, IconPath = PackAssets.EquipScrapHeavyArmor },
                new EquipmentDef { SpecNo = 15, Id = WornLeatherArmor, DisplayName = "낡은 가죽갑옷", Slot = EquipmentSlot.Armor, FixedValue = 20,
                    IgnoreHits = 3, IconPath = PackAssets.EquipWornLeatherArmor },
                new EquipmentDef { SpecNo = 16, Id = SteelHeavyArmor, DisplayName = "강철중갑", Slot = EquipmentSlot.Armor, FixedValue = 20,
                    HpPercent = 0.40f, IconPath = PackAssets.EquipSteelHeavyArmor },
                new EquipmentDef { SpecNo = 17, Id = LeatherArmor, DisplayName = "가죽 갑옷", Slot = EquipmentSlot.Armor, FixedValue = 30,
                    HpPercent = 0.20f, IgnoreHits = 3, IconPath = PackAssets.EquipLeatherArmor },
                new EquipmentDef { SpecNo = 18, Id = HeroHeavyArmor, DisplayName = "용사의 중갑", Slot = EquipmentSlot.Armor, FixedValue = 35,
                    HpPercent = 0.50f, Status = StatusEffect.Stun, DurationTicks = 4, Cooldown = -1f, TriggerHpPercent = 0.20f, AffectsTargeters = true,
                    IconPath = PackAssets.EquipHeroHeavyArmor },
                new EquipmentDef { SpecNo = 19, Id = ArcherLeatherArmor, DisplayName = "궁수의 가죽갑옷", Slot = EquipmentSlot.Armor, FixedValue = 45,
                    AtkSpeedPercent = 0.50f, IgnoreHits = 5, IconPath = PackAssets.EquipArcherLeatherArmor },
            };

            var map = new Dictionary<string, EquipmentDef>();
            for (int i = 0; i < list.Length; i++)
            {
                var def = list[i];
                if (def.BuyPrice <= 0)
                {
                    double rate = def.IsSpecial ? 0.8 : 1.2;
                    def.BuyPrice = (int)System.Math.Round(def.FixedValue * rate, System.MidpointRounding.AwayFromZero);
                    def.SellPrice = (int)System.Math.Round(def.BuyPrice * 0.5, System.MidpointRounding.AwayFromZero);
                }
                map[def.Id] = def;
            }

            return map;
        }

        /// <summary>장비 19종 (장비_수정.xlsx ID 순).</summary>
        public static IEnumerable<EquipmentDef> AllEquipment
        {
            get
            {
                SyncFromItems();
                var list = new List<EquipmentDef>(Equipment.Values);
                list.Sort((a, b) => a.SpecNo.CompareTo(b.SpecNo));
                return list;
            }
        }

        static readonly Dictionary<string, TrapDef> Traps = new Dictionary<string, TrapDef>
        {
            // 5.5 최신 수치. 재설치 = 구매가의 10% (가시 2 / 원령 8 / 지뢰 15솔)
            { SpikeFloor, new TrapDef { Id = SpikeFloor, DisplayName = "가시 바닥", AssetValue = 10, BuyPrice = 20, Consumable = true,
                Summary = "밟은 용사 최대 HP 2% · 같은 용사 1.5초마다" } },
            { SpiritTrap, new TrapDef { Id = SpiritTrap, DisplayName = "원령의 한", AssetValue = 30, BuyPrice = 80, Consumable = true, MaxPerRoom = 1,
                Summary = "처음 밟은 용사 마나 20% 감소 · 방당 1개" } },
            { Mine, new TrapDef { Id = Mine, DisplayName = "지뢰", AssetValue = 90, BuyPrice = 150, Consumable = true, MaxPerRoom = 1,
                Summary = "처음 밟은 용사 최대 HP 20% + 넉백 · 방당 1개" } },
            { Wall, new TrapDef { Id = Wall, DisplayName = "벽", AssetValue = 40, BuyPrice = 50, Consumable = false, Terrain = true,
                Summary = "이동 · 투사체 차단 · 길을 완전히 막을 수 없음" } },
            // [미정 🔴5] 끈끈이 소모/유지 → 결정 전까지 유지형(전투 후에도 남음)으로 둔다.
            { Sticky, new TrapDef { Id = Sticky, DisplayName = "끈끈이", AssetValue = 35, BuyPrice = 50, Consumable = false, Terrain = true,
                Summary = "위에 있는 용사 이동속도 -35% · 중첩 없음" } },
        };

        public static MonsterDef GetMonster(string id)
        {
            return id != null && Monsters.TryGetValue(id, out var def) ? def : null;
        }

        /// <summary>원거리형 종족인가 (근거리 · 원거리 판정의 기준).</summary>
        public static bool IsRangedSpecies(string speciesId)
        {
            var def = GetMonster(speciesId);
            return def != null && def.Ranged;
        }

        /// <summary>고블린 그림을 쓰는 종족 (고블린 · 원거리 고블린).</summary>
        public static bool IsGoblin(string speciesId)
        {
            return speciesId == Goblin || speciesId == GoblinRanged;
        }

        public static HeroJobDef GetHero(string id)
        {
            return id != null && Heroes.TryGetValue(id, out var def) ? def : null;
        }

        public static EquipmentDef GetEquipment(string id)
        {
            SyncFromItems();
            return id != null && Equipment.TryGetValue(id, out var def) ? def : null;
        }

        public static TrapDef GetTrap(string id)
        {
            SyncFromItems();
            return id != null && Traps.TryGetValue(id, out var def) ? def : null;
        }

        static bool _itemsSynced;

        /// <summary>
        /// 아이템 에셋(Resources/Items)의 이름 · 가격 · 자산가치를 위 표에 덮어쓴다.
        /// 에셋이 없으면 코드 값 그대로 쓴다. 기획 수치는 아이템 에셋에서 고치면 된다.
        /// </summary>
        static void SyncFromItems()
        {
            if (_itemsSynced)
                return;
            _itemsSynced = true;

            var db = ItemDatabase.Instance;
            if (db == null)
                return;

            for (int i = 0; i < db.Items.Count; i++)
            {
                var item = db.Items[i];
                if (item == null || string.IsNullOrEmpty(item.id))
                    continue;

                if (Equipment.TryGetValue(item.id, out var eq))
                {
                    if (!string.IsNullOrEmpty(item.displayName))
                        eq.DisplayName = item.displayName;
                    eq.FixedValue = item.assetValue;
                    // 아이템 에셋의 가격이 0이면 공식(자산가치 × 1.2 / × 0.8, 되팔기 50%)으로 계산한다
                    if (item.buyPrice > 0)
                    {
                        eq.BuyPrice = item.buyPrice;
                        eq.SellPrice = item.sellPrice > 0 ? item.sellPrice
                            : (int)System.Math.Round(item.buyPrice * 0.5, System.MidpointRounding.AwayFromZero);
                    }
                    else
                    {
                        double rate = eq.IsSpecial ? 0.8 : 1.2;
                        eq.BuyPrice = (int)System.Math.Round(eq.FixedValue * rate, System.MidpointRounding.AwayFromZero);
                        eq.SellPrice = (int)System.Math.Round(eq.BuyPrice * 0.5, System.MidpointRounding.AwayFromZero);
                    }
                }
                else if (Traps.TryGetValue(item.id, out var trap))
                {
                    if (!string.IsNullOrEmpty(item.displayName))
                        trap.DisplayName = item.displayName;
                    trap.AssetValue = item.assetValue;
                    trap.BuyPrice = item.buyPrice;
                }
            }
        }
    }
}
