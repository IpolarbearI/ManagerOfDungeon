using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 미니게임 화면 그림 (2026-12-09): InternalAssets/minigame의 화면 시안(Frame 167 선택 · 169 코인 발굴)에서
    /// 잘라 정리한 그림(InternalAssets/minigame/ui)으로 화면을 그린다.
    /// - 배경: 시안 그대로(지하 유적 + 카드 · 도구 판 · 칩 · 게이지 틀 · 나가기 판). 바뀌는 숫자 · 글자는 지우고 코드가 그린다.
    /// - 좌표는 시안 1920×1080 기준 (MinigameUi.Rect와 같은 왼쪽 위 기준).
    /// 그림을 못 찾으면 Ready = false → 화면은 예전 와이어프레임 모양으로 그린다.
    /// </summary>
    public static class MinigameArt
    {
        public static readonly Color Cream = new Color(240f / 255f, 222f / 255f, 182f / 255f, 1f);
        public static readonly Color Gold = new Color(1f, 210f / 255f, 120f / 255f, 1f);
        public static readonly Color Soft = new Color(200f / 255f, 182f / 255f, 150f / 255f, 1f);
        public static readonly Color Teal = new Color(95f / 255f, 208f / 255f, 196f / 255f, 1f);
        public static readonly Color Red = new Color(0.9f, 0.36f, 0.3f, 1f);
        public static readonly Color Green = new Color(0.55f, 0.82f, 0.45f, 1f);

        static bool _loaded;
        static Sprite _selectBg, _digBg, _dirt, _dug, _crack, _crackWarn, _coin, _plate, _glow, _panel;

        public static Sprite SelectBg { get { Load(); return _selectBg; } }
        public static Sprite DigBg { get { Load(); return _digBg; } }
        public static Sprite TileDirt { get { Load(); return _dirt; } }
        public static Sprite TileDug { get { Load(); return _dug; } }
        public static Sprite TileCrack { get { Load(); return _crack; } }
        public static Sprite TileCrackWarn { get { Load(); return _crackWarn; } }
        public static Sprite Coin { get { Load(); return _coin; } }
        public static Sprite Plate { get { Load(); return _plate; } }
        public static Sprite PlateGlow { get { Load(); return _glow; } }
        public static Sprite Panel { get { Load(); return _panel; } }

        /// <summary>선택 화면을 그림으로 그릴 수 있는가.</summary>
        public static bool SelectReady => SelectBg != null && Plate != null;

        /// <summary>코인 발굴 화면을 그림으로 그릴 수 있는가.</summary>
        public static bool DigReady => DigBg != null && TileDirt != null && TileDug != null && Plate != null && Panel != null;

        static void Load()
        {
            if (_loaded)
                return;
            _loaded = true;
            _selectBg = PackAssets.LoadSprite(PackAssets.MgSelectBg);
            _digBg = PackAssets.LoadSprite(PackAssets.MgDigBg);
            _dirt = PackAssets.LoadSprite(PackAssets.MgTileDirt);
            _dug = PackAssets.LoadSprite(PackAssets.MgTileDug);
            _crack = PackAssets.LoadSprite(PackAssets.MgTileCrack);
            _crackWarn = PackAssets.LoadSprite(PackAssets.MgTileCrackWarn);
            _coin = PackAssets.LoadSprite(PackAssets.MgCoin);
            _plate = PackAssets.LoadSprite(PackAssets.MgPlate);
            _glow = PackAssets.LoadSprite(PackAssets.MgPlateGlow);
            _panel = PackAssets.LoadSprite(PackAssets.MgPanel);
        }

        /// <summary>
        /// 화면 전체 판: 바깥은 검정(시안 바깥도 검정), 가운데 1920×1080 무대에 배경 그림. 돌려주는 것은 무대.
        /// </summary>
        public static RectTransform Stage(Transform canvasRoot, string name, Sprite background, out GameObject root)
        {
            var stage = MinigameUi.WfStage(canvasRoot, name, out root);
            var rootImage = root.GetComponent<Image>();
            if (rootImage != null)
                rootImage.color = Color.black;

            var bg = MinigameUi.Stretch(stage, "Background");
            var image = bg.gameObject.AddComponent<Image>();
            image.sprite = background;
            image.raycastTarget = false;
            return stage;
        }

        public static Image Img(Transform parent, string name, Sprite sprite, float x, float y, float w, float h, bool sliced = false)
        {
            var rect = MinigameUi.Rect(parent, name, x, y, w, h);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sliced && sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = false;
            if (sprite == null)
                image.color = new Color(0f, 0f, 0f, 0f);
            return image;
        }

        public static Text Label(Transform parent, string name, Font font, int size, Color color, TextAnchor anchor,
            float x, float y, float w, float h, bool shadow = true)
        {
            var text = MinigameUi.Label(parent, name, font, size, color, anchor, x, y, w, h);
            if (shadow)
            {
                var s = text.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0f, 0f, 0f, 0.75f);
                s.effectDistance = new Vector2(2f, -2f);
            }
            return text;
        }

        /// <summary>
        /// 배경에 그려진 판(버튼 그림) 위에 겹치는 투명 버튼. 마우스를 올리면 살짝 밝아지고, 비활성이면 어두워진다.
        /// </summary>
        public static Button HotSpot(Transform parent, string name, float x, float y, float w, float h, UnityAction onClick)
        {
            var rect = MinigameUi.Rect(parent, name, x, y, w, h);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = Color.white;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0f);
            colors.highlightedColor = new Color(1f, 0.86f, 0.55f, 0.16f);
            colors.pressedColor = new Color(0f, 0f, 0f, 0.22f);
            colors.selectedColor = new Color(1f, 1f, 1f, 0f);
            colors.disabledColor = new Color(0f, 0f, 0f, 0.5f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.06f;
            button.colors = colors;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            if (onClick != null)
                button.onClick.AddListener(onClick);
            return button;
        }

        /// <summary>판 그림(mg_plate, 9분할) 버튼 + 가운데 글자.</summary>
        public static Button PlateButton(Transform parent, string name, Font font, string label, int size,
            float x, float y, float w, float h, UnityAction onClick, out Text text)
        {
            var plate = Img(parent, name, Plate, x, y, w, h, true);
            plate.raycastTarget = true;
            var button = plate.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.05f, 0.92f, 1f);
            colors.pressedColor = new Color(0.78f, 0.74f, 0.7f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 1f);
            colors.colorMultiplier = 1.15f;
            colors.fadeDuration = 0.06f;
            button.colors = colors;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            if (onClick != null)
                button.onClick.AddListener(onClick);

            text = Label(plate.transform, "Label", font, size, Cream, TextAnchor.MiddleCenter, 0f, 0f, w, h);
            text.text = label;
            return button;
        }

        /// <summary>선택 표시 틀(mg_plate_glow, 9분할). 처음에는 꺼져 있다.</summary>
        public static GameObject Glow(Transform parent, string name, float x, float y, float w, float h)
        {
            var glow = Img(parent, name, PlateGlow, x - 3f, y - 3f, w + 6f, h + 6f, true);
            if (PlateGlow == null)
            {
                // 그림이 없으면 노란 테두리 4개로
                glow.color = new Color(0f, 0f, 0f, 0f);
                var c = new Color(1f, 0.77f, 0.25f, 1f);
                MinigameUi.Box(glow.transform, "T", 0f, 0f, w + 6f, 3f, c);
                MinigameUi.Box(glow.transform, "B", 0f, h + 3f, w + 6f, 3f, c);
                MinigameUi.Box(glow.transform, "L", 0f, 0f, 3f, h + 6f, c);
                MinigameUi.Box(glow.transform, "R", w + 3f, 0f, 3f, h + 6f, c);
            }
            glow.gameObject.SetActive(false);
            return glow.gameObject;
        }

        /// <summary>
        /// 시안 위쪽 상태 줄: 모래시계 그림 옆 'DAY n' · 시각 (배경에 그림만 남기고 숫자를 지웠다).
        /// money = true면 가운데 동전 · 보석 그림 옆에 솔 · 총자산도 쓴다 (선택 화면).
        /// </summary>
        public static Text[] Hud(RectTransform stage, Font font, GameState state, bool money)
        {
            var day = Label(stage, "HudDay", font, 24, Cream, TextAnchor.MiddleLeft, 74f, 24f, 200f, 30f);
            var clock = Label(stage, "HudClock", font, 32, Cream, TextAnchor.MiddleLeft, 74f, 50f, 200f, 38f);
            Text sol = null, asset = null;
            if (money)
            {
                sol = Label(stage, "HudSol", font, 30, Cream, TextAnchor.MiddleLeft, 904f, 34f, 100f, 40f);
                asset = Label(stage, "HudAsset", font, 30, Cream, TextAnchor.MiddleLeft, 1018f, 34f, 160f, 40f);
            }
            var texts = new[] { day, clock, sol, asset };
            RefreshHud(texts, state);
            return texts;
        }

        public static void RefreshHud(Text[] hud, GameState state)
        {
            if (hud == null || state == null)
                return;
            if (hud[0] != null) hud[0].text = $"DAY {state.day}";
            if (hud[1] != null) hud[1].text = GameClock.Format(state.clockMinutes);
            if (hud.Length > 2 && hud[2] != null) hud[2].text = $"$ {state.sol}";
            if (hud.Length > 3 && hud[3] != null) hud[3].text = AssetCalculator.Total(state).ToString();
        }
    }
}
