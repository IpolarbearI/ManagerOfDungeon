using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 보관함 창 안의 실제 아이템 목록(GameState.inventory · 음식은 GameState.foods 기준) · 스크롤 · 상세 정보.
    /// 음식은 종류마다 한 칸에 묶고 칸 오른쪽 아래에 수량을 띄운다 (합계 최대 50, 2026-12-04).
    /// 기존 보관함 창(DungeonRoomScreen.CreateStoragePanel)의 Grid / Scroll / Thumb / Detail 노드 위에 런타임에 붙는다.
    /// 좌표는 보관함 아트(Frame 6 = 659×475, Frame 29 = 372×439) 좌상단 기준 픽셀.
    /// </summary>
    public sealed class StorageView
    {
        const int Columns = 6;
        const int MinRows = 8;              // 최소 8줄(48칸) 표시 → 화면에 4줄, 나머지는 스크롤
        const float Pitch = 108f;           // 칸 간격
        const float FirstColumnX = 18f;
        const float ViewportTop = 40f;      // Grid 아트에서 첫 줄 위 여백
        const float ViewportHeight = 435f;  // 4줄이 보이는 높이
        const float FirstRowY = 11f;        // 뷰포트 안 첫 줄 위치(아트 51 - 40)
        static readonly Vector2 SelectedOffset = new Vector2(-8f, -7f);
        static readonly Vector2 SelectedSize = new Vector2(116f, 117f);

        // 스크롤바(트랙 image 83, 손잡이 image 84) — 창 좌표
        const float ThumbTop = -130f;
        const float ThumbTravel = 308f;

        // 탭(Frame 11 = 340×48): 무기 / 방어구 / 음식 / 선물 / 기타. 글자 위치는 아트 기준 x 범위
        public const int TabWeapon = 0;
        public const int TabArmor = 1;
        public const int TabFood = 2;
        public const int TabGift = 3;
        public const int TabOther = 4;
        static readonly string[] TabNames = { "무기", "방어구", "음식", "선물", "기타" };
        static readonly Vector2[] TabLabelX = { new Vector2(0f, 41f), new Vector2(68f, 133f), new Vector2(158f, 199f), new Vector2(227f, 270f), new Vector2(295f, 338f) };
        const float TabLabelTop = 16f;
        const float TabLabelHeight = 32f;
        const float DimAlpha = 0.52f;

        static readonly Color Cream = new Color(1f, 0.878f, 0.588f, 1f);
        static readonly Color Soft = new Color(0.92f, 0.85f, 0.7f, 1f);

        Transform _window;
        Font _font;

        ScrollRect _scroll;
        RectTransform _content;
        RectTransform _thumb;
        Image _selected;
        readonly List<Image> _slotImages = new List<Image>();
        readonly List<Image> _iconImages = new List<Image>();
        readonly List<Text> _countLabels = new List<Text>();
        readonly Dictionary<string, int> _foodCounts = new Dictionary<string, int>();
        int _foodTotal;

        Image _detailIcon;
        Text _detailName;
        Text _detailValue;
        Text _detailInfo;

        List<string> _all = new List<string>();
        List<string> _items = new List<string>();
        int _selectedIndex = -1;
        int _tab = TabWeapon;
        readonly Image[] _tabLabels = new Image[5];
        Image _tabArrow;

        public bool Ready => _scroll != null;

        /// <summary>보관함을 열 때마다 호출: 노드를 준비하고 현재 보유 아이템으로 다시 그린다.</summary>
        public void Show(Transform window, Font font, GameState state)
        {
            if (window == null)
                return;

            if (_window != window || _scroll == null)
            {
                _window = window;
                _font = font;
                Build();
            }

            _all = state != null ? new List<string>(state.inventory) : new List<string>();
            _foodCounts.Clear();
            _foodTotal = 0;
            if (state != null && state.foods != null)
            {
                for (int i = 0; i < state.foods.Count; i++)
                {
                    var stack = state.foods[i];
                    if (stack == null || stack.count <= 0 || !FoodCatalog.IsFood(stack.id))
                        continue;
                    _all.Add(stack.id);
                    _foodCounts[stack.id] = stack.count;
                    _foodTotal += stack.count;
                }
            }
            ApplyTab(_tab, true);
        }

        /// <summary>탭을 바꾸고 그 분류의 아이템만 다시 그린다.</summary>
        void ApplyTab(int tab, bool keepSelection)
        {
            _tab = Mathf.Clamp(tab, 0, TabNames.Length - 1);
            _items = new List<string>();
            for (int i = 0; i < _all.Count; i++)
            {
                if (TabOf(_all[i]) == _tab)
                    _items.Add(_all[i]);
            }

            if (!keepSelection || _selectedIndex >= _items.Count)
                _selectedIndex = -1;
            if (_selectedIndex < 0 && _items.Count > 0)
                _selectedIndex = 0;

            RefreshTabs();
            Rebuild();
            _scroll.verticalNormalizedPosition = 1f;
            UpdateThumb(1f);
        }

        /// <summary>아이템이 들어갈 탭. 아이템 데이터의 분류 → 없으면 장비 슬롯 → 그 외는 기타.</summary>
        public static int TabOf(string itemId)
        {
            if (FoodCatalog.IsFood(itemId))
                return TabFood;
            var item = ItemDatabase.Get(itemId);
            if (item != null)
            {
                switch (item.category)
                {
                    case ItemCategory.Weapon: return TabWeapon;
                    case ItemCategory.Armor: return TabArmor;
                    case ItemCategory.Food: return TabFood;
                    case ItemCategory.Gift: return TabGift;
                    default: return TabOther;
                }
            }

            var equipment = GameDefs.GetEquipment(itemId);
            if (equipment != null)
                return equipment.Slot == EquipmentSlot.Weapon ? TabWeapon : TabArmor;
            return TabOther;
        }

        // ───────────── 구성 ─────────────

        void Build()
        {
            var grid = _window.Find("Grid") as RectTransform;
            if (grid == null)
                return;

            // 예시 아이템이 그려진 Grid 아트는 숨기고 그 자리에 실제 칸을 그린다
            var gridImage = grid.GetComponent<Image>();
            if (gridImage != null)
            {
                gridImage.sprite = null;
                gridImage.color = new Color(0f, 0f, 0f, 0f);
                gridImage.raycastTarget = false;
            }

            var old = grid.Find("Viewport");
            if (old != null)
                Object.Destroy(old.gameObject);

            var viewport = Rect("Viewport", grid, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -ViewportTop), new Vector2(grid.sizeDelta.x, ViewportHeight));
            var viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0f); // 휠 스크롤용 레이캐스트
            viewport.gameObject.AddComponent<RectMask2D>();

            _content = Rect("Content", viewport, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 0f));

            _scroll = viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = viewport;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.inertia = false;
            _scroll.scrollSensitivity = 40f;
            _scroll.onValueChanged.AddListener(v => UpdateThumb(v.y));

            // 스크롤바: 트랙 클릭 · 손잡이 드래그
            var track = _window.Find("Scroll");
            _thumb = _window.Find("Thumb") as RectTransform;
            if (track != null)
            {
                var trackImage = track.GetComponent<Image>();
                if (trackImage != null)
                    trackImage.raycastTarget = true;
                var handler = track.gameObject.GetComponent<StorageScrollTrack>();
                if (handler == null)
                    handler = track.gameObject.AddComponent<StorageScrollTrack>();
                handler.Bind(this);
            }

            if (_thumb != null)
            {
                _thumb.SetAsLastSibling();
                var thumbImage = _thumb.GetComponent<Image>();
                if (thumbImage != null)
                    thumbImage.raycastTarget = true;
                var drag = _thumb.gameObject.GetComponent<StorageScrollThumb>();
                if (drag == null)
                    drag = _thumb.gameObject.AddComponent<StorageScrollThumb>();
                drag.Bind(this);
            }

            BuildTabs();
            BuildDetail();
        }

        void BuildTabs()
        {
            var tabs = _window.Find("Tabs") as RectTransform;
            if (tabs == null)
                return;

            // 화살표 · 글자 밝기가 '무기'에 고정된 탭 아트 대신, 글자를 하나씩 그리고 선택 표시를 코드로 옮긴다
            var tabsImage = tabs.GetComponent<Image>();
            if (tabsImage != null)
            {
                tabsImage.sprite = null;
                tabsImage.color = new Color(0f, 0f, 0f, 0f);
                tabsImage.raycastTarget = false;
            }

            var old = tabs.Find("TabItems");
            if (old != null)
                Object.Destroy(old.gameObject);
            var root = Rect("TabItems", tabs, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            for (int i = 0; i < TabNames.Length; i++)
            {
                int tab = i;
                var x = TabLabelX[i];
                // 누르기 쉬운 클릭 영역(글자 좌우 · 위아래 여유)
                var hit = Place("Tab" + i, root, x.x - 10f, 0f, x.y + 10f, 48f);
                var hitImage = hit.gameObject.AddComponent<Image>();
                hitImage.color = new Color(0f, 0f, 0f, 0f);
                var button = hit.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.targetGraphic = hitImage;
                var nav = button.navigation;
                nav.mode = Navigation.Mode.None;
                button.navigation = nav;
                button.onClick.AddListener(() => ApplyTab(tab, false));

                var label = Place("Label", hit, 10f, TabLabelTop, 10f + (x.y - x.x), TabLabelTop + TabLabelHeight);
                var image = label.gameObject.AddComponent<Image>();
                image.raycastTarget = false;
                var sprite = PackAssets.TitleSprite(PackAssets.UiStorageTabLabels[i]);
                if (sprite != null)
                {
                    image.sprite = sprite;
                }
                else
                {
                    // 아트가 없으면 글자로 대신
                    Object.Destroy(image);
                    var text = Label(label, 20, TextAnchor.MiddleCenter, Cream);
                    text.text = TabNames[i];
                    _tabLabels[i] = null;
                    continue;
                }

                _tabLabels[i] = image;
            }

            var arrow = Rect("Arrow", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(18f, 14f));
            _tabArrow = arrow.gameObject.AddComponent<Image>();
            _tabArrow.raycastTarget = false;
            var arrowSprite = PackAssets.TitleSprite(PackAssets.UiStorageTabArrow);
            if (arrowSprite != null)
                _tabArrow.sprite = arrowSprite;
            else
                _tabArrow.color = Cream;
        }

        void RefreshTabs()
        {
            for (int i = 0; i < _tabLabels.Length; i++)
            {
                if (_tabLabels[i] != null)
                    _tabLabels[i].color = new Color(1f, 1f, 1f, i == _tab ? 1f : DimAlpha);
            }

            if (_tabArrow != null)
            {
                var x = TabLabelX[_tab];
                _tabArrow.rectTransform.anchoredPosition = new Vector2((x.x + x.y) * 0.5f, 0f);
            }
        }

        void BuildDetail()
        {
            var detail = _window.Find("Detail");
            if (detail == null)
                return;

            var old = detail.Find("Info");
            if (old != null)
                Object.Destroy(old.gameObject);

            var info = Rect("Info", detail, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            var icon = Place("Icon", info, 150f, 54f, 221f, 121f);
            _detailIcon = icon.gameObject.AddComponent<Image>();
            _detailIcon.preserveAspect = true;
            _detailIcon.raycastTarget = false;

            _detailName = Label(Place("Name", info, 20f, 156f, 352f, 188f), 24, TextAnchor.MiddleCenter, Cream);
            _detailValue = Label(Place("Value", info, 152f, 198f, 352f, 226f), 18, TextAnchor.MiddleLeft, Soft);
            _detailInfo = Label(Place("State", info, 20f, 238f, 352f, 300f), 16, TextAnchor.UpperCenter, Soft);
            _detailInfo.lineSpacing = 1.25f;
        }

        // ───────────── 목록 ─────────────

        void Rebuild()
        {
            if (_content == null)
                return;

            int rows = Mathf.Max(MinRows, Mathf.CeilToInt(_items.Count / (float)Columns) + 1);
            int slots = rows * Columns;
            _content.sizeDelta = new Vector2(0f, FirstRowY + rows * Pitch);

            var filled = PackAssets.TitleSprite(PackAssets.UiStorageSlotFilled);
            var empty = PackAssets.TitleSprite(PackAssets.UiStorageSlotEmpty);

            while (_slotImages.Count < slots)
                CreateSlot(_slotImages.Count);

            for (int i = 0; i < _slotImages.Count; i++)
            {
                bool visible = i < slots;
                _slotImages[i].gameObject.SetActive(visible);
                if (!visible)
                    continue;

                bool has = i < _items.Count;
                _slotImages[i].sprite = has ? filled : empty;
                _slotImages[i].color = (has ? filled : empty) != null ? Color.white : new Color(0.2f, 0.14f, 0.12f, has ? 1f : 0.5f);
                _slotImages[i].raycastTarget = has;

                var icon = _iconImages[i];
                var sprite = has ? IconOf(_items[i]) : null;
                icon.sprite = sprite;
                icon.enabled = sprite != null;

                var count = _countLabels[i];
                int n = has && _foodCounts.TryGetValue(_items[i], out int c) ? c : 0;
                count.text = n > 0 ? "×" + n : string.Empty;
                count.enabled = n > 0;
            }

            if (_selected == null)
            {
                var sel = Rect("Selected", _content, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, SelectedSize);
                _selected = sel.gameObject.AddComponent<Image>();
                _selected.raycastTarget = false;
                _selected.sprite = PackAssets.TitleSprite(PackAssets.UiStorageSlotSelected);
                if (_selected.sprite == null)
                    _selected.color = new Color(1f, 0.85f, 0.6f, 0.35f);
            }

            Select(_selectedIndex);
        }

        void CreateSlot(int index)
        {
            int r = index / Columns;
            int c = index % Columns;
            var slot = Rect("Slot" + index, _content, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(FirstColumnX + c * Pitch, -(FirstRowY + r * Pitch)), new Vector2(Pitch, Pitch));
            var image = slot.gameObject.AddComponent<Image>();
            var button = slot.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = image;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            int captured = index;
            button.onClick.AddListener(() => Select(captured));

            // 아이콘은 칸 테두리 안쪽 가운데(칸 그림은 100×99, 108 간격)
            var icon = Rect("Icon", slot, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -13f), new Vector2(72f, 72f));
            var iconImage = icon.gameObject.AddComponent<Image>();
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;

            // 음식 수량 (칸 오른쪽 아래)
            var countRt = Rect("Count", slot, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -66f), new Vector2(52f, 24f));
            var countText = Label(countRt, 18, TextAnchor.LowerRight, Cream);
            var shadow = countRt.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0.15f, 0.08f, 0.05f, 0.9f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            countText.enabled = false;

            _slotImages.Add(image);
            _iconImages.Add(iconImage);
            _countLabels.Add(countText);
        }

        void Select(int index)
        {
            if (index < 0 || index >= _items.Count)
                index = _items.Count > 0 ? Mathf.Clamp(_selectedIndex, 0, _items.Count - 1) : -1;
            _selectedIndex = index;

            if (_selected != null)
            {
                _selected.gameObject.SetActive(index >= 0);
                if (index >= 0)
                {
                    int r = index / Columns;
                    int c = index % Columns;
                    _selected.rectTransform.anchoredPosition =
                        new Vector2(FirstColumnX + c * Pitch, -(FirstRowY + r * Pitch)) + new Vector2(SelectedOffset.x, -SelectedOffset.y);
                    _selected.transform.SetAsLastSibling();
                }
            }

            ShowDetail(index >= 0 ? _items[index] : null);
        }

        void ShowDetail(string itemId)
        {
            if (_detailName == null)
                return;

            if (string.IsNullOrEmpty(itemId))
            {
                _detailIcon.enabled = false;
                _detailName.text = $"{TabNames[_tab]} 칸이 비어 있습니다";
                _detailValue.text = string.Empty;
                _detailInfo.text = _tab <= TabArmor
                    ? "장착하지 않은 장비가 이곳에 보관됩니다."
                    : _tab == TabFood
                        ? $"음식 보관 {_foodTotal}/{FoodService.MaxFoodHeld}\n파밍 · 상인에게서 얻은 음식이 이곳에 보관됩니다."
                        : "아직 이 분류의 아이템이 없습니다.";
                return;
            }

            var food = FoodCatalog.Get(itemId);
            if (food != null)
            {
                int held = _foodCounts.TryGetValue(itemId, out int c) ? c : 0;
                _detailIcon.sprite = IconOf(itemId);
                _detailIcon.enabled = _detailIcon.sprite != null;
                _detailName.text = food.DisplayName;
                _detailValue.text = $"자산가치 {food.AssetValue} · {held}개";
                _detailInfo.text = $"분류 - 음식 · 보관 {_foodTotal}/{FoodService.MaxFoodHeld}\n맛: {food.TasteSummary}";
                return;
            }

            var item = ItemDatabase.Get(itemId);
            var equipment = GameDefs.GetEquipment(itemId);
            var trap = GameDefs.GetTrap(itemId);

            string name = item != null && !string.IsNullOrEmpty(item.displayName) ? item.displayName
                : equipment != null ? equipment.DisplayName
                : trap != null ? trap.DisplayName
                : itemId;
            int value = equipment != null ? equipment.FixedValue
                : trap != null ? trap.AssetValue
                : item != null ? item.assetValue : 0;

            _detailIcon.sprite = IconOf(itemId);
            _detailIcon.enabled = _detailIcon.sprite != null;
            _detailName.text = name;
            _detailValue.text = $"자산가치 {value}";

            string kind = item != null ? CategoryLabel(item.category)
                : equipment != null ? (equipment.Slot == EquipmentSlot.Weapon ? "무기" : "방어구")
                : "기타";
            string effect = equipment != null ? equipment.Summary
                : item != null && !string.IsNullOrEmpty(item.effect) ? item.effect : string.Empty;
            _detailInfo.text = $"상태: 보관 중 · 분류 - {kind}" + (effect.Length > 0 ? "\n" + effect : string.Empty);
        }

        static string CategoryLabel(ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.Weapon: return "무기";
                case ItemCategory.Armor: return "방어구";
                case ItemCategory.Trap: return "함정";
                case ItemCategory.Food: return "음식";
                case ItemCategory.Gift: return "선물";
                default: return "기타";
            }
        }

        /// <summary>아이템 데이터의 아이콘, 없으면 기존 팩 아이콘으로 대신.</summary>
        public static Sprite IconOf(string itemId)
        {
            var food = FoodCatalog.Icon(itemId);
            if (food != null)
                return food;
            var icon = ItemDatabase.Icon(itemId);
            if (icon != null)
                return icon;
            if (itemId == GameDefs.OldWoodBow)
                return PackAssets.LoadSprite(PackAssets.OldWoodBow);
            if (itemId == GameDefs.ScrapSword)
                return PackAssets.LoadSprite(PackAssets.ScrapSwordIcon);
            if (itemId == GameDefs.SpikeFloor)
                return PackAssets.LoadSprite(PackAssets.SpikeIdle);
            return null;
        }

        // ───────────── 스크롤바 ─────────────

        /// <summary>v: 1 = 맨 위, 0 = 맨 아래 (ScrollRect 기준)</summary>
        void UpdateThumb(float v)
        {
            if (_thumb == null)
                return;
            float t = CanScroll ? 1f - Mathf.Clamp01(v) : 0f;
            var p = _thumb.anchoredPosition;
            _thumb.anchoredPosition = new Vector2(p.x, ThumbTop - t * ThumbTravel);
        }

        bool CanScroll => _scroll != null && _content != null && _content.sizeDelta.y > ViewportHeight + 1f;

        /// <summary>손잡이 위치 비율(0 = 맨 위, 1 = 맨 아래)로 스크롤.</summary>
        internal void ScrollTo(float t)
        {
            if (!CanScroll)
                return;
            _scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(t);
        }

        internal float CurrentT => CanScroll ? 1f - Mathf.Clamp01(_scroll.verticalNormalizedPosition) : 0f;

        internal void DragThumb(float deltaYInCanvasUnits)
        {
            ScrollTo(CurrentT - deltaYInCanvasUnits / ThumbTravel);
        }

        // ───────────── 유틸 ─────────────

        Text Label(RectTransform rt, int size, TextAnchor anchor, Color color)
        {
            var text = rt.gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = color;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        static RectTransform Place(string name, Transform parent, float x0, float y0, float x1, float y1)
        {
            return Rect(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x0, -y0), new Vector2(x1 - x0, y1 - y0));
        }

        static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }
    }

    /// <summary>보관함 스크롤바 손잡이 드래그.</summary>
    public sealed class StorageScrollThumb : MonoBehaviour, IDragHandler, IBeginDragHandler
    {
        StorageView _view;
        Canvas _canvas;

        public void Bind(StorageView view)
        {
            _view = view;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            _canvas = GetComponentInParent<Canvas>();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_view == null)
                return;
            float scale = _canvas != null ? _canvas.scaleFactor : 1f;
            // 화면 위쪽이 +y → 아래로 끌면 delta.y가 음수
            _view.DragThumb(eventData.delta.y / Mathf.Max(0.01f, scale));
        }
    }

    /// <summary>보관함 스크롤바 트랙 클릭: 누른 위치로 이동.</summary>
    public sealed class StorageScrollTrack : MonoBehaviour, IPointerDownHandler
    {
        const float TrackPadding = 20f;
        const float ThumbHeight = 76f;

        StorageView _view;

        public void Bind(StorageView view)
        {
            _view = view;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_view == null)
                return;

            var rt = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, eventData.position, eventData.pressEventCamera, out var local))
                return;

            // local.y: 피벗(좌상단) 기준 → 0(맨 위) ~ -높이(맨 아래)
            float fromTop = -local.y - (rt.pivot.y < 0.5f ? -rt.rect.height : 0f);
            float usable = rt.rect.height - TrackPadding * 2f - ThumbHeight;
            float t = (fromTop - TrackPadding - ThumbHeight * 0.5f) / Mathf.Max(1f, usable);
            _view.ScrollTo(t);
        }
    }
}
