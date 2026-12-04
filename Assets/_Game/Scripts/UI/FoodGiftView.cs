using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 교감 화면 '선물' 버튼 → 음식 고르기 창 (음식시스템_확정기획 2026-12-02 §5).
    /// 왼쪽: 보유 음식(종류별 한 칸 · ×수량 · 공개된 선호 음식은 ♥). 오른쪽: 고른 음식 · 맛 · '선물하기'.
    /// 선물은 몬스터당 게임일 하루 1회. 실제 선물(대사 → EXP → 음식 소비)은 MonsterScreen이 한다.
    /// </summary>
    public sealed class FoodGiftView
    {
        const float W = 1000f;
        const float H = 640f;
        const int Columns = 5;
        const float Cell = 112f;
        const float GridX = 30f;
        const float GridY = 96f;
        const float SideX = 640f;

        GameObject _root;
        Font _font;
        GameState _state;
        MonsterState _monster;
        string _blockedReason;
        System.Action<string> _onGive;
        System.Action _onClose;

        readonly List<string> _foods = new List<string>();
        readonly List<Image> _cellInner = new List<Image>();
        string _selected;

        Image _detailIcon;
        Text _detailName;
        Text _detailInfo;
        Text _detailNote;
        Button _giveButton;
        Image _giveInner;
        Text _giveText;

        public bool IsOpen => _root != null;

        /// <param name="blockedReason">선물할 수 없는 이유(대화 중 등). 비어 있으면 가능 여부를 여기서 판단한다.</param>
        /// <param name="onGive">'선물하기'(음식 id). 창은 먼저 닫힌다(onClose는 부르지 않음).</param>
        public static FoodGiftView Show(Transform canvas, Font font, GameState state, MonsterState monster, string blockedReason,
            System.Action<string> onGive, System.Action onClose)
        {
            var v = new FoodGiftView();
            v.Build(canvas, font != null ? font : PackAssets.KoreanFont(), state, monster, blockedReason, onGive, onClose);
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

        void Build(Transform canvas, Font font, GameState state, MonsterState monster, string blockedReason,
            System.Action<string> onGive, System.Action onClose)
        {
            _font = font;
            _state = state;
            _monster = monster;
            _onGive = onGive;
            _onClose = onClose;

            // 선물할 수 없는 이유 (우선순위: 화면 쪽 사정 → 오늘 이미 줌 → 음식 없음)
            if (!string.IsNullOrEmpty(blockedReason))
                _blockedReason = blockedReason;
            else if (!FoodService.CanGiftToday(state, monster))
                _blockedReason = "오늘은 이미 음식을 선물했어요 (몬스터당 하루 1회)";
            else if (FoodService.TotalCount(state) <= 0)
                _blockedReason = "보관함에 음식이 없어요. 파밍이나 상인에게서 구할 수 있어요";

            var root = MinigameUi.Stretch(canvas, "FoodGift");
            root.gameObject.AddComponent<Image>().color = MinigameUi.Dim;
            root.gameObject.AddComponent<Button>().onClick.AddListener(Close);   // 바깥 누르면 닫기
            root.SetAsLastSibling();
            _root = root.gameObject;

            var win = MinigameUi.CenterWindow(root, "Window", W, H);
            win.parent.gameObject.AddComponent<Button>();   // 창 안 클릭은 막는다
            float innerW = W - 6f;

            var title = MinigameUi.Label(win, "Title", _font, 30, MinigameUi.Ink, TextAnchor.MiddleLeft, 30f, 14f, 600f, 48f);
            title.text = $"{monster.name}에게 음식 선물";
            bool givenToday = !FoodService.CanGiftToday(state, monster);
            var today = MinigameUi.Label(win, "Today", _font, 20, givenToday ? MinigameUi.Danger : MinigameUi.Accent, TextAnchor.MiddleRight,
                innerW - 90f - 300f, 14f, 300f, 48f);
            today.text = $"오늘 {(givenToday ? 1 : 0)} / 1회 · 보관 {FoodService.TotalCount(state)}/{FoodService.MaxFoodHeld}";
            MinigameUi.TextButton(win, "Close", _font, "X", 24, innerW - 72f, 16f, 44f, 44f, Close);
            MinigameUi.Box(win, "Line", 24f, 72f, innerW - 48f, 2f, new Color(MinigameUi.Border.r, MinigameUi.Border.g, MinigameUi.Border.b, 0.7f));

            BuildGrid(win);
            BuildDetail(win, innerW);

            if (_foods.Count > 0)
                Select(_foods[0]);
            else
                Select(null);
        }

        void BuildGrid(RectTransform win)
        {
            if (_state.foods != null)
            {
                for (int i = 0; i < _state.foods.Count; i++)
                {
                    var stack = _state.foods[i];
                    if (stack != null && stack.count > 0 && FoodCatalog.IsFood(stack.id))
                        _foods.Add(stack.id);
                }
            }

            if (_foods.Count == 0)
            {
                var empty = MinigameUi.Label(win, "Empty", _font, 22, MinigameUi.Muted, TextAnchor.MiddleCenter, GridX, GridY + 160f, Columns * Cell, 60f);
                empty.text = "보관함에 음식이 없어요";
                return;
            }

            for (int i = 0; i < _foods.Count; i++)
            {
                string id = _foods[i];
                int col = i % Columns, row = i / Columns;
                var button = MinigameUi.TextButton(win, "Food_" + id, _font, string.Empty, 16,
                    GridX + col * Cell, GridY + row * Cell, Cell - 10f, Cell - 10f, () => Select(id), out var inner, out _);
                _cellInner.Add(inner);

                var icon = MinigameUi.Box(button.transform, "Icon", 12f, 8f, Cell - 34f, Cell - 34f, Color.white);
                icon.sprite = FoodCatalog.Icon(id);
                icon.preserveAspect = true;
                if (icon.sprite == null)
                    icon.color = new Color(0f, 0f, 0f, 0f);

                var count = MinigameUi.Label(button.transform, "Count", _font, 18, MinigameUi.Ink, TextAnchor.LowerRight, 0f, Cell - 38f, Cell - 18f, 26f);
                count.text = "×" + FoodService.CountOf(_state, id);
                var outline = count.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.1f, 0.06f, 0.04f, 1f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);

                if (FoodService.IsDiscovered(_monster, id))
                {
                    var heart = MinigameUi.Label(button.transform, "Liked", _font, 20, MinigameUi.Danger, TextAnchor.UpperLeft, 6f, 2f, 30f, 26f);
                    heart.text = "♥";
                }
            }
        }

        void BuildDetail(RectTransform win, float innerW)
        {
            float w = innerW - SideX - 30f;
            var frame = MinigameUi.Box(win, "Detail", SideX, GridY, w, H - 6f - GridY - 30f, new Color(1f, 224f / 255f, 150f / 255f, 0.05f));
            var t = frame.transform;

            var iconRect = MinigameUi.Rect(t, "Icon", w * 0.5f - 70f, 18f, 140f, 140f);
            _detailIcon = iconRect.gameObject.AddComponent<Image>();
            _detailIcon.preserveAspect = true;
            _detailIcon.raycastTarget = false;

            _detailName = MinigameUi.Label(t, "Name", _font, 28, MinigameUi.Ink, TextAnchor.MiddleCenter, 0f, 166f, w, 40f);
            _detailInfo = MinigameUi.Label(t, "Info", _font, 19, MinigameUi.Muted, TextAnchor.UpperCenter, 10f, 212f, w - 20f, 60f);
            _detailNote = MinigameUi.Label(t, "Note", _font, 18, MinigameUi.Accent, TextAnchor.UpperCenter, 10f, 276f, w - 20f, 70f);

            _giveButton = MinigameUi.TextButton(t, "Give", _font, "선물하기", 26, 20f, H - 6f - GridY - 30f - 84f, w - 40f, 64f,
                Give, out _giveInner, out _giveText);
        }

        void Select(string foodId)
        {
            _selected = foodId;
            for (int i = 0; i < _foods.Count && i < _cellInner.Count; i++)
                _cellInner[i].color = _foods[i] == foodId ? MinigameUi.Border : MinigameUi.Fill;

            var food = FoodCatalog.Get(foodId);
            _detailIcon.sprite = food != null ? FoodCatalog.Icon(foodId) : null;
            _detailIcon.enabled = _detailIcon.sprite != null;
            _detailName.text = food != null ? food.DisplayName : "음식 없음";
            _detailInfo.text = food != null ? $"맛: {food.TasteSummary}\n보유 {FoodService.CountOf(_state, foodId)}개" : string.Empty;

            bool liked = food != null && FoodService.IsDiscovered(_monster, foodId);
            bool can = food != null && string.IsNullOrEmpty(_blockedReason);
            _detailNote.color = can ? MinigameUi.Accent : MinigameUi.Danger;
            _detailNote.text = !string.IsNullOrEmpty(_blockedReason) ? _blockedReason
                : liked ? $"♥ {Josa.Ga(_monster.name)} 좋아하는 음식이에요"
                : "선물하면 유대감 +10 (입맛에 맞으면 더)";

            _giveButton.interactable = can;
            _giveInner.color = can ? MinigameUi.Border : MinigameUi.Fill;
            _giveText.color = can ? MinigameUi.Ink : MinigameUi.Muted;
        }

        void Give()
        {
            if (string.IsNullOrEmpty(_selected) || !string.IsNullOrEmpty(_blockedReason))
                return;
            string id = _selected;
            CloseSilently();
            _onGive?.Invoke(id);
        }
    }
}
