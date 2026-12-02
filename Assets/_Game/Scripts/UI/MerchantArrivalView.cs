using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 상인 씬 입구: 떠돌이 상인이 처음 왔을 때 · 편지함에서 상인을 눌렀을 때 뜨는 수레 고르기 화면.
    /// 2026-12-02 개편: 몬스터 구매창(MerchantShopView)처럼 생활 화면을 가리는 별도 화면(2191×1232 기준)으로 띄운다.
    ///  - 배경 · 상단 바: 상인 창과 같은 아트(merchant/image 194 · merchant_bar_clean), 남은 체류 · 솔 · ◀(던전으로)
    ///  - 왼쪽 마차(carriage/보랏빛) = 몬스터 수레 → 몬스터 구매 쪽 / 오른쪽 마차(carriage/숲빛) = 몬스터 장비 수레 → 장비 구매 쪽
    ///    마차 가운데 검은 칸에 수레 이름과 남은 물건 수를 쓴다.
    ///  - 위 양끝: 마차 두 대(남은 체류 · 솔 아래) / 아래 가운데: 말풍선 + 상인 / 맨 아래: '던전으로 돌아가기'(Frame 103)
    /// 수레를 고르면 이 화면은 닫히고 GameDirector가 상인 창을 연다.
    /// </summary>
    public sealed class MerchantArrivalView
    {
        const float FrameW = 2191f;
        const float FrameH = 1232f;

        // 마차 그림(1312×1199)과 그 안의 검은 칸(글자 자리, 그림 픽셀 기준)
        const float CarriageArtW = 1312f;
        const float CarriageArtH = 1199f;
        const float CarriageScale = 0.62f;
        static readonly Rect CarriageWindow = Rect.MinMaxRect(420f, 360f, 885f, 700f);
        const float CarriageTop = 130f;   // 상단 바 바로 아래
        // 왼쪽 마차는 '남은 체류' 아래, 오른쪽 마차는 '솔' 아래 (화면 양끝)
        static readonly float[] CarriageCenters = { 450f, FrameW - 450f };

        static readonly Color Ink = new Color(1f, 224f / 255f, 150f / 255f, 1f);
        static readonly Color Muted = new Color(0.69f, 0.6f, 0.42f, 1f);
        static readonly Color Idle = new Color(0.85f, 0.85f, 0.85f, 1f);

        const string GreetingText = "흐흐, 좋은 물건 많이 가져왔지.\n어느 수레부터 보겠나?";

        GameObject _root;
        RectTransform _frame;
        Font _bold;
        Font _regular;
        GameState _state;
        Text _stay;
        Text _sol;
        System.Action<bool> _onPickCart;
        System.Action _onClose;

        public bool IsOpen => _root != null;

        /// <param name="onPickCart">false = 몬스터 수레, true = 몬스터 장비 수레</param>
        /// <param name="onClose">'던전으로 돌아가기' · ◀ · ESC · 상인이 떠나 닫힐 때</param>
        public static MerchantArrivalView Show(Transform canvasRoot, Font font, GameState state,
            System.Action<bool> onPickCart, System.Action onClose)
        {
            var v = new MerchantArrivalView();
            v.Build(canvasRoot, font, state, onPickCart, onClose);
            return v;
        }

        /// <summary>던전(생활 화면)으로 돌아간다.</summary>
        public void Close()
        {
            if (_root == null)
                return;
            Object.Destroy(_root);
            _root = null;
            _onClose?.Invoke();
        }

        /// <summary>남은 체류 · 솔 · 화면 크기.</summary>
        public void Tick()
        {
            if (_root == null)
                return;
            FitFrame();
            RefreshBar();
        }

        void PickCart(bool equipment)
        {
            if (_root == null)
                return;
            // 수레로 넘어갈 때는 '돌아가기'(onClose)를 부르지 않는다
            Object.Destroy(_root);
            _root = null;
            _onPickCart?.Invoke(equipment);
        }

        // ───────── 만들기 ─────────

        void Build(Transform canvasRoot, Font font, GameState state, System.Action<bool> onPickCart, System.Action onClose)
        {
            _bold = PackAssets.BoldFont();
            _regular = font != null ? font : PackAssets.KoreanFont();
            if (_bold == null)
                _bold = _regular;
            _state = state;
            _onPickCart = onPickCart;
            _onClose = onClose;

            // 화면 전체를 덮는 검은 판 (뒤의 생활 화면을 가리고 클릭도 막는다)
            var root = new GameObject("MerchantArrival", typeof(RectTransform));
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

            // 배경 · 상단 바 (상인 창과 같은 아트)
            Piece(_frame, "Background", PackAssets.ShopBackground, (FrameW - 1986f) * 0.5f, 0f, 1986f, 1232f);
            Piece(_frame, "TopBar", PackAssets.ShopTopBar, 0f, 0f, FrameW, 124f);
            _stay = Label(_frame, "Stay", _bold, 26, Ink, TextAnchor.MiddleLeft, 87f, 62f, 200f, 30f);
            _sol = Label(_frame, "Sol", _bold, 26, Ink, TextAnchor.MiddleLeft, 2011f, 44f, 160f, 30f);
            var back = Piece(_frame, "Back", null, 2106f, 30f, 56f, 56f);
            MakeButton(back, Close);
            RefreshBar();

            // 마차 두 대: 왼쪽 몬스터 수레 · 오른쪽 몬스터 장비 수레
            Carriage(0, "MonsterCart", PackAssets.MerchantCarriageMonster, "몬스터 수레", MonsterCartLines(), false);
            Carriage(1, "EquipmentCart", PackAssets.MerchantCarriageEquipment, "몬스터 장비 수레", EquipmentCartLines(), true);

            // 아래: 던전으로 돌아가기 (290×62 → 1.3배)
            const float returnW = 377f;
            const float returnH = 81f;
            const float returnY = 1130f;

            // 상인: 마차보다 아래, '던전으로 돌아가기' 바로 위
            const float merchantSize = 200f;
            const float merchantTop = returnY - merchantSize - 10f;
            Piece(_frame, "Merchant", PackAssets.MerchantArrivalPortrait, (FrameW - merchantSize) * 0.5f, merchantTop, merchantSize, merchantSize);

            // 말풍선(508×339, 실제 말풍선 칸은 그림의 x 28~480 · y 100~238): 두 마차 사이에 들어가면 상인 머리 위,
            // 칸이 모자라면 상인 아래로 (꼬리가 위를 보게 뒤집고 버튼을 화면 맨 아래로 내린다)
            const float bubbleW = 508f;
            const float bubbleH = 339f;
            float bubbleX = (FrameW - bubbleW) * 0.5f;
            float carriageW = CarriageArtW * CarriageScale;
            float gapLeft = CarriageCenters[0] + carriageW * 0.5f;
            float gapRight = CarriageCenters[1] - carriageW * 0.5f;
            bool bubbleAbove = bubbleX + 28f >= gapLeft && bubbleX + 480f <= gapRight;
            float retY = returnY;
            if (bubbleAbove)
            {
                float bubbleY = merchantTop + 18f - 238f;   // 꼬리 끝이 상인 머리 위
                Piece(_frame, "Bubble", PackAssets.MerchantArrivalBubble, bubbleX, bubbleY, bubbleW, bubbleH);
                Greeting(bubbleX, bubbleY + 104f);
            }
            else
            {
                float bubbleY = merchantTop + merchantSize - 101f;   // 뒤집힌 꼬리 끝이 상인 발밑
                var bubble = Piece(_frame, "Bubble", PackAssets.MerchantArrivalBubble, bubbleX, bubbleY, bubbleW, bubbleH);
                var rt = bubble.rectTransform;
                rt.pivot = new Vector2(0f, 0f);   // 위아래 뒤집기: 왼쪽 아래를 기준점으로 같은 자리에
                rt.anchoredPosition = new Vector2(bubbleX, -(bubbleY + bubbleH) + bubbleH);
                rt.localScale = new Vector3(1f, -1f, 1f);
                Greeting(bubbleX, bubbleY + bubbleH - 238f + 4f);
                retY = FrameH - returnH - 8f;
            }

            var ret = Piece(_frame, "ReturnButton", PackAssets.MerchantReturnButton, (FrameW - returnW) * 0.5f, retY, returnW, returnH);
            MakeButton(ret, Close);

            _root.transform.SetAsLastSibling();
        }

        /// <summary>말풍선 칸 안의 상인 대사.</summary>
        void Greeting(float bubbleX, float textTop)
        {
            var line = Label(_frame, "Greeting", _bold, 24, Ink, TextAnchor.MiddleCenter, bubbleX + 50f, textTop, 408f, 104f);
            line.horizontalOverflow = HorizontalWrapMode.Wrap;
            line.lineSpacing = 1.15f;
            line.text = GreetingText;
        }

        /// <summary>마차 한 대 + 가운데 검은 칸의 글자(수레 이름 · 남은 물건). 마차 전체가 누르는 곳.</summary>
        void Carriage(int index, string name, string artPath, string title, List<string> lines, bool equipment)
        {
            float w = CarriageArtW * CarriageScale;
            float h = CarriageArtH * CarriageScale;
            float x = CarriageCenters[index] - w * 0.5f;
            var image = Piece(_frame, name, artPath, x, CarriageTop, w, h);
            MakeButton(image, () => PickCart(equipment));

            // 검은 칸 (마차 그림 좌표 → 화면 좌표)
            float wx = x + CarriageWindow.xMin * CarriageScale;
            float wy = CarriageTop + CarriageWindow.yMin * CarriageScale;
            float ww = CarriageWindow.width * CarriageScale;
            float wh = CarriageWindow.height * CarriageScale;

            const float titleH = 44f;
            const float gap = 14f;
            const float lineH = 34f;
            float total = titleH + gap + lines.Count * lineH;
            float y = wy + (wh - total) * 0.5f;

            var t = Label(image.transform.parent, name + "Title", _bold, 34, Ink, TextAnchor.MiddleCenter, wx, y, ww, titleH);
            t.text = title;
            Fit(t, 22);
            y += titleH;

            var rule = Piece(image.transform.parent, name + "Rule", null, wx + ww * 0.5f - 90f, y + 4f, 180f, 2f);
            rule.enabled = true;
            rule.color = new Color(Ink.r, Ink.g, Ink.b, 0.5f);
            y += gap;

            for (int i = 0; i < lines.Count; i++)
            {
                var l = Label(image.transform.parent, name + "Line" + i, _regular, 26, Ink, TextAnchor.MiddleCenter, wx, y, ww, lineH);
                l.text = lines[i];
                Fit(l, 16);
                y += lineH;
            }
        }

        /// <summary>몬스터 수레: 남은 구매 철창 · 이번 방문 판매 가능 여부.</summary>
        List<string> MonsterCartLines()
        {
            int cages = Remaining(MerchantService.CatMonster);
            bool canSell = _state != null && _state.merchant != null && !_state.merchant.soldMonster;
            return new List<string>
            {
                $"구매 철창 {cages}",
                $"판매 슬롯 {(canSell ? 1 : 0)}",
            };
        }

        /// <summary>몬스터 장비 수레: 남은 무기 · 방어구 · 음식.</summary>
        List<string> EquipmentCartLines()
        {
            return new List<string>
            {
                $"무기 {Remaining(MerchantService.CatWeapon)}",
                $"방어구 {Remaining(MerchantService.CatArmor)}",
                $"음식 {Remaining(MerchantService.CatFood)}",
            };
        }

        int Remaining(string category)
        {
            if (_state == null || _state.merchant == null || _state.merchant.stock == null)
                return 0;
            int n = 0;
            var stock = _state.merchant.stock;
            for (int i = 0; i < stock.Count; i++)
            {
                if (stock[i] != null && stock[i].category == category && !stock[i].sold)
                    n++;
            }
            return n;
        }

        void RefreshBar()
        {
            if (_state == null || _stay == null)
                return;
            float remain = _state.merchant != null ? Mathf.Max(0f, _state.merchant.leaveMinute - _state.clockMinutes) : 0f;
            _stay.text = GameClock.Format(remain);
            _sol.text = _state.sol.ToString();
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

        // ───────── uGUI 도우미 (프레임 왼쪽 위 좌표) ─────────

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
            if (string.IsNullOrEmpty(path))
                return null;
            if (Sprites.TryGetValue(path, out var sprite) && sprite != null)
                return sprite;
            sprite = PackAssets.LoadFullSprite(path);
            Sprites[path] = sprite;
            return sprite;
        }

        /// <summary>그림 조각. path가 없으면 빈 칸(누르는 자리 · 선 등)으로 쓴다.</summary>
        static Image Piece(Transform parent, string name, string path, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, x, y, w, h);
            var image = go.AddComponent<Image>();
            image.sprite = Art(path);
            image.color = Color.white;
            image.raycastTarget = false;
            image.enabled = image.sprite != null;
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

        /// <summary>칸보다 길면 한 줄 안에 들어가게 글자를 줄인다.</summary>
        static void Fit(Text text, int minSize)
        {
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = minSize;
            text.resizeTextMaxSize = text.fontSize;
        }

        /// <summary>누를 수 있게 만든다. 마우스를 올리면 밝아진다.</summary>
        static void MakeButton(Image image, UnityEngine.Events.UnityAction onClick)
        {
            // 그림이 없어도 자리는 눌리게 (투명 판)
            if (!image.enabled)
            {
                image.enabled = true;
                image.color = Color.clear;
            }
            image.raycastTarget = true;

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = image.color == Color.clear ? Color.white : Idle;
            colors.highlightedColor = Color.white;
            colors.selectedColor = colors.normalColor;
            colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.onClick.AddListener(onClick);
        }
    }
}
