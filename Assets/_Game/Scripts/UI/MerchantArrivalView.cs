using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 상인 씬 입구: 떠돌이 상인이 처음 왔을 때 · 편지함에서 상인을 눌렀을 때 뜨는 수레 고르기 화면 (2026-12-02).
    /// InternalAssets/Manager of Dungeon (5) 아트를 1920×1080 기준으로 조립해 GameHud.ModalRoot 위에 띄운다.
    ///  - 가운데: 상인(image 215) + 말풍선(image 81)
    ///  - 왼쪽: 몬스터 수레(Frame 165) → 몬스터 구매 쪽 / 오른쪽: 몬스터 장비 수레(Frame 164) → 장비 구매 쪽
    ///  - 아래: '던전으로 돌아가기'(Frame 103) → 생활 화면
    /// 수레를 고르면 이 화면은 닫히고 GameDirector가 상인 창(MerchantShopView)을 연다.
    /// </summary>
    public sealed class MerchantArrivalView
    {
        const float FrameW = 1920f;
        const float FrameH = 1080f;

        static readonly Color Ink = new Color(1f, 224f / 255f, 150f / 255f, 1f);
        static readonly Color Muted = new Color(0.69f, 0.6f, 0.42f, 1f);
        static readonly Color Dim = new Color(0f, 0f, 0f, 0.82f);
        static readonly Color Idle = new Color(0.8f, 0.8f, 0.8f, 1f);

        const string Greeting = "흐흐, 좋은 물건 많이 가져왔지.\n어느 수레부터 보겠나?";

        GameObject _root;
        RectTransform _frame;
        Font _font;
        GameState _state;
        Text _stay;
        System.Action<bool> _onPickCart;
        System.Action _onClose;

        public bool IsOpen => _root != null;

        /// <param name="onPickCart">false = 몬스터 수레, true = 몬스터 장비 수레</param>
        /// <param name="onClose">'던전으로 돌아가기' · ESC · 상인이 떠나 닫힐 때</param>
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

        /// <summary>남은 체류 시간 · 화면 크기.</summary>
        public void Tick()
        {
            if (_root == null)
                return;
            FitFrame();
            RefreshStay();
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
            _font = PackAssets.BoldFont();
            if (_font == null)
                _font = font;
            _state = state;
            _onPickCart = onPickCart;
            _onClose = onClose;

            // 화면 전체를 덮는 어두운 판 (뒤의 생활 화면 클릭을 막는다)
            var root = new GameObject("MerchantArrival", typeof(RectTransform));
            root.transform.SetParent(canvasRoot, false);
            var rootRect = (RectTransform)root.transform;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            root.AddComponent<Image>().color = Dim;
            _root = root;

            var frameGo = new GameObject("Frame", typeof(RectTransform));
            frameGo.transform.SetParent(root.transform, false);
            _frame = (RectTransform)frameGo.transform;
            _frame.anchorMin = _frame.anchorMax = new Vector2(0.5f, 0.5f);
            _frame.pivot = new Vector2(0.5f, 0.5f);
            _frame.sizeDelta = new Vector2(FrameW, FrameH);
            FitFrame();

            // 가운데: 상인 (197×197 → 2배)
            const float merchantSize = 394f;
            Piece(_frame, "Merchant", PackAssets.MerchantArrivalPortrait, (FrameW - merchantSize) * 0.5f, 330f, merchantSize, merchantSize);

            // 말풍선 (508×339, 꼬리 끝이 상인 머리 위)
            const float bubbleW = 508f;
            const float bubbleH = 339f;
            float bubbleX = (FrameW - bubbleW) * 0.5f;
            const float bubbleY = 128f;
            Piece(_frame, "Bubble", PackAssets.MerchantArrivalBubble, bubbleX, bubbleY, bubbleW, bubbleH);
            var line = Label(_frame, "Greeting", 26, Ink, TextAnchor.MiddleCenter, bubbleX + 50f, bubbleY + 104f, bubbleW - 100f, 104f);
            line.text = Greeting;
            line.lineSpacing = 1.15f;

            // 남은 체류 시간 (상인 아래)
            _stay = Label(_frame, "Stay", 24, Muted, TextAnchor.MiddleCenter, (FrameW - 600f) * 0.5f, 742f, 600f, 36f);
            RefreshStay();

            // 왼쪽: 몬스터 수레 (380×223) / 오른쪽: 몬스터 장비 수레 (549×268)
            const float cartCenterY = 520f;
            Cart("MonsterCart", PackAssets.MerchantCartMonster, 430f, cartCenterY, 380f, 223f, false);
            Cart("EquipmentCart", PackAssets.MerchantCartEquipment, 1490f, cartCenterY, 549f, 268f, true);

            // 수레 쪽을 가리키는 화살표 (22×26 → 2배)
            Arrow("ArrowLeft", PackAssets.MerchantArrowLeft, 700f - 22f, cartCenterY - 26f, false);
            Arrow("ArrowRight", PackAssets.MerchantArrowRight, 1220f - 22f, cartCenterY - 26f, true);

            // 아래: 던전으로 돌아가기 (290×62 → 1.3배)
            const float backW = 377f;
            const float backH = 81f;
            var back = Piece(_frame, "ReturnButton", PackAssets.MerchantReturnButton, (FrameW - backW) * 0.5f, 850f, backW, backH);
            MakeButton(back, Close);

            _root.transform.SetAsLastSibling();
        }

        void Cart(string name, string path, float centerX, float centerY, float w, float h, bool equipment)
        {
            var image = Piece(_frame, name, path, centerX - w * 0.5f, centerY - h * 0.5f, w, h);
            MakeButton(image, () => PickCart(equipment));
        }

        void Arrow(string name, string path, float x, float y, bool equipment)
        {
            var image = Piece(_frame, name, path, x, y, 44f, 52f);
            MakeButton(image, () => PickCart(equipment));
        }

        void RefreshStay()
        {
            if (_stay == null || _state == null || _state.merchant == null)
                return;
            _stay.text = $"{GameClock.Format(_state.merchant.leaveMinute)}까지 머뭅니다";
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

        // ───────── uGUI 도우미 (왼쪽 위 좌표) ─────────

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
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>누를 수 있게 만든다. 마우스를 올리면 밝아진다.</summary>
        static void MakeButton(Image image, UnityEngine.Events.UnityAction onClick)
        {
            // 그림이 안 읽혀도 자리는 눌리게 (투명 판)
            if (!image.enabled)
            {
                image.enabled = true;
                image.color = Color.clear;
            }
            image.raycastTarget = true;

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Idle;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Idle;
            colors.pressedColor = new Color(0.65f, 0.65f, 0.65f, 1f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.onClick.AddListener(onClick);
        }
    }
}
