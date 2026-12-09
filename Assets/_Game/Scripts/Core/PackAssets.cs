using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace ManagerOfDungeon
{
    public static class PackAssets
    {
        public const string GoblinPrefab =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/Prefabs/Characters/Goblin.prefab";
        // 용사 (Fantasy Mega Pack으로 통일, 11-18): 전사 = Hero, 궁수 = Archer, 마법사 = Archer 프리팹 + mage 애니메이터
        public const string HeroWarriorPrefab =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/Prefabs/Characters/Hero.prefab";
        public const string HeroWarriorIdle =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/Sprites/Characters/hero/idle/down_0.png";
        public const string HeroArcherPrefab =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/Prefabs/Characters/Archer.prefab";
        public const string HeroArcherIdle =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/Sprites/Characters/archer/idle/down_0.png";
        public const string HeroMageController =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/Animations/Character/mage.controller";
        public const string HeroMageIdle =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/Sprites/Characters/mage/idle/down_0.png";
        public const string ArcherPrefab =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/Prefabs/Characters/Villager.prefab";
        // 함정 그림: 팩 타일(Tiles/Traps)에서 바닥 타일을 지우고 함정 모양만 남긴 판 (InternalAssets/Traps)
        public const string SpikeIdle =
            "Assets/_Game/InternalAssets/Traps/trap_spike.png";
        public const string SpikeActive =
            "Assets/_Game/InternalAssets/Traps/trap_spike_active.png";
        public const string OldWoodBow =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/UI/Icons/icons_ranged_1.png";
        /// <summary>활 장착 몬스터가 쏘는 화살 (32×32, 오른쪽 위 45°를 향한 그림).</summary>
        public const string ArrowProjectile =
            "Assets/_Game/ExternalAssets/Pixel Art Icon Pack - RPG/Texture/Weapon & Tool/Arrow.png";
        public const string HeldBow =
            "Assets/_Game/ExternalAssets/Pixel Art Icon Pack - RPG/Texture/Weapon & Tool/Bow.png";
        public const string ScrapSwordIcon =
            "Assets/_Game/ExternalAssets/Pixel Art Icon Pack - RPG/Texture/Weapon & Tool/Iron Sword.png";
        // Beta 몬스터. 오크 = Fantasy Mega Pack, 웨어울프 = Werewolf Berserker FULL (2026-12-01, 72×72 · 8방향 · 동작 7종 × 9프레임)
        public const string OrcPrefab =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/Prefabs/Characters/Orc.prefab";
        public const string OrcIdle =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/Sprites/Characters/orc/idle/down_0.png";
        /// <summary>웨어울프는 프리팹이 없다(프레임 그림을 코드가 돌린다, WerewolfArt). 비워 두면 GoblinView가 전용 경로로 만든다.</summary>
        public const string WerewolfPrefab = "";
        /// <summary>정면 서 있는 그림 (상인 철창 등 한 장짜리). 임포트 때 자동으로 잘린 스프라이트 south_0.</summary>
        public const string WerewolfIdle =
            "Assets/_Game/ExternalAssets/Werewolf_Berserker_FULL_v1.0/Werewolf_Berserker_FULL_v1.0/Stand/south.png";
        /// <summary>
        /// 웨어울프 그림 폴더 (읽기용, const 아님). 풀 버전은 색 9종이 들어 있어 폴더 전체를 빌드에 넣지 않고,
        /// 실제로 쓰는 두 폴더만 아래 const로 ArtCatalogBuilder에 알린다.
        /// </summary>
        public static readonly string WerewolfArtFolder =
            "Assets/_Game/ExternalAssets/Werewolf_Berserker_FULL_v1.0/Werewolf_Berserker_FULL_v1.0";
        /// <summary>던전 동작 7종(그림자 포함판) — 빌드 목록용 폴더</summary>
        public const string WerewolfArtShadowFolder =
            "Assets/_Game/ExternalAssets/Werewolf_Berserker_FULL_v1.0/Werewolf_Berserker_FULL_v1.0/WithShadow";
        /// <summary>교감 화면 정면 숨쉬기(그림자 없음) — 빌드 목록용 폴더</summary>
        public const string WerewolfArtPortraitFolder =
            "Assets/_Game/ExternalAssets/Werewolf_Berserker_FULL_v1.0/Werewolf_Berserker_FULL_v1.0/Idle/south";

        public const string MerchantPrefab =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/Prefabs/Characters/Merchant.prefab";
        public const string MerchantIdle =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/Sprites/Characters/merchant/idle/down_0.png";

        // Beta 함정·지형 그림 [임시]: 팩에 있는 비슷한 타일을 쓴다.
        public const string SpiritTrapArt =
            "Assets/_Game/InternalAssets/Traps/trap_spirit.png";
        public const string MineArt =
            "Assets/_Game/InternalAssets/Traps/trap_mine.png";
        public const string StickyArt =
            "Assets/_Game/InternalAssets/Traps/trap_sticky.png";
        // 아이콘 판: 같은 모양을 정사각형 칸 가운데에 여백을 두고 맞춘 것 (설치 메뉴 · 함정 카드 칸)
        /// <summary>함정 · 지형 버튼 네모 칸: Frame 64(설계 아이콘)에서 안쪽 격자를 지운 빈 칸.</summary>
        /// <summary>방 구매 버튼 (Frame 34에서 위쪽 "$100" 글자를 지운 판, 가격은 코드가 그린다).</summary>
        public const string UiRoomBuy = "Assets/_Game/InternalAssets/Traps/room_buy.png";
        public const string UiSlotBox = "Assets/_Game/InternalAssets/Traps/slot_box.png";
        /// <summary>생활 화면 '파밍' · '미니게임' 버튼 틀: 설계 버튼 그림(Frame 7 첫 칸)에서 격자 · 글자를 지운 빈 틀 (58×58, 2026-12-04)</summary>
        /// <summary>코어 (InternalAssets/Core.png, 2026-12-04): 방을 모두 뚫리면 코어 방에서 용사가 깨는 연출</summary>
        public const string UiCore = "Assets/_Game/InternalAssets/Core.png";
        public const string UiSideButtonBox = "Assets/_Game/InternalAssets/minigame_button_box.png";

        // 미니게임 화면 (2026-12-09): minigame/Frame 167(선택) · 169(코인 발굴) 시안에서 잘라 정리 → MinigameArt
        public const string MgSelectBg = "Assets/_Game/InternalAssets/minigame/ui/mg_select_bg.png";
        public const string MgDigBg = "Assets/_Game/InternalAssets/minigame/ui/mg_dig_bg.png";
        public const string MgTileDirt = "Assets/_Game/InternalAssets/minigame/ui/mg_tile_dirt.png";
        public const string MgTileDug = "Assets/_Game/InternalAssets/minigame/ui/mg_tile_dug.png";
        public const string MgTileCrack = "Assets/_Game/InternalAssets/minigame/ui/mg_tile_crack.png";
        public const string MgTileCrackWarn = "Assets/_Game/InternalAssets/minigame/ui/mg_tile_crack_warn.png";
        public const string MgCoin = "Assets/_Game/InternalAssets/minigame/ui/mg_coin.png";
        public const string MgPlate = "Assets/_Game/InternalAssets/minigame/ui/mg_plate.png";
        public const string MgPlateGlow = "Assets/_Game/InternalAssets/minigame/ui/mg_plate_glow.png";
        public const string MgPanel = "Assets/_Game/InternalAssets/minigame/ui/mg_panel.png";
        public const string SpikeIcon = "Assets/_Game/InternalAssets/Traps/trap_spike_icon.png";
        public const string SpiritTrapIcon = "Assets/_Game/InternalAssets/Traps/trap_spirit_icon.png";
        public const string MineIcon = "Assets/_Game/InternalAssets/Traps/trap_mine_icon.png";
        public const string StickyIcon = "Assets/_Game/InternalAssets/Traps/trap_sticky_icon.png";
        // 벽 (2026-12-09): 팩의 기둥 타일 → 내부 에셋 벽돌 그림. 가로 / 세로 두 장
        public const string WallArt =
            "Assets/_Game/InternalAssets/Traps/Wall_Horizontal_NoFringe.png";
        public const string WallArtVertical =
            "Assets/_Game/InternalAssets/Traps/Wall_Vertical_NoFringe.png";

        /// <summary>설치 메뉴 · 함정 카드 칸에 쓰는 아이콘 (바닥 없이 칸 안에 맞춘 판). 벽은 원래 그림.</summary>
        public static string TrapIconPath(string trapId)
        {
            switch (trapId)
            {
                case GameDefs.SpiritTrap: return SpiritTrapIcon;
                case GameDefs.Mine: return MineIcon;
                case GameDefs.Sticky: return StickyIcon;
                case GameDefs.Wall: return WallArt;
                default: return SpikeIcon;
            }
        }

        /// <summary>설치 메뉴·카드에 쓰는 함정 그림 경로.</summary>
        public static string TrapArtPath(string trapId)
        {
            switch (trapId)
            {
                case GameDefs.SpiritTrap: return SpiritTrapArt;
                case GameDefs.Mine: return MineArt;
                case GameDefs.Sticky: return StickyArt;
                case GameDefs.Wall: return WallArt;
                default: return SpikeIdle;
            }
        }

        /// <summary>종족 → (프리팹, 기본 그림). 모르는 종족은 고블린.</summary>
        public static void MonsterArt(string speciesId, out string prefab, out string idle)
        {
            switch (speciesId)
            {
                case GameDefs.Orc:
                    prefab = OrcPrefab;
                    idle = OrcIdle;
                    return;
                case GameDefs.Werewolf:
                    prefab = WerewolfPrefab;
                    idle = WerewolfIdle;
                    return;
                default:
                    prefab = GoblinPrefab;
                    idle = GoblinIdle;
                    return;
            }
        }

        public const string GoblinIdle =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/Sprites/Characters/goblin/idle/down_0.png";
        public const string ArcherIdle =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/Sprites/Characters/villager/idle/down_0.png";
        public const string UiFrame61 =
            "Assets/_Game/InternalAssets/Frame 61.png";
        /// <summary>상단 바 아트에서 Day·시간·솔·자산 숫자를 지운 버전(숫자는 코드가 실시간으로 그림).</summary>
        public const string UiFrame61Hud =
            "Assets/_Game/InternalAssets/Frame 61_hud.png";
        public const string UiFrame64 =
            "Assets/_Game/InternalAssets/Frame 64.png";
        public const string UiFrame7 =
            "Assets/_Game/InternalAssets/Frame 7.png";
        public const string UiStorageTitle =
            "Assets/_Game/InternalAssets/Inventory/보관함.png";
        public const string UiStorageGrid =
            "Assets/_Game/InternalAssets/Inventory/Frame 6.png";
        public const string UiStorageTabs =
            "Assets/_Game/InternalAssets/Inventory/Frame 11.png";
        public const string UiStorageDetail =
            "Assets/_Game/InternalAssets/Inventory/Frame 29.png";
        public const string UiStorageScroll =
            "Assets/_Game/InternalAssets/Inventory/image 83.png";
        public const string UiStorageThumb =
            "Assets/_Game/InternalAssets/Inventory/image 84.png";
        public const string UiStorageChest =
            "Assets/_Game/InternalAssets/Inventory/image 101.png";
        public const string UiStorageClose =
            "Assets/_Game/InternalAssets/Inventory/_레이어_1.png";
        // 보관함 실제 목록용 (예시 아이템을 지운 칸 · 상세 패널)
        public const string UiStorageSlotEmpty =
            "Assets/_Game/InternalAssets/Inventory/storage_slot_empty.png";
        public const string UiStorageSlotFilled =
            "Assets/_Game/InternalAssets/Inventory/storage_slot_filled.png";
        public const string UiStorageSlotSelected =
            "Assets/_Game/InternalAssets/Inventory/storage_slot_selected.png";
        public const string UiStorageDetailClean =
            "Assets/_Game/InternalAssets/Inventory/storage_detail.png";
        public const string UiStorageTabArrow =
            "Assets/_Game/InternalAssets/Inventory/storage_tab_arrow.png";
        // 빌드용 ArtCatalog는 const 경로만 모으므로 탭 글자도 const로 둔다
        public const string UiStorageTabWeapon = "Assets/_Game/InternalAssets/Inventory/storage_tab_weapon.png";
        public const string UiStorageTabArmor = "Assets/_Game/InternalAssets/Inventory/storage_tab_armor.png";
        public const string UiStorageTabFood = "Assets/_Game/InternalAssets/Inventory/storage_tab_food.png";
        public const string UiStorageTabGift = "Assets/_Game/InternalAssets/Inventory/storage_tab_gift.png";
        public const string UiStorageTabOther = "Assets/_Game/InternalAssets/Inventory/storage_tab_other.png";
        public static readonly string[] UiStorageTabLabels =
        {
            UiStorageTabWeapon, UiStorageTabArmor, UiStorageTabFood, UiStorageTabGift, UiStorageTabOther,
        };
        public const string UiLogTitle =
            "Assets/_Game/InternalAssets/운영기록/운영 기록.png";
        public const string UiLogTable =
            "Assets/_Game/InternalAssets/운영기록/Frame 79.png";
        public const string UiLogScroll =
            "Assets/_Game/InternalAssets/운영기록/image 83.png";
        public const string UiLogThumb =
            "Assets/_Game/InternalAssets/운영기록/image 84.png";
        /// <summary>운영 기록 표의 빈 칸 하나 (Frame 79에서 잘라 글자를 지운 것, 9-slice 테두리 8px).</summary>
        public const string UiLogCell =
            "Assets/_Game/InternalAssets/운영기록/log_cell.png";
        /// <summary>운영 기록 표의 날짜 칸 (작은 네모 + 날짜 칸, Frame 79에서 잘라 글자를 지운 것, 175×40 그대로 씀).</summary>
        public const string UiLogDateCell =
            "Assets/_Game/InternalAssets/운영기록/log_date_cell.png";
        public const string UiLogIcon =
            "Assets/_Game/InternalAssets/운영기록/image 118.png";
        public const string UiLogClose =
            "Assets/_Game/InternalAssets/운영기록/_레이어_1.png";
        public const string UiLobbyLogo =
            "Assets/_Game/InternalAssets/Lobby/_레이어_1.png";
        public const string TitleStudioLogo =
            "Assets/_Game/InternalAssets/Title/_레이어_1.png";
        public const string TitleLogo =
            "Assets/_Game/InternalAssets/Title/image 148.png";
        public const string TitleBanner =
            "Assets/_Game/InternalAssets/Title/image 158.png";
        public const string TitleBackground =
            "Assets/_Game/InternalAssets/Title/image 203.png";
        public const string TitleBtnTutorial =
            "Assets/_Game/InternalAssets/Title/Frame 74.png";
        public const string TitleBtnNewGame =
            "Assets/_Game/InternalAssets/Title/Frame 75.png";
        public const string TitleBtnContinue =
            "Assets/_Game/InternalAssets/Title/Frame 76.png";
        public const string TitleBtnSetting =
            "Assets/_Game/InternalAssets/Title/Frame 77.png";
        public const string TitleBtnQuit =
            "Assets/_Game/InternalAssets/Title/Frame 78.png";
        public const string UiPausePanel =
            "Assets/_Game/InternalAssets/Frame 107_pause.png";
        public const string UiPauseButton =
            "Assets/_Game/InternalAssets/Frame 107_button.png";
        public const string UiPauseReset =
            "Assets/_Game/InternalAssets/Frame 107_reset.png";
        /// <summary>화면 · 그래픽 탭 패널(graphic.png에서 값 표시를 지운 버전).</summary>
        public const string UiPauseGraphic =
            "Assets/_Game/InternalAssets/graphic_pause.png";
        public const string UiPauseCheckOn =
            "Assets/_Game/InternalAssets/graphic_check_on.png";
        public const string UiPauseCheckOff =
            "Assets/_Game/InternalAssets/graphic_check_off.png";
        // 방어 성공 결과 화면 (InternalAssets/DefenseSuccess)
        public const string UiDefenseDim =
            "Assets/_Game/InternalAssets/DefenseSuccess/Frame 92.png";
        public const string UiDefenseTop =
            "Assets/_Game/InternalAssets/DefenseSuccess/Frame 62.png";
        public const string UiDefenseBottom =
            "Assets/_Game/InternalAssets/DefenseSuccess/Frame 63.png";
        /// <summary>Frame 99에서 예시 결과 문구를 지운 버전(실제 결과는 코드가 씀).</summary>
        public const string UiDefensePanel =
            "Assets/_Game/InternalAssets/DefenseSuccess/Frame 99_panel.png";
        // 하루 시작 화면 (InternalAssets/NewDay)
        public const string UiNewDayBackground =
            "Assets/_Game/InternalAssets/NewDay/image 204.png";
        /// <summary>Frame 62에서 "DAY 4"를 지운 카드(모래시계 · 안내 문구).</summary>
        public const string UiNewDayCard =
            "Assets/_Game/InternalAssets/NewDay/NewDay_card.png";
        /// <summary>Frame 62에서 잘라 낸 "DAY" 글자.</summary>
        public const string UiNewDayLabel =
            "Assets/_Game/InternalAssets/NewDay/NewDay_label.png";
        // 엔딩 화면 (InternalAssets/Ending)
        /// <summary>방어 실패 패널 (InternalAssets/DefenseFail): 해골 · 방어 실패 · 구분선 · 문구 · 확인 버튼.</summary>
        public const string UiDefenseFailPanel =
            "Assets/_Game/InternalAssets/DefenseFail/Frame 99.png";
        /// <summary>전투 정보 창 빈 틀 (Battle/Frame 149 = 용사 · Frame 150 = 몬스터 배치 참고, 글자는 코드가 씀).</summary>
        public const string UiBattleInfoPanel =
            "Assets/_Game/InternalAssets/Battle/battle_panel_clean.png";
        // 게임 오버 화면 (InternalAssets/GameOver)
        public const string UiGameOverDim =
            "Assets/_Game/InternalAssets/GameOver/Frame 92.png";
        public const string UiGameOverTop =
            "Assets/_Game/InternalAssets/GameOver/Frame 62.png";
        public const string UiGameOverBottom =
            "Assets/_Game/InternalAssets/GameOver/Frame 63.png";
        /// <summary>GameOver Frame 99에서 예시 문구(사유 · DAY N 생존)를 지운 버전(실제 값은 코드가 씀).</summary>
        public const string UiGameOverPanel =
            "Assets/_Game/InternalAssets/GameOver/Frame 99_panel.png";
        public const string UiEndingPortal =
            "Assets/_Game/InternalAssets/Ending/image 161.png";
        /// <summary>Frame 99에서 예시 문구(30일 · DAY 1 · N마리 · NNN)를 지운 버전. 실제 값은 코드가 씀.</summary>
        public const string UiEndingPanel =
            "Assets/_Game/InternalAssets/Ending/Ending_panel.png";
        /// <summary>교감 씬 몬스터 정보 창(빈 아트 1170×1344).</summary>
        // 교감(상호작용) 화면 (InternalAssets/interact) — 글자는 지운 버전, 실제 값은 코드가 Galmuri로 쓴다
        public const string UiInteractInfo =
            "Assets/_Game/InternalAssets/Interaction/Frame 107_clean.png";
        public const string UiInteractTopBar =
            "Assets/_Game/InternalAssets/Interaction/Frame 61_clean.png";
        public const string UiInteractDialogue =
            "Assets/_Game/InternalAssets/Interaction/image 32.png";
        public const string UiInteractObserve =
            "Assets/_Game/InternalAssets/Interaction/Frame 108.png";
        public const string UiInteractGift =
            "Assets/_Game/InternalAssets/Interaction/Frame 62.png";
        public const string UiInteractNext =
            "Assets/_Game/InternalAssets/Interaction/Frame 28.png";
        /// <summary>전략 해금 팝업(Unlock.png에서 예시 글자를 지운 버전).</summary>
        public const string UiUnlockPanel =
            "Assets/_Game/InternalAssets/Unlock_clean.png";
        // 몬스터 클릭 정보 카드 (InternalAssets/inspect.png에서 글자 · HP 바 · 하트 · X를 뺀 판 + 아이콘 조각)
        public const string UiInspectPanel =
            "Assets/_Game/InternalAssets/inspect_clean.png";
        /// <summary>정보 카드 넓힌 판 (inspect_clean을 가로 +160 · 세로 +24, 장식은 가운데 그대로). 736×411.</summary>
        public const string UiInspectPanelWide =
            "Assets/_Game/InternalAssets/inspect_clean_wide.png";
        /// <summary>화면 양옆 방 이동 화살표 (13×15 픽셀, 2026-12-02)</summary>
        public const string UiRoomArrowLeft = "Assets/_Game/InternalAssets/room_arrow_left.png";
        public const string UiRoomArrowRight = "Assets/_Game/InternalAssets/room_arrow_right.png";
        public const string UiInspectHeart =
            "Assets/_Game/InternalAssets/inspect_heart.png";
        public const string UiInspectClose =
            "Assets/_Game/InternalAssets/inspect_close.png";
        public const string UiInteractPanel =
            "Assets/_Game/InternalAssets/Interaction/interact.png";
        // ── 장비 아이콘 19종 (InternalAssets/equipicon, 2026-11-30) ── 경로는 GameDefs 장비 정의가 쓴다
        public const string EquipThiefDagger = "Assets/_Game/InternalAssets/equipicon/equip/weapons/Thief_s_Dagger.png";
        public const string EquipPoisonArrow = "Assets/_Game/InternalAssets/equipicon/equip/weapons/Poison_Arrow.png";
        public const string EquipMoltenSword = "Assets/_Game/InternalAssets/equipicon/equip/weapons/Molten_Iron_Sword.png";
        public const string EquipFirePotion = "Assets/_Game/InternalAssets/equipicon/equip/weapons/Fire_Potion.png";
        public const string EquipShortMorningstar = "Assets/_Game/InternalAssets/equipicon/equip/weapons/Short_Handled_Morningstar.png";
        public const string EquipScrapSword = "Assets/_Game/InternalAssets/equipicon/equip/weapons/Scrap_Iron_Sword.png";
        public const string EquipOldWoodBow = "Assets/_Game/InternalAssets/equipicon/equip/weapons/Oldwood_Bow.png";
        public const string EquipHeroSword = "Assets/_Game/InternalAssets/equipicon/equip/weapons/Hero_s_Sword.png";
        public const string EquipCrossbow = "Assets/_Game/InternalAssets/equipicon/equip/weapons/Crossbow.png";
        public const string EquipArcherBow = "Assets/_Game/InternalAssets/equipicon/equip/weapons/Archer_s_Bow.png";
        public const string EquipWoodenClub = "Assets/_Game/InternalAssets/equipicon/equip/weapons/Wooden_Club.png";
        public const string EquipInvertedCross = "Assets/_Game/InternalAssets/equipicon/equip/armors/Inverted_Cross.png";
        public const string EquipBerserkerHelm = "Assets/_Game/InternalAssets/equipicon/equip/armors/Berserker_s_Helm.png";
        public const string EquipScrapHeavyArmor = "Assets/_Game/InternalAssets/equipicon/equip/armors/Scrap_Iron_Heavy_Armor.png";
        public const string EquipWornLeatherArmor = "Assets/_Game/InternalAssets/equipicon/equip/armors/Worn_Leather_Armor.png";
        public const string EquipSteelHeavyArmor = "Assets/_Game/InternalAssets/equipicon/equip/armors/Steel_Heavy_Armor.png";
        public const string EquipLeatherArmor = "Assets/_Game/InternalAssets/equipicon/equip/armors/Leather_Armor.png";
        public const string EquipHeroHeavyArmor = "Assets/_Game/InternalAssets/equipicon/equip/armors/Hero_s_Heavy_Armor.png";
        public const string EquipArcherLeatherArmor = "Assets/_Game/InternalAssets/equipicon/equip/armors/Archer_s_Leather_Armor.png";

        // ── 음식 아이콘 20종 (InternalAssets/food, 2026-12-04) ── 경로는 FoodCatalog가 쓴다
        public const string FoodBlackBread = "Assets/_Game/InternalAssets/food/검은빵.png";
        public const string FoodPotatoSoup = "Assets/_Game/InternalAssets/food/감자수프.png";
        public const string FoodMushroomSoup = "Assets/_Game/InternalAssets/food/버섯 수프.png";
        public const string FoodCheese = "Assets/_Game/InternalAssets/food/치즈.png";
        public const string FoodBoiledEgg = "Assets/_Game/InternalAssets/food/삶은 달걀.png";
        public const string FoodRoastDrumstick = "Assets/_Game/InternalAssets/food/구운 닭다리.png";
        public const string FoodRoastMeat = "Assets/_Game/InternalAssets/food/통구이 고기.png";
        public const string FoodSausage = "Assets/_Game/InternalAssets/food/소시지.png";
        public const string FoodSmokedMeat = "Assets/_Game/InternalAssets/food/훈제 고기.png";
        /// <summary>고기 스튜 전용 그림 (2026-12-04 추가된 고기스튜.png)</summary>
        public const string FoodMeatStew = "Assets/_Game/InternalAssets/food/고기스튜.png";
        public const string FoodGrilledFish = "Assets/_Game/InternalAssets/food/생선구이.png";
        public const string FoodFishSoup = "Assets/_Game/InternalAssets/food/생선 수프.png";
        public const string FoodMushroomSkewer = "Assets/_Game/InternalAssets/food/버섯 꼬치.png";
        public const string FoodBakedPotato = "Assets/_Game/InternalAssets/food/구운 감자.png";
        public const string FoodApplePie = "Assets/_Game/InternalAssets/food/사과 파이.png";
        public const string FoodHoneyCookie = "Assets/_Game/InternalAssets/food/꿀 쿠키.png";
        public const string FoodChocolateCake = "Assets/_Game/InternalAssets/food/초콜릿 케이크.png";
        public const string FoodSlimeJelly = "Assets/_Game/InternalAssets/food/슬라임 젤리.png";
        public const string FoodManaMushroomStew = "Assets/_Game/InternalAssets/food/마력 버섯 스튜.png";
        public const string FoodLavaSpicyStew = "Assets/_Game/InternalAssets/food/용암 매운탕.png";

        /// <summary>장비 아이콘 (equipicon). 정의에 경로가 없으면 null.</summary>
        public static Sprite EquipIcon(string equipmentId)
        {
            var def = GameDefs.GetEquipment(equipmentId);
            if (def == null || string.IsNullOrEmpty(def.IconPath))
                return null;
            return TitleSprite(def.IconPath);
        }

        // ── 던전 방 배경 (InternalAssets/dungeon) ──
        // _1 = 기본 방 · _2 / _3 = 설계에서 사는 방. (파일 이름의 .png.png는 원본 그대로)
        // 2026-12-02: 일상 · 설계 · 전투 모두 battle 배경 하나로 통일 (Daily · normal 그림은 폴더에서 지움)
        public const string RoomBattle1 = "Assets/_Game/InternalAssets/dungeon/Dungeon_battle_background_1.png";
        public const string RoomBattle2 = "Assets/_Game/InternalAssets/dungeon/Dungeon_battle_background_2.png.png";
        public const string RoomBattle3 = "Assets/_Game/InternalAssets/dungeon/Dungeon_battle_background_3.png.png";

        /// <summary>코어 방 배경 (2026-12-04): 방을 모두 뚫리면 코어 파괴 연출이 벌어지는 방</summary>
        public const string RoomCore = "Assets/_Game/InternalAssets/dungeon/Core_Map.png";

        static readonly string[] RoomBattlePaths = { RoomBattle1, RoomBattle2, RoomBattle3 };

        /// <summary>방 번호(0 = 기본 방)에 맞는 배경 그림. 씬 종류와 관계없이 battle 배경을 쓴다.</summary>
        public static Sprite RoomBackground(RoomLayout.SceneKind kind, int room)
        {
            if (room == RoomLayout.CoreRoomIndex)
                return TitleSprite(RoomCore);
            room = Mathf.Clamp(room, 0, RoomBattlePaths.Length - 1);
            return TitleSprite(RoomBattlePaths[room]);
        }
        public const string UiGoblinFront =
            "Assets/_Game/InternalAssets/Interaction/goblin_front.png";
        /// <summary>교감 화면 오크 흉상: Fantasy Mega Pack Portraits/orc.png에서 배경을 지우고 4배 확대한 그림.</summary>
        public const string UiOrcFront =
            "Assets/_Game/InternalAssets/Interaction/orc_front.png";
        // ── 교감 화면 몬스터 표정 (InternalAssets/MonsterInteraction, 2026-12-05) ──
        // 고블린 기본 표정은 예전 goblin_front.png. 오크 · 웨어울프 파일 이름의 'argry'는 원본 그대로.
        const string FaceDir = "Assets/_Game/InternalAssets/MonsterInteraction/";
        public const string FaceGoblinHappy = FaceDir + "goblin_happy.png";
        public const string FaceGoblinSad = FaceDir + "goblin_sad.png";
        public const string FaceGoblinAngry = FaceDir + "goblin_angry.png";
        public const string FaceOrcNormal = FaceDir + "Ork_normal.png";
        public const string FaceOrcHappy = FaceDir + "Ork_happy.png";
        public const string FaceOrcSad = FaceDir + "Ork_sad.png";
        public const string FaceOrcAngry = FaceDir + "Ork_argry.png";
        public const string FaceWerewolfNormal = FaceDir + "Werewolf_normal.png";
        public const string FaceWerewolfHappy = FaceDir + "Werewolf_happy.png";
        public const string FaceWerewolfSad = FaceDir + "Werewolf_sad.png";
        public const string FaceWerewolfAngry = FaceDir + "Werewolf_argry.png";

        /// <summary>종족 · 표정별 교감 화면 전신 그림 경로. 그 종족 그림이 없으면 null.</summary>
        public static string MonsterFacePath(string speciesId, MonsterFace face)
        {
            if (string.IsNullOrEmpty(speciesId) || GameDefs.IsGoblin(speciesId))
            {
                switch (face)
                {
                    case MonsterFace.Happy: return FaceGoblinHappy;
                    case MonsterFace.Sad: return FaceGoblinSad;
                    case MonsterFace.Angry: return FaceGoblinAngry;
                    default: return UiGoblinFront;
                }
            }
            if (speciesId == GameDefs.Orc)
            {
                switch (face)
                {
                    case MonsterFace.Happy: return FaceOrcHappy;
                    case MonsterFace.Sad: return FaceOrcSad;
                    case MonsterFace.Angry: return FaceOrcAngry;
                    default: return FaceOrcNormal;
                }
            }
            if (speciesId == GameDefs.Werewolf)
            {
                switch (face)
                {
                    case MonsterFace.Happy: return FaceWerewolfHappy;
                    case MonsterFace.Sad: return FaceWerewolfSad;
                    case MonsterFace.Angry: return FaceWerewolfAngry;
                    default: return FaceWerewolfNormal;
                }
            }
            return null;
        }

        /// <summary>표정 그림. 그 표정이 없으면 기본 표정, 그것도 없으면 null.</summary>
        public static Sprite MonsterFaceSprite(string speciesId, MonsterFace face)
        {
            string path = MonsterFacePath(speciesId, face);
            var sprite = string.IsNullOrEmpty(path) ? null : TitleSprite(path);
            if (sprite == null && face != MonsterFace.Normal)
            {
                path = MonsterFacePath(speciesId, MonsterFace.Normal);
                sprite = string.IsNullOrEmpty(path) ? null : TitleSprite(path);
            }
            return sprite;
        }

        // ── 상인 몬스터 구매창 (InternalAssets/merchant, Figma 2191×1232 기준 조각) ──
        public const string ShopBackground = "Assets/_Game/InternalAssets/merchant/image 194.png";
        /// <summary>상단 바(남은 체류 · 솔 · 돌아가기)에서 숫자를 지운 판. 숫자는 코드가 그린다.</summary>
        public const string ShopTopBar = "Assets/_Game/InternalAssets/merchant/merchant_bar_clean.png";
        public const string ShopChain = "Assets/_Game/InternalAssets/merchant/image 173.png";
        public const string ShopShortChain = "Assets/_Game/InternalAssets/merchant/image 195.png";
        public const string ShopCageFloor = "Assets/_Game/InternalAssets/merchant/image 167.png";
        public const string ShopCage = "Assets/_Game/InternalAssets/merchant/image 168.png";
        public const string ShopCageOpen = "Assets/_Game/InternalAssets/merchant/image 184.png";
        public const string ShopLock = "Assets/_Game/InternalAssets/merchant/image 110.png";
        public const string ShopTagGoblin = "Assets/_Game/InternalAssets/merchant/Frame 131.png";
        public const string ShopTagOrc = "Assets/_Game/InternalAssets/merchant/Frame 130.png";
        public const string ShopTagWerewolf = "Assets/_Game/InternalAssets/merchant/Frame 129.png";
        public const string ShopTagUnknown = "Assets/_Game/InternalAssets/merchant/Frame 133.png";
        public const string ShopSellButton = "Assets/_Game/InternalAssets/merchant/Frame 135.png";
        // 상인 창 개편 (2026-11-30): 시안(감옥-구입 *.png)에서 글자 · 아이콘을 지운 판 (merchant/ui)
        public const string ShopListBackground = "Assets/_Game/InternalAssets/merchant/ui/shop_list_bg.png";
        public const string ShopEquipBackground = "Assets/_Game/InternalAssets/merchant/ui/shop_equip_bg.png";
        public const string ShopToast = "Assets/_Game/InternalAssets/merchant/ui/shop_toast.png";
        public const string ShopButtonBlank = "Assets/_Game/InternalAssets/merchant/ui/shop_button.png";
        public const string ShopScrollKnob = "Assets/_Game/InternalAssets/merchant/ui/shop_scroll_knob.png";
        /// <summary>구매 · 판매 확인 상자</summary>
        public const string ShopConfirm = "Assets/_Game/InternalAssets/merchant/image 32.png";
        // ── 상인 도착 화면 = 수레 고르기 (InternalAssets/Manager of Dungeon (5), 2026-12-02) ──
        public const string MerchantArrivalPortrait = "Assets/_Game/InternalAssets/Manager of Dungeon (5)/image 215.png";
        public const string MerchantArrivalBubble = "Assets/_Game/InternalAssets/Manager of Dungeon (5)/image 81.png";
        /// <summary>몬스터 장비 수레 (무기 5 · 방어구 5 · 음식 12)</summary>
        public const string MerchantCartEquipment = "Assets/_Game/InternalAssets/Manager of Dungeon (5)/Frame 164.png";
        /// <summary>몬스터 수레 (구매 철창 4 · 판매 슬롯 1)</summary>
        public const string MerchantCartMonster = "Assets/_Game/InternalAssets/Manager of Dungeon (5)/Frame 165.png";
        public const string MerchantArrowLeft = "Assets/_Game/InternalAssets/Manager of Dungeon (5)/Union.png";
        public const string MerchantArrowRight = "Assets/_Game/InternalAssets/Manager of Dungeon (5)/Union-1.png";
        /// <summary>상인 도착 화면의 마차 (InternalAssets/carriage, 1312×1199). 가운데 검은 칸에 수레 이름 · 물건 수를 쓴다.</summary>
        public const string MerchantCarriageMonster = "Assets/_Game/InternalAssets/carriage/정갈한 보랏빛 대형 마차-1.png";
        public const string MerchantCarriageEquipment = "Assets/_Game/InternalAssets/carriage/정갈한 숲빛 대형 덮개 마차-2.png";
        /// <summary>'던전으로 돌아가기' 버튼</summary>
        public const string MerchantReturnButton = "Assets/_Game/InternalAssets/Manager of Dungeon (5)/Frame 103.png";
        public const string UiDesk =
            "Assets/_Game/InternalAssets/Interaction/desk.png";
        public const string UiInteractionBackground =
            "Assets/_Game/InternalAssets/interaction_background_1920x1080.png";
        // 배경 음악 (Audio/Music, 2026-12-04 교체): 메인(생활 · 설계) · 전투 · 미니게임
        public const string AudioDungeon =
            "Assets/_Game/Audio/Music/MainTheme.mp3";
        public const string AudioBattle =
            "Assets/_Game/Audio/Music/Battle.mp3";
        public const string AudioMinigame =
            "Assets/_Game/Audio/Music/MiniGame.mp3";
        // ── 폰트 (Fonts) ── 게임 UI 전체 기본 = Galmuri11(픽셀 폰트). 아트의 N 자리 숫자도 이 폰트로 쓴다.
        public const string FontGalmuri =
            "Assets/_Game/Fonts/Galmuri11.ttf";
        public const string FontGalmuriBold =
            "Assets/_Game/Fonts/Galmuri11-Bold.ttf";
        public const string FontGalmuriCondensed =
            "Assets/_Game/Fonts/Galmuri11-Condensed.ttf";
        /// <summary>Galmuri에 없는 글자(특수 기호 등)용 대체 폰트.</summary>
        public const string FontMalgun =
            "Assets/_Game/Fonts/MalgunGothic.ttf";
        public const string KoreanFontPath = FontGalmuri;

        static Font _koreanFont;
        static Font _boldFont;
        static Font _condensedFont;

        static Material _spriteMaterial;
        static Sprite _frame61;
        static Sprite _frame64;
        static Sprite _frame64Box;
        static Sprite[] _frame7Buttons;
        static Sprite _storageTitle;
        static Sprite _storageGrid;
        static Sprite _storageTabs;
        static Sprite _storageDetail;
        static Sprite _storageScroll;
        static Sprite _storageThumb;
        static Sprite _storageChest;
        static Sprite _storageClose;
        static Sprite _logTitle;
        static Sprite _logTable;
        static Sprite _logScroll;
        static Sprite _logThumb;
        static Sprite _logIcon;
        static Sprite _logClose;
        static Sprite _lobbyLogo;
        static Sprite _goblinFront;
        static Sprite _orcFront;
        static Sprite _desk;
        static Sprite _interactionBackground;

        public static Material SpriteMaterial()
        {
            if (_spriteMaterial == null)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader != null)
                    _spriteMaterial = new Material(shader);
            }

            return _spriteMaterial;
        }

        public static void ApplySpriteMaterial(SpriteRenderer renderer)
        {
            if (renderer == null)
                return;

            var material = SpriteMaterial();
            if (material != null)
                renderer.sharedMaterial = material;
            renderer.enabled = true;
        }

        public static RuntimeAnimatorController LoadController(string path)
        {
#if UNITY_EDITOR
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
            if (controller != null)
                return controller;
#endif
            return ArtCatalog.Main<RuntimeAnimatorController>(path);
        }

        public static GameObject LoadPrefab(string path)
        {
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null)
                return prefab;
#endif
            return ArtCatalog.Main<GameObject>(path);
        }

        public static Sprite LoadSprite(string path)
        {
#if UNITY_EDITOR
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null)
                return sprite;

            var assets = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int i = 0; i < assets.Length; i++)
            {
                sprite = assets[i] as Sprite;
                if (sprite != null)
                    return sprite;
            }
#endif
            return ArtCatalog.FirstSprite(path);
        }

        public static Sprite UiTopBar()
        {
            if (_frame61 == null)
                _frame61 = LoadFullSprite(UiFrame61Hud);
            if (_frame61 == null)
                _frame61 = LoadFullSprite(UiFrame61);
            return _frame61;
        }

        public static Sprite UiButton()
        {
            if (_frame64 == null)
                _frame64 = LoadFullSprite(UiFrame64);
            return _frame64;
        }

        public static Sprite UiButtonBox()
        {
            if (_frame64Box == null)
            {
                _frame64Box = LoadNamedSprite(UiFrame64, "Frame 64_0");
                if (_frame64Box == null)
                    _frame64Box = UiButton();
            }

            return _frame64Box;
        }

        public static Sprite StorageTitle() => CacheFull(ref _storageTitle, UiStorageTitle);
        public static Sprite StorageGrid() => CacheFull(ref _storageGrid, UiStorageGrid);
        public static Sprite StorageTabs() => CacheFull(ref _storageTabs, UiStorageTabs);
        public static Sprite StorageDetail() => CacheFull(ref _storageDetail, UiStorageDetail);
        public static Sprite StorageScroll() => CacheFull(ref _storageScroll, UiStorageScroll);
        public static Sprite StorageThumb() => CacheFull(ref _storageThumb, UiStorageThumb);
        public static Sprite StorageChest() => CacheFull(ref _storageChest, UiStorageChest);
        public static Sprite StorageClose() => CacheFull(ref _storageClose, UiStorageClose);
        public static Sprite LogTitle() => CacheFull(ref _logTitle, UiLogTitle);
        public static Sprite LogTable() => CacheFull(ref _logTable, UiLogTable);
        public static Sprite LogScroll() => CacheFull(ref _logScroll, UiLogScroll);
        public static Sprite LogThumb() => CacheFull(ref _logThumb, UiLogThumb);
        public static Sprite LogIcon() => CacheFull(ref _logIcon, UiLogIcon);
        static Sprite _logCell;
        /// <summary>운영 기록 칸 (9-slice, 점 필터). Image.Type.Sliced로 쓴다.</summary>
        public static Sprite LogCell()
        {
            if (_logCell == null)
            {
                var tex = LoadTexture(UiLogCell);
                if (tex != null)
                {
                    tex.filterMode = FilterMode.Point;
                    _logCell = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f),
                        100f, 0, SpriteMeshType.FullRect, new Vector4(8f, 8f, 8f, 8f));
                }
            }
            return _logCell;
        }
        static Sprite _logDateCell;
        /// <summary>운영 기록 날짜 칸 (점 필터).</summary>
        public static Sprite LogDateCell()
        {
            if (_logDateCell == null)
            {
                var tex = LoadTexture(UiLogDateCell);
                if (tex != null)
                    tex.filterMode = FilterMode.Point;
                _logDateCell = LoadFullSprite(UiLogDateCell);
            }
            return _logDateCell;
        }
        public static Sprite LogClose() => CacheFull(ref _logClose, UiLogClose);
        public static Sprite LobbyLogo() => CacheFull(ref _lobbyLogo, UiLobbyLogo);
        /// <summary>지금 씬 · 지금 방의 배경 (RoomBackground).</summary>
        public static Sprite DungeonMap() => RoomBackground(RoomLayout.CurrentKind, RoomLayout.ActiveRoom);
        public static Sprite GoblinFront() => CacheFull(ref _goblinFront, UiGoblinFront);
        public static Sprite OrcFront() => CacheFull(ref _orcFront, UiOrcFront);
        static Sprite _slotBox;
        /// <summary>격자 없는 빈 네모 칸 (없으면 기존 버튼 틀).</summary>
        static Sprite _coreSprite;
        /// <summary>코어 그림 한 장 전체 (Core.png).</summary>
        public static Sprite CoreSprite() => CacheFull(ref _coreSprite, UiCore);
        static Sprite _sideButtonBox;
        /// <summary>'파밍' · '미니게임' 버튼 틀 (픽셀 그림이라 점 필터로).</summary>
        public static Sprite SideButtonBox()
        {
            if (_sideButtonBox == null)
            {
                var tex = LoadTexture(UiSideButtonBox);
                if (tex != null)
                    tex.filterMode = FilterMode.Point;
                _sideButtonBox = LoadFullSprite(UiSideButtonBox);
            }
            return _sideButtonBox;
        }
        public static Sprite SlotBox() => Or(CacheFull(ref _slotBox, UiSlotBox), UiButtonBox());
        public static Sprite Desk() => CacheFull(ref _desk, UiDesk);
        public static Sprite InteractionBackground() => CacheFull(ref _interactionBackground, UiInteractionBackground);

        static readonly System.Collections.Generic.Dictionary<string, Sprite> _titleSprites =
            new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>경로별로 캐시하는 전체 스프라이트(타이틀 화면 · 일시정지 창 등).</summary>
        public static Sprite TitleSprite(string path)
        {
            if (_titleSprites.TryGetValue(path, out var cached) && cached != null)
                return cached;

            var sprite = LoadFullSprite(path);
            if (sprite != null)
                _titleSprites[path] = sprite;
            return sprite;
        }

        /// <summary>a가 없으면(Unity 기준 null) b. UnityEngine.Object에는 ?? 연산자가 안전하지 않아서 쓴다.</summary>
        public static Sprite Or(Sprite a, Sprite b) => a != null ? a : b;

        static Sprite CacheFull(ref Sprite cache, string path)
        {
            if (cache == null)
                cache = LoadFullSprite(path);
            return cache;
        }

        public static Sprite UiDesignIcon(int index)
        {
            EnsureFrame7Buttons();
            if (_frame7Buttons == null || _frame7Buttons.Length == 0)
                return null;

            if (index < 0)
                index = 0;
            if (index >= _frame7Buttons.Length)
                index = _frame7Buttons.Length - 1;
            return _frame7Buttons[index];
        }

        static void EnsureFrame7Buttons()
        {
            if (_frame7Buttons != null)
                return;

            _frame7Buttons = new Sprite[7];
            var tex = LoadTexture(UiFrame7);
            if (tex == null)
                return;

            float[] x = { 0f, 81f, 164f, 242f, 330f, 412f, 495f };
            for (int i = 0; i < 7; i++)
            {
                float width = i < 6 ? x[i + 1] - x[i] : tex.width - x[i];
                if (width < 1f)
                    width = 60f;
                var sprite = Sprite.Create(
                    tex,
                    new Rect(x[i], 0f, width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f);
                sprite.name = "Frame7_" + i;
                sprite.hideFlags = HideFlags.DontSave;
                _frame7Buttons[i] = sprite;
            }
        }

        public static Texture2D LoadTexture(string path)
        {
#if UNITY_EDITOR
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null)
                return tex;
#endif
            return ArtCatalog.Texture(path);
        }

        public static Sprite LoadNamedSprite(string path, string spriteName)
        {
#if UNITY_EDITOR
            var assets = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int i = 0; i < assets.Length; i++)
            {
                var sprite = assets[i] as Sprite;
                if (sprite != null && sprite.name == spriteName)
                    return sprite;
            }
#else
            var named = ArtCatalog.NamedSprite(path, spriteName);
            if (named != null)
                return named;
#endif
            return LoadSprite(path);
        }

        public static Sprite LoadFullSprite(string path)
        {
            var tex = LoadTexture(path);
            if (tex == null)
                return LoadSprite(path);

            var sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f);
            sprite.name = System.IO.Path.GetFileNameWithoutExtension(path) + "_Full";
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        /// <summary>게임 기본 폰트(Galmuri11). 없으면 맑은 고딕 → OS 폰트.</summary>
        public static Font KoreanFont()
        {
            if (_koreanFont != null)
                return _koreanFont;
            _koreanFont = LoadFont(KoreanFontPath);
            if (_koreanFont == null)
                _koreanFont = LoadFont(FontMalgun);
            if (_koreanFont == null)
            {
                _koreanFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Malgun Gothic", "맑은 고딕", "Gulim", "Dotum", "Arial Unicode MS", "Arial" },
                    40);
            }

            return _koreanFont;
        }

        /// <summary>굵은 글씨용 Galmuri11-Bold (제목 · 강조 숫자). 없으면 기본 폰트.</summary>
        public static Font BoldFont()
        {
            if (_boldFont == null)
                _boldFont = LoadFont(FontGalmuriBold);
            return _boldFont != null ? _boldFont : KoreanFont();
        }

        /// <summary>좁은 칸용 Galmuri11-Condensed. 없으면 기본 폰트.</summary>
        public static Font CondensedFont()
        {
            if (_condensedFont == null)
                _condensedFont = LoadFont(FontGalmuriCondensed);
            return _condensedFont != null ? _condensedFont : KoreanFont();
        }

        static Font LoadFont(string path)
        {
            Font font = null;
#if UNITY_EDITOR
            font = AssetDatabase.LoadAssetAtPath<Font>(path);
#endif
            if (font == null)
                font = ArtCatalog.Main<Font>(path);
            return font;
        }

        public static AudioClip DungeonBgm() => LoadAudio(AudioDungeon);
        public static AudioClip BattleBgm() => LoadAudio(AudioBattle);
        public static AudioClip MinigameBgm() => LoadAudio(AudioMinigame);

        public static AudioClip LoadAudio(string path)
        {
#if UNITY_EDITOR
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null)
                return clip;
#endif
            return ArtCatalog.Main<AudioClip>(path);
        }
    }
}
