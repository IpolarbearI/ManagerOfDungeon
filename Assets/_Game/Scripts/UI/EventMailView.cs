using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 상단 편지 아이콘을 누르면 아이콘 아래로 펼쳐지는 편지함 (2026-12-02, 명세 12.2 '알림 드롭다운').
    /// GameState.events(GameEventLog)를 최근 것부터 보여 준다.
    ///  - 상인 도착 편지: 상인이 아직 와 있으면 '만나기' → 상인 씬(수레 고르기)
    ///  - 고민 편지: 그 몬스터가 아직 고민 중이면 '교감' → 교감 화면
    /// 바깥을 누르거나 편지 아이콘을 다시 누르면 닫힌다. 연 순간 모든 편지를 읽음으로 바꾼다.
    /// </summary>
    public sealed class EventMailView
    {
        const int MaxRows = 8;
        const float PanelW = 640f;
        const float TitleH = 64f;
        const float RowH = 62f;
        const float Pad = 14f;

        static readonly Color Ink = new Color(1f, 224f / 255f, 150f / 255f, 1f);
        static readonly Color Muted = new Color(0.69f, 0.6f, 0.42f, 1f);
        static readonly Color Border = new Color(0.62f, 0.38f, 0.2f, 1f);
        static readonly Color Fill = new Color(0.2f, 0.15f, 0.13f, 0.97f);
        static readonly Color RowFill = new Color(1f, 224f / 255f, 150f / 255f, 0.06f);
        static readonly Color RowHover = new Color(1f, 224f / 255f, 150f / 255f, 0.18f);
        static readonly Color NewDot = new Color(0.95f, 0.45f, 0.35f, 1f);

        GameObject _root;
        Font _font;
        System.Action _onClose;

        public bool IsOpen => _root != null;

        /// <param name="anchor">편지함 왼쪽 위 (캔버스 왼쪽 위 기준, 1920×1080 기준 좌표)</param>
        /// <param name="actionLabel">편지별 버튼 글자('만나기' 등). 빈 문자열이면 버튼 없음.</param>
        /// <param name="onAction">버튼을 누르면: 편지함을 닫은 뒤 부른다.</param>
        public static EventMailView Show(Transform canvasRoot, Font font, GameState state, Vector2 anchor,
            System.Func<GameEventEntry, string> actionLabel, System.Action<GameEventEntry> onAction, System.Action onClose)
        {
            var v = new EventMailView();
            v.Build(canvasRoot, font, state, anchor, actionLabel, onAction, onClose);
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

        void Build(Transform canvasRoot, Font font, GameState state, Vector2 anchor,
            System.Func<GameEventEntry, string> actionLabel, System.Action<GameEventEntry> onAction, System.Action onClose)
        {
            _font = font != null ? font : PackAssets.KoreanFont();
            _onClose = onClose;

            // 바깥 클릭 = 닫기 (투명 판)
            var root = new GameObject("EventMail", typeof(RectTransform));
            root.transform.SetParent(canvasRoot, false);
            var rootRect = (RectTransform)root.transform;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            var blocker = root.AddComponent<Image>();
            blocker.color = new Color(0f, 0f, 0f, 0.001f);
            root.AddComponent<Button>().onClick.AddListener(Close);
            _root = root;

            // 최근 것부터
            var rows = new List<GameEventEntry>();
            if (state != null && state.events != null)
            {
                for (int i = state.events.Count - 1; i >= 0 && rows.Count < MaxRows; i--)
                {
                    if (state.events[i] != null)
                        rows.Add(state.events[i]);
                }
            }

            int shown = Mathf.Max(1, rows.Count);
            float panelH = TitleH + shown * RowH + Pad * 2f;

            // 테두리 + 속
            var border = Rect(root.transform, "Panel", anchor.x, anchor.y, PanelW, panelH);
            var borderImage = border.gameObject.AddComponent<Image>();
            borderImage.color = Border;
            var inner = Rect(border, "Inner", 3f, 3f, PanelW - 6f, panelH - 6f);
            inner.gameObject.AddComponent<Image>().color = Fill;

            var title = Label(inner, "Title", 28, Ink, TextAnchor.MiddleLeft, Pad + 6f, 8f, 300f, TitleH - 12f);
            title.text = "편지함";
            int unread = GameEventLog.UnreadCount(state);
            var count = Label(inner, "Count", 20, Muted, TextAnchor.MiddleRight, PanelW - 340f, 8f, 300f, TitleH - 12f);
            count.text = unread > 0 ? $"새 편지 {unread}" : string.Empty;
            var line = Rect(inner, "Line", Pad, TitleH - 2f, PanelW - 6f - Pad * 2f, 2f);
            line.gameObject.AddComponent<Image>().color = new Color(Border.r, Border.g, Border.b, 0.7f);

            if (rows.Count == 0)
            {
                var empty = Label(inner, "Empty", 22, Muted, TextAnchor.MiddleCenter, Pad, TitleH + Pad, PanelW - 6f - Pad * 2f, RowH);
                empty.text = "아직 온 편지가 없습니다.";
            }

            for (int i = 0; i < rows.Count; i++)
            {
                var entry = rows[i];
                float y = TitleH + Pad + i * RowH;
                var row = Rect(inner, "Row" + i, Pad, y, PanelW - 6f - Pad * 2f, RowH - 6f);
                var rowImage = row.gameObject.AddComponent<Image>();
                rowImage.color = RowFill;
                rowImage.raycastTarget = false;

                float textLeft = 14f;
                if (!entry.read)
                {
                    var dot = Rect(row, "New", 10f, (RowH - 6f) * 0.5f - 5f, 10f, 10f);
                    var dotImage = dot.gameObject.AddComponent<Image>();
                    dotImage.color = NewDot;
                    dotImage.raycastTarget = false;
                    textLeft = 28f;
                }

                string action = actionLabel != null ? actionLabel(entry) : string.Empty;
                bool actionable = !string.IsNullOrEmpty(action);
                float rowW = PanelW - 6f - Pad * 2f;
                float buttonW = actionable ? 104f : 0f;

                var stamp = Label(row, "Stamp", 17, Muted, TextAnchor.MiddleLeft, textLeft, 0f, 118f, RowH - 6f);
                stamp.text = GameEventLog.Stamp(entry);
                var text = Label(row, "Text", 21, actionable || !entry.read ? Ink : Muted, TextAnchor.MiddleLeft,
                    textLeft + 120f, 0f, rowW - textLeft - 120f - buttonW - 10f, RowH - 6f);
                text.text = entry.text;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 14;
                text.resizeTextMaxSize = 21;

                if (actionable)
                {
                    var target = entry;
                    var btn = Rect(row, "Action", rowW - buttonW - 6f, 8f, buttonW, RowH - 22f);
                    var btnImage = btn.gameObject.AddComponent<Image>();
                    btnImage.color = Border;
                    var btnInner = Rect(btn, "Inner", 2f, 2f, buttonW - 4f, RowH - 26f);
                    var innerImage = btnInner.gameObject.AddComponent<Image>();
                    innerImage.color = Fill;
                    innerImage.raycastTarget = false;
                    var btnText = Label(btn, "Label", 20, Ink, TextAnchor.MiddleCenter, 0f, 0f, buttonW, RowH - 22f);
                    btnText.text = action;

                    // 줄 전체도 누를 수 있다
                    rowImage.raycastTarget = true;
                    rowImage.color = Color.white;   // 색은 버튼 색(아래)이 정한다
                    var rowButton = row.gameObject.AddComponent<Button>();
                    rowButton.targetGraphic = rowImage;
                    var colors = rowButton.colors;
                    colors.normalColor = RowFill;
                    colors.highlightedColor = RowHover;
                    colors.pressedColor = RowHover;
                    colors.selectedColor = RowFill;
                    colors.colorMultiplier = 1f;
                    colors.fadeDuration = 0.05f;
                    rowButton.colors = colors;
                    UnityEngine.Events.UnityAction act = () =>
                    {
                        Close();
                        onAction?.Invoke(target);
                    };
                    rowButton.onClick.AddListener(act);
                    btn.gameObject.AddComponent<Button>().onClick.AddListener(act);
                }
            }

            GameEventLog.MarkAllRead(state);
            _root.transform.SetAsLastSibling();
        }

        // ───────── uGUI 도우미 (부모 왼쪽 위 기준 좌표) ─────────

        static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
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

        Text Label(Transform parent, string name, int size, Color color, TextAnchor anchor, float x, float y, float w, float h)
        {
            var rect = Rect(parent, name, x, y, w, h);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }
    }
}
