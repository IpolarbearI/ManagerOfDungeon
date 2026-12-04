using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 운영 기록 창 안의 표 (2026-12-04, 12-05 원래 표 모양으로): 날짜 · 이벤트 · 획득 솔 · 손실 솔 4칸.
    /// 기존 표 아트(Frame 79, 예시 글자가 그려진 7칸)는 숨기고, 거기서 잘라 글자를 지운 칸 그림으로 같은 모양을 다시 그린다.
    /// 날짜 칸 = 작은 네모 + 날짜 칸(log_date_cell.png 175×40 그대로), 나머지 = log_cell.png 9-slice.
    /// 기록이 없어도 빈 칸 9줄은 항상 보인다(원래 표처럼). 최신 기록이 맨 위, 9줄을 넘으면 스크롤.
    /// 좌표: 표 노드(LogPanel/Window/Table, 1604×502) 왼쪽 위 기준 px. 스크롤바는 창 좌표(보관함과 같은 아트 · 같은 이동 범위).
    /// </summary>
    public sealed class OpsLogView
    {
        const float TableW = 1604f;
        const float HeaderH = 44f;
        const float ViewTop = 49f;    // 원래 표의 첫 줄 위치
        const float VisibleRows = 9f;
        const float Pitch = 49f;      // 원래 표의 줄 간격
        const float ViewH = VisibleRows * Pitch;
        const float CellH = 40f;
        const float DateTextX = 44f;  // 날짜 칸 안에서 작은 네모 다음

        // 칸: (x, 폭) — 원래 표의 왼쪽 끝(12) · 오른쪽 끝(1599) · 칸 사이 7px 그대로, 4칸으로 나눔
        static readonly Vector2 ColDate = new Vector2(12f, 175f);
        static readonly Vector2 ColEvent = new Vector2(195f, 556f);
        static readonly Vector2 ColGain = new Vector2(758f, 417f);
        static readonly Vector2 ColLoss = new Vector2(1182f, 417f);

        // 스크롤바 (창 좌표, 보관함과 같은 아트)
        const float ThumbTop = -130f;
        const float ThumbTravel = 308f;

        static readonly Color Cream = new Color(1f, 0.878f, 0.588f, 1f);
        static readonly Color Loss = new Color(0.95f, 0.38f, 0.32f, 1f);
        static readonly Color Muted = new Color(0.69f, 0.6f, 0.42f, 1f);

        Transform _window;
        RectTransform _table;
        Font _font;
        ScrollRect _scroll;
        RectTransform _content;
        RectTransform _thumb;
        Text _empty;
        readonly List<GameObject> _rows = new List<GameObject>();

        public void Show(Transform window, Font font, GameState state)
        {
            if (window == null)
                return;
            if (_window != window || _scroll == null)
            {
                _window = window;
                _font = font;
                Build();
            }
            Fill(state);
        }

        // ───────────── 구성 ─────────────

        void Build()
        {
            _table = _window.Find("Table") as RectTransform;
            if (_table == null)
                return;

            var old = _table.Find("OpsLog");
            if (old != null)
                Object.Destroy(old.gameObject);
            var root = Place("OpsLog", _table, 0f, 0f, TableW, 502f);

            // 머리글
            Header(root, "날짜", ColDate);
            Header(root, "이벤트", ColEvent);
            Header(root, "획득 솔", ColGain);
            Header(root, "손실 솔", ColLoss);

            // 목록 (스크롤)
            var viewport = Place("Viewport", root, 0f, ViewTop, TableW, ViewH);
            var vpImage = viewport.gameObject.AddComponent<Image>();
            // 휠 스크롤용 투명 판. 알파 0이면 'Cull Transparent Mesh' 때문에 그려지지 않아 레이캐스트도 안 맞으므로 컬링을 끈다
            vpImage.color = new Color(0f, 0f, 0f, 0f);
            vpImage.raycastTarget = true;
            var vpRenderer = viewport.GetComponent<CanvasRenderer>();
            if (vpRenderer != null)
                vpRenderer.cullTransparentMesh = false;
            viewport.gameObject.AddComponent<RectMask2D>();

            var go = new GameObject("Content", typeof(RectTransform));
            go.transform.SetParent(viewport, false);
            _content = (RectTransform)go.transform;
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = Vector2.zero;

            _scroll = viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = viewport;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.inertia = false;
            _scroll.scrollSensitivity = 40f;
            _scroll.onValueChanged.AddListener(v => UpdateThumb(v.y));

            _empty = Label(Place("Empty", root, ColEvent.x + 20f, ViewTop, ColEvent.y - 40f, CellH), 22, TextAnchor.MiddleLeft, Muted);
            _empty.text = "아직 기록이 없습니다";

            // 스크롤바: 트랙 클릭 · 손잡이 끌기
            // 창 어디서든 휠을 굴리면 표가 스크롤되게 (칸 · 글자는 레이캐스트를 받지 않아 창까지 올라온다)
            var windowImage = _window.GetComponent<Image>();
            if (windowImage != null)
                windowImage.raycastTarget = true;
            var wheel = _window.GetComponent<OpsLogWheel>() ?? _window.gameObject.AddComponent<OpsLogWheel>();
            wheel.Bind(this);

            var track = _window.Find("Scroll");
            _thumb = _window.Find("Thumb") as RectTransform;
            if (track != null)
            {
                var img = track.GetComponent<Image>();
                if (img != null)
                    img.raycastTarget = true;
                var handler = track.GetComponent<OpsLogScrollTrack>() ?? track.gameObject.AddComponent<OpsLogScrollTrack>();
                handler.Bind(this);
            }
            if (_thumb != null)
            {
                _thumb.SetAsLastSibling();
                var img = _thumb.GetComponent<Image>();
                if (img != null)
                    img.raycastTarget = true;
                var drag = _thumb.GetComponent<OpsLogScrollThumb>() ?? _thumb.gameObject.AddComponent<OpsLogScrollThumb>();
                drag.Bind(this);
            }
        }

        void Header(RectTransform root, string text, Vector2 col)
        {
            var label = Label(Place("Head_" + text, root, col.x, 0f, col.y, HeaderH), 28, TextAnchor.MiddleLeft, Cream);
            var bold = PackAssets.BoldFont();
            if (bold != null)
                label.font = bold;
            label.text = text;
        }

        // ───────────── 목록 ─────────────

        void Fill(GameState state)
        {
            if (_content == null)
                return;

            // 예시 글자가 그려진 옛 표 아트는 감춘다(칸은 직접 그림)
            var tableImage = _table != null ? _table.GetComponent<Image>() : null;
            if (tableImage != null)
                tableImage.enabled = false;

            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i] != null)
                    Object.Destroy(_rows[i]);
            }
            _rows.Clear();

            var list = state != null && state.opsLog != null ? state.opsLog : new List<OpsLogEntry>();
            int n = 0;
            for (int i = list.Count - 1; i >= 0; i--)   // 최신이 위
            {
                var e = list[i];
                if (e == null)
                    continue;
                _rows.Add(BuildRow(e, n));
                n++;
            }
            // 원래 표처럼 빈 칸 줄을 채워 9줄은 항상 보이게
            for (int i = n; i < VisibleRows; i++)
                _rows.Add(BuildRow(null, i));

            _content.sizeDelta = new Vector2(0f, Mathf.Max(ViewH, n * Pitch));
            _empty.gameObject.SetActive(n == 0);
            _scroll.verticalNormalizedPosition = 1f;
            UpdateThumb(1f);
        }

        GameObject BuildRow(OpsLogEntry e, int index)
        {
            var row = Place("Row" + index, _content, 0f, index * Pitch, TableW, CellH);
            DateCell(row, e != null ? $"DAY {e.day:00}" : string.Empty);
            Cell(row, ColEvent, e != null ? OpsLog.KindLabel(e) : string.Empty, Cream);
            Cell(row, ColGain, e == null ? string.Empty : e.gained > 0 ? $"$ {e.gained}" : "-", Cream);
            Cell(row, ColLoss, e == null ? string.Empty : e.lost > 0 ? $"$ {e.lost}" : "-", e != null && e.lost > 0 ? Loss : Cream);
            return row.gameObject;
        }

        void DateCell(RectTransform row, string text)
        {
            var sprite = PackAssets.LogDateCell();
            if (sprite == null)
            {
                Cell(row, ColDate, text, Cream);
                return;
            }
            var cell = Place("Cell", row, ColDate.x, 0f, ColDate.y, CellH);
            var image = cell.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            var label = Label(Place("Text", cell, DateTextX, 0f, ColDate.y - DateTextX - 8f, CellH), 20, TextAnchor.MiddleLeft, Cream);
            label.text = text;
        }

        void Cell(RectTransform row, Vector2 col, string text, Color color)
        {
            var cell = Place("Cell", row, col.x, 0f, col.y, CellH);
            var image = cell.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            var sprite = PackAssets.LogCell();
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = Image.Type.Sliced;
            }
            else
            {
                image.color = new Color(0.21f, 0.15f, 0.12f, 1f);
            }
            var label = Label(Place("Text", cell, 14f, 0f, col.y - 28f, CellH), 20, TextAnchor.MiddleLeft, color);
            label.text = text;
        }

        // ───────────── 스크롤바 ─────────────

        void UpdateThumb(float v)
        {
            if (_thumb == null)
                return;
            float t = CanScroll ? 1f - Mathf.Clamp01(v) : 0f;
            var p = _thumb.anchoredPosition;
            _thumb.anchoredPosition = new Vector2(p.x, ThumbTop - t * ThumbTravel);
        }

        bool CanScroll => _scroll != null && _content != null && _content.sizeDelta.y > ViewH + 1f;

        internal void ScrollTo(float t)
        {
            if (!CanScroll)
                return;
            _scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(t);
        }

        internal float CurrentT => CanScroll ? 1f - Mathf.Clamp01(_scroll.verticalNormalizedPosition) : 0f;

        internal void Wheel(PointerEventData eventData)
        {
            if (_scroll != null && _scroll.isActiveAndEnabled)
                _scroll.OnScroll(eventData);
        }

        internal void DragThumb(float deltaYInCanvasUnits)
        {
            ScrollTo(CurrentT - deltaYInCanvasUnits / ThumbTravel);
        }

        // ───────────── 유틸 ─────────────

        Text Label(RectTransform rt, int size, TextAnchor anchor, Color color)
        {
            var text = rt.gameObject.AddComponent<Text>();
            text.font = _font != null ? _font : PackAssets.KoreanFont();
            text.fontSize = size;
            text.alignment = anchor;
            text.color = color;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = size;
            text.raycastTarget = false;
            return text;
        }

        static RectTransform Place(string name, Transform parent, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }
    }

    /// <summary>운영 기록 창 위에서 굴린 휠을 표 스크롤로 넘긴다.</summary>
    public sealed class OpsLogWheel : MonoBehaviour, IScrollHandler
    {
        OpsLogView _view;

        public void Bind(OpsLogView view) => _view = view;

        public void OnScroll(PointerEventData eventData)
        {
            _view?.Wheel(eventData);
        }
    }

    /// <summary>운영 기록 스크롤바 손잡이 끌기.</summary>
    public sealed class OpsLogScrollThumb : MonoBehaviour, IDragHandler, IBeginDragHandler
    {
        OpsLogView _view;
        Canvas _canvas;

        public void Bind(OpsLogView view) => _view = view;

        public void OnBeginDrag(PointerEventData eventData)
        {
            _canvas = GetComponentInParent<Canvas>();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_view == null)
                return;
            float scale = _canvas != null ? _canvas.scaleFactor : 1f;
            _view.DragThumb(eventData.delta.y / Mathf.Max(0.01f, scale));
        }
    }

    /// <summary>운영 기록 스크롤바 트랙 클릭: 누른 위치로 이동.</summary>
    public sealed class OpsLogScrollTrack : MonoBehaviour, IPointerDownHandler
    {
        const float TrackPadding = 20f;
        const float ThumbHeight = 76f;

        OpsLogView _view;

        public void Bind(OpsLogView view) => _view = view;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_view == null)
                return;
            var rt = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, eventData.position, eventData.pressEventCamera, out var local))
                return;
            // local.y: 피벗 기준. 위에서부터 거리로 바꾼다
            float fromTop = rt.rect.yMax - local.y;
            float usable = rt.rect.height - TrackPadding * 2f - ThumbHeight;
            float t = (fromTop - TrackPadding - ThumbHeight * 0.5f) / Mathf.Max(1f, usable);
            _view.ScrollTo(t);
        }
    }
}
