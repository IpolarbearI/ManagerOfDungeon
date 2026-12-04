using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 미니게임 화면 공통 uGUI 도우미 (편지함과 같은 갈색 · 크림색 톤).
    /// 좌표는 부모 왼쪽 위 기준 (1920×1080 캔버스 단위).
    /// 미니게임 중에는 Time.timeScale = 0 이므로 움직임은 모두 unscaled 시간으로 돌린다.
    /// </summary>
    public static class MinigameUi
    {
        public static readonly Color Ink = new Color(1f, 224f / 255f, 150f / 255f, 1f);
        public static readonly Color Muted = new Color(0.69f, 0.6f, 0.42f, 1f);
        public static readonly Color Border = new Color(0.62f, 0.38f, 0.2f, 1f);
        public static readonly Color Fill = new Color(0.2f, 0.15f, 0.13f, 0.98f);
        public static readonly Color FillLight = new Color(0.29f, 0.22f, 0.18f, 1f);
        public static readonly Color Accent = new Color(0.95f, 0.72f, 0.3f, 1f);
        public static readonly Color Danger = new Color(0.9f, 0.38f, 0.3f, 1f);
        public static readonly Color Dim = new Color(0f, 0f, 0f, 0.62f);

        public static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        /// <summary>부모를 꽉 채우는 판.</summary>
        public static RectTransform Stretch(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>화면 가운데 놓이는 창 (가운데 기준 크기 w×h). 돌려주는 것은 창 안쪽(테두리 3px 안).</summary>
        public static RectTransform CenterWindow(Transform parent, string name, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(w, h);
            go.AddComponent<Image>().color = Border;
            var inner = Rect(rect, "Inner", 3f, 3f, w - 6f, h - 6f);
            inner.gameObject.AddComponent<Image>().color = Fill;
            return inner;
        }

        public static Image Box(Transform parent, string name, float x, float y, float w, float h, Color color, bool raycast = false)
        {
            var rect = Rect(parent, name, x, y, w, h);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        public static Text Label(Transform parent, string name, Font font, int size, Color color, TextAnchor anchor,
            float x, float y, float w, float h)
        {
            var rect = Rect(parent, name, x, y, w, h);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>테두리 있는 글자 버튼. 돌려주는 Image는 속 판(색을 바꿔 선택 표시에 쓴다).</summary>
        public static Button TextButton(Transform parent, string name, Font font, string label, int size,
            float x, float y, float w, float h, UnityAction onClick, out Image innerImage, out Text text)
        {
            var outer = Rect(parent, name, x, y, w, h);
            var outerImage = outer.gameObject.AddComponent<Image>();
            outerImage.color = Border;
            var inner = Rect(outer, "Inner", 2f, 2f, w - 4f, h - 4f);
            innerImage = inner.gameObject.AddComponent<Image>();
            innerImage.color = Fill;
            innerImage.raycastTarget = false;
            text = Label(outer, "Label", font, size, Ink, TextAnchor.MiddleCenter, 0f, 0f, w, h);
            text.text = label;

            var button = outer.gameObject.AddComponent<Button>();
            button.targetGraphic = outerImage;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.15f, 1f, 1f);
            colors.pressedColor = new Color(0.8f, 0.75f, 0.7f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 1f);
            colors.colorMultiplier = 1.2f;
            colors.fadeDuration = 0.05f;
            button.colors = colors;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            if (onClick != null)
                button.onClick.AddListener(onClick);
            return button;
        }

        public static Button TextButton(Transform parent, string name, Font font, string label, int size,
            float x, float y, float w, float h, UnityAction onClick)
        {
            return TextButton(parent, name, font, label, size, x, y, w, h, onClick, out _, out _);
        }

        // ───────── 와이어프레임 톤 (미니게임·파밍 와이어프레임.html, 2026-12-04) ─────────
        // 미니게임 화면(WF-02 선택 · WF-03 발굴 · WF-05 결과)만 쓴다. 파밍 화면은 위 갈색 톤 그대로.

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        public static readonly Color WfBg = Hex("#12101a");
        public static readonly Color WfHudBg = Hex("#0c0a11");
        public static readonly Color WfPanel = Hex("#1c1a24");
        public static readonly Color WfButton = Hex("#2a2733");
        public static readonly Color WfLine = Hex("#4a4558");
        public static readonly Color WfText = Hex("#e9e4d8");
        public static readonly Color WfMuted = Hex("#9a94a8");
        public static readonly Color WfAmber = Hex("#e0a63a");
        public static readonly Color WfAmberDark = Hex("#3b2f14");
        public static readonly Color WfCyan = Hex("#5fd0c4");
        public static readonly Color WfRed = Hex("#d9584f");
        public static readonly Color WfGreen = Hex("#7bbf6a");
        public static readonly Color WfDisabled = Hex("#201e28");

        /// <summary>
        /// 화면 전체를 덮는 미니게임 판: 배경은 화면 끝까지, 내용은 가운데 1920×1080 무대(왼쪽 위 기준 좌표)에 놓는다.
        /// 돌려주는 것은 무대.
        /// </summary>
        public static RectTransform WfStage(Transform canvasRoot, string name, out GameObject root)
        {
            var bg = Stretch(canvasRoot, name);
            var bgImage = bg.gameObject.AddComponent<Image>();
            bgImage.color = WfBg;   // 뒤 화면 클릭도 막는다
            root = bg.gameObject;

            var go = new GameObject("Stage", typeof(RectTransform));
            go.transform.SetParent(bg, false);
            var stage = (RectTransform)go.transform;
            stage.anchorMin = stage.anchorMax = new Vector2(0.5f, 0.5f);
            stage.pivot = new Vector2(0.5f, 0.5f);
            stage.anchoredPosition = Vector2.zero;
            stage.sizeDelta = new Vector2(1920f, 1080f);
            // 화면 비율이 16:9가 아니면(16:10 · 에디터 Game 창 등) 무대 가장자리가 잘리므로 화면 안에 들어오게 줄인다
            go.AddComponent<MinigameStageFit>();
            return stage;
        }

        /// <summary>테두리 3px 판 (와이어프레임 .p). 돌려주는 것은 안쪽 판.</summary>
        public static RectTransform WfPanelBox(Transform parent, string name, float x, float y, float w, float h, Color? fill = null, Color? line = null)
        {
            var outer = Box(parent, name, x, y, w, h, line ?? WfLine);
            var inner = Rect(outer.transform, "Inner", 3f, 3f, w - 6f, h - 6f);
            var img = inner.gameObject.AddComponent<Image>();
            img.color = fill ?? WfPanel;
            img.raycastTarget = false;
            return inner;
        }

        /// <summary>와이어프레임 버튼(.b): 테두리 3px. primary = 노란 바탕 · 검은 글씨.</summary>
        public static WfButtonRef WfBtn(Transform parent, string name, Font font, string label, int size,
            float x, float y, float w, float h, UnityAction onClick, bool primary = false, string tooltip = null)
        {
            var outer = Rect(parent, name, x, y, w, h);
            var lineImage = outer.gameObject.AddComponent<Image>();
            var inner = Rect(outer, "Inner", 3f, 3f, w - 6f, h - 6f);
            var fillImage = inner.gameObject.AddComponent<Image>();
            fillImage.raycastTarget = false;
            var text = Label(outer, "Label", font, size, WfText, TextAnchor.MiddleCenter, 6f, 0f, w - 12f, h);

            var button = outer.gameObject.AddComponent<Button>();
            button.targetGraphic = lineImage;
            button.transition = Selectable.Transition.None;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            if (onClick != null)
                button.onClick.AddListener(onClick);

            var r = outer.gameObject.AddComponent<WfButtonRef>();
            r.Init(button, lineImage, fillImage, text, primary);
            text.text = label;
            if (!string.IsNullOrEmpty(tooltip))
                outer.gameObject.AddComponent<MinigameTooltip>().Set(font, tooltip);
            return r;
        }

        /// <summary>
        /// 미니게임 화면 맨 위 상태 줄 (와이어프레임 hud): Day · 시각 · 솔 · 음식 n/50 · 게임 시간 정지.
        /// 솔이 바뀌면 Refresh로 다시 쓴다.
        /// </summary>
        public static Text WfHud(RectTransform stage, Font font, GameState state)
        {
            Box(stage, "Hud", 0f, 0f, 1920f, 72f, WfHudBg);
            Box(stage, "HudLine", 0f, 72f, 1920f, 3f, WfLine);
            var left = Label(stage, "HudInfo", font, 28, WfText, TextAnchor.MiddleLeft, 40f, 0f, 1400f, 72f);
            var right = Label(stage, "HudPause", font, 28, WfCyan, TextAnchor.MiddleRight, 1380f, 0f, 500f, 72f);
            right.text = "게임 시간 정지";
            WfHudRefresh(left, state);
            return left;
        }

        public static void WfHudRefresh(Text hud, GameState state)
        {
            if (hud == null || state == null)
                return;
            string amber = ColorUtility.ToHtmlStringRGB(WfAmber);
            hud.text = $"Day {state.day}        {GameClock.Format(state.clockMinutes)}        <color=#{amber}>솔 {state.sol}</color>        "
                + $"음식 {FoodService.TotalCount(state)}/{FoodService.MaxFoodHeld}";
        }

        // ───────── 코인 그림 (코드로 만드는 픽셀 동전) ─────────

        static readonly Dictionary<int, Sprite> _coins = new Dictionary<int, Sprite>();

        /// <summary>코인 가치별 색: 10 = 구리 · 50 = 은 · 100 = 금.</summary>
        public static Color CoinColor(int value)
        {
            if (value >= 100) return new Color(1f, 0.8f, 0.25f, 1f);
            if (value >= 50) return new Color(0.82f, 0.86f, 0.9f, 1f);
            return new Color(0.82f, 0.5f, 0.3f, 1f);
        }

        /// <summary>16×16 픽셀 동전 (테두리 · 하이라이트). 가치별로 한 번만 만든다.</summary>
        public static Sprite CoinSprite(int value)
        {
            if (_coins.TryGetValue(value, out var cached) && cached != null)
                return cached;

            const int n = 16;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.DontSave;
            var body = CoinColor(value);
            var dark = Color.Lerp(body, Color.black, 0.45f);
            var light = Color.Lerp(body, Color.white, 0.55f);
            var pixels = new Color[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x - c, dy = y - c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                Color p;
                if (d > 7.6f) p = Color.clear;
                else if (d > 6.4f) p = dark;                                  // 테두리
                else if (d > 4.6f && d < 5.6f) p = Color.Lerp(body, dark, 0.35f); // 안쪽 고리
                else if (dx < -1.5f && dy > 1.5f && d < 4.4f) p = light;       // 왼쪽 위 반짝임
                else p = body;
                pixels[y * n + x] = p;
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new UnityEngine.Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 16f);
            sprite.name = "DigCoin_" + value;
            sprite.hideFlags = HideFlags.DontSave;
            _coins[value] = sprite;
            return sprite;
        }
    }

    /// <summary>"+50솔" 같은 글자를 위로 띄우며 사라지게 한다 (unscaled 시간).</summary>
    public sealed class MinigameFloatUp : MonoBehaviour
    {
        public float Duration = 1.1f;
        public float Rise = 70f;

        float _t;
        Vector2 _start;
        Graphic _graphic;

        void Start()
        {
            _start = ((RectTransform)transform).anchoredPosition;
            _graphic = GetComponent<Graphic>();
        }

        void Update()
        {
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(_t / Duration);
            ((RectTransform)transform).anchoredPosition = _start + new Vector2(0f, Rise * k);
            if (_graphic != null)
            {
                var c = _graphic.color;
                c.a = 1f - k * k;
                _graphic.color = c;
            }
            if (k >= 1f)
                Destroy(gameObject);
        }
    }

    /// <summary>잠깐 흔들기 (균열이 오를 때 발굴판). unscaled 시간.</summary>
    public sealed class MinigameShake : MonoBehaviour
    {
        float _left;
        float _power;
        Vector2 _home;
        bool _homeSet;

        public void Shake(float seconds, float power)
        {
            if (!_homeSet)
            {
                _home = ((RectTransform)transform).anchoredPosition;
                _homeSet = true;
            }
            _left = Mathf.Max(_left, seconds);
            _power = Mathf.Max(_power, power);
        }

        void Update()
        {
            if (!_homeSet)
                return;
            var rt = (RectTransform)transform;
            if (_left <= 0f)
            {
                rt.anchoredPosition = _home;
                _power = 0f;
                return;
            }
            _left -= Time.unscaledDeltaTime;
            rt.anchoredPosition = _home + Random.insideUnitCircle * _power;
        }
    }

    /// <summary>와이어프레임 버튼 상태(보통 · 선택(on) · 비활성 · hover 테두리 노랑).</summary>
    public sealed class WfButtonRef : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
    {
        Button _button;
        Image _line;
        Image _fill;
        Text _text;
        bool _primary;
        bool _on;
        bool _hover;

        public Button Button => _button;
        public Text Text => _text;

        public void Init(Button button, Image line, Image fill, Text text, bool primary)
        {
            _button = button;
            _line = line;
            _fill = fill;
            _text = text;
            _primary = primary;
            Apply();
        }

        public bool Interactable
        {
            get => _button != null && _button.interactable;
            set
            {
                if (_button != null)
                    _button.interactable = value;
                Apply();
            }
        }

        public bool On
        {
            get => _on;
            set
            {
                _on = value;
                Apply();
            }
        }

        public void SetLabel(string label)
        {
            if (_text != null)
                _text.text = label;
        }

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e)
        {
            _hover = true;
            Apply();
        }

        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e)
        {
            _hover = false;
            Apply();
        }

        void Apply()
        {
            if (_line == null)
                return;
            bool enabled = _button == null || _button.interactable;
            if (!enabled)
            {
                _line.color = MinigameUi.WfLine * new Color(1f, 1f, 1f, 0.4f);
                _fill.color = MinigameUi.WfDisabled;
                _text.color = MinigameUi.WfText * new Color(1f, 1f, 1f, 0.4f);
                return;
            }
            if (_primary)
            {
                _line.color = MinigameUi.WfAmber;
                _fill.color = _hover ? Color.Lerp(MinigameUi.WfAmber, Color.white, 0.15f) : MinigameUi.WfAmber;
                _text.color = new Color(0.1f, 0.07f, 0f, 1f);
                return;
            }
            _line.color = _on || _hover ? MinigameUi.WfAmber : MinigameUi.WfLine;
            _fill.color = _on ? MinigameUi.WfAmberDark : MinigameUi.WfButton;
            _text.color = MinigameUi.WfText;
        }
    }

    /// <summary>
    /// 1920×1080 무대를 부모(화면) 안에 맞춘다: 가로 · 세로 중 작은 비율로 줄이거나 늘린다.
    /// 16:9가 아닌 화면에서도 미니게임 화면의 왼쪽 · 오른쪽 판이 잘리지 않는다.
    /// </summary>
    public sealed class MinigameStageFit : MonoBehaviour
    {
        const float Width = 1920f;
        const float Height = 1080f;

        void LateUpdate()
        {
            var parent = transform.parent as RectTransform;
            if (parent == null)
                return;
            var size = parent.rect.size;
            if (size.x <= 0f || size.y <= 0f)
                return;
            float k = Mathf.Min(size.x / Width, size.y / Height);
            var scale = new Vector3(k, k, 1f);
            if (transform.localScale != scale)
                transform.localScale = scale;
        }
    }

    /// <summary>
    /// 마우스를 올리면 위쪽에 검은 말풍선 (와이어프레임 data-tip).
    /// 글자 길이에 맞춰 폭을 정하고, 화면(캔버스) 밖으로 나가면 안쪽으로 민다. 위에 자리가 없으면 아래에 띄운다.
    /// </summary>
    public sealed class MinigameTooltip : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
    {
        const float Pad = 20f;
        const float Margin = 8f;
        const float H = 44f;

        Font _font;
        string _text;
        GameObject _tip;

        public void Set(Font font, string text)
        {
            _font = font;
            _text = text;
        }

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e)
        {
            if (_tip != null || string.IsNullOrEmpty(_text))
                return;

            var go = new GameObject("Tooltip", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 8f);

            var border = go.AddComponent<Image>();
            border.color = MinigameUi.WfAmber;
            border.raycastTarget = false;
            var inner = MinigameUi.Rect(rt, "Inner", 2f, 2f, 10f, H - 4f);
            var bg = inner.gameObject.AddComponent<Image>();
            bg.color = Color.black;
            bg.raycastTarget = false;
            var label = MinigameUi.Label(rt, "Text", _font, 20, MinigameUi.WfText, TextAnchor.MiddleCenter, 0f, 0f, 10f, H);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;   // 한 줄로
            label.text = _text;

            // 글자 폭에 맞춘 크기
            float w = Mathf.Max(120f, label.preferredWidth + Pad * 2f);
            rt.sizeDelta = new Vector2(w, H);
            inner.sizeDelta = new Vector2(w - 4f, H - 4f);
            label.rectTransform.sizeDelta = new Vector2(w, H);

            // 다른 칸 위에 그려지도록
            var canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 200;
            _tip = go;

            KeepInsideCanvas(rt);
        }

        /// <summary>말풍선이 캔버스 밖으로 나가면 안쪽으로 옮긴다.</summary>
        void KeepInsideCanvas(RectTransform rt)
        {
            var rootCanvas = GetComponentInParent<Canvas>();
            if (rootCanvas != null)
                rootCanvas = rootCanvas.rootCanvas;
            var area = rootCanvas != null ? rootCanvas.transform as RectTransform : null;
            if (area == null)
                return;

            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);   // 0 왼쪽 아래 · 2 오른쪽 위
            Vector2 min = area.InverseTransformPoint(corners[0]);
            Vector2 max = area.InverseTransformPoint(corners[2]);
            var bounds = area.rect;

            // 위로 나가면 버튼 아래쪽에
            if (max.y > bounds.yMax - Margin)
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, -8f);
                rt.GetWorldCorners(corners);
                min = area.InverseTransformPoint(corners[0]);
                max = area.InverseTransformPoint(corners[2]);
            }

            float dx = 0f;
            if (max.x > bounds.xMax - Margin)
                dx = (bounds.xMax - Margin) - max.x;
            else if (min.x < bounds.xMin + Margin)
                dx = (bounds.xMin + Margin) - min.x;
            if (Mathf.Abs(dx) > 0.01f)
            {
                // 캔버스 단위 → 말풍선 부모 단위
                float unit = area.lossyScale.x / Mathf.Max(0.0001f, ((RectTransform)rt.parent).lossyScale.x);
                rt.anchoredPosition += new Vector2(dx * unit, 0f);
            }
        }

        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e)
        {
            if (_tip != null)
                Destroy(_tip);
            _tip = null;
        }

        void OnDisable()
        {
            if (_tip != null)
                Destroy(_tip);
            _tip = null;
        }
    }
}
