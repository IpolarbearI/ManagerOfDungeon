using UnityEngine;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 저장 슬롯 1~3 선택 창 (17장). 메인 메뉴(새 게임 · 이어하기)와 ESC(저장하기 · 불러오기)가 함께 쓴다.
    /// - 새 게임: 빈 슬롯은 바로, 점유 슬롯은 '덮어쓸까요?' 확인 후 시작.
    /// - 이어하기 · 불러오기: 빈 슬롯/깨진 슬롯은 고를 수 없다.
    /// - 저장하기: 점유 슬롯이 지금 판의 슬롯이 아니면 확인 후 덮어쓴다.
    /// 화면은 코드로 만들고 닫으면 지운다. 게임 시간이 멈춰 있어도(timeScale 0) 동작한다.
    /// </summary>
    public sealed class SaveSlotPicker
    {
        public enum Mode
        {
            NewGame,
            Continue,
            Save,
            Load
        }

        static readonly Color Dim = new Color(0f, 0f, 0f, 0.6f);
        static readonly Color Panel = new Color(0.17f, 0.13f, 0.11f, 0.97f);
        static readonly Color Border = new Color(187f / 255f, 125f / 255f, 72f / 255f, 1f);
        static readonly Color Cream = new Color(0.96f, 0.91f, 0.8f, 1f);
        static readonly Color Muted = new Color(0.7f, 0.65f, 0.58f, 1f);
        static readonly Color SlotColor = new Color(0.27f, 0.21f, 0.17f, 1f);
        static readonly Color SlotActive = new Color(0.42f, 0.29f, 0.18f, 1f);

        GameObject _root;
        Font _font;
        Mode _mode;
        int _activeSlot;
        System.Action<int> _onPick;
        System.Action _onCancel;
        GameObject _confirm;
        int _pending;

        public bool IsOpen => _root != null;

        public static SaveSlotPicker Show(Transform canvasRoot, Font font, Mode mode, int activeSlot, System.Action<int> onPick, System.Action onCancel = null)
        {
            var picker = new SaveSlotPicker();
            picker.Build(canvasRoot, font, mode, activeSlot, onPick, onCancel);
            return picker;
        }

        public void Close()
        {
            if (_root != null)
                Object.Destroy(_root);
            _root = null;
        }

        void Build(Transform canvasRoot, Font font, Mode mode, int activeSlot, System.Action<int> onPick, System.Action onCancel)
        {
            _font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _mode = mode;
            _activeSlot = activeSlot;
            _onPick = onPick;
            _onCancel = onCancel;

            var root = MakeRect("SaveSlotPicker", canvasRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            root.gameObject.AddComponent<Image>().color = Dim;
            _root = root.gameObject;

            var border = MakeRect("Border", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 560f));
            border.gameObject.AddComponent<Image>().color = Border;
            var window = MakeRect("Window", border, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(848f, 548f));
            window.gameObject.AddComponent<Image>().color = Panel;

            Label(window, "Title", Title(mode), 34, new Vector2(0f, 228f), new Vector2(780f, 56f), Cream, TextAnchor.MiddleCenter);

            for (int i = 0; i < SaveService.SlotCount; i++)
            {
                int slot = SaveService.FirstSlot + i;
                BuildSlot(window, slot, new Vector2(0f, 110f - i * 104f));
            }

            MakeButton(window, "Cancel", "닫기", new Vector2(0f, -236f), new Vector2(200f, 50f), () =>
            {
                Close();
                _onCancel?.Invoke();
            });

            _root.transform.SetAsLastSibling();
        }

        void BuildSlot(RectTransform window, int slot, Vector2 position)
        {
            var info = SaveService.Peek(slot);
            bool selectable = CanPick(info);

            var rect = MakeRect("Slot" + slot, window, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(760f, 92f));
            var image = rect.gameObject.AddComponent<Image>();
            image.color = slot == _activeSlot && (_mode == Mode.Save || _mode == Mode.Load) ? SlotActive : SlotColor;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.interactable = selectable;
            button.onClick.AddListener(() => OnSlot(slot, info));

            string head = $"슬롯 {slot}" + (slot == _activeSlot && (_mode == Mode.Save || _mode == Mode.Load) ? " · 진행 중" : string.Empty);
            Label(rect, "Head", head, 22, new Vector2(-250f, 18f), new Vector2(240f, 36f), Cream, TextAnchor.MiddleLeft);
            Label(rect, "Body", Describe(info), 18, new Vector2(100f, -16f), new Vector2(540f, 36f), selectable ? Cream : Muted, TextAnchor.MiddleLeft);
            Label(rect, "When", info.Exists && !info.Broken ? info.SavedAt : string.Empty, 16, new Vector2(270f, 18f), new Vector2(180f, 30f), Muted, TextAnchor.MiddleRight);
        }

        bool CanPick(SaveSlotInfo info)
        {
            switch (_mode)
            {
                case Mode.Continue:
                case Mode.Load:
                    return info.Exists && !info.Broken;
                default:
                    return true;
            }
        }

        void OnSlot(int slot, SaveSlotInfo info)
        {
            bool overwrite = info.Exists && (_mode == Mode.NewGame || (_mode == Mode.Save && slot != _activeSlot));
            if (!overwrite)
            {
                Pick(slot);
                return;
            }

            _pending = slot;
            ShowConfirm($"슬롯 {slot}의 저장을 덮어쓸까요? 되돌릴 수 없습니다.");
        }

        void ShowConfirm(string text)
        {
            if (_confirm != null)
                Object.Destroy(_confirm);

            var window = _root.transform.Find("Border/Window") as RectTransform;
            var box = MakeRect("Confirm", window, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 200f));
            box.gameObject.AddComponent<Image>().color = Border;
            var inner = MakeRect("Inner", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(608f, 188f));
            inner.gameObject.AddComponent<Image>().color = Panel;
            Label(inner, "Text", text, 20, new Vector2(0f, 40f), new Vector2(560f, 60f), Cream, TextAnchor.MiddleCenter);
            MakeButton(inner, "Yes", "덮어쓰기", new Vector2(-110f, -48f), new Vector2(180f, 50f), () => Pick(_pending));
            MakeButton(inner, "No", "취소", new Vector2(110f, -48f), new Vector2(180f, 50f), () =>
            {
                Object.Destroy(_confirm);
                _confirm = null;
            });
            _confirm = box.gameObject;
        }

        void Pick(int slot)
        {
            var callback = _onPick;
            Close();
            callback?.Invoke(slot);
        }

        static string Title(Mode mode)
        {
            switch (mode)
            {
                case Mode.NewGame: return "새 게임을 시작할 슬롯";
                case Mode.Continue: return "이어할 게임";
                case Mode.Save: return "저장하기";
                default: return "불러오기";
            }
        }

        static string Describe(SaveSlotInfo info)
        {
            if (!info.Exists)
                return "비어 있음";
            if (info.Broken)
                return "불러올 수 없는 저장입니다";

            string state = info.GameOver ? " · 게임 오버" : info.Endless ? " · 엔드리스" : string.Empty;
            return $"DAY {info.Day} {info.Clock} · 코인 {info.Coins} · {info.Sol}솔 · 몬스터 {info.Monsters}{state}";
        }

        // ───────── 작은 uGUI 도우미 ─────────

        static RectTransform MakeRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            if (anchorMin == Vector2.zero && anchorMax == Vector2.one)
            {
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }
            else
            {
                rect.anchoredPosition = position;
                rect.sizeDelta = size;
            }

            return rect;
        }

        Text Label(Transform parent, string name, string content, int size, Vector2 position, Vector2 box, Color color, TextAnchor anchor)
        {
            var rect = MakeRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, box);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = _font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        void MakeButton(Transform parent, string name, string label, Vector2 position, Vector2 size, UnityEngine.Events.UnityAction onClick)
        {
            var rect = MakeRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = Border;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);
            Label(rect, "Label", label, 20, Vector2.zero, size, new Color(0.15f, 0.1f, 0.07f, 1f), TextAnchor.MiddleCenter);
        }
    }
}
