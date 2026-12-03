using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 상인 거래 창 (11.1 · 12.1): 수레 선택(몬스터 / 무기 / 방어구 / 음식 / 팔기) · 세부 목록 · 가격 · 체류 시간.
    /// 코드로 만든 uGUI. 열려 있는 동안 GameDirector가 게임 시간을 멈춘다(BalanceConfig.MerchantWindowPausesClock).
    /// </summary>
    public sealed class MerchantWindow
    {
        static readonly Color Dim = new Color(0f, 0f, 0f, 0.6f);
        static readonly Color Panel = new Color(0.17f, 0.13f, 0.11f, 0.97f);
        static readonly Color Border = new Color(187f / 255f, 125f / 255f, 72f / 255f, 1f);
        static readonly Color Cream = new Color(0.96f, 0.91f, 0.8f, 1f);
        static readonly Color Muted = new Color(0.7f, 0.65f, 0.58f, 1f);
        static readonly Color Row = new Color(0.27f, 0.21f, 0.17f, 1f);
        static readonly Color TabOn = new Color(0.55f, 0.37f, 0.22f, 1f);
        static readonly Color Danger = new Color(0.72f, 0.28f, 0.22f, 1f);

        const string TabMonster = "몬스터";
        const string TabWeapon = "무기";
        const string TabArmor = "방어구";
        const string TabFood = "음식";
        const string TabSell = "팔기";
        static readonly string[] Tabs = { TabMonster, TabWeapon, TabArmor, TabFood, TabSell };

        GameObject _root;
        Font _font;
        GameState _state;
        System.Action<string> _onMessage;
        System.Action _onClose;
        string _tab = TabMonster;
        Text _info;
        Text _status;
        RectTransform _content;
        readonly Dictionary<string, Image> _tabImages = new Dictionary<string, Image>();
        string _confirmEvict = string.Empty;
        bool _changed;
        string _initialTab = TabMonster;

        public bool IsOpen => _root != null;
        /// <summary>몬스터 수가 바뀌었는가(닫을 때 방을 다시 만든다).</summary>
        public bool Changed => _changed;

        public static MerchantWindow Show(Transform canvasRoot, Font font, GameState state, System.Action<string> onMessage, System.Action onClose)
        {
            var w = new MerchantWindow();
            w.Build(canvasRoot, font, state, onMessage, onClose);
            return w;
        }

        /// <summary>몬스터 구매창의 '몬스터 판매' 버튼: '팔기' 칸을 연 채로 띄운다(무기 칸도 여기서 볼 수 있다).</summary>
        public static MerchantWindow ShowSell(Transform canvasRoot, Font font, GameState state, System.Action<string> onMessage, System.Action onClose)
        {
            var w = new MerchantWindow();
            w._initialTab = TabSell;
            w.Build(canvasRoot, font, state, onMessage, onClose);
            return w;
        }

        public void Close()
        {
            if (_root == null)
                return;
            Object.Destroy(_root);
            _root = null;
            _onClose?.Invoke();
        }

        void Build(Transform canvasRoot, Font font, GameState state, System.Action<string> onMessage, System.Action onClose)
        {
            _font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _state = state;
            _onMessage = onMessage;
            _onClose = onClose;

            var root = MakeRect("MerchantWindow", canvasRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            root.gameObject.AddComponent<Image>().color = Dim;
            _root = root.gameObject;

            var border = MakeRect("Border", root, Center, Center, Vector2.zero, new Vector2(1100f, 700f));
            border.gameObject.AddComponent<Image>().color = Border;
            var window = MakeRect("Window", border, Center, Center, Vector2.zero, new Vector2(1088f, 688f));
            window.gameObject.AddComponent<Image>().color = Panel;

            Label(window, "Title", "떠돌이 상인", 34, new Vector2(-300f, 300f), new Vector2(420f, 56f), Cream, TextAnchor.MiddleLeft);
            _info = Label(window, "Info", string.Empty, 20, new Vector2(230f, 300f), new Vector2(560f, 40f), Cream, TextAnchor.MiddleRight);

            // 들여올 물건이 아예 없는 수레(방어구 · 음식)는 탭을 만들지 않는다
            var tabs = new List<string>();
            for (int i = 0; i < Tabs.Length; i++)
            {
                if (Tabs[i] == TabArmor && GameDefs.MerchantArmors.Length == 0)
                    continue;
                if (Tabs[i] == TabFood && GameDefs.MerchantFoods.Length == 0)
                    continue;
                tabs.Add(Tabs[i]);
            }

            float first = -(tabs.Count - 1) * 85f;
            for (int i = 0; i < tabs.Count; i++)
            {
                string tab = tabs[i];
                var t = MakeButton(window, "Tab_" + tab, tab, new Vector2(first + i * 170f, 236f), new Vector2(160f, 48f), Row, () => ShowTab(tab));
                _tabImages[tab] = t;
            }

            // 목록 (스크롤)
            var viewport = MakeRect("Viewport", window, Center, Center, new Vector2(0f, -30f), new Vector2(1000f, 440f));
            viewport.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.18f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(viewport, false);
            _content = (RectTransform)content.transform;
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = new Vector2(0f, 0f);
            var layout = content.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.padding = new RectOffset(8, 8, 8, 8);
            layout.childControlHeight = false;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = content.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = _content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 30f;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            _status = Label(window, "Status", string.Empty, 18, new Vector2(0f, -280f), new Vector2(1000f, 30f), Cream, TextAnchor.MiddleCenter);
            MakeButton(window, "Close", "거래 끝내기", new Vector2(0f, -316f), new Vector2(240f, 46f), Border, Close);

            ShowTab(_initialTab);
            _root.transform.SetAsLastSibling();
        }

        void ShowTab(string tab)
        {
            _tab = tab;
            _confirmEvict = string.Empty;
            Refresh();
        }

        void Refresh()
        {
            if (_root == null)
                return;

            foreach (var pair in _tabImages)
                pair.Value.color = pair.Key == _tab ? TabOn : Row;

            var m = _state.merchant;
            _info.text = $"보유 {_state.sol}솔 · {GameClock.Format(m.leaveMinute)}까지 머묾";

            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                var child = _content.GetChild(i).gameObject;
                child.SetActive(false);   // 레이아웃에서 바로 빠지도록
                Object.Destroy(child);
            }

            switch (_tab)
            {
                case TabMonster:
                    StockRows(MerchantService.CatMonster, "철창이 비어 있습니다.");
                    break;
                case TabWeapon:
                    StockRows(MerchantService.CatWeapon, "무기 수레가 비어 있습니다.");
                    break;
                case TabArmor:
                    StockRows(MerchantService.CatArmor, "오늘은 방어구를 가져오지 않았습니다.");
                    break;
                case TabFood:
                    StockRows(MerchantService.CatFood, "오늘은 음식을 가져오지 않았습니다.");
                    break;
                default:
                    SellRows();
                    break;
            }
        }

        void StockRows(string category, string empty)
        {
            var indices = MerchantService.StockIndices(_state, category);
            if (indices.Count == 0)
            {
                Note(empty);
                return;
            }

            for (int i = 0; i < indices.Count; i++)
            {
                int index = indices[i];
                var slot = _state.merchant.stock[index];
                string name;
                string detail;
                if (category == MerchantService.CatMonster)
                {
                    var def = GameDefs.GetMonster(slot.itemId);
                    name = def != null ? def.DisplayName : slot.itemId;
                    detail = def != null ? $"HP {def.MaxHealth} · 공격력 {def.AttackPower} · 공속 {def.AttackSpeed:0.##} · 자산가치 {def.AssetValue}" : string.Empty;
                }
                else
                {
                    var def = GameDefs.GetEquipment(slot.itemId);
                    name = def != null ? def.DisplayName : slot.itemId;
                    detail = def != null ? Join(ItemEffect(slot.itemId), $"자산가치 {def.FixedValue}") : string.Empty;
                }

                bool afford = _state.sol >= slot.price;
                string action = slot.sold ? "품절" : $"{slot.price}솔에 사기";
                AddRow(name, detail, action, !slot.sold && afford, Border, () => Do(MerchantService.Buy(_state, index, out var msg), msg, category == MerchantService.CatMonster));
            }
        }

        void SellRows()
        {
            var merchant = _state.merchant;
            Note(merchant.soldMonster ? "이번에는 이미 몬스터를 한 마리 보냈습니다. 다음 방문 때 다시 팔 수 있습니다." : "몬스터는 한 번 방문에 한 마리만 팔 수 있습니다. 끼고 있던 장비는 보관함으로 돌아옵니다.");
            for (int i = 0; i < _state.monsters.Count; i++)
            {
                var mon = _state.monsters[i];
                var def = GameDefs.GetMonster(mon.speciesId);
                string id = mon.id;
                bool canSell = MerchantService.CanSellMonster(_state, mon, out _);
                string detail = $"{(def != null ? def.DisplayName : mon.speciesId)} · 유대감 Lv.{mon.bondLevel}"
                    + (string.IsNullOrEmpty(mon.weaponId) ? string.Empty : $" · {EquipName(mon.weaponId)} 착용");
                var row = AddRow(mon.name, detail, $"{MerchantService.MonsterBuyback(mon)}솔에 팔기", canSell, Border,
                    () => Do(MerchantService.SellMonster(_state, id, out var msg), msg, true));

                bool confirming = _confirmEvict == id;
                string monName = mon.name;
                MakeButton(row, "Evict", confirming ? "정말 추방" : "추방", new Vector2(350f, 0f), new Vector2(130f, 44f), Danger, () =>
                {
                    if (_confirmEvict != id)
                    {
                        _confirmEvict = id;
                        Refresh();
                        _status.text = $"한 번 더 누르면 {Josa.Ga(monName)} 보상 없이 떠나고, 끼고 있던 장비도 사라집니다.";
                        _status.color = Danger;
                        return;
                    }

                    _confirmEvict = string.Empty;
                    Do(MerchantService.Evict(_state, id, out var msg), msg, true);
                }).GetComponent<Button>().interactable = _state.monsters.Count > 1;
            }

            Note("보관함에 있는 장비");
            if (_state.inventory.Count == 0)
                Note("보관함이 비어 있습니다.");
            for (int i = 0; i < _state.inventory.Count; i++)
            {
                int index = i;
                string item = _state.inventory[i];
                AddRow(EquipName(item), ItemEffect(item), $"{MerchantService.ItemBuyback(item)}솔에 팔기", true, Border,
                    () => Do(MerchantService.SellItem(_state, index, out var msg), msg, false));
            }
        }

        void Do(bool ok, string message, bool rosterChanged)
        {
            if (ok && rosterChanged)
                _changed = true;
            _status.text = message;
            _status.color = ok ? Cream : Danger;
            _onMessage?.Invoke(message);
            Refresh();
        }

        static string EquipName(string id)
        {
            var def = GameDefs.GetEquipment(id);
            return def != null ? def.DisplayName : id;
        }

        /// <summary>장비 효과 한 줄 (장비 정의에서 만든다).</summary>
        static string ItemEffect(string id)
        {
            var def = GameDefs.GetEquipment(id);
            return def != null ? def.Summary : string.Empty;
        }

        static string Join(string a, string b)
        {
            return string.IsNullOrEmpty(a) ? b : a + " · " + b;
        }

        // ───────── 줄 ─────────

        RectTransform AddRow(string title, string detail, string action, bool interactable, Color actionColor, UnityEngine.Events.UnityAction onClick)
        {
            var row = new GameObject("Row", typeof(RectTransform));
            row.transform.SetParent(_content, false);
            var rect = (RectTransform)row.transform;
            rect.sizeDelta = new Vector2(0f, 62f);
            row.AddComponent<Image>().color = Row;

            Label(rect, "Title", title, 22, new Vector2(-330f, 10f), new Vector2(300f, 32f), Cream, TextAnchor.MiddleLeft);
            var detailText = Label(rect, "Detail", detail, 16, new Vector2(-190f, -14f), new Vector2(580f, 26f), Muted, TextAnchor.MiddleLeft);
            // 장비 효과가 길면(궁수의 활 등) 한 줄에 들어가게 글자를 줄인다
            detailText.verticalOverflow = VerticalWrapMode.Truncate;
            detailText.resizeTextForBestFit = true;
            detailText.resizeTextMinSize = 11;
            detailText.resizeTextMaxSize = 16;
            var button = MakeButton(rect, "Action", action, new Vector2(200f, 0f), new Vector2(170f, 44f), actionColor, onClick);
            button.GetComponent<Button>().interactable = interactable;
            return rect;
        }

        void Note(string text)
        {
            var row = new GameObject("Note", typeof(RectTransform));
            row.transform.SetParent(_content, false);
            ((RectTransform)row.transform).sizeDelta = new Vector2(0f, 34f);
            Label((RectTransform)row.transform, "Text", text, 17, Vector2.zero, new Vector2(960f, 30f), Muted, TextAnchor.MiddleLeft);
        }

        // ───────── 작은 uGUI 도우미 ─────────

        static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        static RectTransform MakeRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = Center;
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
            var rect = MakeRect(name, parent, Center, Center, position, box);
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

        Image MakeButton(Transform parent, string name, string label, Vector2 position, Vector2 size, Color color, UnityEngine.Events.UnityAction onClick)
        {
            var rect = MakeRect(name, parent, Center, Center, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);
            Label(rect, "Label", label, 19, Vector2.zero, size, new Color(0.15f, 0.1f, 0.07f, 1f), TextAnchor.MiddleCenter);
            return image;
        }
    }
}
