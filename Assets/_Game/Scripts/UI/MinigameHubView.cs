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
    /// 생활 화면의 '미니게임' 아이콘(오른쪽 아래) · '파밍' 아이콘(왼쪽 설계 버튼 위). 자기 캔버스(다른 창보다 아래)에 그린다.
    /// GameDirector가 생활 씬에서만 붙인다.
    /// </summary>
    public sealed class MinigameLauncher : MonoBehaviour
    {
        const string CanvasName = "MinigameLauncherCanvas";
        // 미니게임 아이콘: 오른쪽 아래 (와이어프레임 WF-01, 2026-12-04). 화면 오른쪽 · 아래에서 띄운 거리
        static readonly Vector2 Position = new Vector2(-40f, 136f);
        static readonly Vector2 Size = new Vector2(92f, 120f);
        // 파밍 아이콘: 설계 버튼(아래 136 · 높이 132) 바로 위. 왼쪽 방 화살표(세로 44% · 약 453~498)와 겹치지 않게 286~406 (2026-12-04)
        static readonly Vector2 FarmPosition = new Vector2(24f, 286f);

        GameDirector _director;
        GameObject _canvas;
        GameObject _button;
        GameObject _farmButton;
        Text _farmBadge;

        public void Bind(GameDirector director, Font font)
        {
            _director = director;
            if (_canvas != null)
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
            _canvas = canvasGo;

            var go = new GameObject("Minigame", typeof(RectTransform));
            go.transform.SetParent(canvasGo.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = Position;
            rect.sizeDelta = Size;
            _button = go;

            var f = font != null ? font : PackAssets.KoreanFont();
            var button = MinigameUi.TextButton(rect, "Icon", f, string.Empty, 16, 2f, 0f, 88f, 88f, () => _director?.OpenMinigameMenu(), out var inner, out _);
            inner.color = MinigameUi.FillLight;
            var coin = MinigameUi.Rect(button.transform, "Coin", 16f, 12f, 56f, 56f);
            var coinImage = coin.gameObject.AddComponent<Image>();
            coinImage.sprite = MinigameUi.CoinSprite(100);
            coinImage.preserveAspect = true;
            coinImage.raycastTarget = false;
            button.gameObject.AddComponent<MinigameTooltip>().Set(f, "코인 발굴 · 고대 룬 해독 (시간 정지)");

            Caption(rect, f, "미니게임");

            // 파밍
            var farmGo = new GameObject("Farming", typeof(RectTransform));
            farmGo.transform.SetParent(canvasGo.transform, false);
            var farmRect = (RectTransform)farmGo.transform;
            farmRect.anchorMin = farmRect.anchorMax = Vector2.zero;
            farmRect.pivot = Vector2.zero;
            farmRect.anchoredPosition = FarmPosition;
            farmRect.sizeDelta = Size;
            _farmButton = farmGo;
            var farm = MinigameUi.TextButton(farmRect, "Icon", f, string.Empty, 16, 2f, 0f, 88f, 88f, () => _director?.OpenFarming(), out var farmInner, out _);
            farmInner.color = MinigameUi.FillLight;
            var meat = MinigameUi.Rect(farm.transform, "Food", 12f, 10f, 64f, 64f);
            var meatImage = meat.gameObject.AddComponent<Image>();
            meatImage.sprite = FoodCatalog.Icon(FoodCatalog.RoastDrumstick);
            meatImage.preserveAspect = true;
            meatImage.raycastTarget = false;
            if (meatImage.sprite == null)
                meatImage.color = new Color(0f, 0f, 0f, 0f);
            _farmBadge = MinigameUi.Label(farm.transform, "Badge", f, 15, MinigameUi.Accent, TextAnchor.LowerCenter, 0f, 58f, 88f, 26f);
            var badgeOutline = _farmBadge.gameObject.AddComponent<Outline>();
            badgeOutline.effectColor = new Color(0.1f, 0.06f, 0.04f, 1f);
            badgeOutline.effectDistance = new Vector2(1.5f, -1.5f);
            Caption(farmRect, f, "파밍");
        }

        static void Caption(RectTransform parent, Font f, string label)
        {
            var caption = MinigameUi.Label(parent, "Caption", f, 17, MinigameUi.Ink, TextAnchor.MiddleCenter, -8f, 90f, 108f, 28f);
            caption.text = label;
            var outline = caption.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.1f, 0.06f, 0.04f, 0.95f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
        }

        void Update()
        {
            if (_button == null)
                return;
            bool show = _director != null && _director.MinigameButtonVisible;
            if (_button.activeSelf != show)
                _button.SetActive(show);
            if (_farmButton != null && _farmButton.activeSelf != show)
                _farmButton.SetActive(show);

            // 파밍 아이콘 아래 작은 글씨: 원정 중 · 출발 가능
            if (show && _farmBadge != null)
            {
                var state = _director.State;
                string badge = string.Empty;
                if (FarmingService.AwayMonster(state) != null)
                    badge = "원정 중";
                else if (FarmingService.CanDispatchNow(state, out _))
                    badge = "출발 가능";
                if (_farmBadge.text != badge)
                    _farmBadge.text = badge;
            }
        }
    }
}
