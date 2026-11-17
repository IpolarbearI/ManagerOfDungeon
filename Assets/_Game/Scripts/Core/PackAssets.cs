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
        public const string SpikeIdle =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/Sprites/Tiles/Traps/spikes_0.png";
        public const string SpikeActive =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/Sprites/Tiles/Traps/spikes_1.png";
        public const string OldWoodBow =
            "Assets/_Game/ExternalAssets/Fantasy_Mega_Pack/UI/Icons/icons_ranged_1.png";
        /// <summary>활 장착 몬스터가 쏘는 화살 (32×32, 오른쪽 위 45°를 향한 그림).</summary>
        public const string ArrowProjectile =
            "Assets/_Game/ExternalAssets/Pixel Art Icon Pack - RPG/Texture/Weapon & Tool/Arrow.png";
        public const string HeldBow =
            "Assets/_Game/ExternalAssets/Pixel Art Icon Pack - RPG/Texture/Weapon & Tool/Bow.png";
        public const string ScrapSwordIcon =
            "Assets/_Game/ExternalAssets/Pixel Art Icon Pack - RPG/Texture/Weapon & Tool/Iron Sword.png";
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
            "Assets/_Game/InternalAssets/interact/Frame 107_clean.png";
        public const string UiInteractTopBar =
            "Assets/_Game/InternalAssets/interact/Frame 61_clean.png";
        public const string UiInteractDialogue =
            "Assets/_Game/InternalAssets/interact/image 32.png";
        public const string UiInteractObserve =
            "Assets/_Game/InternalAssets/interact/Frame 108.png";
        public const string UiInteractGift =
            "Assets/_Game/InternalAssets/interact/Frame 62.png";
        public const string UiInteractNext =
            "Assets/_Game/InternalAssets/interact/Frame 28.png";
        /// <summary>전략 해금 팝업(Unlock.png에서 예시 글자를 지운 버전).</summary>
        public const string UiUnlockPanel =
            "Assets/_Game/InternalAssets/Unlock_clean.png";
        // 몬스터 클릭 정보 카드 (InternalAssets/inspect.png에서 글자 · HP 바 · 하트 · X를 뺀 판 + 아이콘 조각)
        public const string UiInspectPanel =
            "Assets/_Game/InternalAssets/inspect_clean.png";
        public const string UiInspectHeart =
            "Assets/_Game/InternalAssets/inspect_heart.png";
        public const string UiInspectClose =
            "Assets/_Game/InternalAssets/inspect_close.png";
        public const string UiInteractPanel =
            "Assets/_Game/InternalAssets/interact/interact.png";
        public const string UiDungeonMap =
            "Assets/_Game/InternalAssets/dungeon_1920x1080.png";
        public const string UiGoblinFront =
            "Assets/_Game/InternalAssets/goblin_front.png";
        public const string UiDesk =
            "Assets/_Game/InternalAssets/desk.png";
        public const string UiInteractionBackground =
            "Assets/_Game/InternalAssets/interaction_background_1920x1080.png";
        public const string AudioDungeon =
            "Assets/_Game/Audio/Music/dungeon.mp3";
        public const string AudioBattle =
            "Assets/_Game/Audio/Music/battle.mp3";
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
        static Sprite _dungeonMap;
        static Sprite _goblinFront;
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
        public static Sprite LogClose() => CacheFull(ref _logClose, UiLogClose);
        public static Sprite LobbyLogo() => CacheFull(ref _lobbyLogo, UiLobbyLogo);
        public static Sprite DungeonMap() => CacheFull(ref _dungeonMap, UiDungeonMap);
        public static Sprite GoblinFront() => CacheFull(ref _goblinFront, UiGoblinFront);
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
