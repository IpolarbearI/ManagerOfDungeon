using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    [ExecuteAlways]
    public sealed class DungeonRoomScreen : MonoBehaviour
    {
        const string CanvasName = "DungeonCanvas";
        // 설계 씬 '배치' 버튼: 일단 숨김 (다시 쓰려면 true)
        const bool ShowPlaceButton = false;
        const int UiVersion = 29;   // 29: 함정 팔레트 끝에 '일괄 제거' 버튼 · 28: 상인 버튼 삭제(상인은 편지함 · 첫 도착으로만) · 27: 함정·지형 버튼도 방 구매처럼 위 가격 · 아래 이름 · 26: 지형 팔레트에 방 구매 버튼 2개   // 22: 함정·지형 팔레트 · 23: 상인 버튼 · 24: 코어 강화 버튼 숨김 · 25: 설계 씬 배치 버튼
        const float Frame61Width = 2191f;
        const float Frame61Height = 124f;

        static readonly Color FieldColor = new Color(0.73f, 0.73f, 0.73f, 1f);
        static readonly Color BarColor = new Color(0.16f, 0.16f, 0.18f, 1f);
        static readonly Color LineColor = new Color(0.12f, 0.12f, 0.12f, 1f);
        static readonly Color FillColor = new Color(0.93f, 0.93f, 0.93f, 1f);
        static readonly Color TextDark = new Color(0.15f, 0.15f, 0.15f, 1f);
        static readonly Color ChipColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        static readonly Color ToolColor = new Color(0.27f, 0.27f, 0.27f, 1f);
        static readonly Color ToolIcon = new Color(0.92f, 0.92f, 0.92f, 1f);

        [SerializeField] int builtVersion;

        Font _font;
        StorageView _storageView;
        OpsLogView _logView;
        Sprite _squareSprite;
        Sprite _circleSprite;
        bool _demoBound;
        bool _designMenuOpen;
        bool _trapPaletteOpen;
        bool _terrainPaletteOpen;
        bool _storageOpen;
        bool _logOpen;
        IDungeonScreenHost _host;
        Text _hudDay;
        Text _hudClock;
        Text _hudRoom;
        Text _hudSol;
        Text _hudAsset;
        Image[] _hudCoinShade;

        void OnEnable()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.EditorApplication.delayCall -= EnsureUi;
                UnityEditor.EditorApplication.delayCall += EnsureUi;
                return;
            }
#endif
            EnsureUi();
        }

        void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall -= EnsureUi;
#endif
        }

        void EnsureUi()
        {
            if (this == null || !isActiveAndEnabled)
                return;

            _font = ResolveFont();
            EnsureSprites();
            EnsureCamera();
            EnsureEventSystem();

            if (builtVersion != UiVersion || transform.Find(CanvasName) == null)
                RebuildUi();

            ApplyFonts();
            ApplyUiFrames();
            ApplyDungeonMap();
            if (Application.isPlaying)
            {
                DestroyPreview("WarriorVisuals");
                DestroyPreview("HeroVisuals");
            }
            else
            {
                SpawnWarriorVisuals();
            }
        }

        void Start()
        {
            if (Application.isPlaying)
            {
                // 본 게임에서는 GameDirector가 곡을 고른다(생활 · 설계 = 일상 곡, 침입 = 전투 곡).
                // 여기서 전투 곡을 틀면 생활 · 설계 씬에 들어올 때마다 일상 곡이 끊겼다 (2026-12-04)
                if (!GameSession.IsGame)
                    GameMusic.PlayBattle();
                BindDemo();
            }
        }

        void RebuildUi()
        {
            _storageOpen = false;
            _logOpen = false;
            _designMenuOpen = false;
            _trapPaletteOpen = false;

            var existing = transform.Find(CanvasName);
            if (existing != null)
            {
                existing.name = CanvasName + "_Old";
                if (Application.isPlaying)
                    Destroy(existing.gameObject);
                else
                    DestroyImmediate(existing.gameObject);
            }

            BuildUi();
            builtVersion = UiVersion;
#if UNITY_EDITOR
            if (!Application.isPlaying)
                UnityEditor.EditorUtility.SetDirty(this);
#endif
        }

        void BuildUi()
        {
            var canvasGo = new GameObject(CanvasName);
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<GraphicRaycaster>();
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            CreateTopBar(canvasGo.transform);
            CreateDesignDock(canvasGo.transform);
            CreateStoragePanel(canvasGo.transform);
            CreateLogPanel(canvasGo.transform);
            CreateUnitCard(canvasGo.transform);
            CreateBottomBar(canvasGo.transform);
        }

        void CreateTopBar(Transform parent)
        {
            var bar = CreatePanel(parent, "TopBar", BarColor, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            var rect = bar.GetComponent<RectTransform>();
            rect.offsetMin = new Vector2(0f, -88f);
            rect.offsetMax = Vector2.zero;

            CreateBarChip(bar.transform, "Alert", "", new Vector2(190f, 0f), new Vector2(0f, 0.5f));
            CreateBarChip(bar.transform, "Report", "", new Vector2(280f, 0f), new Vector2(0f, 0.5f));
            CreateBarChip(bar.transform, "Menu", "", new Vector2(-24f, 0f), new Vector2(1f, 0.5f));
        }

        void CreateDesignDock(Transform parent)
        {
            var dock = new GameObject("DesignDock");
            dock.transform.SetParent(parent, false);
            var dockRect = dock.AddComponent<RectTransform>();
            dockRect.anchorMin = new Vector2(0f, 0f);
            dockRect.anchorMax = new Vector2(0f, 0f);
            dockRect.pivot = new Vector2(0f, 0f);
            dockRect.anchoredPosition = new Vector2(24f, 136f);
            dockRect.sizeDelta = new Vector2(760f, 140f);

            CreateToolButton(dock.transform, "Design", "설계", "▦", 0f);
            var menu = new GameObject("DesignMenu");
            menu.transform.SetParent(dock.transform, false);
            Stretch(menu.AddComponent<RectTransform>());
            CreateToolButton(menu.transform, "Trap", "함정", "▲", 92f);
            CreateToolButton(menu.transform, "Terrain", "지형", "≡", 184f);
            // 배치 (설계 씬에서만 보인다): 누르면 배치 모드, 한 번 더 누르면 '배치 완료'로 위치 저장
            CreateToolButton(menu.transform, "Place", "배치", "◆", 276f);
            CreateToolButton(menu.transform, "Storage", "보관함", "▣", 276f);
            // 코어 강화(정찰 · 은폐)는 아직 없는 기능이라 버튼을 두지 않는다. 생기면 Storage 다음에 다시 넣는다.
            CreateToolButton(menu.transform, "Log", "기록", "☰", 368f);
            CreateToolButton(menu.transform, "Back", "이전", "◀", 460f);
            menu.SetActive(false);

            // 상인 버튼은 없다 (2026-12-02): 상인은 처음 왔을 때 자동으로, 그 뒤로는 상단 편지함에서 만난다.

            CreatePalette(dock.transform, "TrapPalette", 96f, GameDefs.TrapPalette);
            CreateClearAllButton(dock.transform.Find("TrapPalette"));
            CreatePalette(dock.transform, "TerrainPalette", 188f, GameDefs.TerrainPalette);
            CreateRoomBuyButtons(dock.transform.Find("TerrainPalette"));
        }

        /// <summary>
        /// 함정 팔레트 오른쪽 끝 '일괄 제거' (2026-12-08, 설계 씬 전용): 지금 보는 방의 함정을 확인 후 모두 철거.
        /// 모양은 다른 팔레트 칸과 같고, 칸 안에 빨간 ×, 위 가격 자리는 비운다.
        /// </summary>
        void CreateClearAllButton(Transform palette)
        {
            if (palette == null)
                return;

            int index = GameDefs.TrapPalette.Length;
            CreatePaletteButton(palette, ClearAllName, "일괄 제거", 0, 92f * index);
            var button = palette.Find(ClearAllName);
            if (button == null)
                return;

            var price = button.Find("Price") != null ? button.Find("Price").GetComponent<Text>() : null;
            if (price != null)
                price.text = string.Empty;
            var icon = button.Find("Icon");
            if (icon != null)
                CreateCenteredText(icon, "×", 40, new Color(0.92f, 0.28f, 0.22f, 1f));

            var rect = palette as RectTransform;
            if (rect != null)
                rect.sizeDelta = new Vector2(120f + 92f * index, rect.sizeDelta.y);
        }

        const string ClearAllName = "ClearAll";

        /// <summary>지형 팔레트 오른쪽 끝에 방 구매 버튼 2개 (Frame 34). 가격은 BalanceConfig.RoomBuyPrices.</summary>
        void CreateRoomBuyButtons(Transform palette)
        {
            if (palette == null)
                return;

            int start = GameDefs.TerrainPalette.Length;
            var prices = BalanceConfig.RoomBuyPrices;
            for (int i = 0; i < prices.Length; i++)
            {
                var go = new GameObject("Room" + (i + 1));
                go.transform.SetParent(palette, false);
                var wrap = go.AddComponent<RectTransform>();
                wrap.anchorMin = wrap.anchorMax = new Vector2(0f, 0f);
                wrap.pivot = new Vector2(0f, 0f);
                wrap.anchoredPosition = new Vector2(92f * (start + i), 0f);
                wrap.sizeDelta = new Vector2(92f, 132f);

                // 그림 (자물쇠 칸 + "방 구매" 글자) — 누르는 판정
                var art = new GameObject("Icon");
                art.transform.SetParent(go.transform, false);
                var artRect = art.AddComponent<RectTransform>();
                artRect.anchorMin = Vector2.zero;
                artRect.anchorMax = Vector2.one;
                artRect.offsetMin = Vector2.zero;
                artRect.offsetMax = Vector2.zero;
                var image = art.AddComponent<Image>();
                image.color = new Color(1f, 1f, 1f, 0f);   // 그림은 ApplyRoomBuyArt에서
                image.preserveAspect = true;
                art.AddComponent<Button>();

                // 가격 (그림 위쪽, 지운 "$100" 자리)
                var price = new GameObject("Price");
                price.transform.SetParent(go.transform, false);
                var priceRect = price.AddComponent<RectTransform>();
                priceRect.anchorMin = new Vector2(0f, 1f);
                priceRect.anchorMax = new Vector2(1f, 1f);
                priceRect.pivot = new Vector2(0.5f, 1f);
                priceRect.anchoredPosition = new Vector2(0f, -2f);
                priceRect.sizeDelta = new Vector2(0f, 26f);
                var text = price.AddComponent<Text>();
                ConfigureText(text, $"$ {prices[i]}", 20, TextAnchor.MiddleCenter, PaletteGold);
                text.raycastTarget = false;
            }

            var paletteRect = palette as RectTransform;
            if (paletteRect != null)
                paletteRect.sizeDelta = new Vector2(120f + 92f * (start + prices.Length - 1), 132f);
        }

        /// <summary>설계 → 함정/지형 위에 뜨는 설치물 버튼 줄. 버튼 이름 = 함정 id.</summary>
        void CreatePalette(Transform dock, string objectName, float x, string[] trapIds)
        {
            var palette = new GameObject(objectName);
            palette.transform.SetParent(dock, false);
            var paletteRect = palette.AddComponent<RectTransform>();
            paletteRect.anchorMin = new Vector2(0f, 0f);
            paletteRect.anchorMax = new Vector2(0f, 0f);
            paletteRect.pivot = new Vector2(0f, 0f);
            paletteRect.anchoredPosition = new Vector2(x, 118f);
            paletteRect.sizeDelta = new Vector2(120f + 92f * (trapIds.Length - 1), 120f);
            for (int i = 0; i < trapIds.Length; i++)
            {
                var def = GameDefs.GetTrap(trapIds[i]);
                string trapName = def != null ? def.DisplayName : trapIds[i];
                int price = def != null ? def.BuyPrice : 0;
                CreatePaletteButton(palette.transform, trapIds[i], trapName, price, 92f * i);
            }

            palette.SetActive(false);
        }

        // 팔레트 버튼 배치 = 방 구매 그림(Frame 34)과 같은 자리: 위 가격 · 가운데 칸 · 아래 이름
        const float PaletteBoxTop = 39f;    // 칸 윗변(버튼 위에서부터)
        const float PaletteBoxSize = 63f;   // 칸 폭 (방 구매 자물쇠 칸과 같은 크기)
        static readonly Color PaletteGold = new Color(1f, 224f / 255f, 150f / 255f, 1f);

        /// <summary>함정 · 지형 버튼: 방 구매 버튼과 같은 모양. 위에 "$ 가격", 가운데 네모 칸(아이콘), 아래 이름.</summary>
        void CreatePaletteButton(Transform parent, string objectName, string displayName, int price, float x)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            var wrap = go.AddComponent<RectTransform>();
            wrap.anchorMin = wrap.anchorMax = new Vector2(0f, 0f);
            wrap.pivot = new Vector2(0f, 0f);
            wrap.anchoredPosition = new Vector2(x, 0f);
            wrap.sizeDelta = new Vector2(92f, 132f);

            var iconGo = CreatePanel(go.transform, "Icon", Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            var iconRect = iconGo.GetComponent<RectTransform>();
            iconRect.anchoredPosition = new Vector2(0f, -PaletteBoxTop);
            iconRect.sizeDelta = new Vector2(PaletteBoxSize, PaletteBoxSize * SlotBoxH / SlotBoxW);
            iconGo.AddComponent<Button>();

            var priceGo = new GameObject("Price");
            priceGo.transform.SetParent(go.transform, false);
            var priceRect = priceGo.AddComponent<RectTransform>();
            priceRect.anchorMin = new Vector2(0f, 1f);
            priceRect.anchorMax = new Vector2(1f, 1f);
            priceRect.pivot = new Vector2(0.5f, 1f);
            priceRect.anchoredPosition = new Vector2(0f, -2f);
            priceRect.sizeDelta = new Vector2(0f, 26f);
            var priceText = priceGo.AddComponent<Text>();
            ConfigureText(priceText, $"$ {price}", 20, TextAnchor.MiddleCenter, PaletteGold);
            priceText.raycastTarget = false;

            var caption = new GameObject("Caption");
            caption.transform.SetParent(go.transform, false);
            var captionRect = caption.AddComponent<RectTransform>();
            captionRect.anchorMin = new Vector2(0f, 0f);
            captionRect.anchorMax = new Vector2(1f, 0f);
            captionRect.pivot = new Vector2(0.5f, 0f);
            captionRect.anchoredPosition = new Vector2(0f, 2f);
            captionRect.sizeDelta = new Vector2(8f, 22f);
            var text = caption.AddComponent<Text>();
            ConfigureText(text, displayName, 16, TextAnchor.MiddleCenter, PaletteGold);
            text.raycastTarget = false;
        }

        void CreateStoragePanel(Transform parent)
        {
            var root = CreatePanel(parent, "StoragePanel", Color.clear, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            Stretch(root.GetComponent<RectTransform>());
            root.GetComponent<Image>().raycastTarget = false;

            var dim = CreatePanel(root.transform, "Dim", new Color(0f, 0f, 0f, 0.45f), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            Stretch(dim.GetComponent<RectTransform>());
            dim.AddComponent<Button>();

            var window = CreatePanel(root.transform, "Window", Color.clear, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            var windowRect = window.GetComponent<RectTransform>();
            windowRect.sizeDelta = new Vector2(1180f, 590f);
            window.GetComponent<Image>().raycastTarget = false;

            CreateUiArt(window.transform, "Title", new Vector2(0f, 1f), new Vector2(28f, -18f), new Vector2(116f, 56f));
            CreateUiArt(window.transform, "Chest", new Vector2(0f, 1f), new Vector2(160f, -14f), new Vector2(64f, 64f));
            CreateUiArt(window.transform, "Tabs", new Vector2(0f, 1f), new Vector2(430f, -22f), new Vector2(340f, 48f));
            var close = CreateUiArt(window.transform, "Close", new Vector2(1f, 1f), new Vector2(-12f, -10f), new Vector2(46f, 44f));
            close.GetComponent<Image>().raycastTarget = true;
            close.AddComponent<Button>();
            CreateUiArt(window.transform, "Grid", new Vector2(0f, 1f), new Vector2(24f, -86f), new Vector2(659f, 475f));
            CreateUiArt(window.transform, "Scroll", new Vector2(0f, 1f), new Vector2(700f, -110f), new Vector2(48f, 424f));
            CreateUiArt(window.transform, "Thumb", new Vector2(0f, 1f), new Vector2(706f, -130f), new Vector2(37f, 76f));
            CreateUiArt(window.transform, "Detail", new Vector2(1f, 1f), new Vector2(-24f, -86f), new Vector2(372f, 439f));

            var manage = CreatePanel(window.transform, "Manage", new Color(1f, 1f, 1f, 0.01f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f));
            var manageRect = manage.GetComponent<RectTransform>();
            manageRect.anchoredPosition = new Vector2(-70f, -470f);
            manageRect.sizeDelta = new Vector2(280f, 56f);
            manage.AddComponent<Button>();

            root.SetActive(false);
        }

        void CreateLogPanel(Transform parent)
        {
            var root = CreatePanel(parent, "LogPanel", Color.clear, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            Stretch(root.GetComponent<RectTransform>());
            root.GetComponent<Image>().raycastTarget = false;

            var dim = CreatePanel(root.transform, "Dim", new Color(0f, 0f, 0f, 0.45f), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            Stretch(dim.GetComponent<RectTransform>());
            dim.AddComponent<Button>();

            var window = CreatePanel(root.transform, "Window", Color.clear, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            var windowRect = window.GetComponent<RectTransform>();
            windowRect.sizeDelta = new Vector2(1740f, 620f);
            window.GetComponent<Image>().raycastTarget = false;

            CreateUiArt(window.transform, "Title", new Vector2(0f, 1f), new Vector2(28f, -16f), new Vector2(172f, 56f));
            CreateUiArt(window.transform, "Icon", new Vector2(0f, 1f), new Vector2(214f, -18f), new Vector2(50f, 50f));
            var close = CreateUiArt(window.transform, "Close", new Vector2(1f, 1f), new Vector2(-12f, -10f), new Vector2(46f, 44f));
            close.GetComponent<Image>().raycastTarget = true;
            close.AddComponent<Button>();
            CreateUiArt(window.transform, "Table", new Vector2(0.5f, 1f), new Vector2(-28f, -82f), new Vector2(1604f, 502f));
            CreateUiArt(window.transform, "Scroll", new Vector2(1f, 1f), new Vector2(-18f, -110f), new Vector2(48f, 424f));
            CreateUiArt(window.transform, "Thumb", new Vector2(1f, 1f), new Vector2(-24f, -130f), new Vector2(37f, 76f));

            root.SetActive(false);
        }

        GameObject CreateUiArt(Transform parent, string objectName, Vector2 anchor, Vector2 anchoredPosition, Vector2 size)
        {
            var go = CreatePanel(parent, objectName, Color.white, anchor, anchor, anchor);
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            return go;
        }

        void CreateToolButton(Transform parent, string objectName, string label, string icon, float x)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            var wrap = go.AddComponent<RectTransform>();
            wrap.anchorMin = new Vector2(0f, 0f);
            wrap.anchorMax = new Vector2(0f, 0f);
            wrap.pivot = new Vector2(0f, 0f);
            wrap.anchoredPosition = new Vector2(x, 0f);
            wrap.sizeDelta = new Vector2(92f, 132f);

            var iconGo = CreatePanel(go.transform, "Icon", Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            var iconRect = iconGo.GetComponent<RectTransform>();
            iconRect.anchoredPosition = Vector2.zero;
            iconRect.sizeDelta = new Vector2(88f, 100f);
            iconGo.AddComponent<Button>();
            CreateCenteredText(iconGo.transform, icon, 28, ToolIcon);

            var caption = new GameObject("Caption");
            caption.transform.SetParent(go.transform, false);
            var captionRect = caption.AddComponent<RectTransform>();
            captionRect.anchorMin = new Vector2(0.5f, 0f);
            captionRect.anchorMax = new Vector2(0.5f, 0f);
            captionRect.pivot = new Vector2(0.5f, 0f);
            captionRect.anchoredPosition = Vector2.zero;
            captionRect.sizeDelta = new Vector2(96f, 40f);
            var text = caption.AddComponent<Text>();
            ConfigureText(text, label, 16, TextAnchor.UpperCenter, TextDark);
        }

        void CreateUnitCard(Transform parent)
        {
            var go = CreatePanel(parent, "UnitCard", Color.white, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(0f, 132f);
            rect.sizeDelta = new Vector2(760f, 168f);
            AddOutline(go, 2f);

            CreateBarText(go.transform, "Title", "고블린 A - 고블린", 22, TextAnchor.MiddleLeft, new Vector2(20f, 54f), new Vector2(0f, 0.5f), new Vector2(360f, 36f));

            var hp = CreatePanel(go.transform, "HpTrack", new Color(0.82f, 0.82f, 0.82f, 1f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            var hpRect = hp.GetComponent<RectTransform>();
            hpRect.anchoredPosition = new Vector2(-20f, 54f);
            hpRect.sizeDelta = new Vector2(280f, 22f);

            var fill = CreatePanel(hp.transform, "Fill", new Color(0.45f, 0.45f, 0.45f, 1f), Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            var fillImage = fill.GetComponent<Image>();
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImage.fillAmount = 1f;
            Stretch(fill.GetComponent<RectTransform>());

            CreateBarText(hp.transform, "HpValue", "NNN / NNN", 16, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(280f, 22f));

            CreateActionButton(go.transform, "EquipToggle", "장비 착용 전환", new Vector2(20f, -18f), new Vector2(0f, 0.5f), new Vector2(200f, 44f));
            CreateEquipSlot(go.transform);
            CreateRoundButton(go.transform, "CardClose", "X", new Vector2(-24f, -18f), new Vector2(1f, 0.5f));
            CreateRoundButton(go.transform, "CardBond", "♥", new Vector2(-88f, -18f), new Vector2(1f, 0.5f));
            AddButtonIfMissing(go.transform.Find("CardClose"));
            AddButtonIfMissing(go.transform.Find("CardBond"));
            CreateBarText(go.transform, "Action", "행동 : 기본 공격 중", 20, TextAnchor.MiddleLeft, new Vector2(20f, -62f), new Vector2(0f, 0.5f), new Vector2(500f, 32f));
            go.SetActive(false);
        }

        void CreateEquipSlot(Transform parent)
        {
            var go = CreatePanel(parent, "EquipSlot", FillColor, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(236f, -18f);
            rect.sizeDelta = new Vector2(48f, 48f);
            AddOutline(go, 1.5f);
            go.AddComponent<Button>();
        }

        void CreateBottomBar(Transform parent)
        {
            var bar = CreatePanel(parent, "DemoBar", new Color(0.18f, 0.18f, 0.2f, 0.94f), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            var rect = bar.GetComponent<RectTransform>();
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = new Vector2(0f, 120f);

            CreateBarText(bar.transform, "Hint", "시연을 시작하세요.", 20, TextAnchor.MiddleLeft, new Vector2(24f, 36f), new Vector2(0f, 0.5f), new Vector2(1100f, 40f));
            CreateBarText(bar.transform, "Status", "", 18, TextAnchor.MiddleLeft, new Vector2(24f, -8f), new Vector2(0f, 0.5f), new Vector2(1100f, 36f));

            CreateActionButton(bar.transform, "StartBattle", "전투 시작", new Vector2(-24f, 0f), new Vector2(1f, 0.5f), new Vector2(128f, 44f));
        }

        void CreateActionButton(Transform parent, string objectName, string label, Vector2 anchoredPosition, Vector2 anchor, Vector2 size)
        {
            var go = CreatePanel(parent, objectName, FillColor, anchor, anchor, anchor);
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
            AddOutline(go, 1.5f);
            CreateCenteredText(go.transform, label, 18, TextDark);
            go.AddComponent<Button>();
        }

        void BindDemo()
        {
            // 본 게임이면 GameDirector, 아니면 A1 쇼케이스(AlphaDemoDirector)가 이 화면을 움직인다.
            _host = null;
            var game = GetComponent<GameDirector>();
            if (game != null)
            {
                _host = game;
            }
            else
            {
                var demo = GetComponent<AlphaDemoDirector>();
                if (demo != null)
                    _host = demo;
            }

            var combat = GetComponent<CombatDirector>();
            if (_host == null || combat == null)
                return;

            AddButtonIfMissing(FindUi("TopBar/Alert"));
            AddButtonIfMissing(FindUi("TopBar/Menu"));

            BindButton("DesignDock/Design/Icon", ToggleDesignMenu);
            BindButton("DesignDock/DesignMenu/Trap/Icon", OpenTrapPalette);
            BindButton("DesignDock/DesignMenu/Terrain/Icon", OpenTerrainPalette);
            for (int i = 0; i < BalanceConfig.RoomBuyPrices.Length; i++)
            {
                int room = i;
                BindButton($"DesignDock/TerrainPalette/Room{i + 1}/Icon", () => OnRoomBuy(room));
            }
            BindButton("DesignDock/DesignMenu/Place/Icon", OnPlaceButton);
            BindButton("DesignDock/DesignMenu/Storage/Icon", OpenStorage);
            BindButton("DesignDock/DesignMenu/Log/Icon", OpenLog);
            BindButton("DesignDock/DesignMenu/Back/Icon", CloseDesignStep);
            for (int i = 0; i < GameDefs.TrapPalette.Length; i++)
            {
                string id = GameDefs.TrapPalette[i];
                BindButton($"DesignDock/TrapPalette/{id}/Icon", () => _host.BeginTrapPlacement(id));
            }
            BindButton($"DesignDock/TrapPalette/{ClearAllName}/Icon", () => _host.OnRemoveAllTraps());

            for (int i = 0; i < GameDefs.TerrainPalette.Length; i++)
            {
                string id = GameDefs.TerrainPalette[i];
                BindButton($"DesignDock/TerrainPalette/{id}/Icon", () => _host.BeginTrapPlacement(id));
            }
            BindButton("StoragePanel/Dim", CloseStorage);
            BindButton("StoragePanel/Window/Close", CloseStorage);
            BindButton("StoragePanel/Window/Manage", () => _host.SetStatus("장비는 몬스터를 클릭한 뒤 정보 창의 무기 · 방어구 칸에서 바꿀 수 있습니다."));
            BindButton("LogPanel/Dim", CloseLog);
            BindButton("LogPanel/Window/Close", CloseLog);
            BindButton("DemoBar/StartBattle", () => _host.TryStartBattle());
            BindButton("TopBar/Report", () => _host.OnReportButton());
            BindButton("TopBar/Alert", () => _host.OnAlertButton());
            BindButton("TopBar/Menu", () => _host.OnMenuButton());
            BindButton("UnitCard/EquipToggle", () => _host.OnCardPrimary());
            BindButton("UnitCard/EquipSlot", () => _host.OnCardSlot());
            BindButton("UnitCard/CardClose", () => _host.ClearSelection());
            BindButton("UnitCard/CardBond", () => _host.OnCardBond());
            ApplyPackIcons();
            ApplyUiFrames();
            RefreshWorryBlink();

            if (!_demoBound)
            {
                _demoBound = true;
                _host.Bind(this, combat);
            }
            else
            {
                RefreshDemoUi();
            }
        }

        void ApplyPackIcons()
        {
            ApplyButtonSprite("UnitCard/EquipSlot",
                PackAssets.Or(ItemDatabase.Icon(GameDefs.OldWoodBow), PackAssets.LoadSprite(PackAssets.OldWoodBow)));
            ApplySpikeIcon();
        }

        void ApplyUiFrames()
        {
            ApplyBarFrame("TopBar", PackAssets.UiTopBar(), false);
            KeepTopBarAspect();
            SkinTopBarChips();
            PlaceTopHudHit("TopBar/Menu", 2100f, 26f, 70f, 71f);
            EnsureTopHud();
            PlaceTopHudHit("TopBar/Alert", 215f, 26f, 74f, 71f);
            PlaceTopHudHit("TopBar/Report", 305f, 26f, 74f, 71f);
            EnsureWorryBlink();
            EnsureMailBadge();
            EnsureRoomNav();
            ApplyDesignIcon("DesignDock/Design/Icon", 0);
            ApplyDesignIcon("DesignDock/DesignMenu/Trap/Icon", 1);
            ApplyDesignIcon("DesignDock/DesignMenu/Terrain/Icon", 2);
            ApplyDesignIcon("DesignDock/DesignMenu/Storage/Icon", 3);
            ApplyDesignIcon("DesignDock/DesignMenu/Log/Icon", 5);
            ApplyDesignIcon("DesignDock/DesignMenu/Back/Icon", 6);
            ApplyButtonFrame("DesignDock/DesignMenu/Place/Icon", PackAssets.UiButtonBox(), true);
            // 함정 · 지형 팔레트: 격자 없는 빈 네모 칸 안에 함정 아이콘
            for (int i = 0; i < GameDefs.TrapPalette.Length; i++)
                ApplyButtonFrame($"DesignDock/TrapPalette/{GameDefs.TrapPalette[i]}/Icon", PackAssets.SlotBox(), true);
            ApplyButtonFrame($"DesignDock/TrapPalette/{ClearAllName}/Icon", PackAssets.SlotBox(), true);
            for (int i = 0; i < GameDefs.TerrainPalette.Length; i++)
                ApplyButtonFrame($"DesignDock/TerrainPalette/{GameDefs.TerrainPalette[i]}/Icon", PackAssets.SlotBox(), true);
            try
            {
                ApplyStorageArt();
                ApplyLogArt();
            }
            catch (System.Exception)
            {
            }
        }

        void ApplyDesignIcon(string path, int index)
        {
            ApplyButtonFrame(path, PackAssets.UiDesignIcon(index), true);
            HideChildLabel(path);
            var node = FindUi(path);
            if (node == null || node.parent == null)
                return;

            var caption = node.parent.Find("Caption");
            if (caption != null)
                caption.gameObject.SetActive(false);
        }

        /// <summary>
        /// 상단 바 아트(2191×124)를 화면 폭에 맞추되 비율은 유지한다.
        /// 예전에는 높이를 88로 고정해 세로로 눌려서 편지 · 고민 아이콘이 납작한 직사각형으로 보였다.
        /// </summary>
        void KeepTopBarAspect()
        {
            var bar = FindUi("TopBar");
            if (bar == null)
                return;

            var fitter = bar.GetComponent<AspectRatioFitter>();
            if (fitter == null)
                fitter = bar.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
            fitter.aspectRatio = Frame61Width / Frame61Height;
        }

        void ApplyBarFrame(string path, Sprite sprite, bool preserveAspect)
        {
            if (sprite == null)
                return;

            var node = FindUi(path);
            if (node == null)
                return;

            var image = node.GetComponent<Image>();
            if (image == null)
                return;

            image.sprite = sprite;
            image.color = Color.white;
            image.type = Image.Type.Simple;
            image.preserveAspect = preserveAspect;
            image.raycastTarget = true;
        }

        // 빈 네모 칸 그림(slot_box) 크기: 69×65, 안쪽 판은 상하좌우 8px 여백으로 대칭
        const float SlotBoxW = 69f;
        const float SlotBoxH = 65f;

        /// <summary>
        /// 팔레트 버튼 칸을 네모 그림 비율(69×65)에 딱 맞추고, 함정 아이콘을 그 정중앙에 둔다.
        /// (버튼 영역이 88×100이라 그림이 위아래로 여백을 두고 그려지던 것을 없앤다)
        /// </summary>
        void FitPaletteBox(string path)
        {
            var node = FindUi(path) as RectTransform;
            if (node == null)
                return;

            float w = node.sizeDelta.x > 1f ? node.sizeDelta.x : PaletteBoxSize;
            node.sizeDelta = new Vector2(w, w * SlotBoxH / SlotBoxW);

            var art = node.Find("Art") as RectTransform;
            if (art != null)
            {
                art.anchorMin = new Vector2(0.18f, 0.18f);
                art.anchorMax = new Vector2(0.82f, 0.82f);
                art.offsetMin = Vector2.zero;
                art.offsetMax = Vector2.zero;
                art.pivot = new Vector2(0.5f, 0.5f);
            }
        }

        /// <summary>버튼 틀을 없애고(투명) 누르는 판정만 남긴다. 그림은 ApplyIconArt의 Art가 그린다.</summary>
        void ApplyBareButton(string path)
        {
            var node = FindUi(path);
            if (node == null)
                return;

            var image = node.GetComponent<Image>();
            if (image != null)
            {
                image.sprite = null;
                image.color = new Color(1f, 1f, 1f, 0f);   // 안 보이지만 클릭은 받는다
                image.raycastTarget = true;
            }

            var outline = node.GetComponent<Outline>();
            if (outline != null)
                outline.enabled = false;

            // 틀이 없으니 함정 그림을 칸 가득 키운다
            var art = node.Find("Art") as RectTransform;
            if (art != null)
            {
                art.anchorMin = new Vector2(0.04f, 0.04f);
                art.anchorMax = new Vector2(0.96f, 0.96f);
            }
        }

        void ApplyButtonFrame(string path, Sprite sprite, bool preserveAspect)
        {
            ApplyBarFrame(path, sprite, preserveAspect);
            var node = FindUi(path);
            if (node == null)
                return;

            var outline = node.GetComponent<Outline>();
            if (outline != null)
                outline.enabled = false;
        }

        void SkinTopBarChips()
        {
            SkinChip("TopBar/Alert");
            SkinChip("TopBar/Report");
            SkinChip("TopBar/Menu");
        }

        void SkinChip(string path)
        {
            var node = FindUi(path);
            if (node == null)
                return;

            var image = node.GetComponent<Image>();
            if (image != null)
            {
                image.sprite = null;
                image.color = new Color(1f, 1f, 1f, 0.01f);
            }
        }

        void PlaceTopHudHit(string path, float x, float y, float width, float height)
        {
            var node = FindUi(path);
            if (node == null)
                return;

            var rect = node.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(x / Frame61Width, y / Frame61Height);
            rect.anchorMax = new Vector2((x + width) / Frame61Width, (y + height) / Frame61Height);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        void EnsureWorryBlink()
        {
            var report = FindUi("TopBar/Report");
            if (report == null)
                return;

            var blink = report.Find("Blink");
            if (blink == null)
            {
                var go = new GameObject("Blink");
                go.transform.SetParent(report, false);
                go.AddComponent<RectTransform>();
                var image = go.AddComponent<Image>();
                image.sprite = _squareSprite;
                image.color = new Color(0f, 0f, 0f, 0f);
                image.raycastTarget = false;
                blink = go.transform;
            }

            var rect = blink.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.16f, 0.16f);
            rect.anchorMax = new Vector2(0.84f, 0.84f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        void HideChildLabel(string path)
        {
            var node = FindUi(path + "/Label");
            if (node != null)
                node.gameObject.SetActive(false);
        }

        void ApplyStorageArt()
        {
            ApplyUiArt("StoragePanel/Window/Title", PackAssets.StorageTitle());
            ApplyUiArt("StoragePanel/Window/Chest", PackAssets.StorageChest());
            // Tabs(무기 고정 아트)는 StorageView가 탭별 글자 · 화살표로 대신 그린다
            ApplyUiArt("StoragePanel/Window/Close", PackAssets.StorageClose());
            // Grid(예시 아이템이 그려진 아트)는 StorageView가 실제 칸으로 대신 그린다
            ApplyUiArt("StoragePanel/Window/Scroll", PackAssets.StorageScroll());
            ApplyUiArt("StoragePanel/Window/Thumb", PackAssets.StorageThumb());
            ApplyUiArt("StoragePanel/Window/Detail",
                PackAssets.Or(PackAssets.TitleSprite(PackAssets.UiStorageDetailClean), PackAssets.StorageDetail()));
        }

        void ApplyLogArt()
        {
            ApplyUiArt("LogPanel/Window/Title", PackAssets.LogTitle());
            ApplyUiArt("LogPanel/Window/Icon", PackAssets.LogIcon());
            ApplyUiArt("LogPanel/Window/Close", PackAssets.LogClose());
            ApplyUiArt("LogPanel/Window/Table", PackAssets.LogTable());
            ApplyUiArt("LogPanel/Window/Scroll", PackAssets.LogScroll());
            ApplyUiArt("LogPanel/Window/Thumb", PackAssets.LogThumb());
        }

        void ApplyUiArt(string path, Sprite sprite)
        {
            if (sprite == null)
                return;

            var node = FindUi(path);
            if (node == null)
                return;

            var image = node.GetComponent<Image>();
            if (image == null)
                return;

            image.sprite = sprite;
            image.color = Color.white;
            image.preserveAspect = true;
            image.type = Image.Type.Simple;
        }

        void ApplySpikeIcon()
        {
            for (int i = 0; i < GameDefs.TrapPalette.Length; i++)
                ApplyPaletteIcon("TrapPalette", GameDefs.TrapPalette[i]);
            for (int i = 0; i < GameDefs.TerrainPalette.Length; i++)
                ApplyPaletteIcon("TerrainPalette", GameDefs.TerrainPalette[i]);
            ApplyRoomBuyArt();
            ApplyIconArt("DesignDock/DesignMenu/Place/Icon", PackAssets.LoadSprite(PackAssets.GoblinIdle));
        }

        void ApplyPaletteIcon(string palette, string trapId)
        {
            var sprite = PackAssets.Or(PackAssets.LoadSprite(PackAssets.TrapIconPath(trapId)), ItemDatabase.Icon(trapId));
            ApplyIconArt($"DesignDock/{palette}/{trapId}/Icon", sprite);
            FitPaletteBox($"DesignDock/{palette}/{trapId}/Icon");

            // 가격 · 이름 글씨는 방 구매 버튼과 같은 굵은 글꼴
            var bold = PackAssets.BoldFont();
            if (bold == null)
                return;
            foreach (var part in new[] { "Price", "Caption" })
            {
                var node = FindUi($"DesignDock/{palette}/{trapId}/{part}");
                var label = node != null ? node.GetComponent<Text>() : null;
                if (label != null)
                    label.font = bold;
            }
        }

        void ApplyIconArt(string iconPath, Sprite sprite)
        {
            var icon = FindUi(iconPath);
            if (icon == null || sprite == null)
                return;

            var caption = icon.Find("Label");
            if (caption != null)
                caption.gameObject.SetActive(false);

            var existing = icon.Find("Art");
            if (existing != null)
            {
                var image = existing.GetComponent<Image>();
                if (image != null)
                    image.sprite = sprite;
                return;
            }

            var art = new GameObject("Art");
            art.transform.SetParent(icon, false);
            var rect = art.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.15f, 0.15f);
            rect.anchorMax = new Vector2(0.85f, 0.85f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var artImage = art.AddComponent<Image>();
            artImage.sprite = sprite;
            artImage.color = Color.white;
            artImage.preserveAspect = true;
            artImage.raycastTarget = false;
        }

        void ApplyButtonSprite(string path, Sprite sprite)
        {
            if (sprite == null)
                return;

            var node = FindUi(path);
            if (node == null)
                return;

            var image = node.GetComponent<Image>();
            if (image == null)
                return;

            image.sprite = sprite;
            image.color = Color.white;
            image.preserveAspect = true;
        }

        void Update()
        {
            if (!Application.isPlaying)
                return;

            RefreshWorryBlink();
            RefreshMailBadge();
            RefreshRoomNav();
            RefreshTopHud();
        }

        // ───────── 화면 양옆 방 이동 화살표 (생활 · 설계 씬) ─────────

        const float RoomNavArtScale = 3f;   // 13×15 픽셀 그림을 3배

        void EnsureRoomNav()
        {
            if (!Application.isPlaying)
                return;
            var canvas = FindUi(null);
            if (canvas == null)
                return;
            RoomNavButton(canvas, "RoomNavLeft", PackAssets.UiRoomArrowLeft, new Vector2(0f, 0.44f), new Vector2(44f, 0f), -1);
            RoomNavButton(canvas, "RoomNavRight", PackAssets.UiRoomArrowRight, new Vector2(1f, 0.44f), new Vector2(-44f, 0f), 1);
        }

        void RoomNavButton(Transform canvas, string name, string spritePath, Vector2 anchor, Vector2 offset, int step)
        {
            var node = canvas.Find(name) as RectTransform;
            if (node == null)
            {
                var go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(canvas, false);
                node = (RectTransform)go.transform;
                var image = go.AddComponent<Image>();
                image.preserveAspect = true;
                go.AddComponent<Button>();
            }

            node.anchorMin = node.anchorMax = anchor;
            node.pivot = new Vector2(0.5f, 0.5f);
            node.anchoredPosition = offset;
            node.sizeDelta = new Vector2(13f * RoomNavArtScale, 15f * RoomNavArtScale);

            var img = node.GetComponent<Image>();
            var sprite = PackAssets.LoadFullSprite(spritePath);
            if (sprite != null)
            {
                img.sprite = sprite;
                img.color = Color.white;
            }
            else
            {
                img.sprite = null;
                img.color = new Color(1f, 0.878f, 0.588f, 1f);   // 그림이 없으면 네모라도
            }

            var button = node.GetComponent<Button>();
            if (button == null)
                button = node.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => (_host as GameDirector)?.StepRoom(step));
            node.gameObject.SetActive(false);
        }

        void RefreshRoomNav()
        {
            var game = _host as GameDirector;
            bool show = game != null && game.RoomNavVisible && !_storageOpen && !_logOpen;
            RefreshRoomNavSide("RoomNavLeft", show, game, -1);
            RefreshRoomNavSide("RoomNavRight", show, game, 1);
        }

        /// <summary>화면 좌표가 양옆 방 화살표 위(조금 넉넉하게)인가: -1 왼쪽 / +1 오른쪽 / 0 아님.</summary>
        public int RoomNavStepAt(Vector2 screen)
        {
            if (IsOverRoomNav("RoomNavLeft", screen))
                return -1;
            if (IsOverRoomNav("RoomNavRight", screen))
                return 1;
            return 0;
        }

        bool IsOverRoomNav(string name, Vector2 screen)
        {
            var node = FindUi(name) as RectTransform;
            if (node == null || !node.gameObject.activeInHierarchy)
                return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(node, screen, null, out var local))
                return false;
            var r = node.rect;
            const float pad = 40f;   // 몬스터를 끌면서 맞추기 쉽게 화살표보다 넓게
            return local.x >= r.xMin - pad && local.x <= r.xMax + pad && local.y >= r.yMin - pad && local.y <= r.yMax + pad;
        }

        /// <summary>몬스터를 끈 채 화살표 위에 머무는 동안: 그쪽 화살표를 점점 키운다 (t 0~1). step 0이면 원래대로.</summary>
        public void SetRoomNavCharge(int step, float t)
        {
            SetNavScale("RoomNavLeft", step == -1 ? 1f + 0.8f * t : 1f);
            SetNavScale("RoomNavRight", step == 1 ? 1f + 0.8f * t : 1f);
        }

        void SetNavScale(string name, float scale)
        {
            var node = FindUi(name);
            if (node != null)
                node.localScale = new Vector3(scale, scale, 1f);
        }

        void RefreshRoomNavSide(string name, bool show, GameDirector game, int step)
        {
            var node = FindUi(name);
            if (node == null)
                return;
            if (node.gameObject.activeSelf != show)
                node.gameObject.SetActive(show);
            if (!show)
                return;
            // 그쪽에 방이 없으면 흐리게 (눌러도 "첫 번째 방입니다" 등 안내만)
            var img = node.GetComponent<Image>();
            float alpha = game.HasRoomStep(step) ? 1f : 0.35f;
            if (img != null && !Mathf.Approximately(img.color.a, alpha))
                img.color = new Color(img.color.r, img.color.g, img.color.b, alpha);
        }

        // ───────── 편지 아이콘: 읽지 않은 편지 수 ─────────

        void EnsureMailBadge()
        {
            var alert = FindUi("TopBar/Alert");
            if (alert == null)
                return;

            var badge = alert.Find("Badge");
            if (badge == null)
            {
                var go = new GameObject("Badge");
                go.transform.SetParent(alert, false);
                go.AddComponent<RectTransform>();
                var image = go.AddComponent<Image>();
                image.sprite = _circleSprite;
                image.color = new Color(0.86f, 0.27f, 0.2f, 1f);
                image.raycastTarget = false;

                var label = new GameObject("Count");
                label.transform.SetParent(go.transform, false);
                Stretch(label.AddComponent<RectTransform>());
                var text = label.AddComponent<Text>();
                ConfigureText(text, string.Empty, 16, TextAnchor.MiddleCenter, Color.white);
                text.raycastTarget = false;
                badge = go.transform;
            }

            // 아이콘 오른쪽 위 모서리에 걸친 작은 원
            var rect = badge.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.9f, 0.88f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(26f, 26f);
            badge.gameObject.SetActive(false);
        }

        void RefreshMailBadge()
        {
            var badge = FindUi("TopBar/Alert/Badge");
            if (badge == null)
                return;

            int unread = _host is GameDirector game ? game.UnreadEvents : 0;
            bool show = unread > 0;
            if (badge.gameObject.activeSelf != show)
                badge.gameObject.SetActive(show);
            if (!show)
                return;

            var text = badge.GetComponentInChildren<Text>(true);
            string label = unread > 9 ? "9+" : unread.ToString();
            if (text != null && text.text != label)
                text.text = label;
        }

        void RefreshWorryBlink()
        {
            var report = FindUi("TopBar/Report");
            if (report == null)
                return;

            var blink = report.Find("Blink");
            var image = blink != null ? blink.GetComponent<Image>() : null;
            bool active = _host != null && _host.WorryPending;

            if (image == null)
                return;

            if (!active)
            {
                image.color = new Color(0f, 0f, 0f, 0f);
                return;
            }

            float pulse = (Mathf.Sin(Time.unscaledTime * 8f) + 1f) * 0.5f;
            image.color = Color.Lerp(new Color(0f, 0f, 0f, 0.08f), new Color(0f, 0f, 0f, 0.5f), pulse);
        }

        void BindButton(string path, UnityEngine.Events.UnityAction action)
        {
            var node = FindUi(path);
            if (node == null)
                return;

            var button = node.GetComponent<Button>();
            if (button == null)
                return;

            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(action);
        }

        public void RefreshDemoUi()
        {
            if (_host == null)
                return;

            // 본 게임(Living · 전투)에는 하단 안내창을 두지 않는다. 설계 버튼 · 유닛 카드는 화면 맨 아래로.
            bool game = _host is GameDirector;
            SetActive("DemoBar", !game);
            SetAnchoredY("DesignDock", game ? 24f : 136f);
            SetAnchoredY("UnitCard", game ? 20f : 132f);

            SetText("DemoBar/Hint", _host.Hint());
            SetText("DemoBar/Status", _host.Status);
            RefreshTopHud();
            RefreshUnitCard();
            RefreshDesignDock();

            SetActive("DemoBar/StartBattle", _host.StartBattleVisible);
            SetButtonInteractable("DemoBar/StartBattle", _host.StartBattleInteractable);
        }

        public void HideDesignMenus()
        {
            _designMenuOpen = false;
            _trapPaletteOpen = false;
            _terrainPaletteOpen = false;
            _storageOpen = false;
            _logOpen = false;
            RefreshDesignDock();
        }

        void ToggleDesignMenu()
        {
            if (_host != null && _host.InBattle)
                return;

            // 본 게임: 설계는 별도 씬. 생활 씬에서는 설계 씬으로 넘어가고, 설계 씬에서는 메뉴가 늘 펼쳐져 있다.
            if (_host != null && _host.DesignInSeparateScene)
            {
                if (!_host.InDesignScene)
                    _host.OnDesignButton();
                return;
            }

            _designMenuOpen = !_designMenuOpen;
            if (!_designMenuOpen)
            {
                _trapPaletteOpen = false;
                _terrainPaletteOpen = false;
                _host?.CancelSpikePlacement();
            }
            else
            {
                _storageOpen = false;
                _logOpen = false;
                _host?.ClearSelection();
            }

            RefreshDesignDock();
        }

        void OpenTrapPalette()
        {
            if (_host != null && !_host.CanOpenTrapPalette(out var reason))
            {
                _host.SetStatus(reason);
                return;
            }

            _trapPaletteOpen = true;
            _terrainPaletteOpen = false;
            _host?.CancelSpikePlacement();
            RefreshDesignDock();
        }

        void OpenTerrainPalette()
        {
            if (_host != null && !_host.CanOpenTrapPalette(out var reason))
            {
                _host.SetStatus(reason);
                return;
            }

            _terrainPaletteOpen = true;
            _trapPaletteOpen = false;
            _host?.CancelSpikePlacement();
            RefreshDesignDock();
        }

        void OpenStorage()
        {
            if (_host != null && _host.InBattle)
                return;

            _storageOpen = true;
            _logOpen = false;
            _designMenuOpen = false;
            _trapPaletteOpen = false;
            _terrainPaletteOpen = false;
            _host?.CancelSpikePlacement();
            _host?.ClearSelection();
            RefreshDesignDock();

            // 실제 보유 아이템(GameState.inventory)으로 목록을 다시 그린다
            if (Application.isPlaying)
            {
                if (_storageView == null)
                    _storageView = new StorageView();
                _storageView.Show(FindUi("StoragePanel/Window"), _font, GameSession.Current);
            }
        }

        void CloseStorage()
        {
            _storageOpen = false;
            RefreshDesignDock();
        }

        void OpenLog()
        {
            if (_host != null && _host.InBattle)
                return;

            _logOpen = true;
            _storageOpen = false;
            _designMenuOpen = false;
            _trapPaletteOpen = false;
            _terrainPaletteOpen = false;
            _host?.CancelSpikePlacement();
            _host?.ClearSelection();
            RefreshDesignDock();

            // 운영 기록(용사 침입 · 상인 방문)으로 표를 다시 그린다 (2026-12-04)
            if (Application.isPlaying)
            {
                if (_logView == null)
                    _logView = new OpsLogView();
                _logView.Show(FindUi("LogPanel/Window"), _font, GameSession.Current);
            }
        }

        void CloseLog()
        {
            _logOpen = false;
            RefreshDesignDock();
        }

        void CloseDesignStep()
        {
            if (_trapPaletteOpen || _terrainPaletteOpen)
            {
                _trapPaletteOpen = false;
                _terrainPaletteOpen = false;
                _host?.CancelSpikePlacement();
                RefreshDesignDock();
                return;
            }

            // 설계 씬의 '이전' = 생활 씬으로
            if (_host != null && _host.InDesignScene)
            {
                _host.OnDesignExit();
                return;
            }

            _designMenuOpen = false;
            _host?.CancelSpikePlacement();
            RefreshDesignDock();
        }

        void ApplyRoomBuyArt()
        {
            var sprite = PackAssets.LoadFullSprite(PackAssets.UiRoomBuy);
            var bold = PackAssets.BoldFont();
            for (int i = 0; i < BalanceConfig.RoomBuyPrices.Length; i++)
            {
                var icon = FindUi($"DesignDock/TerrainPalette/Room{i + 1}/Icon");
                var image = icon != null ? icon.GetComponent<Image>() : null;
                if (image != null && sprite != null)
                {
                    image.sprite = sprite;
                    image.color = Color.white;
                    image.preserveAspect = true;
                    image.raycastTarget = true;
                }

                var price = FindUi($"DesignDock/TerrainPalette/Room{i + 1}/Price");
                var text = price != null ? price.GetComponent<Text>() : null;
                if (text != null && bold != null)
                    text.font = bold;
            }
        }

        /// <summary>
        /// 방 구매 · 이동 (2026-11-30). index 0 → _2 방, 1 → _3 방.
        /// 안 산 방: 솔을 내고 사서 그 방으로 옮긴다. 산 방: 그 방으로 옮긴다. 지금 쓰는 방을 다시 누르면 기본 방으로.
        /// </summary>
        void OnRoomBuy(int index)
        {
            if (_host == null)
                return;
            if (_host is GameDirector director)
            {
                director.OnRoomButton(index + 1);
                return;
            }

            int price = BalanceConfig.RoomBuyPrices[index];
            _host.SetStatus($"{index + 1}번째 방 구매({price}솔)는 본 게임에서만 할 수 있습니다.");
        }

        /// <summary>방 버튼 위 글자: 가격 / 이동 / 사용 중.</summary>
        void RefreshRoomBuyLabels()
        {
            var state = GameSession.IsGame ? GameSession.Current : null;
            for (int i = 0; i < BalanceConfig.RoomBuyPrices.Length; i++)
            {
                var price = FindUi($"DesignDock/TerrainPalette/Room{i + 1}/Price");
                var text = price != null ? price.GetComponent<Text>() : null;
                if (text == null)
                    continue;
                int room = i + 1;
                string label;
                if (state != null && state.activeRoom == room)
                    label = "사용 중";
                else if (state != null && state.OwnsRoom(room))
                    label = "이동";
                else
                    label = $"$ {BalanceConfig.RoomBuyPrices[i]}";
                if (text.text != label)
                {
                    text.text = label;
                    RequestGlyphs(label, 20);
                }
            }
        }

        void OnPlaceButton()
        {
            if (_host == null || !_host.InDesignScene)
                return;
            _trapPaletteOpen = false;
            _terrainPaletteOpen = false;
            _host.OnPlaceButton();
            RefreshDesignDock();
        }

        void LockedTool()
        {
            _host?.SetStatus("아직 열리지 않은 기능입니다.");
        }

        void RefreshDesignDock()
        {
            bool inBattle = _host != null && _host.InBattle;
            if (inBattle)
            {
                _designMenuOpen = false;
                _trapPaletteOpen = false;
                _terrainPaletteOpen = false;
                _storageOpen = false;
                _logOpen = false;
            }

            bool overlay = _storageOpen || _logOpen;
            bool designScene = _host != null && _host.InDesignScene;
            bool showPlace = designScene && ShowPlaceButton;
            if (designScene && !overlay)
                _designMenuOpen = true;   // 설계 씬에서는 메뉴가 늘 펼쳐져 있다

            // 설계 씬: 함정 · 지형 · 배치 · 보관함 · 기록 · 이전 / 그 외: 배치 없이 한 칸씩 당긴다
            SetActive("DesignDock/DesignMenu/Place", showPlace);
            SetAnchoredX("DesignDock/DesignMenu/Storage", showPlace ? 368f : 276f);
            SetAnchoredX("DesignDock/DesignMenu/Log", showPlace ? 460f : 368f);
            SetAnchoredX("DesignDock/DesignMenu/Back", showPlace ? 552f : 460f);
            bool placing = designScene && _host.PlacingMonsters;
            SetText("DesignDock/DesignMenu/Place/Caption", placing ? "배치 완료" : "배치");

            SetActive("DesignDock", !inBattle);
            SetActive("DesignDock/DesignMenu", _designMenuOpen && !inBattle && !overlay);
            SetActive("DesignDock/TrapPalette", _designMenuOpen && _trapPaletteOpen && !inBattle && !overlay);
            SetActive($"DesignDock/TrapPalette/{ClearAllName}", designScene);   // 일괄 제거는 설계 씬에서만
            SetActive("DesignDock/TerrainPalette", _designMenuOpen && _terrainPaletteOpen && !inBattle && !overlay);
            RefreshRoomBuyLabels();
            SetActive("StoragePanel", _storageOpen && !inBattle);
            SetActive("LogPanel", _logOpen && !inBattle);
        }

        void SetAnchoredX(string path, float x)
        {
            var node = FindUi(path) as RectTransform;
            if (node != null && !Mathf.Approximately(node.anchoredPosition.x, x))
                node.anchoredPosition = new Vector2(x, node.anchoredPosition.y);
        }

        void SetAnchoredY(string path, float y)
        {
            var node = FindUi(path) as RectTransform;
            if (node != null && !Mathf.Approximately(node.anchoredPosition.y, y))
                node.anchoredPosition = new Vector2(node.anchoredPosition.x, y);
        }

        void SetActive(string path, bool active)
        {
            var node = FindUi(path);
            if (node != null)
                node.gameObject.SetActive(active);
        }

        Transform FindUi(string path)
        {
            var canvas = FindNamedChild(transform, CanvasName);
            if (canvas == null)
                return null;
            if (string.IsNullOrEmpty(path))
                return canvas;

            var current = canvas;
            var parts = path.Split('/');
            for (int i = 0; i < parts.Length; i++)
            {
                current = FindNamedChild(current, parts[i]);
                if (current == null)
                    return null;
            }

            return current;
        }

        static Transform FindNamedChild(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                if (child.name == name)
                    return child;
            }

            return null;
        }

        void RefreshUnitCard()
        {
            var card = FindUi("UnitCard");
            if (card == null || _host == null)
                return;

            var view = _host.Card;
            bool show = view != null && !_host.InBattle && !_designMenuOpen && !_storageOpen && !_logOpen;
            card.gameObject.SetActive(show);
            if (!show)
                return;

            EnsureCardSkin();

            SetText("UnitCard/Title", view.Title);
            SetActive("UnitCard/HpTrack", view.ShowHp);
            if (view.ShowHp)
            {
                SetText("UnitCard/HpTrack/HpValue", $"{Mathf.FloorToInt(view.Hp)}/{Mathf.FloorToInt(view.MaxHp)}");
                var fill = FindUi("UnitCard/HpTrack/Fill");
                if (fill != null)
                {
                    var image = fill.GetComponent<Image>();
                    if (image != null)
                        image.fillAmount = view.MaxHp <= 0f ? 0f : view.Hp / view.MaxHp;
                }
            }

            SetButtonInteractable("UnitCard/EquipToggle", view.PrimaryInteractable);
            SetButtonInteractable("UnitCard/EquipSlot", view.SlotInteractable);
            SetText("UnitCard/EquipToggle/Label", view.PrimaryLabel);

            var slot = FindUi("UnitCard/EquipSlot");
            if (slot != null)
            {
                var image = slot.GetComponent<Image>();
                if (image != null)
                {
                    if (_cardSkinned)
                    {
                        // inspect 아트에 칸 테두리가 있으므로 아이콘만 (없으면 빈 칸)
                        image.sprite = view.SlotSprite;
                        image.enabled = view.SlotSprite != null;
                        image.preserveAspect = true;
                        image.color = view.SlotFilled ? Color.white : new Color(1f, 1f, 1f, 0.55f);
                    }
                    else
                    {
                        if (view.SlotSprite != null)
                            image.sprite = view.SlotSprite;
                        image.color = view.SlotFilled ? Color.white : new Color(1f, 1f, 1f, 0.55f);
                    }
                }
            }

            SetActive("UnitCard/CardBond", view.ShowBond);
            SetText("UnitCard/Action", view.Action);

            // 설계 씬: ◀ 방 N ▶ (몬스터를 다른 방으로)
            EnsureCardRoomRow();
            SetActive("UnitCard/RoomRow", view.ShowRoom);
            if (view.ShowRoom)
            {
                SetText("UnitCard/RoomRow/RoomLabel", view.RoomLabel);
                SetButtonInteractable("UnitCard/RoomRow/RoomPrev", view.RoomPrevEnabled);
                SetButtonInteractable("UnitCard/RoomRow/RoomNext", view.RoomNextEnabled);
                RequestGlyphs(view.RoomLabel + "◀▶", 18);
            }
        }

        /// <summary>정보 카드에 '◀ 방 N ▶' 줄을 한 번 만든다 (씬에 저장된 카드에도 실행 중에 붙인다).</summary>
        void EnsureCardRoomRow()
        {
            var card = FindUi("UnitCard") as RectTransform;
            if (card == null || card.Find("RoomRow") != null)
                return;

            var row = new GameObject("RoomRow", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(card, false);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(0f, 1f);
            row.pivot = new Vector2(0f, 1f);
            if (_cardSkinned)
            {
                // inspect 아트(576×387) 패널 안, '행동' 줄 아래
                row.anchoredPosition = new Vector2(178f, -212f);
                row.sizeDelta = new Vector2(220f, 30f);
            }
            else
            {
                row.anchoredPosition = new Vector2(540f, -118f);
                row.sizeDelta = new Vector2(200f, 32f);
            }

            Color cream = _cardSkinned ? CardCream : TextDark;
            RoomRowButton(row, "RoomPrev", "◀", 0f, 32f, cream, () => (_host as GameDirector)?.OnCardRoom(-1));
            var label = new GameObject("RoomLabel", typeof(RectTransform)).GetComponent<RectTransform>();
            label.SetParent(row, false);
            label.anchorMin = new Vector2(0f, 0f);
            label.anchorMax = new Vector2(0f, 1f);
            label.pivot = new Vector2(0f, 0.5f);
            label.anchoredPosition = new Vector2(36f, 0f);
            label.sizeDelta = new Vector2(row.sizeDelta.x - 72f, 0f);
            var text = label.gameObject.AddComponent<Text>();
            ConfigureText(text, "방 1", 18, TextAnchor.MiddleCenter, cream);
            text.raycastTarget = false;
            var outline = label.GetComponent<Outline>();
            if (outline != null)
                outline.enabled = false;
            RoomRowButton(row, "RoomNext", "▶", row.sizeDelta.x - 32f, 32f, cream, () => (_host as GameDirector)?.OnCardRoom(1));
        }

        void RoomRowButton(RectTransform row, string name, string glyph, float x, float width, Color color, UnityEngine.Events.UnityAction onClick)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(row, false);
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0f);
            rt.sizeDelta = new Vector2(width, 0f);
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);   // 누르는 칸만 (보이지 않음)
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.onClick.AddListener(onClick);
            CreateCenteredText(rt, glyph, 18, color);
            var label = rt.Find("Label");
            var t = label != null ? label.GetComponent<Text>() : null;
            if (t != null)
            {
                t.raycastTarget = false;
                // 못 누를 때는 흐리게: Button 색 전환 대신 글자 색으로
                var colors = button.colors;
                colors.disabledColor = new Color(1f, 1f, 1f, 0.3f);
                button.colors = colors;
                button.targetGraphic = t;
            }
        }

        // ───────────── 정보 카드 스킨 (inspect 아트) ─────────────

        const float CardArtScale = 1920f / 2191f;
        static readonly Color CardCream = new Color(1f, 0.878f, 0.588f, 1f);
        static readonly Color CardMuted = new Color(0.69f, 0.6f, 0.42f, 1f);
        static readonly Color CardTrack = new Color(47f / 255f, 36f / 255f, 32f / 255f, 1f);
        bool _cardSkinned;
        bool _cardWide;

        /// <summary>
        /// 몬스터(함정)를 클릭하면 뜨는 카드를 inspect.png 모양으로 바꾼다. 처음 한 번만.
        /// 좌표는 아트(576×387) 좌상단 기준 픽셀. 글자는 Galmuri(제목은 Bold), 값은 GameDirector.Card의 실제 값.
        /// </summary>
        void EnsureCardSkin()
        {
            if (_cardSkinned || !Application.isPlaying)
                return;
            var card = FindUi("UnitCard") as RectTransform;
            // 2026-12-02: 글자가 칸 밖으로 삐져나와 넓힌 판(736×411)을 쓴다. 없으면 예전 판(576×387)
            var panel = PackAssets.TitleSprite(PackAssets.UiInspectPanelWide);
            _cardWide = panel != null;
            if (panel == null)
                panel = PackAssets.TitleSprite(PackAssets.UiInspectPanel);
            if (card == null || panel == null)
                return;
            // 넓힌 판: 글자 칸 오른쪽 끝 +160, 패널 아래 요소(HP · 하트 · X)는 가운데 맞춰 +80 · 아래로 +24
            float textRight = _cardWide ? 720f : 560f;
            float dx = _cardWide ? 80f : 0f;
            float dy = _cardWide ? 24f : 0f;
            _cardSkinned = true;

            var cardImage = card.GetComponent<Image>();
            if (cardImage != null)
            {
                cardImage.sprite = panel;
                cardImage.color = Color.white;
                cardImage.type = Image.Type.Simple;
            }
            HideOutline(card);
            card.sizeDelta = _cardWide ? new Vector2(736f, 411f) : new Vector2(576f, 387f);
            card.localScale = new Vector3(CardArtScale, CardArtScale, 1f);

            var bold = PackAssets.BoldFont();

            // 제목 "고블린 B - 고블린"
            var title = CardPlace(card, "Title", 47f, 78f, textRight, 106f);
            CardText(title, bold, 20, TextAnchor.MiddleLeft, CardCream);
            FitCardText(title, 20);

            // 무기 · 함정 칸: 아트 네모의 안쪽(x 48~141, y 131~214) 정중앙에 맞춘다
            var slot = CardPlace(card, "EquipSlot", 53f, 134f, 136f, 211f);
            HideOutline(slot);

            // "고목 활 착용 중" (누르면 무기 바꾸기 — 예전 버튼 그대로)
            var toggle = CardPlace(card, "EquipToggle", 178f, 136f, textRight, 170f);
            HideOutline(toggle);
            var toggleImage = toggle != null ? toggle.GetComponent<Image>() : null;
            if (toggleImage != null)
                toggleImage.color = new Color(1f, 1f, 1f, 0f);
            var toggleLabel = toggle != null ? toggle.Find("Label") as RectTransform : null;
            if (toggleLabel != null)
            {
                Stretch(toggleLabel);
                CardText(toggleLabel, _font, 18, TextAnchor.MiddleLeft, CardCream);
                FitCardText(toggleLabel, 18);
            }

            // "행동 : 기본 공격 · 유대 Lv.1 (0/70)"
            var action = CardPlace(card, "Action", 178f, 178f, textRight, 208f);
            CardText(action, _font, 18, TextAnchor.MiddleLeft, CardCream);
            FitCardText(action, 18);

            // HP 바 (패널 아래)
            var hp = CardPlace(card, "HpTrack", 163f + dx, 282f + dy, 415f + dx, 301f + dy);
            if (hp != null)
            {
                HideOutline(hp);
                var track = hp.GetComponent<Image>();
                if (track != null)
                    track.color = CardTrack;
                var fill = hp.Find("Fill");
                var fillImage = fill != null ? fill.GetComponent<Image>() : null;
                if (fillImage != null)
                    fillImage.color = CardCream;
                var value = hp.Find("HpValue") as RectTransform;
                if (value != null)
                {
                    Stretch(value);
                    CardText(value, _font, 14, TextAnchor.MiddleCenter, CardMuted);
                }
            }

            // 하트(교감) · X(닫기)
            CardIconButton(card, "CardBond", PackAssets.UiInspectHeart, 243f + dx, 342f + dy, 281f + dx, 374f + dy);
            CardIconButton(card, "CardClose", PackAssets.UiInspectClose, 314f + dx, 343f + dy, 346f + dx, 373f + dy);
        }

        /// <summary>한 줄 글자가 칸보다 길면 칸 안에 들어가게 글자를 줄인다(최소 12).</summary>
        static void FitCardText(RectTransform rt, int maxSize)
        {
            var text = rt != null ? rt.GetComponent<Text>() : null;
            if (text == null)
                return;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = maxSize;
        }

        RectTransform CardPlace(RectTransform card, string child, float x0, float y0, float x1, float y1)
        {
            var rt = card.Find(child) as RectTransform;
            if (rt == null)
                return null;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x0, -y0);
            rt.sizeDelta = new Vector2(x1 - x0, y1 - y0);
            return rt;
        }

        void CardText(RectTransform rt, Font font, int size, TextAnchor anchor, Color color)
        {
            var text = rt != null ? rt.GetComponent<Text>() : null;
            if (text == null)
                return;
            text.font = font != null ? font : _font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Normal;
            text.alignment = anchor;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var outline = rt.GetComponent<Outline>();
            if (outline != null)
                outline.enabled = false;
        }

        void CardIconButton(RectTransform card, string child, string spritePath, float x0, float y0, float x1, float y1)
        {
            var rt = CardPlace(card, child, x0, y0, x1, y1);
            if (rt == null)
                return;
            HideOutline(rt);
            var image = rt.GetComponent<Image>();
            var sprite = PackAssets.TitleSprite(spritePath);
            if (image != null && sprite != null)
            {
                image.sprite = sprite;
                image.color = Color.white;
                image.preserveAspect = true;
            }
            var label = rt.Find("Label");
            if (label != null)
                label.gameObject.SetActive(false);
        }

        static void HideOutline(Transform node)
        {
            if (node == null)
                return;
            var outline = node.GetComponent<Outline>();
            if (outline != null)
                outline.enabled = false;
        }

        // ───────────── 상단 바 실시간 값 (Day·시간·방·솔·자산·코인) ─────────────

        void EnsureTopHud()
        {
            var bar = FindUi("TopBar");
            if (bar == null)
                return;

            var gold = new Color(1f, 0.878f, 0.588f, 1f);
            _hudDay = EnsureHudText(bar, "HudDay", 84f, 30f, 190f, 54f, TextAnchor.MiddleLeft, gold);
            _hudClock = EnsureHudText(bar, "HudClock", 84f, 62f, 190f, 92f, TextAnchor.MiddleLeft, gold);
            _hudRoom = EnsureHudText(bar, "HudRoom", 1030f, 62f, 1160f, 88f, TextAnchor.MiddleCenter, gold);
            _hudSol = EnsureHudText(bar, "HudSol", 1614f, 42f, 1684f, 78f, TextAnchor.MiddleLeft, gold);
            _hudAsset = EnsureHudText(bar, "HudAsset", 1722f, 42f, 1800f, 78f, TextAnchor.MiddleLeft, gold);

            // 코인 슬롯 3칸(아트 기준). 잃은 코인·없는 칸은 어둡게 덮는다.
            float[] coinX = { 1938f, 1984f, 2029f };
            _hudCoinShade = new Image[coinX.Length];
            for (int i = 0; i < coinX.Length; i++)
            {
                string name = "HudCoinShade" + i;
                var node = bar.Find(name);
                GameObject go;
                if (node != null)
                {
                    go = node.gameObject;
                }
                else
                {
                    go = new GameObject(name);
                    go.transform.SetParent(bar, false);
                    go.AddComponent<RectTransform>();
                    go.AddComponent<Image>();
                }

                PlaceOnTopBar(go.GetComponent<RectTransform>(), coinX[i], 41f, coinX[i] + 40f, 77f);
                var image = go.GetComponent<Image>();
                image.sprite = _circleSprite;
                image.color = new Color(0.10f, 0.07f, 0.05f, 0.78f);
                image.raycastTarget = false;
                _hudCoinShade[i] = image;
            }
        }

        Text EnsureHudText(Transform bar, string name, float x0, float yTop0, float x1, float yTop1, TextAnchor anchor, Color color)
        {
            var node = bar.Find(name);
            GameObject go;
            if (node != null)
            {
                go = node.gameObject;
            }
            else
            {
                go = new GameObject(name);
                go.transform.SetParent(bar, false);
                go.AddComponent<RectTransform>();
                go.AddComponent<Text>();
            }

            PlaceOnTopBar(go.GetComponent<RectTransform>(), x0, yTop0, x1, yTop1);
            var text = go.GetComponent<Text>();
            text.font = _font;
            text.alignment = anchor;
            text.color = color;
            text.raycastTarget = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 8;
            text.resizeTextMaxSize = 40;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        /// <summary>상단 바 아트(2191×124) 픽셀 좌표(위에서부터 y)를 앵커로 변환.</summary>
        static void PlaceOnTopBar(RectTransform rect, float x0, float yTop0, float x1, float yTop1)
        {
            rect.anchorMin = new Vector2(x0 / Frame61Width, 1f - yTop1 / Frame61Height);
            rect.anchorMax = new Vector2(x1 / Frame61Width, 1f - yTop0 / Frame61Height);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        void RefreshTopHud()
        {
            if (_host == null || _hudDay == null)
                return;

            var info = _host.HudInfo;
            _hudDay.text = "DAY " + info.Day;
            _hudClock.text = info.Clock;
            _hudRoom.text = info.Room;
            _hudSol.text = info.Sol.ToString();
            _hudAsset.text = info.Asset.ToString();
            RequestGlyphs(_hudRoom.text, 24);
            if (_hudCoinShade != null)
            {
                for (int i = 0; i < _hudCoinShade.Length; i++)
                {
                    if (_hudCoinShade[i] != null)
                        _hudCoinShade[i].enabled = i >= info.Coins;
                }
            }
        }

        void SetText(string path, string value)
        {
            var node = FindUi(path);
            if (node == null)
                return;

            var text = node.GetComponent<Text>();
            if (text == null)
                text = node.GetComponentInChildren<Text>();
            if (text != null)
            {
                if (text.font == null)
                    text.font = _font;   // 굵은 글씨(Galmuri Bold)로 바꿔 둔 글자는 그대로 둔다
                text.text = value;
                RequestGlyphs(value, text.fontSize);
            }
        }

        void SetButtonInteractable(string path, bool interactable)
        {
            var node = FindUi(path);
            if (node == null)
                return;

            var button = node.GetComponent<Button>();
            if (button != null)
                button.interactable = interactable;
        }

        void CreateToken(
            Transform parent,
            string objectName,
            string label,
            bool circle,
            Vector2 size,
            Vector2 anchoredPosition,
            Vector2 anchor)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;

            var image = go.AddComponent<Image>();
            image.sprite = circle ? _circleSprite : _squareSprite;
            image.color = FillColor;
            image.type = Image.Type.Simple;
            AddOutline(go, 2f);
            CreateCenteredText(go.transform, label, circle && size.x > 180f ? 28 : 20, TextDark);
        }

        void CreateRoundButton(Transform parent, string objectName, string label, Vector2 anchoredPosition, Vector2 anchor)
        {
            CreateToken(parent, objectName, label, true, new Vector2(54f, 54f), anchoredPosition, anchor);
        }

        static void AddButtonIfMissing(Transform node)
        {
            if (node != null && node.GetComponent<Button>() == null)
                node.gameObject.AddComponent<Button>();
        }

        GameObject CreatePanel(Transform parent, string objectName, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            var image = go.AddComponent<Image>();
            image.color = color;
            return go;
        }

        void CreateBarText(
            Transform parent,
            string objectName,
            string content,
            int fontSize,
            TextAnchor alignment,
            Vector2 anchoredPosition,
            Vector2 anchor,
            Vector2 size)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = alignment == TextAnchor.MiddleLeft || alignment == TextAnchor.UpperLeft
                ? new Vector2(0f, alignment == TextAnchor.UpperLeft ? 1f : 0.5f)
                : alignment == TextAnchor.MiddleRight ? new Vector2(1f, 0.5f) : new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
            var text = go.AddComponent<Text>();
            ConfigureText(text, content, fontSize, alignment, objectName == "Hint" || objectName == "Status" || parent.name == "TopBar" ? Color.white : TextDark);
        }

        void CreateBarChip(Transform parent, string objectName, string label, Vector2 anchoredPosition, Vector2 anchor)
        {
            var go = CreatePanel(parent, objectName, ChipColor, anchor, anchor, new Vector2(0.5f, 0.5f));
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(78f, 48f);
            if (!string.IsNullOrEmpty(label))
                CreateCenteredText(go.transform, label, 18, TextDark);
            if (objectName == "Report")
                go.AddComponent<Button>();
        }

        void CreateCenteredText(Transform parent, string content, int fontSize, Color color)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            Stretch(go.AddComponent<RectTransform>());
            var text = go.AddComponent<Text>();
            ConfigureText(text, content, fontSize, TextAnchor.MiddleCenter, color);
        }

        void AddOutline(GameObject go, float distance)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = LineColor;
            outline.effectDistance = new Vector2(distance, -distance);
            outline.useGraphicAlpha = true;
        }

        void ConfigureText(Text text, string content, int fontSize, TextAnchor alignment, Color color)
        {
            text.font = _font;
            text.text = content;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            RequestGlyphs(content, fontSize);
        }

        void ApplyFonts()
        {
            var texts = GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                texts[i].font = _font;
                RequestGlyphs(texts[i].text, texts[i].fontSize);
            }
        }

        void RequestGlyphs(string content, int fontSize)
        {
            if (_font == null || string.IsNullOrEmpty(content))
                return;
            _font.RequestCharactersInTexture(content, Mathf.Max(16, fontSize), FontStyle.Normal);
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        void SpawnWarriorVisuals()
        {
            var cam = Camera.main;
            if (cam == null)
                return;

            var position = RoomLayout.ToWorld(cam, 0.14f, 0.48f);

            // 예전 Hero Knight 미리보기(WarriorVisuals)는 지운다
            DestroyPreview("WarriorVisuals");

            var existing = transform.Find("HeroVisuals");
            if (existing != null && existing.childCount == 1)
            {
                existing.GetChild(0).position = position;
                return;
            }

            if (existing != null)
            {
                if (Application.isPlaying)
                    Destroy(existing.gameObject);
                else
                    DestroyImmediate(existing.gameObject);
            }

            var root = new GameObject("HeroVisuals");
            root.transform.SetParent(transform, false);
            GoblinView.SpawnHero(root.transform, position, GameDefs.Warrior);
        }

        void DestroyPreview(string name)
        {
            var node = transform.Find(name);
            if (node == null)
                return;
            if (Application.isPlaying)
                Destroy(node.gameObject);
            else
                DestroyImmediate(node.gameObject);
        }

        void EnsureCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.10f, 0.12f, 1f);
            cam.orthographic = true;
        }

        /// <summary>방을 바꾼 뒤 배경을 다시 깐다.</summary>
        public void RefreshRoomArt()
        {
            ApplyDungeonMap();
            RefreshDesignDock();
        }

        /// <summary>씬(일상 · 전투 · 설계)과 지금 방에 맞는 배경. 큰 방은 RoomCameraPan이 마우스를 따라 움직인다.</summary>
        void ApplyDungeonMap()
        {
            RoomLayout.ApplyBackground(transform, "DungeonMapArt", Camera.main);
        }

        static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null)
                return;

            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        void EnsureSprites()
        {
            if (_squareSprite == null)
                _squareSprite = CreateFilledSprite(32, false);
            if (_circleSprite == null)
                _circleSprite = CreateFilledSprite(64, true);
        }

        static Sprite CreateFilledSprite(int size, bool circle)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            float radius = size * 0.5f - 0.5f;
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool filled = !circle || (x - center.x) * (x - center.x) + (y - center.y) * (y - center.y) <= radius * radius;
                    pixels[y * size + x] = filled ? Color.white : new Color32(0, 0, 0, 0);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            tex.hideFlags = HideFlags.DontSave;
            var sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        static Font ResolveFont()
        {
            var font = PackAssets.KoreanFont();
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null)
            {
                font.RequestCharactersInTexture(
                    "번째구매준비배치완료끌어놓으저장취소상인떠돌이원령의한지뢰벽끈끈이환불재설치슬롯Day방입구코어기사고블린오크웨어울프설계알림고민메뉴코인전투시작점사부터장착가시바닥이유없이화가난다해결다음유대감전략기본공격원거리근거리사거리장비고목활정보용사몬스터선택설치관찰비교종료착용전환행동중함정지형보관함업그레이드기록이전이에게생겼습니다아직없습니다후에생깁니다왼쪽위를눌러하세요의을를AB시연끝났돌아갑니다자동전투조작하지않습니다설치한뒤켜타겟선차와비교하세요준비중입니다사용할수없습니다먼저활을중앙에만abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ▦▲≡▣◆☰◀※♥X<>0123456789:/+%.LvATKHP EXP",
                    32,
                    FontStyle.Normal);
            }

            return font;
        }
    }
}
