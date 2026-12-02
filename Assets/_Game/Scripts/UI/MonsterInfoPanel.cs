using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 교감(Monster) 씬의 몬스터 정보 창 — interact.png 아트(1170×1344) 위에 실제 몬스터 정보를 쓴다.
    /// 이름 · Day · 종족 · HP · 공격력 · 공격속도 · 이동속도 · 무기/방어구 칸 · 유대감 · 전략.
    /// 이름(또는 왼쪽 위 '이름 변경')을 누르면 이름을 바꿀 수 있다: 공백 포함 최대 8글자, 다른 몬스터와 같은 이름 허용 (2026-12-02).
    /// 무기 · 방어구 칸을 누르면 보관함(GameState.inventory)의 장비 목록이 떠서 바로 바꿔 낄 수 있다.
    /// 좌표는 모두 아트 좌상단 기준 픽셀이고, 창 전체를 Scale배로 줄여 표시한다.
    /// </summary>
    public sealed class MonsterInfoPanel
    {
        const float Scale = 0.5f;
        static readonly Vector2 ArtSize = new Vector2(1170f, 1344f);
        static readonly Vector2 ScreenPosition = new Vector2(56f, -118f);  // 화면 좌상단 기준 (상단 바 아래)

        static readonly Color Cream = new Color(1f, 0.878f, 0.588f, 1f);
        static readonly Color Soft = new Color(0.92f, 0.85f, 0.7f, 1f);
        static readonly Color Faint = new Color(0.92f, 0.85f, 0.7f, 0.45f);
        static readonly Color BarFill = new Color(0.86f, 0.55f, 0.24f, 1f);
        static readonly Color PopupBack = new Color(0.16f, 0.11f, 0.09f, 0.97f);
        static readonly Color RowHover = new Color(1f, 0.878f, 0.588f, 0.18f);

        // 아트 영역
        static readonly UnityEngine.Rect WeaponSlot = UnityEngine.Rect.MinMaxRect(909f, 303f, 1031f, 448f);
        static readonly UnityEngine.Rect ArmorSlot = UnityEngine.Rect.MinMaxRect(909f, 489f, 1031f, 635f);
        static readonly UnityEngine.Rect BarInner = UnityEngine.Rect.MinMaxRect(110f, 849f, 1059f, 885f);
        static readonly UnityEngine.Rect Dropdown = UnityEngine.Rect.MinMaxRect(102f, 973f, 1068f, 1059f);
        static readonly float[] StatRowTop = { 268f, 371f, 465f, 560f };
        static readonly float[] StatRowBottom = { 371f, 465f, 560f, 668f };
        static readonly string[] StatNames = { "HP", "공격력", "공격속도", "이동속도" };

        /// <summary>몬스터 이름 최대 글자 수 (공백 포함).</summary>
        public const int MaxNameLength = 8;

        Font _font;
        System.Func<MonsterState> _monster;
        System.Action _onChanged;

        RectTransform _root;
        Transform _canvas;
        Text _name;
        Text _day;
        Text _species;
        readonly Text[] _stats = new Text[4];
        Image _weaponIcon;
        Text _weaponEmpty;
        Image _armorIcon;
        Text _armorEmpty;
        Text _bondValue;
        RectTransform _bondFill;
        Text _strategy;
        Text _strategyInfo;
        GameObject _popup;

        public bool Built => _root != null;
        public RectTransform Root => _root;

        public void Build(Transform canvas, Font font, System.Func<MonsterState> monster, System.Action onChanged)
        {
            _canvas = canvas;
            _font = font;
            _monster = monster;
            _onChanged = onChanged;

            var old = canvas.Find("MonsterInfo");
            if (old != null)
                Object.Destroy(old.gameObject);

            _root = Rect("MonsterInfo", canvas, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), ScreenPosition, ArtSize);
            _root.localScale = new Vector3(Scale, Scale, 1f);
            var art = _root.gameObject.AddComponent<Image>();
            var sprite = PackAssets.TitleSprite(PackAssets.UiInteractPanel);
            if (sprite != null)
                art.sprite = sprite;
            else
                art.color = new Color(0.17f, 0.12f, 0.1f, 0.95f);

            // 머리: 이름 · Day
            _name = Label(Place("Name", 51f, 48f, 1118f, 170f), 50, TextAnchor.MiddleCenter, Cream, true);
            _day = Label(Place("Day", 860f, 60f, 1100f, 104f), 28, TextAnchor.UpperRight, Soft);
            // 이름을 눌러도, 왼쪽 위 '이름 변경'을 눌러도 이름 바꾸기 창이 뜬다
            AddHit(Place("NameHit", 51f, 48f, 1118f, 170f).gameObject, OpenRename);
            var rename = Place("Rename", 70f, 62f, 260f, 116f);
            AddHit(rename.gameObject, OpenRename);
            var renameLabel = Label(Rect("Label", rename, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero), 28, TextAnchor.MiddleLeft, Soft);
            renameLabel.text = "이름 변경";
            var underline = Rect("Underline", rename, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 6f), new Vector2(118f, 3f));
            var underlineImage = underline.gameObject.AddComponent<Image>();
            underlineImage.color = Soft;
            underlineImage.raycastTarget = false;

            // 종족
            Label(Place("SpeciesLabel", 90f, 173f, 330f, 266f), 34, TextAnchor.MiddleLeft, Soft).text = "종족";
            _species = Label(Place("Species", 330f, 173f, 1100f, 266f), 36, TextAnchor.MiddleLeft, Cream, true);

            // 능력치 4줄
            for (int i = 0; i < StatNames.Length; i++)
            {
                Label(Place("StatLabel" + i, 90f, StatRowTop[i], 330f, StatRowBottom[i]), 34, TextAnchor.MiddleLeft, Soft).text = StatNames[i];
                _stats[i] = Label(Place("Stat" + i, 330f, StatRowTop[i], 800f, StatRowBottom[i]), 36, TextAnchor.MiddleLeft, Cream, true);
            }

            // 장비 칸
            BuildSlot("Weapon", WeaponSlot, "무기", out _weaponIcon, out _weaponEmpty, () => OpenPicker(EquipmentSlot.Weapon, WeaponSlot));
            BuildSlot("Armor", ArmorSlot, "방어구", out _armorIcon, out _armorEmpty, () => OpenPicker(EquipmentSlot.Armor, ArmorSlot));

            // 유대감
            Label(Place("BondLabel", 90f, 690f, 600f, 752f), 36, TextAnchor.MiddleLeft, Soft, true).text = "유대감";
            _bondValue = Label(Place("BondValue", 102f, 752f, 1067f, 832f), 44, TextAnchor.MiddleCenter, Cream, true);
            var bar = Place("BondBar", BarInner.xMin, BarInner.yMin, BarInner.xMax, BarInner.yMax);
            _bondFill = Rect("Fill", bar, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            var fillImage = _bondFill.gameObject.AddComponent<Image>();
            fillImage.color = BarFill;
            fillImage.raycastTarget = false;

            // 전략: 드롭다운(아트의 칸) + 아래 설명
            var dropdown = Place("Strategy", Dropdown.xMin, Dropdown.yMin, Dropdown.xMax, Dropdown.yMax);
            AddHit(dropdown.gameObject, OpenStrategyList);
            _strategy = Label(Rect("Label", dropdown, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero), 34, TextAnchor.MiddleLeft, Cream);
            _strategy.rectTransform.offsetMin = new Vector2(30f, 0f);
            _strategy.rectTransform.offsetMax = new Vector2(-80f, 0f);
            _strategyInfo = Label(Place("StrategyInfo", 102f, 1078f, 1068f, 1270f), 28, TextAnchor.UpperLeft, Soft);
            _strategyInfo.lineSpacing = 1.2f;

            Refresh();
        }

        public void SetVisible(bool visible)
        {
            if (_root != null)
                _root.gameObject.SetActive(visible);
            if (!visible)
                ClosePopup();
        }

        // ───────────── 값 반영 ─────────────

        public void Refresh()
        {
            var m = _monster != null ? _monster() : null;
            if (_root == null || m == null)
                return;

            var state = GameSession.Current;
            var def = GameDefs.GetMonster(m.speciesId);
            var monster = def != null ? def.CreateMonster(m.name) : new Goblin(m.name);
            monster.SetBondLevel(m.bondLevel);
            StrategyRules.ApplyStatStrategies(monster, m);   // 켠 능력치형 전략(장비 활용 패시브 등)까지 반영한 능력치
            var weaponDef = GameDefs.GetEquipment(m.weaponId);
            var weapon = weaponDef != null ? weaponDef.CreateWeapon() : null;
            if (weapon != null)
                monster.EquipWeapon(weapon);
            var armorDef = GameDefs.GetEquipment(m.armorId);
            var armor = armorDef != null ? armorDef.CreateArmor() : null;
            if (armor != null)
                monster.EquipArmor(armor);
            monster.RestoreHealth();

            _name.text = m.name;
            _day.text = state != null ? $"Day {state.day}" : string.Empty;
            _species.text = def != null ? def.DisplayName : m.speciesId;
            _stats[0].text = monster.MaxHealth.ToString("0");
            _stats[1].text = monster.AttackPower.ToString("0");
            _stats[2].text = monster.AttackSpeed.ToString("0.##");
            _stats[3].text = monster.MoveSpeed.ToString("0.##");

            SetSlot(_weaponIcon, _weaponEmpty, m.weaponId);
            SetSlot(_armorIcon, _armorEmpty, m.armorId);

            int need = BondRules.ExpToNextLevel(m.bondLevel);
            _bondValue.text = need > 0 ? $"Lv.{m.bondLevel} · EXP {m.bondExp} / {need}" : $"Lv.{m.bondLevel} (최대)";
            float t = need > 0 ? Mathf.Clamp01(m.bondExp / (float)need) : 1f;
            _bondFill.anchorMax = new Vector2(t, 1f);

            _strategy.text = StrategyRules.Describe(m);
            float stratValue = AssetCalculator.StrategyValue(m, state);
            float growth = AssetCalculator.BondStatValue(m);
            _strategyInfo.text =
                $"켠 전략의 총자산 +{stratValue:0.##} · 자동 성장 +{growth:0.##}\n" +
                "칸을 누르면 전략 목록이 열립니다. (해금만 하고 끈 전략은 총자산 +0)";

            if (_strategyPanelOpen)
                BuildStrategyPanel();
        }

        static void SetSlot(Image icon, Text empty, string itemId)
        {
            var sprite = string.IsNullOrEmpty(itemId) ? null : StorageView.IconOf(itemId);
            icon.sprite = sprite;
            icon.enabled = sprite != null;
            empty.gameObject.SetActive(string.IsNullOrEmpty(itemId));
        }

        void Changed(string message)
        {
            if (!string.IsNullOrEmpty(message))
                GameSession.PendingStatus = message;
            Refresh();
            _onChanged?.Invoke();
        }

        // ───────────── 이름 바꾸기 ─────────────

        InputField _nameInput;
        Text _nameHint;

        void OpenRename()
        {
            var m = _monster != null ? _monster() : null;
            if (m == null)
                return;
            ClosePopup();

            // 창 바깥 아무 데나 누르면 취소
            var blocker = Rect("Popup", _root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            blocker.offsetMin = new Vector2(-6000f, -6000f);
            blocker.offsetMax = new Vector2(6000f, 6000f);
            AddHit(blocker.gameObject, ClosePopup);
            _popup = blocker.gameObject;

            const float width = 900f;
            const float height = 380f;
            var box = Rect("Box", blocker, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(width, height));
            box.anchoredPosition = new Vector2((ArtSize.x - width) * 0.5f + 6000f, -(150f + 6000f));
            var back = box.gameObject.AddComponent<Image>();
            back.color = PopupBack;   // 창 안을 눌러도 닫히지 않게 막는다
            var outline = box.gameObject.AddComponent<Outline>();
            outline.effectColor = Cream;
            outline.effectDistance = new Vector2(3f, -3f);

            var title = Label(Rect("Title", box, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(-60f, 60f)), 36, TextAnchor.MiddleLeft, Soft, true);
            title.text = "이름 변경";

            // 입력 칸
            var field = Rect("Input", box, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(-60f, 96f));
            var fieldImage = field.gameObject.AddComponent<Image>();
            fieldImage.color = new Color(0f, 0f, 0f, 0.45f);
            var fieldOutline = field.gameObject.AddComponent<Outline>();
            fieldOutline.effectColor = Faint;
            fieldOutline.effectDistance = new Vector2(2f, -2f);

            var text = Label(Rect("Text", field, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-40f, 0f)), 44, TextAnchor.MiddleLeft, Cream, true);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var placeholder = Label(Rect("Placeholder", field, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-40f, 0f)), 40, TextAnchor.MiddleLeft, Faint);
            placeholder.text = "새 이름";

            _nameInput = field.gameObject.AddComponent<InputField>();
            _nameInput.targetGraphic = fieldImage;
            _nameInput.textComponent = text;
            _nameInput.placeholder = placeholder;
            _nameInput.characterLimit = MaxNameLength;   // 공백 포함
            _nameInput.lineType = InputField.LineType.SingleLine;
            _nameInput.caretColor = Cream;
            _nameInput.customCaretColor = true;
            _nameInput.caretWidth = 3;
            _nameInput.selectionColor = new Color(Cream.r, Cream.g, Cream.b, 0.35f);
            _nameInput.text = m.name.Length > MaxNameLength ? m.name.Substring(0, MaxNameLength) : m.name;
            _nameInput.onValueChanged.AddListener(_ => RefreshRenameHint());
            _nameInput.onEndEdit.AddListener(_ =>
            {
                var kb = Keyboard.current;
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                    ConfirmRename();
            });

            _nameHint = Label(Rect("Hint", box, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -196f), new Vector2(-60f, 50f)), 28, TextAnchor.MiddleLeft, Soft);
            RefreshRenameHint();

            PopupButton(box, "Ok", "확인", new Vector2(width * 0.5f - 230f, -290f), ConfirmRename);
            PopupButton(box, "Cancel", "취소", new Vector2(width * 0.5f + 30f, -290f), ClosePopup);

            _nameInput.Select();
            _nameInput.ActivateInputField();
        }

        void RefreshRenameHint()
        {
            if (_nameHint == null || _nameInput == null)
                return;
            int length = _nameInput.text.Length;
            _nameHint.text = $"공백 포함 최대 {MaxNameLength}글자 ({length}/{MaxNameLength})";
        }

        void ConfirmRename()
        {
            var m = _monster != null ? _monster() : null;
            if (m == null || _nameInput == null)
            {
                ClosePopup();
                return;
            }

            // 앞뒤 공백만 떼고, 가운데 공백은 그대로. 같은 이름(다른 몬스터와 중복)도 허용
            string name = (_nameInput.text ?? string.Empty).Trim();
            if (name.Length > MaxNameLength)
                name = name.Substring(0, MaxNameLength);
            if (name.Length == 0)
            {
                if (_nameHint != null)
                    _nameHint.text = "이름을 한 글자 이상 입력하세요.";
                _nameInput.ActivateInputField();
                return;
            }

            string before = m.name;
            ClosePopup();
            if (name == before)
                return;

            m.name = name;   // 저장 데이터의 이름 → 생활 · 전투 · 편지 · 대화 모두 이 이름을 쓴다
            Changed($"이름을 '{name}'(으)로 바꿨습니다.");
        }

        void PopupButton(RectTransform box, string name, string label, Vector2 position, UnityAction onClick)
        {
            var rt = Rect(name, box, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), position, new Vector2(200f, 70f));
            var image = rt.gameObject.AddComponent<Image>();
            image.color = Color.white;
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = new Color(1f, 0.878f, 0.588f, 0.12f);
            colors.highlightedColor = RowHover;
            colors.pressedColor = new Color(1f, 0.878f, 0.588f, 0.3f);
            colors.selectedColor = new Color(1f, 0.878f, 0.588f, 0.12f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            button.onClick.AddListener(onClick);
            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = Cream;
            outline.effectDistance = new Vector2(2f, -2f);
            var t = Label(Rect("Label", rt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero), 34, TextAnchor.MiddleCenter, Cream, true);
            t.text = label;
        }

        // ───────────── 장비 선택 ─────────────

        void OpenPicker(EquipmentSlot slot, UnityEngine.Rect slotRect)
        {
            var m = _monster != null ? _monster() : null;
            var state = GameSession.Current;
            if (m == null || state == null)
                return;

            var entries = new List<KeyValuePair<string, UnityAction>>();
            string current = slot == EquipmentSlot.Weapon ? m.weaponId : m.armorId;

            if (!string.IsNullOrEmpty(current))
            {
                entries.Add(new KeyValuePair<string, UnityAction>(string.Empty, () =>
                {
                    if (slot == EquipmentSlot.Weapon)
                        EquipmentService.UnequipWeapon(state, m.id);
                    else
                        EquipmentService.UnequipArmor(state, m.id);
                    ClosePopup();
                    Changed($"{m.name}: {(slot == EquipmentSlot.Weapon ? "무기" : "방어구")} 해제");
                }));
            }

            var seen = new HashSet<string>();
            for (int i = 0; i < state.inventory.Count; i++)
            {
                string id = state.inventory[i];
                var def = GameDefs.GetEquipment(id);
                if (def == null || def.Slot != slot || !seen.Add(id))
                    continue;
                // 원거리 무기는 원거리 몬스터만 (2026-12-03)
                if (slot == EquipmentSlot.Weapon && def.Ranged && !GameDefs.IsRangedSpecies(m.speciesId))
                    continue;

                entries.Add(new KeyValuePair<string, UnityAction>(id, () =>
                {
                    EquipmentService.TryEquip(state, m.id, id, out string message);
                    ClosePopup();
                    Changed(message);
                }));
            }

            string title = slot == EquipmentSlot.Weapon ? "무기 바꾸기" : "방어구 바꾸기";
            string emptyText = slot == EquipmentSlot.Weapon ? "보관함에 무기가 없습니다." : "보관함에 방어구가 없습니다.";
            OpenPopup(title, entries, emptyText, new Vector2(slotRect.xMax + 24f, slotRect.yMin));
        }

        // ───────────── 유대감 전략 목록 (유대감전략_자산가치_수정본 v1.1, 2026-12-03) ─────────────

        bool _strategyPanelOpen;

        void OpenStrategyList()
        {
            _strategyPanelOpen = true;
            BuildStrategyPanel();
        }

        /// <summary>
        /// 정보 창 오른쪽에 지금 형태(근거리/원거리)의 전략 Lv.1~10을 모두 보여 준다.
        /// 줄을 누르면 ON/OFF (기본 성향은 택1). 잠김 · 준비 중은 안내만.
        /// </summary>
        void BuildStrategyPanel()
        {
            var m = _monster != null ? _monster() : null;
            if (m == null)
                return;
            ClosePopup();
            _strategyPanelOpen = true;
            StrategyRules.EnsureDefaults(m);
            var state = GameSession.Current;
            bool ranged = StrategyRules.IsRanged(m);
            var list = StrategyCatalog.ForType(ranged);

            // 창 바깥 아무 데나 누르면 닫히는 막
            var blocker = Rect("Popup", _root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            blocker.offsetMin = new Vector2(-6000f, -6000f);
            blocker.offsetMax = new Vector2(6000f, 6000f);
            AddHit(blocker.gameObject, () => { _strategyPanelOpen = false; ClosePopup(); });
            _popup = blocker.gameObject;

            const float width = 1180f;
            const float titleHeight = 96f;
            const float rowHeight = 100f;
            const float footHeight = 150f;
            float height = titleHeight + list.Count * rowHeight + footHeight;
            var box = Rect("StrategyBox", blocker, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(width, height));
            box.anchoredPosition = new Vector2(ArtSize.x + 30f + 6000f, -(0f + 6000f));   // 정보 창 오른쪽
            box.gameObject.AddComponent<Image>().color = PopupBack;   // 창 안을 눌러도 닫히지 않게
            var outline = box.gameObject.AddComponent<Outline>();
            outline.effectColor = Cream;
            outline.effectDistance = new Vector2(3f, -3f);

            var title = Label(Rect("Title", box, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(-60f, titleHeight - 14f)), 38, TextAnchor.MiddleLeft, Cream, true);
            title.text = $"{(ranged ? "원거리" : "근거리")} 전략 · 유대감 Lv.{m.bondLevel}";
            var total = Label(Rect("Total", box, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(-60f, titleHeight - 14f)), 28, TextAnchor.MiddleRight, Soft);
            total.text = $"켠 전략 총자산 +{AssetCalculator.StrategyValue(m, state):0.##}";

            for (int i = 0; i < list.Count; i++)
            {
                var info = list[i];
                bool unlocked = StrategyRules.IsUnlocked(m, info);
                bool on = StrategyRules.IsOn(m, info.Id);
                bool stance = !string.IsNullOrEmpty(info.Group);

                var row = Rect("Row" + i, box, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -(titleHeight + i * rowHeight)), new Vector2(-24f, rowHeight - 6f));
                var rowImage = row.gameObject.AddComponent<Image>();
                rowImage.color = Color.white;
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = rowImage;
                var colors = button.colors;
                var idle = on && unlocked && info.Implemented ? new Color(1f, 0.878f, 0.588f, 0.12f) : new Color(1f, 1f, 1f, 0f);
                colors.normalColor = idle;
                colors.highlightedColor = RowHover;
                colors.pressedColor = RowHover;
                colors.selectedColor = idle;
                colors.colorMultiplier = 1f;
                button.colors = colors;
                var nav = button.navigation;
                nav.mode = Navigation.Mode.None;
                button.navigation = nav;
                string id = info.Id;
                button.onClick.AddListener(() =>
                {
                    StrategyRules.TryToggle(m, id, out string message);
                    Changed(message);   // Refresh가 목록을 다시 그린다
                });

                bool usable = unlocked && info.Implemented;
                Color nameColor = usable ? (on ? Cream : Soft) : Faint;

                var lv = Label(Rect("Lv", row, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -6f), new Vector2(110f, 50f)), 28, TextAnchor.MiddleLeft, usable ? Soft : Faint);
                lv.text = $"Lv.{info.UnlockLevel}";
                var name = Label(Rect("Name", row, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(124f, -6f), new Vector2(-400f, 50f)), 32, TextAnchor.MiddleLeft, nameColor, true);
                name.text = stance ? $"{info.Name} (기본 성향 · 택1)" : info.Name;
                name.horizontalOverflow = HorizontalWrapMode.Overflow;
                var desc = Label(Rect("Desc", row, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(124f, -54f), new Vector2(-150f, 40f)), 22, TextAnchor.MiddleLeft, usable ? Soft : Faint);
                desc.text = info.Description;
                desc.horizontalOverflow = HorizontalWrapMode.Wrap;
                desc.resizeTextForBestFit = true;
                desc.resizeTextMinSize = 16;
                desc.resizeTextMaxSize = 22;

                string badge;
                Color badgeColor;
                if (!unlocked) { badge = $"잠김 · Lv.{info.UnlockLevel}"; badgeColor = Faint; }
                else if (!info.Implemented) { badge = "준비 중"; badgeColor = Faint; }
                else if (on) { badge = $"ON · +{AssetCalculator.StrategyValue(m, state, info.Id):0.##}"; badgeColor = Cream; }
                else { badge = "OFF · +0"; badgeColor = Soft; }
                var state2 = Label(Rect("State", row, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -6f), new Vector2(260f, 50f)), 28, TextAnchor.MiddleRight, badgeColor, true);
                state2.text = badge;
            }

            var foot = Label(Rect("Foot", box, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(-60f, footHeight - 20f)), 22, TextAnchor.UpperLeft, Soft);
            foot.horizontalOverflow = HorizontalWrapMode.Wrap;
            foot.lineSpacing = 1.15f;
            foot.text =
                "· 해금됨 · OFF: 총자산 +0 — 아직 쓰지 않아 총자산에 들어가지 않습니다.\n" +
                "· 해금됨 · ON: 쓰는 전략의 가치를 총자산에 더합니다. 기본 성향은 하나만 켜지고 다른 쪽은 자동으로 꺼집니다.\n" +
                $"· 자동 성장: 유대감 레벨의 HP · 공격력 상승분(+{AssetCalculator.BondStatValue(m):0.##})은 전략과 관계없이 총자산에 들어갑니다.";
        }

        /// <summary>
        /// 목록 팝업. 항목 키: 장비 id(아이콘 · 이름 · 효과) / "" = 해제 / "@글자" = 글자만.
        /// pos는 아트 좌표(창 좌상단 기준).
        /// </summary>
        void OpenPopup(string title, List<KeyValuePair<string, UnityAction>> entries, string emptyText, Vector2 pos, float width = 640f)
        {
            ClosePopup();

            // 창 바깥 아무 데나 누르면 닫히는 막
            var blocker = Rect("Popup", _root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            blocker.offsetMin = new Vector2(-6000f, -6000f);
            blocker.offsetMax = new Vector2(6000f, 6000f);
            AddHit(blocker.gameObject, ClosePopup);

            const float rowHeight = 96f;
            const float titleHeight = 70f;
            int rows = Mathf.Max(1, entries.Count);
            float height = titleHeight + rows * rowHeight + 16f;

            var box = Rect("Box", blocker, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(width, height));
            // blocker가 창보다 6000 크므로 창 기준 좌표로 보정
            box.anchoredPosition = new Vector2(pos.x + 6000f, -(pos.y + 6000f));
            var back = box.gameObject.AddComponent<Image>();
            back.color = PopupBack;
            var outline = box.gameObject.AddComponent<Outline>();
            outline.effectColor = Cream;
            outline.effectDistance = new Vector2(3f, -3f);

            var titleText = Label(Rect("Title", box, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(-40f, titleHeight - 8f)), 32, TextAnchor.MiddleLeft, Soft, true);
            titleText.text = title;

            if (entries.Count == 0)
            {
                var empty = Label(Rect("Empty", box, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -titleHeight), new Vector2(-40f, rowHeight)), 30, TextAnchor.MiddleLeft, Faint);
                empty.text = emptyText;
            }

            for (int i = 0; i < entries.Count; i++)
            {
                var row = Rect("Row" + i, box, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -(titleHeight + i * rowHeight)), new Vector2(-16f, rowHeight - 6f));
                var rowImage = row.gameObject.AddComponent<Image>();
                rowImage.color = Color.white;
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = rowImage;
                var colors = button.colors;
                colors.normalColor = new Color(1f, 1f, 1f, 0f);
                colors.highlightedColor = RowHover;
                colors.pressedColor = RowHover;
                colors.selectedColor = new Color(1f, 1f, 1f, 0f);
                colors.colorMultiplier = 1f;
                button.colors = colors;
                var nav = button.navigation;
                nav.mode = Navigation.Mode.None;
                button.navigation = nav;
                button.onClick.AddListener(entries[i].Value);

                string key = entries[i].Key;
                if (key.StartsWith("@"))
                {
                    var t = Label(Rect("Text", row, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero), 32, TextAnchor.MiddleLeft, Cream);
                    t.rectTransform.offsetMin = new Vector2(24f, 0f);
                    t.text = key.Substring(1);
                    continue;
                }

                if (string.IsNullOrEmpty(key))
                {
                    var t = Label(Rect("Text", row, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero), 32, TextAnchor.MiddleLeft, Soft);
                    t.rectTransform.offsetMin = new Vector2(24f, 0f);
                    t.text = "장착 해제 (보관함으로)";
                    continue;
                }

                var icon = Rect("Icon", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(72f, 72f));
                var iconImage = icon.gameObject.AddComponent<Image>();
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = false;
                iconImage.sprite = StorageView.IconOf(key);
                iconImage.enabled = iconImage.sprite != null;

                var item = ItemDatabase.Get(key);
                var def = GameDefs.GetEquipment(key);
                var name = Label(Rect("Name", row, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(108f, -6f), new Vector2(-120f, 44f)), 32, TextAnchor.MiddleLeft, Cream, true);
                name.text = def != null ? def.DisplayName : key;
                var effect = Label(Rect("Effect", row, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(108f, 6f), new Vector2(-120f, 38f)), 24, TextAnchor.MiddleLeft, Soft);
                effect.text = def != null ? def.Summary : item != null ? item.effect : string.Empty;
                effect.verticalOverflow = VerticalWrapMode.Truncate;   // 긴 효과는 칸에 맞게 줄인다
                effect.resizeTextForBestFit = true;
                effect.resizeTextMinSize = 14;
                effect.resizeTextMaxSize = 24;
            }

            _popup = blocker.gameObject;
        }

        void ClosePopup()
        {
            _strategyPanelOpen = false;   // 전략 목록은 BuildStrategyPanel이 다시 그릴 때만 다시 켠다
            if (_popup == null)
                return;
            Object.Destroy(_popup);
            _popup = null;
            _nameInput = null;
            _nameHint = null;
        }

        // ───────────── 구성 도우미 ─────────────

        void BuildSlot(string name, UnityEngine.Rect area, string emptyLabel, out Image icon, out Text empty, UnityAction onClick)
        {
            var slot = Place(name + "Slot", area.xMin, area.yMin, area.xMax, area.yMax);
            var hit = slot.gameObject.AddComponent<Image>();
            hit.color = Color.white;
            var button = slot.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            var colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0f);
            colors.highlightedColor = RowHover;
            colors.pressedColor = new Color(0f, 0f, 0f, 0.25f);
            colors.selectedColor = new Color(1f, 1f, 1f, 0f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            button.onClick.AddListener(onClick);

            var iconRect = Rect("Icon", slot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-28f, -28f));
            icon = iconRect.gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            empty = Label(Rect("Empty", slot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero), 26, TextAnchor.MiddleCenter, Faint);
            empty.text = emptyLabel;
        }

        static void AddHit(GameObject go, UnityAction action)
        {
            var image = go.GetComponent<Image>();
            if (image == null)
                image = go.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
            var button = go.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = image;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            button.onClick.AddListener(action);
        }

        Text Label(RectTransform rt, int size, TextAnchor anchor, Color color, bool bold = false)
        {
            var text = rt.gameObject.AddComponent<Text>();
            text.font = bold ? PackAssets.BoldFont() : _font;
            if (text.font == null)
                text.font = _font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Normal;   // 픽셀 폰트는 가짜 굵게 대신 Galmuri Bold를 쓴다
            text.alignment = anchor;
            text.color = color;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>창 아트 좌상단 기준 픽셀 좌표(x0,y0)-(x1,y1).</summary>
        RectTransform Place(string name, float x0, float y0, float x1, float y1)
        {
            return Rect(name, _root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x0, -y0), new Vector2(x1 - x0, y1 - y0));
        }

        static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }
    }
}
