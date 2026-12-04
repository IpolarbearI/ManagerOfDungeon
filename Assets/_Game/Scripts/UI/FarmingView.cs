using UnityEngine;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 몬스터 파밍 창 (미니게임_파밍 기획서 v1.2 §5 · §7 '파밍 화면'): 몬스터 고르기 · 출발 가능 시간 · 파견 상태 · 20:00 귀환.
    /// 몬스터를 누르면 확인 상자 → '보내기'. 보낸 뒤 창을 닫는다. 열린 동안 시계는 멈춘다(GameDirector).
    /// </summary>
    public sealed class FarmingView
    {
        const float W = 1000f;
        const float H = 820f;
        const int Columns = 3;
        const float RowH = 58f;

        GameObject _root;
        GameObject _confirm;
        GameState _state;
        Font _font;
        System.Func<string, bool> _onDispatch;
        System.Action _onClose;

        public bool IsOpen => _root != null;

        /// <param name="onDispatch">보내기 확정(몬스터 id). true면 창을 닫는다.</param>
        public static FarmingView Show(Transform canvasRoot, Font font, GameState state,
            System.Func<string, bool> onDispatch, System.Action onClose)
        {
            var v = new FarmingView();
            v.Build(canvasRoot, font != null ? font : PackAssets.KoreanFont(), state, onDispatch, onClose);
            return v;
        }

        /// <summary>ESC: 확인 상자가 있으면 그것만, 아니면 창을 닫는다.</summary>
        public void HandleEscape()
        {
            if (_confirm != null)
                HideConfirm();
            else
                Close();
        }

        public void Close()
        {
            if (_root == null)
                return;
            Object.Destroy(_root);
            _root = null;
            _onClose?.Invoke();
        }

        void Build(Transform canvasRoot, Font font, GameState state, System.Func<string, bool> onDispatch, System.Action onClose)
        {
            _state = state;
            _font = font;
            _onDispatch = onDispatch;
            _onClose = onClose;

            var root = MinigameUi.Stretch(canvasRoot, "Farming");
            root.gameObject.AddComponent<Image>().color = MinigameUi.Dim;
            root.gameObject.AddComponent<Button>().onClick.AddListener(Close);   // 바깥 누르면 닫기
            _root = root.gameObject;

            var win = MinigameUi.CenterWindow(root, "Window", W, H);
            win.parent.gameObject.AddComponent<Button>();   // 창 안 클릭은 막는다
            float innerW = W - 6f;

            var title = MinigameUi.Label(win, "Title", _font, 30, MinigameUi.Ink, TextAnchor.MiddleLeft, 32f, 14f, 400f, 48f);
            title.text = "몬스터 파밍";
            var clock = MinigameUi.Label(win, "Clock", _font, 20, MinigameUi.Muted, TextAnchor.MiddleRight, innerW - 90f - 300f, 14f, 300f, 48f);
            clock.text = $"지금 {GameClock.Format(state.clockMinutes)}";
            MinigameUi.TextButton(win, "Close", _font, "X", 24, innerW - 72f, 16f, 44f, 44f, Close);
            MinigameUi.Box(win, "Line", 24f, 72f, innerW - 48f, 2f, new Color(MinigameUi.Border.r, MinigameUi.Border.g, MinigameUi.Border.b, 0.7f));

            var rules = MinigameUi.Label(win, "Rules", _font, 19, MinigameUi.Muted, TextAnchor.UpperLeft, 36f, 88f, innerW - 72f, 60f);
            rules.text = $"하루 1마리 · 출발 {GameClock.Format(FarmingService.DepartFromMinute)}~{GameClock.Format(FarmingService.DepartUntilMinute)} · "
                + $"귀환 {GameClock.Format(FarmingService.ReturnMinute)}\n"
                + $"성공 {FarmingService.SuccessPercent}% → {FarmingService.SuccessSol}솔 + 음식 1~2개 · 실패하면 빈손이지만 반드시 살아 돌아옵니다";

            bool canGo = FarmingService.CanDispatchNow(state, out string reason);
            var status = MinigameUi.Label(win, "Status", _font, 22, canGo ? MinigameUi.Accent : MinigameUi.Danger, TextAnchor.MiddleLeft,
                36f, 150f, innerW - 72f, 36f);
            status.text = canGo ? "보낼 몬스터를 고르세요" : reason;

            // 몬스터 목록 (3열)
            float gridX = 36f;
            float gridY = 200f;
            float cellW = (innerW - 72f - 12f * (Columns - 1)) / Columns;
            for (int i = 0; i < state.monsters.Count; i++)
            {
                var m = state.monsters[i];
                if (m == null)
                    continue;
                int col = i % Columns;
                int row = i / Columns;
                bool away = FarmingService.IsAway(state, m);
                var def = GameDefs.GetMonster(m.speciesId);
                string species = def != null ? def.DisplayName : m.speciesId;
                string label = away ? $"{m.name}  <size=16>원정 중</size>" : $"{m.name}  <size=16>{species} · Lv.{m.bondLevel}</size>";
                string id = m.id;
                var button = MinigameUi.TextButton(win, "Monster" + i, _font, label, 21,
                    gridX + col * (cellW + 12f), gridY + row * RowH, cellW, RowH - 8f, () => ShowConfirm(id), out var inner, out var text);
                button.interactable = canGo && !away;
                inner.color = button.interactable ? MinigameUi.FillLight : MinigameUi.Fill;
                if (!button.interactable)
                    text.color = MinigameUi.Muted;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 14;
                text.resizeTextMaxSize = 21;
            }

            var note = MinigameUi.Label(win, "Note", _font, 18, MinigameUi.Muted, TextAnchor.MiddleLeft, 36f, H - 6f - 70f, innerW - 72f, 50f);
            note.text = "원정 중인 몬스터는 방어전에 참여하지 않고, 교감 · 판매 · 추방할 수 없습니다.";
        }

        void ShowConfirm(string monsterId)
        {
            if (_root == null || _confirm != null)
                return;
            var m = _state.FindMonster(monsterId);
            if (m == null)
                return;

            var dim = MinigameUi.Stretch(_root.transform, "Confirm");
            dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f);
            _confirm = dim.gameObject;

            bool alone = _state.monsters.Count <= 1;
            var box = MinigameUi.CenterWindow(dim, "Box", 660f, alone ? 360f : 310f);
            var title = MinigameUi.Label(box, "Title", _font, 28, MinigameUi.Ink, TextAnchor.MiddleCenter, 0f, 28f, 654f, 44f);
            title.text = $"{Josa.Eul(m.name)} 파밍에 보낼까요?";
            var body = MinigameUi.Label(box, "Body", _font, 20, MinigameUi.Muted, TextAnchor.UpperCenter, 24f, 88f, 606f, alone ? 120f : 80f);
            body.text = $"오늘 {GameClock.Format(FarmingService.ReturnMinute)}에 돌아옵니다.\n그동안 용사가 쳐들어오면 이 몬스터는 싸우지 않습니다.";
            if (alone)
                body.text += "\n<color=#E6614D>던전에 남는 몬스터가 없습니다.</color>";
            float y = alone ? 270f : 220f;
            MinigameUi.TextButton(box, "Send", _font, "보내기", 24, 107f, y, 200f, 62f, () => Send(monsterId));
            MinigameUi.TextButton(box, "Cancel", _font, "취소", 24, 347f, y, 200f, 62f, HideConfirm);
        }

        void HideConfirm()
        {
            if (_confirm == null)
                return;
            Object.Destroy(_confirm);
            _confirm = null;
        }

        void Send(string monsterId)
        {
            HideConfirm();
            if (_onDispatch != null && _onDispatch(monsterId))
                Close();
        }
    }

    /// <summary>파밍 귀환 결과 창 (§7 결과 화면): 솔 · 음식 · 보관 초과분 변환 솔, 확인.</summary>
    public sealed class FarmingResultView
    {
        GameObject _root;
        System.Action _onClose;

        public bool IsOpen => _root != null;

        public static FarmingResultView Show(Transform canvasRoot, Font font, FarmingService.Result result, System.Action onClose)
        {
            var v = new FarmingResultView();
            v.Build(canvasRoot, font != null ? font : PackAssets.KoreanFont(), result, onClose);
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

        void Build(Transform canvasRoot, Font font, FarmingService.Result result, System.Action onClose)
        {
            _onClose = onClose;
            var root = MinigameUi.Stretch(canvasRoot, "FarmingResult");
            root.gameObject.AddComponent<Image>().color = MinigameUi.Dim;
            _root = root.gameObject;

            int foodCount = result.Foods.Count + result.Overflow.Count;
            float h = result.Success ? (foodCount > 0 ? 470f : 330f) : 300f;
            if (result.Overflow.Count > 0)
                h += 40f;
            var box = MinigameUi.CenterWindow(root, "Box", 700f, h);
            float w = 694f;

            var title = MinigameUi.Label(box, "Title", font, 32, result.Success ? MinigameUi.Accent : MinigameUi.Danger,
                TextAnchor.MiddleCenter, 0f, 26f, w, 48f);
            title.text = result.Success ? "파밍 성공!" : "파밍 실패";
            var who = MinigameUi.Label(box, "Who", font, 21, MinigameUi.Ink, TextAnchor.MiddleCenter, 0f, 80f, w, 34f);
            who.text = $"{Josa.Ga(result.MonsterName)} 무사히 돌아왔습니다";

            float y = 128f;
            if (!result.Success)
            {
                var none = MinigameUi.Label(box, "None", font, 22, MinigameUi.Muted, TextAnchor.MiddleCenter, 0f, y, w, 40f);
                none.text = "아무것도 얻지 못했습니다";
                y += 60f;
            }
            else
            {
                var sol = MinigameUi.Label(box, "Sol", font, 34, MinigameUi.Accent, TextAnchor.MiddleCenter, 0f, y, w, 48f);
                sol.text = $"+{result.Sol}솔";
                y += 60f;

                if (foodCount > 0)
                {
                    float itemW = 150f;
                    float startX = (w - itemW * foodCount) * 0.5f;
                    int k = 0;
                    for (int i = 0; i < result.Foods.Count; i++, k++)
                        FoodItem(box, font, result.Foods[i], startX + k * itemW, y, itemW, false);
                    for (int i = 0; i < result.Overflow.Count; i++, k++)
                        FoodItem(box, font, result.Overflow[i], startX + k * itemW, y, itemW, true);
                    y += 150f;
                }

                if (result.Overflow.Count > 0)
                {
                    var over = MinigameUi.Label(box, "Overflow", font, 18, MinigameUi.Muted, TextAnchor.MiddleCenter, 20f, y, w - 40f, 34f);
                    over.text = $"음식 보관함이 가득 차 {result.Overflow.Count}개를 솔로 바꿨습니다 (+{result.OverflowSol}솔)";
                    y += 40f;
                }
            }

            MinigameUi.TextButton(box, "Ok", font, "확인", 26, (w - 200f) * 0.5f, h - 6f - 30f - 62f, 200f, 62f, Close);
        }

        static void FoodItem(RectTransform parent, Font font, string foodId, float x, float y, float w, bool overflow)
        {
            var food = FoodCatalog.Get(foodId);
            var icon = MinigameUi.Box(parent, "Food_" + foodId, x + (w - 96f) * 0.5f, y, 96f, 96f, overflow ? new Color(1f, 1f, 1f, 0.4f) : Color.white);
            icon.sprite = FoodCatalog.Icon(foodId);
            icon.preserveAspect = true;
            if (icon.sprite == null)
                icon.color = MinigameUi.FillLight;
            var name = MinigameUi.Label(parent, "FoodName_" + foodId, font, 17, overflow ? MinigameUi.Muted : MinigameUi.Ink, TextAnchor.MiddleCenter,
                x, y + 100f, w, 30f);
            name.text = food != null ? food.DisplayName + (overflow ? " (솔)" : string.Empty) : foodId;
        }
    }
}
