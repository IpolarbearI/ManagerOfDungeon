using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 전략 해금 팝업 (교감 화면용, 2026-12-02). GameHud.ShowStrategyUnlock과 같은 Unlock 아트 · 글자 배치.
    /// 교감에서 유대감 레벨이 올라 전략이 열리면 생활 화면으로 돌아가지 않고 그 자리에서 띄운다.
    /// 여러 개가 열리면 차례로 하나씩, 화면 아무 곳이나 누르면 다음 것(마지막이면 닫힘).
    /// </summary>
    public sealed class StrategyUnlockPopup
    {
        const float ArtWidth = 2191f;
        const float Scale = 1920f / ArtWidth;
        static readonly Color Cream = new Color(1f, 0.878f, 0.588f, 1f);
        static readonly Color Dim = new Color(0f, 0f, 0f, 0.55f);

        readonly Queue<KeyValuePair<StrategyInfo, string>> _queue = new Queue<KeyValuePair<StrategyInfo, string>>();
        GameObject _root;
        Text _who;
        Text _name;
        Text _desc;
        System.Action _onAllClosed;

        public bool IsOpen => _root != null;

        /// <summary>해금된 전략을 차례로 보여 준다. 모두 닫히면 onAllClosed.</summary>
        public void Show(Transform canvasRoot, Font font, IList<StrategyInfo> unlocked, string monsterName, System.Action onAllClosed)
        {
            if (unlocked == null || unlocked.Count == 0 || canvasRoot == null)
            {
                onAllClosed?.Invoke();
                return;
            }
            for (int i = 0; i < unlocked.Count; i++)
            {
                if (unlocked[i] != null)
                    _queue.Enqueue(new KeyValuePair<StrategyInfo, string>(unlocked[i], monsterName));
            }
            _onAllClosed = onAllClosed;
            if (_root == null)
                Build(canvasRoot, font);
            ShowNext();
        }

        void ShowNext()
        {
            if (_queue.Count == 0)
            {
                if (_root != null)
                    Object.Destroy(_root);
                _root = null;
                var done = _onAllClosed;
                _onAllClosed = null;
                done?.Invoke();
                return;
            }

            var next = _queue.Dequeue();
            _who.text = $"{next.Value} · 새 전략 해금";
            _name.text = next.Key.Name;
            _desc.text = next.Key.Description;
            _root.transform.SetAsLastSibling();
        }

        void Build(Transform canvasRoot, Font font)
        {
            if (font == null)
                font = PackAssets.KoreanFont();

            _root = new GameObject("StrategyUnlock", typeof(RectTransform));
            _root.transform.SetParent(canvasRoot, false);
            var rect = (RectTransform)_root.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var dim = _root.AddComponent<Image>();
            dim.color = Dim;
            var button = _root.AddComponent<Button>();
            button.targetGraphic = dim;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(ShowNext);

            var art = Rect(_root.transform, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(526f, 541f));
            art.localScale = new Vector3(Scale, Scale, 1f);
            var artImage = art.gameObject.AddComponent<Image>();
            artImage.sprite = PackAssets.TitleSprite(PackAssets.UiUnlockPanel);
            artImage.raycastTarget = false;
            if (artImage.sprite == null)
                artImage.color = new Color(0.16f, 0.12f, 0.1f, 0.95f);

            // Unlock 아트(526×541) 안 글자 자리 — GameHud와 같은 값
            _who = Line(art, "Who", 196f, 224f, 20, font, Cream);
            _name = Line(art, "Name", 244f, 328f, 68, PackAssets.BoldFont() ?? font, Cream);
            _desc = Line(art, "Desc", 438f, 498f, 20, font, Cream);
            _desc.horizontalOverflow = HorizontalWrapMode.Wrap;
            _desc.rectTransform.sizeDelta = new Vector2(500f, 60f);
            _desc.lineSpacing = 1.15f;
            var hint = Line(art, "Hint", 512f, 540f, 20, font, new Color(Cream.r, Cream.g, Cream.b, 0.7f));
            hint.text = "(아무 곳이나 클릭)";
        }

        static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>아트 안 한 줄(가운데 정렬). y0~y1은 아트 좌상단 기준 픽셀.</summary>
        static Text Line(RectTransform art, string name, float y0, float y1, int size, Font font, Color color)
        {
            var rt = Rect(art, name, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -(y0 + y1) * 0.5f), new Vector2(900f, y1 - y0));
            var text = rt.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }
}
