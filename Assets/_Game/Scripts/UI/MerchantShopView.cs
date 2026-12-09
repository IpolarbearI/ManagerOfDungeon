using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 떠돌이 상인 창 (11.1). InternalAssets/merchant 아트(Figma 2191×1232 기준)를 조립해
    /// 생활 화면 위(GameHud.ModalRoot)에 띄운다. 별도 씬이 아니다. (2026-11-30 개편: 4쪽 + 구매 확인)
    /// - 몬스터 구매: 철창 4칸. 누르면 구매 확인 상자 → 예 → 팔린 철창은 문이 열린다(품절).
    /// - 몬스터 판매: 목록(이름 · 종족 · 유대감 · 판매가), 방문당 1마리 · 마지막 1마리 불가.
    /// - 장비 구매: 무기 5 · 방어구 5 · 음식 칸. 칸을 누르면 오른쪽 상세, '구매' → 확인 → 품절.
    /// - 장비 판매: 보관함 장비 목록(이름 · 효과 · 보유 · 매입가), 수량 ◀ n ▶ 조절.
    /// 위쪽 가운데 탭으로 네 쪽을 자유롭게 오간다. 상단 ◀ = 수레 고르기(상인 도착 화면)로 돌아가기.
    /// 열려 있는 동안 GameDirector가 게임 시간을 멈춘다(BalanceConfig.MerchantWindowPausesClock).
    /// </summary>
    public sealed class MerchantShopView
    {
        enum Page { MonsterBuy, MonsterSell, EquipBuy, EquipSell }

        // Figma 프레임 크기. 모든 배치 좌표는 이 프레임의 왼쪽 위 기준 픽셀.
        const float FrameW = 2191f;
        const float FrameH = 1232f;

        static readonly Color Ink = new Color(1f, 224f / 255f, 150f / 255f, 1f);   // 바의 글자색 (255,224,150)
        static readonly Color Soft = new Color(0.96f, 0.91f, 0.8f, 1f);
        static readonly Color Muted = new Color(0.69f, 0.6f, 0.42f, 1f);
        static readonly Color Warn = new Color(0.95f, 0.45f, 0.35f, 1f);
        static readonly Color SoldTint = new Color(0.55f, 0.55f, 0.55f, 1f);
        static readonly Color RowPick = new Color(1f, 224f / 255f, 150f / 255f, 0.14f);
        static readonly Color RowLine = new Color(0.69f, 0.6f, 0.42f, 0.28f);
        /// <summary>장비 구매 쪽 오른쪽 상세 패널 바탕색 (shop_equip_bg 49,35,29)</summary>
        static readonly Color DetailPanelFill = new Color(49f / 255f, 35f / 255f, 29f / 255f, 1f);

        // ── 몬스터 구매(철창) ──
        static readonly float[] SlotCenters = { FrameW * 0.2f, FrameW * 0.4f, FrameW * 0.6f, FrameW * 0.8f };
        const float ChainTop = 100f;
        const float CageTop = 363f;
        const float PieceW = 427f;
        const float CageW = 423f;
        const float CageH = 592f;
        const float MonsterSize = 270f;
        const float MonsterTop = CageTop + 250f;
        const float ShortChainTop = CageTop + 540f;
        const float TagTop = CageTop + 600f;

        // ── 목록(판매) 쪽: shop_list_bg 의 칸 ──
        static readonly float[] ColumnX = { 270f, 677f, 1080f, 1487f };
        const float ListLeft = 262f;
        const float ListRight = 1840f;
        const float ListTop = 448f;
        const float RowH = 48f;
        const int VisibleRows = 9;
        const float TrackTop = 452f;
        const float TrackBottom = 862f;
        const float KnobH = 78f;

        // ── 장비 구매 쪽: shop_equip_bg 의 칸 (테두리 왼쪽 위) ──
        static readonly float[] SlotLefts = { 526f, 684f, 842f, 1001f, 1159f };
        static readonly float[] SlotTops = { 311f, 567f, 863f, 1120f };
        const float SlotSize = 120f;

        GameObject _root;
        RectTransform _frame;
        RectTransform _pageRoot;
        RectTransform _topLayer;
        Font _bold;
        Font _regular;
        GameState _state;
        System.Action _onChanged;
        System.Action _onClose;
        Text _stayText;
        Text _solText;
        Text _status;
        bool _changed;
        Page _page = Page.MonsterBuy;

        // 목록 쪽 상태
        string _pickMonster;
        string _pickItem;
        int _quantity = 1;
        int _scroll;
        int _rowCount;
        // 장비 구매 쪽
        int _pickStock = -1;
        int _foodPage;   // 음식 칸 12개 중 한 번에 10개(2줄)씩 보인다 (2026-12-09)
        const int FoodPerPage = 10;

        // 확인 상자 · 알림
        GameObject _confirm;
        GameObject _toast;
        float _toastTime;

        public bool IsOpen => _root != null;
        /// <summary>몬스터를 사거나 팔았는가(닫을 때 방을 다시 만든다).</summary>
        public bool Changed => _changed;

        /// <summary>
        /// onSell은 예전 거래 창용 (이제 판매 쪽이 이 창 안에 있어 쓰지 않는다).
        /// equipmentCart: 상인 도착 화면에서 '몬스터 장비 수레'를 골랐으면 장비 구매 쪽부터 연다.
        /// </summary>
        public static MerchantShopView Show(Transform canvasRoot, Font font, GameState state,
            System.Action onChanged, System.Action onClose, System.Action onSell = null, bool equipmentCart = false)
        {
            var v = new MerchantShopView();
            v._page = equipmentCart ? Page.EquipBuy : Page.MonsterBuy;
            v.Build(canvasRoot, font, state, onChanged, onClose);
            return v;
        }

        public void Close()
        {
            if (_root == null)
                return;
            Object.Destroy(_root);
            _root = null;
            _onClose?.Invoke();
        }

        /// <summary>ESC: 확인 상자가 떠 있으면 그것만 닫고, 아니면 상인 창을 닫는다.</summary>
        public void HandleEscape()
        {
            if (_confirm != null)
            {
                CloseConfirm();
                return;
            }
            Close();
        }

        public void MarkChanged()
        {
            _changed = true;
        }

        /// <summary>매 프레임: 남은 체류 · 솔 · 화면 크기 · 알림 시간 · 목록 휠.</summary>
        public void Tick()
        {
            if (_root == null)
                return;
            FitFrame();
            RefreshBar();

            if (_toast != null)
            {
                _toastTime -= Time.unscaledDeltaTime;
                if (_toastTime <= 0f)
                {
                    Object.Destroy(_toast);
                    _toast = null;
                }
            }

            if (_confirm == null && (_page == Page.MonsterSell || _page == Page.EquipSell) && _rowCount > VisibleRows)
            {
                var mouse = Mouse.current;
                float wheel = mouse != null ? mouse.scroll.ReadValue().y : 0f;
                if (Mathf.Abs(wheel) > 0.01f)
                {
                    int next = Mathf.Clamp(_scroll + (wheel > 0f ? -1 : 1), 0, _rowCount - VisibleRows);
                    if (next != _scroll)
                    {
                        _scroll = next;
                        BuildPage();
                    }
                }
            }
        }

        /// <summary>지금 쪽을 다시 그린다.</summary>
        public void Refresh()
        {
            if (_root == null)
                return;
            BuildPage();
            RefreshBar();
        }

        // ───────── 만들기 ─────────

        void Build(Transform canvasRoot, Font font, GameState state, System.Action onChanged, System.Action onClose)
        {
            _bold = PackAssets.BoldFont();
            _regular = font != null ? font : _bold;
            if (_bold == null)
                _bold = _regular;
            _state = state;
            _onChanged = onChanged;
            _onClose = onClose;

            // 화면 전체를 덮는 검은 판 (뒤의 생활 화면 클릭을 막는다)
            var root = new GameObject("MerchantShop", typeof(RectTransform));
            root.transform.SetParent(canvasRoot, false);
            var rootRect = (RectTransform)root.transform;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            root.AddComponent<Image>().color = Color.black;
            _root = root;

            var frameGo = new GameObject("Frame", typeof(RectTransform));
            frameGo.transform.SetParent(root.transform, false);
            _frame = (RectTransform)frameGo.transform;
            _frame.anchorMin = _frame.anchorMax = new Vector2(0.5f, 0.5f);
            _frame.pivot = new Vector2(0.5f, 0.5f);
            _frame.sizeDelta = new Vector2(FrameW, FrameH);
            FitFrame();

            _pageRoot = Layer("Page");
            _topLayer = Layer("Top");

            // 상단: 남은 체류 · 솔 · 닫기(◀)
            _stayText = Label(_topLayer, "Stay", _bold, 26, Ink, TextAnchor.MiddleLeft, 87f, 62f, 200f, 30f);
            _solText = Label(_topLayer, "Sol", _bold, 26, Ink, TextAnchor.MiddleLeft, 2011f, 44f, 160f, 30f);
            HitArea(_topLayer, "Back", 2106f, 30f, 56f, 56f, Close);

            BuildPage();
            RefreshBar();
            _root.transform.SetAsLastSibling();
        }

        RectTransform Layer(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_frame, false);
            var rt = (RectTransform)go.transform;
            Place(rt, 0f, 0f, FrameW, FrameH);
            return rt;
        }

        void Go(Page page)
        {
            if (_page == page)
                return;
            _page = page;
            _scroll = 0;
            _quantity = 1;
            _pickMonster = null;
            _pickItem = null;
            _pickStock = -1;
            BuildPage();
        }

        void BuildPage()
        {
            for (int i = _pageRoot.childCount - 1; i >= 0; i--)
                Object.Destroy(_pageRoot.GetChild(i).gameObject);
            _status = null;

            switch (_page)
            {
                case Page.MonsterBuy: BuildMonsterBuy(); break;
                case Page.MonsterSell: BuildMonsterSell(); break;
                case Page.EquipBuy: BuildEquipBuy(); break;
                case Page.EquipSell: BuildEquipSell(); break;
            }

            BuildTabs();
        }

        /// <summary>위쪽 가운데 탭 4개. 지금 쪽 위에 ▼.</summary>
        void BuildTabs()
        {
            string[] names = { "몬스터 구매", "몬스터 판매", "장비 구매", "장비 판매" };
            const float w = 190f;
            const float gap = 30f;
            float total = names.Length * w + (names.Length - 1) * gap;
            float x = (FrameW - total) * 0.5f;
            for (int i = 0; i < names.Length; i++)
            {
                var page = (Page)i;
                bool on = page == _page;
                var tab = Label(_pageRoot, "Tab" + i, _bold, 28, on ? Ink : Muted, TextAnchor.MiddleCenter, x, 46f, w, 40f);
                tab.text = names[i];
                AddShadow(tab);
                if (on)
                {
                    var arrow = Label(_pageRoot, "TabArrow", _bold, 20, Ink, TextAnchor.MiddleCenter, x, 18f, w, 26f);
                    arrow.text = "▼";
                }
                MakeButton(tab.gameObject, () => Go(page));
                x += w + gap;
            }
        }

        // ───────── 몬스터 구매 (철창) ─────────

        void BuildMonsterBuy()
        {
            Piece(_pageRoot, "Background", PackAssets.ShopBackground, (FrameW - 1986f) * 0.5f, 0f, 1986f, 1232f);

            var indices = MerchantService.StockIndices(_state, MerchantService.CatMonster);
            for (int k = 0; k < SlotCenters.Length; k++)
            {
                float cx = SlotCenters[k];
                bool has = k < indices.Count;
                int stockIndex = has ? indices[k] : -1;
                var stock = has ? _state.merchant.stock[stockIndex] : null;
                bool sold = stock == null || stock.sold;
                bool afford = stock != null && _state.sol >= stock.price;

                Piece(_pageRoot, "Chain" + k, PackAssets.ShopChain, cx - PieceW * 0.5f, ChainTop, PieceW, 286f);
                Piece(_pageRoot, "Floor" + k, PackAssets.ShopCageFloor, cx - CageW * 0.5f, CageTop, CageW, CageH);

                if (!sold)
                {
                    PackAssets.MonsterArt(stock.itemId, out _, out var idle);
                    var monster = SpriteImage(_pageRoot, "Monster" + k, PackAssets.LoadSprite(idle),
                        cx - MonsterSize * 0.5f, MonsterTop, MonsterSize, MonsterSize);
                    monster.preserveAspect = true;
                }

                var cage = Piece(_pageRoot, "Cage" + k, sold ? PackAssets.ShopCageOpen : PackAssets.ShopCage,
                    cx - CageW * 0.5f, CageTop, CageW, CageH);
                if (stock == null)
                    cage.color = SoldTint;

                if (!sold && !afford)
                    Piece(_pageRoot, "Lock" + k, PackAssets.ShopLock, cx - 72f, CageTop + 300f, 144f, 144f);

                Piece(_pageRoot, "ShortChain" + k, PackAssets.ShopShortChain, cx - PieceW * 0.5f, ShortChainTop, PieceW, 66f);
                var tag = Piece(_pageRoot, "Tag" + k, TagFor(stock != null ? stock.itemId : null), cx - 94f, TagTop, 188f, 118f);
                if (sold)
                {
                    tag.color = SoldTint;
                    if (stock != null)
                    {
                        var soldOut = Label(_pageRoot, "SoldOut" + k, _bold, 30, Warn, TextAnchor.MiddleCenter, cx - 120f, TagTop + 124f, 240f, 40f);
                        soldOut.text = "품절";
                        AddShadow(soldOut);
                    }
                }

                int slotNumber = k;
                MakeButton(cage.gameObject, () => OnCage(slotNumber));
            }

            Piece(_pageRoot, "TopBar", PackAssets.ShopTopBar, 0f, 0f, FrameW, 124f);

            // 몬스터 판매 바로가기 (탭과 같은 곳으로 간다)
            var sell = Piece(_pageRoot, "SellButton", PackAssets.ShopSellButton, FrameW - 239f - 60f, FrameH - 58f - 40f, 239f, 58f);
            MakeButton(sell.gameObject, () => Go(Page.MonsterSell));

            _status = Label(_pageRoot, "Status", _bold, 26, Soft, TextAnchor.MiddleCenter, 300f, FrameH - 88f, FrameW - 900f, 40f);
            _status.text = "철창을 누르면 몬스터를 데려올 수 있습니다.";
        }

        static string TagFor(string speciesId)
        {
            switch (speciesId)
            {
                case GameDefs.Goblin: return PackAssets.ShopTagGoblin;
                case GameDefs.GoblinRanged: return PackAssets.ShopTagGoblin;   // 원거리 고블린 전용 이름표 그림이 없어 고블린 것을 쓴다
                case GameDefs.Orc: return PackAssets.ShopTagOrc;
                case GameDefs.Werewolf: return PackAssets.ShopTagWerewolf;
                default: return PackAssets.ShopTagUnknown;
            }
        }

        void OnCage(int slotNumber)
        {
            var indices = MerchantService.StockIndices(_state, MerchantService.CatMonster);
            if (slotNumber >= indices.Count)
            {
                Say("빈 철창입니다.", Soft);
                return;
            }

            int stockIndex = indices[slotNumber];
            var stock = _state.merchant.stock[stockIndex];
            var def = GameDefs.GetMonster(stock.itemId);
            string name = def != null ? def.DisplayName : stock.itemId;

            if (stock.sold)
            {
                Say($"{name}은(는) 이미 데려왔습니다. (품절)", Soft);
                return;
            }

            if (_state.sol < stock.price)
            {
                Say($"{name} · {stock.price}솔 — 솔이 {stock.price - _state.sol}솔 부족합니다.", Warn);
                return;
            }

            string stats = def != null ? $"HP {def.MaxHealth} · 공격력 {def.AttackPower} · 공속 {def.AttackSpeed:0.##} · 자산가치 {def.AssetValue}" : string.Empty;
            Say($"{name} ({stats})", Ink);
            AskConfirm("구매 확인", $"{Josa.Eul(name)} {stock.price}솔에 구매할까요?", stats, () =>
            {
                bool ok = MerchantService.Buy(_state, stockIndex, out var message);
                if (ok)
                {
                    _changed = true;
                    _onChanged?.Invoke();
                    ShowToast($"구매 완료 · {name} · 보유 솔 {_state.sol}");
                }
                else
                {
                    ShowToast(message, true);
                }
                BuildPage();
            });
        }

        void Say(string text, Color color)
        {
            if (_status == null)
                return;
            _status.text = text;
            _status.color = color;
        }

        // ───────── 몬스터 판매 (목록) ─────────

        void BuildMonsterSell()
        {
            Piece(_pageRoot, "Background", PackAssets.ShopListBackground, 0f, 0f, FrameW, FrameH);
            bool soldThisVisit = _state.merchant != null && _state.merchant.soldMonster;
            var title = Label(_pageRoot, "Title", _bold, 30, Ink, TextAnchor.MiddleLeft, 270f, 330f, 1300f, 38f);
            title.text = "몬스터 판매 (방문당 1마리)" + (soldThisVisit ? "  · 이번 방문에는 이미 팔았습니다" : string.Empty);
            HitArea(_pageRoot, "Close", 1866f, 322f, 56f, 56f, () => Go(Page.MonsterBuy));
            Headers("이름", "종족", "유대감", "판매가");

            var monsters = _state.monsters;
            _rowCount = monsters.Count;
            _scroll = Mathf.Clamp(_scroll, 0, Mathf.Max(0, _rowCount - VisibleRows));
            if (_pickMonster != null && _state.FindMonster(_pickMonster) == null)
                _pickMonster = null;

            for (int r = 0; r < VisibleRows && _scroll + r < monsters.Count; r++)
            {
                var m = monsters[_scroll + r];
                var def = GameDefs.GetMonster(m.speciesId);
                string id = m.id;
                Row(r, m.id == _pickMonster, () => { _pickMonster = id; BuildPage(); },
                    m.name,
                    def != null ? def.DisplayName : m.speciesId,
                    $"Lv.{m.bondLevel}",
                    $"{MerchantService.MonsterBuyback(m)} 솔");
            }

            if (monsters.Count == 0)
                EmptyLine("팔 수 있는 몬스터가 없습니다.");
            Scrollbar();

            var picked = _state.FindMonster(_pickMonster);
            bool canSell = MerchantService.CanSellMonster(_state, picked, out var reason);
            var total = Label(_pageRoot, "Total", _bold, 26, Ink, TextAnchor.MiddleRight, 640f, 985f, 400f, 38f);
            total.text = picked != null ? $"판매가 {MerchantService.MonsterBuyback(picked)}솔" : "팔 몬스터를 고르세요";
            ActionButton("판매", picked != null && canSell, () =>
            {
                if (picked == null)
                {
                    ShowToast("팔 몬스터를 먼저 고르세요.", true);
                    return;
                }
                if (!canSell)
                {
                    ShowToast(reason, true);
                    return;
                }
                int price = MerchantService.MonsterBuyback(picked);
                string name = picked.name;
                string id = picked.id;
                AskConfirm("판매 확인", $"{Josa.Eul(name)} {price}솔에 판매할까요?", "장착한 장비는 보관함으로 돌아옵니다.", () =>
                {
                    bool ok = MerchantService.SellMonster(_state, id, out var message);
                    if (ok)
                    {
                        _changed = true;
                        _pickMonster = null;
                        _onChanged?.Invoke();
                        ShowToast($"판매 완료 · {name} · 보유 솔 {_state.sol}");
                    }
                    else
                    {
                        ShowToast(message, true);
                    }
                    BuildPage();
                });
            });
        }

        // ───────── 장비 판매 (목록 · 수량) ─────────

        sealed class Stack
        {
            public string Id;
            public string Name;
            public string Summary;
            public bool IsFood;
            public int SortKey;
            public int Count;
        }

        static string StockName(MerchantSlot stock)
        {
            if (stock == null)
                return string.Empty;
            if (stock.category == MerchantService.CatFood)
            {
                var food = FoodCatalog.Get(stock.itemId);
                return food != null ? food.DisplayName : stock.itemId;
            }
            var def = GameDefs.GetEquipment(stock.itemId);
            return def != null ? def.DisplayName : stock.itemId;
        }

        static Sprite StockIcon(MerchantSlot stock)
        {
            if (stock == null)
                return null;
            return stock.category == MerchantService.CatFood ? FoodCatalog.Icon(stock.itemId) : ItemDatabase.Icon(stock.itemId);
        }

        int UnitBuyback(Stack stack)
        {
            if (stack == null)
                return 0;
            return stack.IsFood ? MerchantService.FoodBuyback(stack.Id) : MerchantService.ItemBuyback(stack.Id);
        }

        List<Stack> InventoryStacks()
        {
            var map = new Dictionary<string, Stack>();
            for (int i = 0; i < _state.inventory.Count; i++)
            {
                string id = _state.inventory[i];
                var def = GameDefs.GetEquipment(id);
                if (def == null)
                    continue;
                if (!map.TryGetValue(id, out var stack))
                {
                    stack = new Stack { Id = id, Name = def.DisplayName, Summary = def.Summary, SortKey = def.SpecNo };
                    map[id] = stack;
                }
                stack.Count++;
            }

            var list = new List<Stack>(map.Values);
            list.Sort((a, b) => a.SortKey.CompareTo(b.SortKey));

            // 음식은 장비 다음에 (번호 순) — 2026-12-09
            if (_state.foods != null)
            {
                var foods = new List<Stack>();
                for (int i = 0; i < _state.foods.Count; i++)
                {
                    var held = _state.foods[i];
                    var food = held != null && held.count > 0 ? FoodCatalog.Get(held.id) : null;
                    if (food == null)
                        continue;
                    foods.Add(new Stack { Id = food.Id, Name = food.DisplayName, Summary = "음식 · " + food.TasteSummary, IsFood = true, SortKey = food.No, Count = held.count });
                }
                foods.Sort((a, b) => a.SortKey.CompareTo(b.SortKey));
                list.AddRange(foods);
            }
            return list;
        }

        void BuildEquipSell()
        {
            Piece(_pageRoot, "Background", PackAssets.ShopListBackground, 0f, 0f, FrameW, FrameH);
            var title = Label(_pageRoot, "Title", _bold, 30, Ink, TextAnchor.MiddleLeft, 270f, 330f, 1300f, 38f);
            title.text = "장비 · 음식 판매 (보관함)";
            HitArea(_pageRoot, "Close", 1866f, 322f, 56f, 56f, () => Go(Page.EquipBuy));
            Headers("이름", "효과", "보유", "매입가");

            var stacks = InventoryStacks();
            _rowCount = stacks.Count;
            _scroll = Mathf.Clamp(_scroll, 0, Mathf.Max(0, _rowCount - VisibleRows));
            Stack picked = null;
            for (int i = 0; i < stacks.Count; i++)
            {
                if (stacks[i].Id == _pickItem)
                    picked = stacks[i];
            }
            if (picked == null)
                _pickItem = null;
            _quantity = picked != null ? Mathf.Clamp(_quantity, 1, picked.Count) : 1;

            for (int r = 0; r < VisibleRows && _scroll + r < stacks.Count; r++)
            {
                var s = stacks[_scroll + r];
                string id = s.Id;
                var cells = Row(r, s.Id == _pickItem, () =>
                    {
                        if (_pickItem != id)
                            _quantity = 1;
                        _pickItem = id;
                        BuildPage();
                    },
                    s.Name,
                    s.Summary,
                    $"X{s.Count}",
                    $"{UnitBuyback(s)} 솔");
                // 이름 · 효과 칸은 길면 줄여서 칸 안에
                Fit(cells[0], 14);
                Fit(cells[1], 13);
            }

            if (stacks.Count == 0)
                EmptyLine("보관함에 팔 장비 · 음식이 없습니다. (몬스터가 착용한 장비는 먼저 벗겨야 합니다)");
            Scrollbar();

            // 수량 ◀ n ▶
            bool hasPick = picked != null;
            Color qtyColor = hasPick ? Ink : new Color(Muted.r, Muted.g, Muted.b, 0.5f);
            Label(_pageRoot, "QtyLabel", _bold, 24, qtyColor, TextAnchor.MiddleRight, 380f, 985f, 110f, 38f).text = "수량";
            var minus = Label(_pageRoot, "QtyMinus", _bold, 26, qtyColor, TextAnchor.MiddleCenter, 500f, 982f, 44f, 44f);
            minus.text = "◀";
            var qty = Label(_pageRoot, "Qty", _bold, 28, qtyColor, TextAnchor.MiddleCenter, 544f, 985f, 70f, 38f);
            qty.text = hasPick ? _quantity.ToString() : "-";
            var plus = Label(_pageRoot, "QtyPlus", _bold, 26, qtyColor, TextAnchor.MiddleCenter, 614f, 982f, 44f, 44f);
            plus.text = "▶";
            int max = hasPick ? picked.Count : 1;
            MakeButton(minus.gameObject, () => { if (hasPick && _quantity > 1) { _quantity--; BuildPage(); } });
            MakeButton(plus.gameObject, () => { if (hasPick && _quantity < max) { _quantity++; BuildPage(); } });

            int unit = hasPick ? UnitBuyback(picked) : 0;
            int sum = unit * _quantity;
            var total = Label(_pageRoot, "Total", _bold, 26, Ink, TextAnchor.MiddleRight, 670f, 985f, 370f, 38f);
            total.text = hasPick ? $"매입 합계 {sum}솔" : "팔 물건을 고르세요";

            ActionButton("판매", hasPick, () =>
            {
                if (!hasPick)
                {
                    ShowToast("팔 물건을 먼저 고르세요.", true);
                    return;
                }
                string id = picked.Id;
                string name = picked.Name;
                bool sellFood = picked.IsFood;
                int count = _quantity;
                AskConfirm("판매 확인", $"{name} {count}개를 {sum}솔에 판매할까요?", $"개당 {unit}솔", () =>
                {
                    int sold = 0;
                    if (sellFood)
                    {
                        sold = MerchantService.SellFood(_state, id, count, out _);
                    }
                    else
                    {
                        for (int i = 0; i < count; i++)
                        {
                            int index = _state.inventory.IndexOf(id);
                            if (index < 0 || !MerchantService.SellItem(_state, index, out _))
                                break;
                            sold++;
                        }
                    }

                    if (sold > 0)
                    {
                        _onChanged?.Invoke();
                        ShowToast($"판매 완료 · {name} {sold}개 · 보유 솔 {_state.sol}");
                    }
                    else
                    {
                        ShowToast("팔지 못했습니다.", true);
                    }
                    _quantity = 1;
                    BuildPage();
                });
            });
        }

        // ───────── 장비 구매 (칸 · 상세) ─────────

        void BuildEquipBuy()
        {
            Piece(_pageRoot, "Background", PackAssets.ShopEquipBackground, 0f, 0f, FrameW, FrameH);

            var weapons = MerchantService.StockIndices(_state, MerchantService.CatWeapon);
            var armors = MerchantService.StockIndices(_state, MerchantService.CatArmor);
            var foods = MerchantService.StockIndices(_state, MerchantService.CatFood);
            if (_pickStock >= _state.merchant.stock.Count)
                _pickStock = -1;

            BuildShelf(0, weapons);
            BuildShelf(1, armors);
            // 음식 칸(3 · 4줄, 한 번에 10개). 12종이면 ◀ 1/2 ▶ 로 넘긴다 (2026-12-09, 음식시스템 v1.2)
            int foodPages = Mathf.Max(1, (foods.Count + FoodPerPage - 1) / FoodPerPage);
            _foodPage = Mathf.Clamp(_foodPage, 0, foodPages - 1);
            int foodStart = _foodPage * FoodPerPage;
            int pageCount = Mathf.Clamp(foods.Count - foodStart, 0, FoodPerPage);
            var food1 = foods.GetRange(foodStart, Mathf.Min(5, pageCount));
            var food2 = pageCount > 5 ? foods.GetRange(foodStart + 5, pageCount - 5) : new List<int>();
            BuildShelf(2, food1);
            BuildShelf(3, food2);
            if (foods.Count == 0)
            {
                var note = Label(_pageRoot, "FoodNote", _bold, 22, Muted, TextAnchor.MiddleLeft, 526f, 1000f, 700f, 32f);
                note.text = "오늘은 음식을 들여오지 않았습니다.";
                AddShadow(note);
            }
            else
            {
                var held = Label(_pageRoot, "FoodHeld", _bold, 22, FoodService.FreeSpace(_state) > 0 ? Muted : Warn, TextAnchor.MiddleLeft, 526f, 816f, 360f, 36f);
                held.text = $"음식 보관 {FoodService.TotalCount(_state)}/{FoodService.MaxFoodHeld}";
                AddShadow(held);
            }

            if (foodPages > 1)
            {
                var prev = Label(_pageRoot, "FoodPrev", _bold, 26, _foodPage > 0 ? Ink : Muted, TextAnchor.MiddleCenter, 1047f, 814f, 44f, 40f);
                prev.text = "◀";
                AddShadow(prev);
                var page = Label(_pageRoot, "FoodPage", _bold, 22, Ink, TextAnchor.MiddleCenter, 1091f, 816f, 140f, 36f);
                page.text = $"음식 {_foodPage + 1}/{foodPages}";
                AddShadow(page);
                var next = Label(_pageRoot, "FoodNext", _bold, 26, _foodPage < foodPages - 1 ? Ink : Muted, TextAnchor.MiddleCenter, 1231f, 814f, 44f, 40f);
                next.text = "▶";
                AddShadow(next);
                MakeButton(prev.gameObject, () => { if (_foodPage > 0) { _foodPage--; BuildPage(); } });
                MakeButton(next.gameObject, () => { if (_foodPage < foodPages - 1) { _foodPage++; BuildPage(); } });
            }

            BuildDetail();
        }

        void BuildShelf(int row, List<int> stockIndices)
        {
            float top = SlotTops[row];
            for (int col = 0; col < SlotLefts.Length; col++)
            {
                float left = SlotLefts[col];
                if (col >= stockIndices.Count)
                {
                    // 빈 칸: 어둡게
                    var dim = SpriteImage(_pageRoot, $"Dim{row}_{col}", null, left - 2f, top - 2f, SlotSize + 4f, Mathf.Min(SlotSize + 4f, FrameH - top + 2f));
                    dim.enabled = true;
                    dim.color = new Color(0f, 0f, 0f, 0.5f);
                    continue;
                }

                int stockIndex = stockIndices[col];
                var stock = _state.merchant.stock[stockIndex];
                string name = StockName(stock);
                bool sold = stock.sold;
                bool afford = _state.sol >= stock.price;

                var icon = SpriteImage(_pageRoot, $"Icon{row}_{col}", StockIcon(stock), left + 14f, top + 14f, SlotSize - 28f, SlotSize - 28f);
                icon.preserveAspect = true;
                if (sold)
                    icon.color = new Color(1f, 1f, 1f, 0.3f);

                if (stockIndex == _pickStock)
                    Outline(left - 4f, top - 4f, SlotSize + 8f, SlotSize + 8f, Ink, 4f);

                if (top + SlotSize + 90f <= FrameH)
                {
                    var label = Label(_pageRoot, $"Name{row}_{col}", _bold, 22, sold ? Muted : Ink, TextAnchor.MiddleCenter, left - 22f, top + 130f, SlotSize + 44f, 40f);
                    label.text = name;
                    label.lineSpacing = 0.9f;
                    Fit(label, 15);   // 긴 이름(모닝스타)은 두 줄
                    AddShadow(label);
                    var price = Label(_pageRoot, $"Price{row}_{col}", _bold, 28, sold || !afford ? Warn : Ink, TextAnchor.MiddleCenter, left - 22f, top + 172f, SlotSize + 44f, 36f);
                    price.text = sold ? "품절" : $"$ {stock.price}";
                    AddShadow(price);
                }

                // 칸 전체를 누르는 곳
                int pick = stockIndex;
                HitArea(_pageRoot, $"Hit{row}_{col}", left, top, SlotSize, SlotSize, () => { _pickStock = pick; BuildPage(); });
            }
        }

        void BuildDetail()
        {
            MerchantSlot stock = _pickStock >= 0 && _pickStock < _state.merchant.stock.Count ? _state.merchant.stock[_pickStock] : null;
            bool isFood = stock != null && stock.category == MerchantService.CatFood;
            var def = stock != null && !isFood ? GameDefs.GetEquipment(stock.itemId) : null;
            var food = isFood ? FoodCatalog.Get(stock.itemId) : null;

            if (stock == null || (def == null && food == null))
            {
                // 아무것도 안 골랐을 때: 배경 그림에 박힌 솔 동전(가격 줄 자리)을 가리고, 안내를 패널 가운데에 (2026-12-02)
                var cover = SpriteImage(_pageRoot, "DetailCoinCover", null, 1472f, 505f, 26f, 24f);
                cover.enabled = true;
                cover.color = DetailPanelFill;

                var hint = Label(_pageRoot, "DetailHint", _bold, 26, Ink, TextAnchor.MiddleCenter, 1365f, 470f, 330f, 36f);
                hint.text = "물건을 고르세요";
                AddShadow(hint);
                var sub = Label(_pageRoot, "DetailHintSub", _regular, 19, Muted, TextAnchor.UpperCenter, 1365f, 516f, 330f, 64f);
                sub.horizontalOverflow = HorizontalWrapMode.Wrap;
                sub.lineSpacing = 1.15f;
                sub.text = "왼쪽 칸에서 장비 · 음식을 누르면\n이름 · 효과 · 가격이 여기에 나옵니다";

                // 구매 버튼: 아직 누를 수 없음 (버튼 틀째로 어둡게)
                var shade = SpriteImage(_pageRoot, "DetailButtonShade", null, 1414f, 662f, 230f, 46f);
                shade.enabled = true;
                shade.color = new Color(0f, 0f, 0f, 0.45f);
                Label(_pageRoot, "DetailButton", _bold, 24, new Color(Muted.r, Muted.g, Muted.b, 0.6f), TextAnchor.MiddleCenter, 1415f, 663f, 230f, 42f).text = "구매";
                return;
            }

            var icon = SpriteImage(_pageRoot, "DetailIcon", StockIcon(stock), 1490f, 355f, 76f, 76f);
            icon.preserveAspect = true;
            if (stock.sold)
                icon.color = new Color(1f, 1f, 1f, 0.35f);

            var title = Label(_pageRoot, "DetailName", _bold, 28, Ink, TextAnchor.MiddleCenter, 1380f, 458f, 300f, 36f);
            title.text = StockName(stock);
            Fit(title, 16);
            var value = Label(_pageRoot, "DetailValue", _regular, 22, Soft, TextAnchor.MiddleLeft, 1502f, 504f, 180f, 30f);
            value.text = $"자산가치 {(isFood ? food.AssetValue : def.FixedValue)}";

            var effect = Label(_pageRoot, "DetailEffect", _regular, 20, Soft, TextAnchor.UpperCenter, 1385f, 545f, 300f, 100f);
            effect.horizontalOverflow = HorizontalWrapMode.Wrap;
            effect.verticalOverflow = VerticalWrapMode.Truncate;
            effect.resizeTextForBestFit = true;
            effect.resizeTextMinSize = 13;
            effect.resizeTextMaxSize = 20;
            effect.lineSpacing = 1.1f;
            effect.text = isFood
                ? $"음식 · {food.TasteSummary}\n구매가 {stock.price}솔 · 보관 {FoodService.TotalCount(_state)}/{FoodService.MaxFoodHeld}"
                : $"{(def.Slot == EquipmentSlot.Weapon ? "무기" : "방어구")} · {def.Summary}\n구매가 {stock.price}솔";

            bool afford = _state.sol >= stock.price;
            bool full = isFood && FoodService.FreeSpace(_state) <= 0;
            string buttonText = stock.sold ? "품절" : full ? "보관함 가득" : (afford ? "구매" : $"솔 {stock.price - _state.sol} 부족");
            var button = Label(_pageRoot, "DetailButton", _bold, 24, stock.sold || !afford || full ? Warn : Ink, TextAnchor.MiddleCenter, 1415f, 663f, 230f, 42f);
            button.text = buttonText;
            int stockIndex = _pickStock;
            string itemName = StockName(stock);
            MakeButton(button.gameObject, () =>
            {
                if (stock.sold)
                {
                    ShowToast($"{itemName}은(는) 품절입니다.", true);
                    return;
                }
                if (full)
                {
                    ShowToast($"음식 보관함이 가득 찼습니다. ({FoodService.MaxFoodHeld}개)", true);
                    return;
                }
                if (_state.sol < stock.price)
                {
                    ShowToast($"솔이 {stock.price - _state.sol}솔 부족합니다.", true);
                    return;
                }
                string where = isFood
                    ? $"산 음식은 보관함(음식)에 들어갑니다. ({FoodService.TotalCount(_state)}/{FoodService.MaxFoodHeld})"
                    : "산 장비는 보관함에 들어갑니다.";
                AskConfirm("구매 확인", $"{Josa.Eul(itemName)} {stock.price}솔에 구매할까요?", where, () =>
                {
                    bool ok = MerchantService.Buy(_state, stockIndex, out var message);
                    if (ok)
                    {
                        _onChanged?.Invoke();
                        ShowToast($"구매 완료 · {itemName} · 보유 솔 {_state.sol}");
                    }
                    else
                    {
                        ShowToast(message, true);
                    }
                    BuildPage();
                });
            });
        }

        // ───────── 목록 도우미 ─────────

        void Headers(string a, string b, string c, string d)
        {
            string[] names = { a, b, c, d };
            for (int i = 0; i < names.Length; i++)
                Label(_pageRoot, "Head" + i, _bold, 24, Ink, TextAnchor.MiddleLeft, ColumnX[i], 403f, 380f, 34f).text = names[i];
        }

        Text[] Row(int visibleIndex, bool picked, UnityEngine.Events.UnityAction onClick, params string[] cells)
        {
            float y = ListTop + visibleIndex * RowH;
            var hit = SpriteImage(_pageRoot, "Row" + visibleIndex, null, ListLeft, y, ListRight - ListLeft, RowH);
            hit.enabled = true;
            hit.color = picked ? RowPick : new Color(0f, 0f, 0f, 0f);
            MakeButton(hit.gameObject, onClick);

            var line = SpriteImage(_pageRoot, "Line" + visibleIndex, null, ListLeft + 8f, y + RowH - 2f, ListRight - ListLeft - 16f, 2f);
            line.enabled = true;
            line.color = RowLine;

            var texts = new Text[cells.Length];
            for (int i = 0; i < cells.Length && i < ColumnX.Length; i++)
            {
                float width = (i + 1 < ColumnX.Length ? ColumnX[i + 1] : ListRight) - ColumnX[i] - 20f;
                var t = Label(_pageRoot, $"Cell{visibleIndex}_{i}", _regular, 22, picked ? Ink : Soft, TextAnchor.MiddleLeft, ColumnX[i], y + 6f, width, RowH - 12f);
                t.text = cells[i];
                texts[i] = t;
            }
            return texts;
        }

        void EmptyLine(string text)
        {
            var t = Label(_pageRoot, "Empty", _regular, 22, Muted, TextAnchor.MiddleLeft, ColumnX[0], ListTop + 6f, 1400f, RowH - 12f);
            t.text = text;
        }

        void Scrollbar()
        {
            float t = _rowCount > VisibleRows ? _scroll / (float)(_rowCount - VisibleRows) : 0f;
            float y = Mathf.Lerp(TrackTop, TrackBottom - KnobH, t);
            var knob = Piece(_pageRoot, "Knob", PackAssets.ShopScrollKnob, 1876f, y, 36f, KnobH);
            if (_rowCount <= VisibleRows)
                knob.color = new Color(1f, 1f, 1f, 0.45f);
        }

        void ActionButton(string text, bool enabled, UnityEngine.Events.UnityAction onClick)
        {
            var label = Label(_pageRoot, "Action", _bold, 24, enabled ? Ink : new Color(Muted.r, Muted.g, Muted.b, 0.6f), TextAnchor.MiddleCenter, 1060f, 981f, 226f, 46f);
            label.text = text;
            MakeButton(label.gameObject, onClick);
        }

        void Outline(float x, float y, float w, float h, Color color, float thick)
        {
            Bar(x, y, w, thick, color);
            Bar(x, y + h - thick, w, thick, color);
            Bar(x, y, thick, h, color);
            Bar(x + w - thick, y, thick, h, color);
        }

        void Bar(float x, float y, float w, float h, Color color)
        {
            var img = SpriteImage(_pageRoot, "Select", null, x, y, w, h);
            img.enabled = true;
            img.color = color;
        }

        static void Fit(Text text, int min)
        {
            if (text == null)
                return;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = min;
            text.resizeTextMaxSize = text.fontSize;
        }

        // ───────── 확인 상자 (image 32) ─────────

        void AskConfirm(string header, string question, string detail, System.Action onYes)
        {
            CloseConfirm();
            var go = new GameObject("Confirm", typeof(RectTransform));
            go.transform.SetParent(_topLayer, false);
            var rt = (RectTransform)go.transform;
            Place(rt, 0f, 0f, FrameW, FrameH);
            var shade = go.AddComponent<Image>();
            shade.color = new Color(0f, 0f, 0f, 0.55f);   // 뒤를 누르지 못하게
            _confirm = go;

            const float bw = 660f;
            const float bh = 412f;
            float bx = (FrameW - bw) * 0.5f;
            float by = (FrameH - bh) * 0.5f;
            Piece(rt, "Box", PackAssets.ShopConfirm, bx, by, bw, bh);

            // 위 장식 줄은 비워 두고(머리글은 이름으로만 남긴다) 본문에 질문 · 설명
            rt.name = "Confirm_" + header;
            var q = Label(rt, "Question", _bold, 28, Ink, TextAnchor.MiddleCenter, bx + 50f, by + 128f, bw - 100f, 94f);
            q.text = question;
            Fit(q, 18);
            var d = Label(rt, "Detail", _regular, 20, Muted, TextAnchor.MiddleCenter, bx + 50f, by + 222f, bw - 100f, 34f);
            d.text = detail ?? string.Empty;
            Fit(d, 13);

            ConfirmButton(rt, "Yes", "예", bx + 95f, by + 266f, () =>
            {
                CloseConfirm();
                onYes?.Invoke();
            });
            ConfirmButton(rt, "No", "아니요", bx + bw - 95f - 220f, by + 266f, CloseConfirm);
        }

        void ConfirmButton(RectTransform parent, string name, string text, float x, float y, UnityEngine.Events.UnityAction onClick)
        {
            var img = Piece(parent, name, PackAssets.ShopButtonBlank, x, y, 220f, 54f);
            MakeButton(img.gameObject, onClick);
            var label = Label(img.rectTransform, "Label", _bold, 26, Ink, TextAnchor.MiddleCenter, 0f, 0f, 220f, 54f);
            label.text = text;
        }

        void CloseConfirm()
        {
            if (_confirm != null)
                Object.Destroy(_confirm);
            _confirm = null;
        }

        // ───────── 알림 (구매 완료 등) ─────────

        void ShowToast(string text, bool warn = false)
        {
            if (string.IsNullOrEmpty(text))
                return;
            if (_toast != null)
                Object.Destroy(_toast);

            const float w = 640f;
            const float h = 104f;   // shop_toast(435×87)를 가로로 늘린 비율에 맞춤
            var img = Piece(_topLayer, "Toast", PackAssets.ShopToast, (FrameW - w) * 0.5f, 104f, w, h);
            _toast = img.gameObject;
            var label = Label(img.rectTransform, "Text", _bold, 26, warn ? Warn : Ink, TextAnchor.MiddleCenter, 30f, 14f, w - 60f, h - 22f);
            label.text = text;
            Fit(label, 16);
            _toastTime = 2.4f;
            if (_confirm != null)
                _confirm.transform.SetAsLastSibling();
        }

        // ───────── 상단 바 · 크기 ─────────

        void RefreshBar()
        {
            if (_state == null || _solText == null)
                return;
            float remain = _state.merchant != null ? Mathf.Max(0f, _state.merchant.leaveMinute - _state.clockMinutes) : 0f;
            _stayText.text = GameClock.Format(remain);
            _solText.text = _state.sol.ToString();
        }

        void FitFrame()
        {
            var parent = _root != null ? (RectTransform)_root.transform : null;
            if (parent == null || _frame == null)
                return;
            var size = parent.rect.size;
            if (size.x < 1f || size.y < 1f)
                return;
            float s = Mathf.Min(size.x / FrameW, size.y / FrameH);
            _frame.localScale = new Vector3(s, s, 1f);
        }

        // ───────── uGUI 도우미 (Figma 왼쪽 위 좌표) ─────────

        static void Place(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
        }

        static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

        static Sprite Art(string path)
        {
            if (Sprites.TryGetValue(path, out var sprite) && sprite != null)
                return sprite;
            sprite = PackAssets.LoadFullSprite(path);
            Sprites[path] = sprite;
            return sprite;
        }

        static Image Piece(Transform parent, string name, string path, float x, float y, float w, float h)
        {
            return SpriteImage(parent, name, Art(path), x, y, w, h);
        }

        static Image SpriteImage(Transform parent, string name, Sprite sprite, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, x, y, w, h);
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.color = Color.white;
            image.raycastTarget = false;
            image.enabled = sprite != null;
            return image;
        }

        Text Label(Transform parent, string name, Font font, int size, Color color, TextAnchor anchor, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, x, y, w, h);
            var text = go.AddComponent<Text>();
            text.font = font != null ? font : _regular;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        static void AddShadow(Text text)
        {
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        static void HitArea(Transform parent, string name, float x, float y, float w, float h, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, x, y, w, h);
            var image = go.AddComponent<Image>();
            image.color = Color.clear;
            MakeButton(go, onClick);
        }

        /// <summary>누를 수 있게 만든다. 그림(Image)이 없으면 글자(Text) 자체가 누르는 곳이 된다.</summary>
        static void MakeButton(GameObject go, UnityEngine.Events.UnityAction onClick)
        {
            Graphic target = go.GetComponent<Image>();
            if (target == null)
                target = go.GetComponent<Text>();
            if (target != null)
                target.raycastTarget = true;

            var button = go.AddComponent<Button>();
            button.targetGraphic = target;
            button.onClick.AddListener(onClick);
        }
    }
}
