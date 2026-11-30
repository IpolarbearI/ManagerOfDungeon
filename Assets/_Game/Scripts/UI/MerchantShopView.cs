using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 떠돌이 상인 몬스터 구매창 (11.1). InternalAssets/merchant 아트(Figma 2191×1232 기준)를 조립해
    /// 생활 화면 위(GameHud.ModalRoot)에 띄운다. 별도 씬이 아니다.
    /// - 상단 바: 남은 체류 시간 · 보유 솔 · 돌아가기(◀)
    /// - 철창 4칸: 상인이 들여온 몬스터. 한 번 누르면 정보, 한 번 더 누르면 구매.
    ///   솔이 모자라면 자물쇠, 팔린 칸은 문이 열린 빈 철창.
    /// - '몬스터 판매' 버튼: 기존 거래 창(팔기 · 추방 · 무기 칸)을 띄운다.
    /// 열려 있는 동안 GameDirector가 게임 시간을 멈춘다(BalanceConfig.MerchantWindowPausesClock).
    /// </summary>
    public sealed class MerchantShopView
    {
        // Figma 프레임 크기. 모든 배치 좌표는 이 프레임의 왼쪽 위 기준 픽셀.
        const float FrameW = 2191f;
        const float FrameH = 1232f;

        static readonly Color Ink = new Color(1f, 224f / 255f, 150f / 255f, 1f);   // 바의 글자색 (255,224,150)
        static readonly Color Soft = new Color(0.96f, 0.91f, 0.8f, 1f);
        static readonly Color Warn = new Color(0.95f, 0.45f, 0.35f, 1f);
        static readonly Color SoldTint = new Color(0.55f, 0.55f, 0.55f, 1f);

        // 철창 4칸 가운데 x, 사슬·철창·가격표 높이 (shop_mock 시안과 같은 값)
        static readonly float[] SlotCenters = { FrameW * 0.2f, FrameW * 0.4f, FrameW * 0.6f, FrameW * 0.8f };
        const float ChainTop = 100f;
        const float CageTop = 363f;          // = ChainTop + 사슬 286 − 철창 그림 위 여백 23
        const float PieceW = 427f;           // 사슬 · 짧은 사슬 그림 폭
        const float CageW = 423f;
        const float CageH = 592f;
        const float MonsterSize = 270f;
        const float MonsterTop = CageTop + 250f;
        const float ShortChainTop = CageTop + 540f;
        const float TagTop = CageTop + 600f;

        GameObject _root;
        RectTransform _frame;
        Font _font;
        GameState _state;
        System.Action _onChanged;
        System.Action _onClose;
        System.Action _onSell;
        Text _stayText;
        Text _solText;
        Text _status;
        readonly List<GameObject> _slotNodes = new List<GameObject>();
        int _armed = -1;   // 한 번 누른 칸 (다시 누르면 구매)
        bool _changed;

        public bool IsOpen => _root != null;
        /// <summary>몬스터를 샀는가(닫을 때 방을 다시 만든다).</summary>
        public bool Changed => _changed;

        public static MerchantShopView Show(Transform canvasRoot, Font font, GameState state,
            System.Action onChanged, System.Action onClose, System.Action onSell)
        {
            var v = new MerchantShopView();
            v.Build(canvasRoot, font, state, onChanged, onClose, onSell);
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

        /// <summary>'몬스터 판매' 창에서 팔거나 추방한 뒤 다시 그린다.</summary>
        public void MarkChanged()
        {
            _changed = true;
        }

        /// <summary>매 프레임: 남은 체류 · 솔 · 화면 크기 맞춤.</summary>
        public void Tick()
        {
            if (_root == null)
                return;
            FitFrame();
            RefreshBar();
        }

        // ───────── 만들기 ─────────

        void Build(Transform canvasRoot, Font font, GameState state, System.Action onChanged, System.Action onClose, System.Action onSell)
        {
            // 바의 숫자 · 안내문은 굵은 Galmuri (없으면 HUD 글꼴)
            _font = PackAssets.BoldFont();
            if (_font == null)
                _font = font;
            _state = state;
            _onChanged = onChanged;
            _onClose = onClose;
            _onSell = onSell;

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

            // Figma 프레임 (2191×1232)을 화면에 맞춰 축소
            var frameGo = new GameObject("Frame", typeof(RectTransform));
            frameGo.transform.SetParent(root.transform, false);
            _frame = (RectTransform)frameGo.transform;
            _frame.anchorMin = _frame.anchorMax = new Vector2(0.5f, 0.5f);
            _frame.pivot = new Vector2(0.5f, 0.5f);
            _frame.sizeDelta = new Vector2(FrameW, FrameH);
            FitFrame();

            // 배경 (투명도가 들어간 그림이라 검은 판 위에서 어둡게 보인다)
            Piece(_frame, "Background", PackAssets.ShopBackground, (FrameW - 1986f) * 0.5f, 0f, 1986f, 1232f);

            // 철창 4칸
            BuildSlots();

            // 상단 바 + 숫자 + 돌아가기
            Piece(_frame, "TopBar", PackAssets.ShopTopBar, 0f, 0f, FrameW, 124f);
            _stayText = Label(_frame, "Stay", 26, Ink, TextAnchor.MiddleLeft, 87f, 62f, 200f, 30f);
            _solText = Label(_frame, "Sol", 26, Ink, TextAnchor.MiddleLeft, 2011f, 44f, 160f, 30f);
            HitArea(_frame, "Back", 2106f, 30f, 56f, 56f, Close);

            // 몬스터 판매 → 기존 거래 창(팔기 칸)
            var sell = Piece(_frame, "SellButton", PackAssets.ShopSellButton, FrameW - 239f - 60f, FrameH - 58f - 40f, 239f, 58f);
            MakeButton(sell.gameObject, () => _onSell?.Invoke());

            // 안내 한 줄
            _status = Label(_frame, "Status", 26, Soft, TextAnchor.MiddleCenter, 300f, FrameH - 88f, FrameW - 900f, 40f);
            _status.text = "철창을 누르면 몬스터 정보를 볼 수 있습니다.";

            RefreshBar();
            _root.transform.SetAsLastSibling();
        }

        void BuildSlots()
        {
            for (int i = 0; i < _slotNodes.Count; i++)
            {
                if (_slotNodes[i] != null)
                    Object.Destroy(_slotNodes[i]);
            }
            _slotNodes.Clear();

            var indices = MerchantService.StockIndices(_state, MerchantService.CatMonster);
            for (int k = 0; k < SlotCenters.Length; k++)
            {
                float cx = SlotCenters[k];
                var slotGo = new GameObject("Slot" + (k + 1), typeof(RectTransform));
                slotGo.transform.SetParent(_frame, false);
                var slot = (RectTransform)slotGo.transform;
                Place(slot, 0f, 0f, FrameW, FrameH);
                _slotNodes.Add(slotGo);

                bool has = k < indices.Count;
                int stockIndex = has ? indices[k] : -1;
                var stock = has ? _state.merchant.stock[stockIndex] : null;
                bool sold = stock == null || stock.sold;
                bool afford = stock != null && _state.sol >= stock.price;

                Piece(slot, "Chain", PackAssets.ShopChain, cx - PieceW * 0.5f, ChainTop, PieceW, 286f);
                Piece(slot, "Floor", PackAssets.ShopCageFloor, cx - CageW * 0.5f, CageTop, CageW, CageH);

                if (!sold)
                {
                    PackAssets.MonsterArt(stock.itemId, out _, out var idle);
                    var monster = SpriteImage(slot, "Monster", PackAssets.LoadSprite(idle),
                        cx - MonsterSize * 0.5f, MonsterTop, MonsterSize, MonsterSize);
                    monster.preserveAspect = true;
                }

                var cage = Piece(slot, "Cage", sold ? PackAssets.ShopCageOpen : PackAssets.ShopCage,
                    cx - CageW * 0.5f, CageTop, CageW, CageH);
                if (stock == null)
                    cage.color = SoldTint;

                if (!sold && !afford)
                    Piece(slot, "Lock", PackAssets.ShopLock, cx - 72f, CageTop + 300f, 144f, 144f);

                Piece(slot, "ShortChain", PackAssets.ShopShortChain, cx - PieceW * 0.5f, ShortChainTop, PieceW, 66f);
                var tag = Piece(slot, "Tag", TagFor(stock != null ? stock.itemId : null), cx - 94f, TagTop, 188f, 118f);
                if (sold)
                    tag.color = SoldTint;

                int slotNumber = k;
                MakeButton(cage.gameObject, () => OnSlot(slotNumber));
            }
        }

        static string TagFor(string speciesId)
        {
            switch (speciesId)
            {
                case GameDefs.Goblin: return PackAssets.ShopTagGoblin;
                case GameDefs.Orc: return PackAssets.ShopTagOrc;
                case GameDefs.Werewolf: return PackAssets.ShopTagWerewolf;
                default: return PackAssets.ShopTagUnknown;
            }
        }

        // ───────── 구매 ─────────

        void OnSlot(int slotNumber)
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
                Say($"{name}은(는) 이미 데려왔습니다.", Soft);
                return;
            }

            if (_state.sol < stock.price)
            {
                _armed = -1;
                Say($"{name} · {stock.price}솔 — 솔이 {stock.price - _state.sol}솔 부족합니다.", Warn);
                return;
            }

            if (_armed != slotNumber)
            {
                _armed = slotNumber;
                string stats = def != null ? $"HP {def.MaxHealth} · 공격력 {def.AttackPower} · 공속 {def.AttackSpeed:0.##} · 자산가치 {def.AssetValue}" : string.Empty;
                Say($"{name} ({stats}) — 한 번 더 누르면 {stock.price}솔에 데려옵니다.", Ink);
                return;
            }

            _armed = -1;
            bool ok = MerchantService.Buy(_state, stockIndex, out var message);
            if (ok)
            {
                _changed = true;
                _onChanged?.Invoke();
            }

            Say(message, ok ? Soft : Warn);
            BuildSlots();
            // 상단 바와 안내가 철창 위에 오도록
            _frame.Find("TopBar")?.SetAsLastSibling();
            _stayText.transform.SetAsLastSibling();
            _solText.transform.SetAsLastSibling();
            _frame.Find("Back")?.SetAsLastSibling();
            _frame.Find("SellButton")?.SetAsLastSibling();
            _status.transform.SetAsLastSibling();
            RefreshBar();
        }

        /// <summary>판매 창을 닫고 돌아왔을 때: 솔 · 자물쇠 상태를 다시 그린다.</summary>
        public void Refresh()
        {
            if (_root == null)
                return;
            int keep = _armed;
            BuildSlots();
            _armed = keep;
            _frame.Find("TopBar")?.SetAsLastSibling();
            _stayText.transform.SetAsLastSibling();
            _solText.transform.SetAsLastSibling();
            _frame.Find("Back")?.SetAsLastSibling();
            _frame.Find("SellButton")?.SetAsLastSibling();
            _status.transform.SetAsLastSibling();
            RefreshBar();
        }

        void Say(string text, Color color)
        {
            if (_status == null)
                return;
            _status.text = text;
            _status.color = color;
        }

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

        Text Label(Transform parent, string name, int size, Color color, TextAnchor anchor, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, x, y, w, h);
            var text = go.AddComponent<Text>();
            text.font = _font;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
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

        static void MakeButton(GameObject go, UnityEngine.Events.UnityAction onClick)
        {
            var image = go.GetComponent<Image>();
            if (image != null)
            {
                image.raycastTarget = true;
            }

            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);
        }
    }
}
