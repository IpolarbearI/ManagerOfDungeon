using UnityEngine;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// WF-02 미니게임 선택 (미니게임·파밍 와이어프레임 2026-12-04 · 기획서 v1.2 §2).
    /// 화면 전체: 위 상태 줄(게임 시간 정지) · "미니게임 선택" · 카드 2장(코인 발굴 / 고대 룬 해독) · 왼쪽 아래 '← 뒤로가기'.
    /// 카드: 아이콘 · 이름 · 설명 · "오늘 남은 횟수 n/m" · '입장'(오늘 끝났으면 '오늘 완료' 비활성).
    /// 진입만으로는 횟수를 쓰지 않는다. 고대 룬 해독은 퍼즐 방식이 정해질 때까지 '준비 중'(비활성).
    /// </summary>
    public sealed class MinigameHubView
    {
        GameObject _root;
        System.Action _onClose;

        public bool IsOpen => _root != null;

        /// <param name="onPick">게임을 고르면: 이 화면을 닫고(onClose는 부르지 않음) 부른다.</param>
        /// <param name="onClose">고르지 않고 닫으면(뒤로가기 · ESC).</param>
        public static MinigameHubView Show(Transform canvasRoot, Font font, GameState state,
            System.Action<MinigameKind> onPick, System.Action onClose)
        {
            var v = new MinigameHubView();
            v.Build(canvasRoot, font != null ? font : PackAssets.KoreanFont(), state, onPick, onClose);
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

        void CloseSilently()
        {
            if (_root == null)
                return;
            Object.Destroy(_root);
            _root = null;
        }

        void Build(Transform canvasRoot, Font font, GameState state, System.Action<MinigameKind> onPick, System.Action onClose)
        {
            _onClose = onClose;
            if (MinigameArt.SelectReady)
            {
                BuildArt(canvasRoot, font, state, onPick);
                return;
            }

            var stage = MinigameUi.WfStage(canvasRoot, "MinigameSelect", out _root);
            MinigameUi.WfHud(stage, font, state);

            var title = MinigameUi.Label(stage, "Title", font, 44, MinigameUi.WfText, TextAnchor.MiddleLeft, 60f, 96f, 900f, 64f);
            title.text = "<b>미니게임 선택</b>";

            // 코인 발굴 카드 (왼쪽)
            bool digDone = !MinigameService.CanCoinDigToday(state);
            string digLeft = GameSession.TestMode ? "제한 없음(테스트)" : $"{(digDone ? 0 : 1)}/{MinigameService.CoinDigPerDay}";
            Card(stage, font, 200f, "코인 발굴", "곡괭이·망치로 숨겨진 코인을 발굴.\n보상: 발굴한 코인의 솔", digLeft, digDone,
                digDone ? "오늘 완료" : "입장", !digDone, true,
                () =>
                {
                    CloseSilently();
                    onPick?.Invoke(MinigameKind.CoinDig);
                });

            // 고대 룬 해독 카드 (오른쪽): 퍼즐 방식 미정 → 준비 중
            Card(stage, font, 1000f, "고대 룬 해독", "석판의 룬 퍼즐 해결.\n정답 1문제당 50솔", "2/2", false,
                "준비 중", false, false, null);

            MinigameUi.WfBtn(stage, "Back", font, "◀ 뒤로가기", 26, 60f, 1080f - 50f - 76f, 260f, 76f, Close);
        }

        // ───────────── 그림 화면 (2026-12-09, InternalAssets/minigame Frame 167) ─────────────
        // 배경에 카드 · 아이콘 · 이름 · 설명 · 입장 판이 그려져 있다. 코드는 바뀌는 것만 쓴다:
        // 위 상태 줄 숫자, 카드 아래 '오늘 남은 횟수', 입장 판 글자(입장 / 오늘 완료 / 준비 중)와 누르는 곳, 왼쪽 아래 '돌아가기'.

        // 카드 · 입장 판 자리 (시안 1920×1080 기준)
        const float ArtCardW = 368f;
        const float ArtCountY = 684f, ArtCountH = 32f;
        const float ArtEnterY = 800f, ArtEnterW = 247f, ArtEnterH = 40f;
        static readonly float[] ArtCardX = { 572f, 985f };    // 왼쪽(코인 발굴) · 오른쪽(고대 룬 해독) 카드 안쪽
        static readonly float[] ArtEnterX = { 630f, 1043f };

        void BuildArt(Transform canvasRoot, Font font, GameState state, System.Action<MinigameKind> onPick)
        {
            var stage = MinigameArt.Stage(canvasRoot, "MinigameSelect", MinigameArt.SelectBg, out _root);
            MinigameArt.Hud(stage, font, state, true);

            bool digDone = !MinigameService.CanCoinDigToday(state);
            string digCount = GameSession.TestMode
                ? "오늘 남은 횟수 제한 없음"
                : digDone ? "오늘 완료" : $"오늘 남은 횟수 1/{MinigameService.CoinDigPerDay}";
            ArtCard(stage, font, 0, digCount, digDone ? MinigameArt.Red : MinigameArt.Gold,
                digDone ? "오늘 완료" : "입장", !digDone,
                () =>
                {
                    CloseSilently();
                    onPick?.Invoke(MinigameKind.CoinDig);
                });

            // 고대 룬 해독: 퍼즐 방식이 정해질 때까지 준비 중 (기획서 v1.2 §4)
            ArtCard(stage, font, 1, "준비 중 · 퍼즐 방식 결정 대기", MinigameArt.Soft, "준비 중", false, null);

            MinigameArt.PlateButton(stage, "Back", font, "◀ 돌아가기", 24, 60f, 990f, 251f, 58f, Close, out _);
        }

        static void ArtCard(RectTransform stage, Font font, int index, string count, Color countColor,
            string enterLabel, bool enabled, UnityEngine.Events.UnityAction onEnter)
        {
            var left = MinigameArt.Label(stage, "Count" + index, font, 26, countColor, TextAnchor.MiddleCenter,
                ArtCardX[index], ArtCountY, ArtCardW, ArtCountH);
            left.text = $"<b>{count}</b>";

            var button = MinigameArt.HotSpot(stage, "Enter" + index, ArtEnterX[index], ArtEnterY, ArtEnterW, ArtEnterH, onEnter);
            button.interactable = enabled;
            var label = MinigameArt.Label(button.transform, "Label", font, 22,
                enabled ? MinigameArt.Cream : MinigameArt.Soft * new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter,
                0f, 0f, ArtEnterW, ArtEnterH);
            label.text = enterLabel;
        }

        static void Card(RectTransform stage, Font font, float x, string name, string desc, string left, bool done,
            string buttonLabel, bool enabled, bool coinIcon, UnityEngine.Events.UnityAction onEnter)
        {
            const float y = 230f, w = 720f, h = 560f;
            var card = MinigameUi.WfPanelBox(stage, "Card_" + name, x, y, w, h);
            float iw = w - 6f;

            if (coinIcon)
            {
                var icon = MinigameUi.Rect(card, "Icon", iw * 0.5f - 64f, 24f, 128f, 128f);
                var image = icon.gameObject.AddComponent<Image>();
                image.sprite = MinigameUi.CoinSprite(100);
                image.preserveAspect = true;
                image.raycastTarget = false;
            }
            else
            {
                // 룬 석판 느낌: 청록 테두리 칸 안에 '룬'
                var box = MinigameUi.WfPanelBox(card, "Icon", iw * 0.5f - 64f, 24f, 128f, 128f, new Color(0.15f, 0.2f, 0.23f, 1f), MinigameUi.WfCyan);
                var rune = MinigameUi.Label(box, "Rune", font, 52, MinigameUi.WfCyan, TextAnchor.MiddleCenter, 0f, 0f, 122f, 122f);
                rune.text = "룬";
            }

            var title = MinigameUi.Label(card, "Name", font, 42, MinigameUi.WfText, TextAnchor.MiddleCenter, 0f, 170f, iw, 60f);
            title.text = $"<b>{name}</b>";
            var body = MinigameUi.Label(card, "Desc", font, 26, MinigameUi.WfMuted, TextAnchor.UpperCenter, 40f, 246f, iw - 80f, 90f);
            body.text = desc;
            var remain = MinigameUi.Label(card, "Left", font, 26, done ? MinigameUi.WfRed : MinigameUi.WfAmber, TextAnchor.MiddleCenter,
                0f, 350f, iw, 44f);
            remain.text = $"오늘 남은 횟수 {left}" + (done ? " · 완료" : string.Empty);

            var btn = MinigameUi.WfBtn(card, "Enter", font, buttonLabel, 28, iw * 0.5f - 150f, 420f, 300f, 80f, onEnter, enabled);
            btn.Interactable = enabled;
        }
    }

    /// <summary>
    /// 생활 화면 왼쪽 아래 '설계' 버튼 위에 쌓는 '파밍' · '미니게임' 버튼 (2026-12-04 사용자 요청).
    /// 설계 버튼과 같은 크기 · 같은 틀(설계 버튼 그림에서 격자만 지운 minigame_button_box.png) · 같은 글자색.
    /// 설계 버튼이 실제로 그려진 자리를 매 프레임 읽어서 그 바로 위에 1칸(미니게임) · 2칸(파밍)으로 놓는다.
    /// 자기 캔버스(다른 창보다 아래)에 그린다. GameDirector가 생활 씬에서만 붙인다.
    /// </summary>
    public sealed class MinigameLauncher : MonoBehaviour
    {
        const string CanvasName = "MinigameLauncherCanvas";
        const string DesignIconPath = "DesignDock/Design/Icon";

        // 설계 버튼 그림(Frame 7의 첫 칸, 81×113 px) 안의 자리 (px, 위에서부터)
        const float ArtW = 81f;
        const float ArtH = 113f;
        const float BoxX = 0f, BoxTop = 28f, BoxSize = 58f;
        const float CaptionTop = 94f, CaptionH = 17f;
        const float ElementTop = 28f, ElementBottom = 109f;   // 틀 위 ~ 글자 아래
        const float StackGap = 12f;                           // 버튼 사이 간격 (px)
        static readonly Color CaptionColor = new Color(1f, 224f / 255f, 150f / 255f, 1f);

        GameDirector _director;
        RectTransform _canvasRect;
        RectTransform _farm;
        RectTransform _minigame;
        Image _designIcon;

        public void Bind(GameDirector director, Font font)
        {
            _director = director;
            if (_canvasRect != null)
                return;

            var canvasGo = new GameObject(CanvasName, typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;   // DungeonCanvas 위 · GameModalCanvas(50) 아래
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            _canvasRect = (RectTransform)canvasGo.transform;

            var f = font != null ? font : PackAssets.KoreanFont();
            // 위 칸 = 파밍, 바로 아래(설계 버튼 위) = 미니게임
            _minigame = BuildButton(f, "Minigame", "미니게임", MinigameUi.CoinSprite(100), () => _director?.OpenMinigameMenu());
            _farm = BuildButton(f, "Farming", "파밍", FoodCatalog.Icon(FoodCatalog.RoastDrumstick), () => _director?.OpenFarming());
            Place(null);
        }

        /// <summary>설계 버튼 그림 한 칸(81×113 px) 크기의 판 안에 틀 · 아이콘 · 글자. 크기는 Place에서 비율로 맞춘다.</summary>
        RectTransform BuildButton(Font font, string name, string caption, Sprite icon, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_canvasRect, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0f, 1f);   // 왼쪽 위

            // 틀 (누르는 곳)
            var box = Child(rect, "Box");
            var boxImage = box.gameObject.AddComponent<Image>();
            boxImage.sprite = PackAssets.SideButtonBox();
            if (boxImage.sprite == null)
                boxImage.color = new Color(0.2f, 0.15f, 0.13f, 1f);
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = boxImage;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.1f, 1f, 1f);
            colors.pressedColor = new Color(0.8f, 0.75f, 0.7f, 1f);
            colors.selectedColor = Color.white;
            colors.colorMultiplier = 1.2f;
            colors.fadeDuration = 0.05f;
            button.colors = colors;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            button.onClick.AddListener(onClick);

            // 아이콘 (틀 안 가운데)
            var iconRect = Child(box, "Icon");
            var iconImage = iconRect.gameObject.AddComponent<Image>();
            iconImage.sprite = icon;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            if (icon == null)
                iconImage.color = new Color(0f, 0f, 0f, 0f);

            // 글자 (틀 아래)
            var label = Child(rect, "Caption");
            var text = label.gameObject.AddComponent<Text>();
            text.font = font;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = CaptionColor;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = caption;
            return rect;
        }

        static RectTransform Child(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            return rt;
        }

        void LateUpdate()
        {
            if (_canvasRect == null)
                return;
            bool show = _director != null && _director.MinigameButtonVisible;
            if (_farm.gameObject.activeSelf != show)
                _farm.gameObject.SetActive(show);
            if (_minigame.gameObject.activeSelf != show)
                _minigame.gameObject.SetActive(show);
            if (show)
                Place(FindDesignIcon());
        }

        Image FindDesignIcon()
        {
            if (_designIcon != null)
                return _designIcon;
            var screen = FindAnyObjectByType<DungeonRoomScreen>();
            if (screen == null)
                return null;
            for (int i = 0; i < screen.transform.childCount; i++)
            {
                var node = screen.transform.GetChild(i).Find(DesignIconPath);
                if (node != null && node.gameObject.activeInHierarchy)
                {
                    _designIcon = node.GetComponent<Image>();
                    break;
                }
            }
            return _designIcon;
        }

        /// <summary>
        /// 설계 버튼 그림이 실제로 그려진 사각형(preserveAspect 반영)을 이 캔버스 좌표로 구해
        /// 같은 크기의 판을 위로 1칸 · 2칸 올려 놓는다. 설계 버튼을 못 찾으면 예전 자리(왼쪽 아래)에 둔다.
        /// </summary>
        void Place(Image design)
        {
            float scale;
            Vector2 topLeft;   // 설계 그림 칸의 왼쪽 위 (캔버스 가운데 기준)
            if (design != null && design.sprite != null)
            {
                var rt = design.rectTransform;
                var r = rt.rect;
                var spriteSize = design.sprite.rect.size;
                float aspect = spriteSize.x / Mathf.Max(1f, spriteSize.y);
                // Image.preserveAspect와 같은 계산 (피벗 기준으로 남는 자리를 나눈다)
                if (r.width / Mathf.Max(1f, r.height) > aspect)
                {
                    float w = r.height * aspect;
                    r.x += (r.width - w) * rt.pivot.x;
                    r.width = w;
                }
                else
                {
                    float h = r.width / Mathf.Max(0.0001f, aspect);
                    r.y += (r.height - h) * rt.pivot.y;
                    r.height = h;
                }
                Vector3 worldTopLeft = rt.TransformPoint(new Vector3(r.xMin, r.yMax, 0f));
                Vector3 worldBottomRight = rt.TransformPoint(new Vector3(r.xMax, r.yMin, 0f));
                Vector2 a = _canvasRect.InverseTransformPoint(worldTopLeft);
                Vector2 b = _canvasRect.InverseTransformPoint(worldBottomRight);
                topLeft = a;
                scale = Mathf.Abs(a.y - b.y) / ArtH;
            }
            else
            {
                // 못 찾음: 1920×1080 기준 왼쪽 아래 (설계 버튼 자리 근처)
                var size = _canvasRect.rect.size;
                scale = 100f / ArtH;
                topLeft = new Vector2(-size.x * 0.5f + 34f, -size.y * 0.5f + 268f);
            }

            float step = (ElementBottom - ElementTop + StackGap) * scale;
            Layout(_minigame, topLeft + new Vector2(0f, step), scale);
            Layout(_farm, topLeft + new Vector2(0f, step * 2f), scale);
        }

        static void Layout(RectTransform element, Vector2 topLeft, float s)
        {
            element.anchoredPosition = topLeft;
            element.sizeDelta = new Vector2(ArtW * s, ArtH * s);

            var box = (RectTransform)element.Find("Box");
            box.anchoredPosition = new Vector2(BoxX * s, -BoxTop * s);
            box.sizeDelta = new Vector2(BoxSize * s, BoxSize * s);
            var icon = (RectTransform)box.Find("Icon");
            float iconSize = BoxSize * 0.58f * s;
            icon.anchoredPosition = new Vector2((BoxSize * s - iconSize) * 0.5f, -(BoxSize * s - iconSize) * 0.5f);
            icon.sizeDelta = new Vector2(iconSize, iconSize);

            var caption = (RectTransform)element.Find("Caption");
            caption.anchoredPosition = new Vector2(BoxX * s - 10f * s, -CaptionTop * s);
            caption.sizeDelta = new Vector2((BoxSize + 20f) * s, CaptionH * s);
            var text = caption.GetComponent<Text>();
            int fontSize = Mathf.Max(10, Mathf.RoundToInt(14f * s));
            if (text.fontSize != fontSize)
                text.fontSize = fontSize;
        }
    }
}
