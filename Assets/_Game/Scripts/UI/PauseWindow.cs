using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 일시정지(환경설정) 창. 상단 바 메뉴 버튼 / ESC로 연다.
    /// 탭마다 패널 아트가 다르다: 사운드 = Frame 107, 화면 · 그래픽 = graphic.
    /// 아트에 그려져 있던 값(슬라이더 · 체크 · 숫자)은 지운 버전을 쓰고, 실제 값은 코드가 그린다.
    /// 좌표는 모두 패널 아트(1189×650) 좌상단 기준 픽셀.
    /// </summary>
    public sealed class PauseWindow
    {
        const string Hint = "ESC 또는 X를 누르면 게임으로 돌아갑니다.";
        const string LobbyHint = "ESC 또는 X를 누르면 메인 화면으로 돌아갑니다.";
        const int TabSound = 0;
        const int TabGraphic = 1;

        static readonly Vector2 PanelSize = new Vector2(1189f, 650f);
        static readonly Color Cream = new Color(1f, 0.878f, 0.588f, 1f);
        static readonly Color Soft = new Color(0.863f, 0.753f, 0.51f, 0.9f);
        static readonly Color Dark = new Color(0.086f, 0.071f, 0.039f, 1f);
        static readonly Color Track = new Color(0.376f, 0.322f, 0.239f, 0.66f);
        static readonly Color BtnNormal = new Color(0.9f, 0.9f, 0.9f, 1f);
        static readonly Color BtnPressed = new Color(0.7f, 0.7f, 0.7f, 1f);
        static readonly Color ListBack = new Color(0.13f, 0.1f, 0.085f, 0.98f);
        static readonly Color ListHover = new Color(1f, 0.878f, 0.588f, 0.22f);

        IGameFlowHost _director;
        Font _font;

        GameObject _root;
        RectTransform _window;
        Image _panel;
        GameObject _soundPage;
        GameObject _graphicPage;
        Text _status;
        int _tab;

        // 사운드
        readonly Slider[] _volume = new Slider[3];
        readonly Text[] _volumeText = new Text[3];

        // 화면 · 그래픽
        readonly Image[] _modeBox = new Image[3];
        Text _resolutionText;
        Text _fpsText;
        Image _vsyncOnBack;
        Text _vsyncOnText;
        Image _vsyncOffBack;
        Text _vsyncOffText;
        Slider _brightness;
        Text _brightnessText;

        GameObject _dropdown;

        public bool IsOpen => _root != null && _root.activeSelf;

        /// <summary>로비에서 연 환경설정(director 없음): 저장 · 불러오기 · 메인 메뉴 버튼 없이 X/ESC로 닫는다.</summary>
        bool LobbyMode => _director == null;

        /// <summary>로비 모드에서 X/ESC로 닫혔을 때 (Setting 씬 → 로비로 돌아가기).</summary>
        public System.Action Closed;

        /// <summary>패널 테두리 색. 로비 모드(Setting 씬)에서는 반투명 패널 뒤를 이 색으로 채워 불투명하게 보이게 한다.</summary>
        static readonly Color BorderColor = new Color(187f / 255f, 125f / 255f, 72f / 255f, 1f);

        Transform _canvasRoot;
        SaveSlotPicker _slots;

        public void Build(Transform canvasRoot, IGameFlowHost director, Font font, Color dim)
        {
            _director = director;
            _font = font;
            _canvasRoot = canvasRoot;

            var root = Rect("Pause", canvasRoot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            root.gameObject.AddComponent<Image>().color = dim;

            // 로비 모드: 패널 아트가 반투명(알파 0.6)이라 뒤를 테두리 색으로 채운다
            if (LobbyMode)
            {
                var backing = Rect("Backing", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 46f), PanelSize);
                var backingImage = backing.gameObject.AddComponent<Image>();
                backingImage.color = BorderColor;
                backingImage.raycastTarget = false;
            }

            // 패널 아래에 버튼 줄이 붙으므로 살짝 위로
            _window = Rect("Window", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 46f), PanelSize);
            _panel = _window.gameObject.AddComponent<Image>();

            AddHit(Place("Close", _window, 1084f, 68f, 1138f, 122f), () =>
            {
                if (LobbyMode)
                    Hide();
                else
                    _director.TogglePause();
            });
            AddHit(Place("TabSound", _window, 324f, 56f, 404f, 112f), () => ShowTab(TabSound));
            AddHit(Place("TabGraphic", _window, 414f, 56f, 564f, 112f), () => ShowTab(TabGraphic));
            AddHit(Place("TabControl", _window, 576f, 76f, 726f, 112f), () => SetStatus("조작 설정은 곧 추가될 예정입니다."));
            AddHit(Place("TabGameplay", _window, 739f, 76f, 861f, 112f), () => SetStatus("게임플레이 설정은 곧 추가될 예정입니다."));

            _soundPage = Page("SoundPage");
            BuildSoundPage(_soundPage.transform);
            _graphicPage = Page("GraphicPage");
            BuildGraphicPage(_graphicPage.transform);

            // 패널 아래 버튼 줄 (모든 탭 공통)
            const float rowY = 664f;
            AddArtButton("ResetAll", 110f, rowY, null, PackAssets.UiPauseReset, () =>
            {
                AudioPrefs.ResetAll();
                GraphicsPrefs.ResetAll();
                RefreshAll();
                SetStatus("설정을 모두 초기화했습니다.");
            });
            if (!LobbyMode)
            {
                AddArtButton("Save", 356f, rowY, "저장하기", PackAssets.UiPauseButton, OpenSaveSlots);
                AddArtButton("Load", 602f, rowY, "불러오기", PackAssets.UiPauseButton, OpenLoadSlots);
                AddArtButton("MainMenu", 848f, rowY, "메인 메뉴로", PackAssets.UiPauseButton, () => _director.ReturnToMenu());
            }

            _status = Label(Place("Status", _window, 0f, 714f, PanelSize.x, 746f), 18, TextAnchor.MiddleCenter, Soft);

            _root = root.gameObject;
            _root.SetActive(false);
            ShowTab(TabSound);
        }

        // ───────── 저장 슬롯 (17장): 저장하기 · 불러오기 모두 슬롯 1~3 선택 ─────────

        void OpenSaveSlots()
        {
            if (_director == null || (_slots != null && _slots.IsOpen))
                return;
            if (!_director.CanSave)
            {
                SetStatus("전투 중에는 저장할 수 없습니다.");
                return;
            }

            _slots = SaveSlotPicker.Show(_canvasRoot, _font, SaveSlotPicker.Mode.Save, _director.ActiveSlot, slot =>
            {
                _director.SaveToSlot(slot);
                SetStatus(_director.Status);
            });
        }

        void OpenLoadSlots()
        {
            if (_director == null || (_slots != null && _slots.IsOpen))
                return;
            _slots = SaveSlotPicker.Show(_canvasRoot, _font, SaveSlotPicker.Mode.Load, _director.ActiveSlot, slot =>
            {
                _director.LoadFromSlot(slot);
                SetStatus(_director.Status);
            });
        }

        public void Show()
        {
            if (_root == null)
                return;

            CloseDropdown();
            RefreshAll();
            ShowTab(_tab);
            SetStatus(LobbyMode ? LobbyHint : Hint);
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
        }

        public void Hide()
        {
            if (!IsOpen)
                return;

            CloseDropdown();
            if (_slots != null)
                _slots.Close();
            _root.SetActive(false);
            AudioPrefs.Save();
            GraphicsPrefs.Save();
            if (LobbyMode)
                Closed?.Invoke();
        }

        void ShowTab(int tab)
        {
            CloseDropdown();
            _tab = tab;
            _soundPage.SetActive(tab == TabSound);
            _graphicPage.SetActive(tab == TabGraphic);

            var sprite = PackAssets.TitleSprite(tab == TabGraphic ? PackAssets.UiPauseGraphic : PackAssets.UiPausePanel);
            if (sprite != null)
            {
                _panel.sprite = sprite;
                _panel.color = Color.white;
            }
            else
            {
                _panel.sprite = null;
                _panel.color = new Color(0.19f, 0.15f, 0.13f, 0.95f);
            }
        }

        void SetStatus(string message)
        {
            if (_status != null)
                _status.text = message;
        }

        // ───────────── 사운드 탭 ─────────────

        void BuildSoundPage(Transform page)
        {
            float[] rows = { 208.5f, 300.5f, 392.5f };
            _volume[0] = MakeSlider(page, "Master", rows[0], out _volumeText[0], v => AudioPrefs.Master = v);
            _volume[1] = MakeSlider(page, "Music", rows[1], out _volumeText[1], v => AudioPrefs.Music = v);
            _volume[2] = MakeSlider(page, "Sfx", rows[2], out _volumeText[2], v => AudioPrefs.Sfx = v);
        }

        // ───────────── 화면 · 그래픽 탭 ─────────────

        void BuildGraphicPage(Transform page)
        {
            // 화면 모드: 체크박스 + 라벨(라벨은 아트)
            float[] boxX = { 309f, 448f, 572f };
            float[] hitRight = { 420f, 540f, 720f };
            for (int i = 0; i < 3; i++)
            {
                int mode = i;
                var hit = Place("Mode" + i, page, boxX[i] - 4f, 188f, hitRight[i], 226f);
                AddHit(hit, () =>
                {
                    GraphicsPrefs.Mode = (GraphicsPrefs.DisplayMode)mode;
                    RefreshGraphic((GraphicsPrefs.DisplayMode)mode);
                });
                _modeBox[i] = Place("Box", page, boxX[i], 194f, boxX[i] + 27f, 220f).gameObject.AddComponent<Image>();
                _modeBox[i].raycastTarget = false;
            }

            // 해상도
            var res = Place("Resolution", page, 302f, 284f, 520f, 318f);
            AddHit(res, OpenResolutionList);
            _resolutionText = Label(Place("Value", res, 7f, 0f, 218f, 34f), 18, TextAnchor.MiddleLeft, Cream, true);

            // 수직동기화
            MakeToggleBox(page, "VSyncOn", 309f, 385f, 370f, 421f, "ON", true, out _vsyncOnBack, out _vsyncOnText);
            MakeToggleBox(page, "VSyncOff", 395f, 385f, 465f, 421f, "OFF", false, out _vsyncOffBack, out _vsyncOffText);

            // FPS 제한
            var fps = Place("Fps", page, 302f, 486f, 520f, 520f);
            AddHit(fps, OpenFpsList);
            _fpsText = Label(Place("Value", fps, 7f, 0f, 218f, 34f), 18, TextAnchor.MiddleLeft, Cream, true);

            // 밝기
            _brightness = MakeSlider(page, "Brightness", 595.5f, out _brightnessText, v => GraphicsPrefs.Brightness = v);
        }

        void MakeToggleBox(Transform page, string name, float x0, float y0, float x1, float y1, string label, bool on,
            out Image back, out Text text)
        {
            var rt = Place(name, page, x0, y0, x1, y1);
            back = rt.gameObject.AddComponent<Image>();
            var button = rt.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = back;
            NoNavigation(button);
            button.onClick.AddListener(() =>
            {
                GraphicsPrefs.VSync = on;
                RefreshGraphic(GraphicsPrefs.Mode);
                if (on)
                    SetStatus("수직동기화를 켜면 FPS 제한 대신 모니터 주사율을 따릅니다.");
            });

            // 1px 테두리
            Edge(rt, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f));
            Edge(rt, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f));
            Edge(rt, "Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0f));
            Edge(rt, "Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0f));

            text = Label(Rect("Label", rt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero), 18, TextAnchor.MiddleCenter, Cream, true);
            text.text = label;
        }

        void Edge(RectTransform parent, string name, Vector2 min, Vector2 max, Vector2 size)
        {
            // 테두리가 박스 안쪽에 붙도록 피벗을 가장자리에 맞춘다
            var pivot = new Vector2(min.x == max.x ? min.x : 0.5f, min.y == max.y ? min.y : 0.5f);
            var rt = Rect(name, parent, min, max, pivot, Vector2.zero, size);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = Cream;
            image.raycastTarget = false;
        }

        void OpenResolutionList()
        {
            var options = GraphicsPrefs.ResolutionOptions();
            var labels = new List<string>();
            for (int i = 0; i < options.Count; i++)
                labels.Add(GraphicsPrefs.Label(options[i]));

            OpenDropdown(309f, 320f, 200f, labels, i =>
            {
                GraphicsPrefs.SetResolution(options[i].x, options[i].y);
                RefreshGraphic(GraphicsPrefs.Mode);
            });
        }

        void OpenFpsList()
        {
            var labels = new List<string>();
            for (int i = 0; i < GraphicsPrefs.FpsOptions.Length; i++)
                labels.Add(GraphicsPrefs.FpsLabel(GraphicsPrefs.FpsOptions[i]));

            OpenDropdown(309f, 522f, 160f, labels, i =>
            {
                GraphicsPrefs.Fps = GraphicsPrefs.FpsOptions[i];
                RefreshGraphic(GraphicsPrefs.Mode);
                if (GraphicsPrefs.VSync)
                    SetStatus("수직동기화가 켜져 있으면 FPS 제한은 적용되지 않습니다.");
            });
        }

        // ───────────── 드롭다운 ─────────────

        void OpenDropdown(float x, float y, float width, List<string> labels, System.Action<int> onPick)
        {
            CloseDropdown();

            // 화면 전체를 덮는 투명 막: 바깥을 누르면 닫힘
            var blocker = Rect("Dropdown", _window, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            blocker.offsetMin = new Vector2(-4000f, -4000f);
            blocker.offsetMax = new Vector2(4000f, 4000f);
            AddHit(blocker, CloseDropdown);

            const float itemHeight = 34f;
            var list = Rect("List", blocker, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(width, itemHeight * labels.Count + 8f));
            // blocker가 창보다 4000 크므로 창 기준 좌표로 보정
            list.anchoredPosition = new Vector2(x + 4000f, -(y + 4000f));
            var back = list.gameObject.AddComponent<Image>();
            back.color = ListBack;
            var outline = list.gameObject.AddComponent<Outline>();
            outline.effectColor = Cream;
            outline.effectDistance = new Vector2(1f, -1f);

            for (int i = 0; i < labels.Count; i++)
            {
                int index = i;
                var item = Rect(labels[i], list, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -4f - itemHeight * i), new Vector2(-8f, itemHeight));
                var image = item.gameObject.AddComponent<Image>();
                image.color = Color.white;
                var button = item.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                var colors = button.colors;
                colors.normalColor = new Color(1f, 1f, 1f, 0f);
                colors.highlightedColor = ListHover;
                colors.selectedColor = new Color(1f, 1f, 1f, 0f);
                colors.pressedColor = ListHover;
                colors.colorMultiplier = 1f;
                button.colors = colors;
                NoNavigation(button);
                button.onClick.AddListener(() =>
                {
                    CloseDropdown();
                    onPick(index);
                });

                var text = Label(Rect("Text", item, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero), 18, TextAnchor.MiddleLeft, Cream);
                text.rectTransform.offsetMin = new Vector2(12f, 0f);
                text.text = labels[i];
            }

            _dropdown = blocker.gameObject;
        }

        void CloseDropdown()
        {
            if (_dropdown == null)
                return;

            if (Application.isPlaying)
                Object.Destroy(_dropdown);
            else
                Object.DestroyImmediate(_dropdown);
            _dropdown = null;
        }

        // ───────────── 값 반영 ─────────────

        void RefreshAll()
        {
            float[] volumes = { AudioPrefs.Master, AudioPrefs.Music, AudioPrefs.Sfx };
            for (int i = 0; i < volumes.Length; i++)
            {
                _volume[i].SetValueWithoutNotify(volumes[i]);
                _volumeText[i].text = Percent(volumes[i]);
            }

            RefreshGraphic(GraphicsPrefs.Mode);
        }

        void RefreshGraphic(GraphicsPrefs.DisplayMode mode)
        {
            var on = PackAssets.TitleSprite(PackAssets.UiPauseCheckOn);
            var off = PackAssets.TitleSprite(PackAssets.UiPauseCheckOff);
            for (int i = 0; i < _modeBox.Length; i++)
            {
                bool selected = (int)mode == i;
                _modeBox[i].sprite = selected ? on : off;
                _modeBox[i].color = (selected ? on : off) != null ? Color.white : (selected ? Cream : Track);
            }

            _resolutionText.text = GraphicsPrefs.Label(GraphicsPrefs.CurrentResolution) + "  ▼";
            _fpsText.text = GraphicsPrefs.FpsLabel(GraphicsPrefs.Fps) + "  ▼";

            bool vsync = GraphicsPrefs.VSync;
            _vsyncOnBack.color = vsync ? Cream : new Color(0f, 0f, 0f, 0f);
            _vsyncOnText.color = vsync ? Dark : Cream;
            _vsyncOffBack.color = vsync ? new Color(0f, 0f, 0f, 0f) : Cream;
            _vsyncOffText.color = vsync ? Cream : Dark;

            float b = GraphicsPrefs.Brightness;
            _brightness.SetValueWithoutNotify(b);
            _brightnessText.text = Percent(b);
        }

        static string Percent(float v) => Mathf.RoundToInt(v * 100f) + "%";

        // ───────────── 공용 위젯 ─────────────

        GameObject Page(string name)
        {
            var rt = Rect(name, _window, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return rt.gameObject;
        }

        /// <summary>아트 스타일 슬라이더(퍼센트 + 바 + 흰 손잡이). centerY = 바 중심 y.</summary>
        Slider MakeSlider(Transform page, string name, float centerY, out Text percent, System.Action<float> onChanged)
        {
            var pctText = Label(Place(name + "Percent", page, 62f, centerY - 14f, 150f, centerY + 14f), 18, TextAnchor.MiddleLeft, Soft, true);
            percent = pctText;

            var root = Place(name, page, 313f, centerY - 16f, 1125f, centerY + 16f);
            var hit = root.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);

            var track = Rect("Track", root, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 8f));
            var trackImage = track.gameObject.AddComponent<Image>();
            trackImage.color = Track;
            trackImage.raycastTarget = false;

            var fillArea = Rect("Fill Area", root, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 8f));
            var fill = Rect("Fill", fillArea, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.color = Cream;
            fillImage.raycastTarget = false;

            var handleArea = Rect("Handle Slide Area", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var handle = Rect("Handle", handleArea, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f));
            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.color = Dark;
            var knob = Rect("Knob", handle, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f));
            var knobImage = knob.gameObject.AddComponent<Image>();
            knobImage.color = Color.white;
            knobImage.raycastTarget = false;

            var slider = root.gameObject.AddComponent<Slider>();
            slider.transition = Selectable.Transition.None;
            slider.targetGraphic = handleImage;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            NoNavigation(slider);
            slider.onValueChanged.AddListener(v =>
            {
                onChanged(v);
                pctText.text = Percent(v);
            });
            return slider;
        }

        void AddArtButton(string name, float x, float y, string label, string spritePath, UnityAction action)
        {
            var rt = Place(name, _window, x, y, x + 230f, y + 41f);
            var image = rt.gameObject.AddComponent<Image>();
            var sprite = PackAssets.TitleSprite(spritePath);
            if (sprite != null)
                image.sprite = sprite;
            else
                image.color = new Color(0.22f, 0.15f, 0.12f, 1f);

            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = BtnNormal;
            colors.highlightedColor = Color.white;
            colors.selectedColor = BtnNormal;
            colors.pressedColor = BtnPressed;
            button.colors = colors;
            NoNavigation(button);
            button.onClick.AddListener(action);

            if (!string.IsNullOrEmpty(label) || sprite == null)
            {
                var text = Label(Rect("Label", rt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero), 18, TextAnchor.MiddleCenter, Cream);
                text.text = string.IsNullOrEmpty(label) ? "설정 전체 초기화" : label;
            }
        }

        static void AddHit(RectTransform rt, UnityAction action)
        {
            var image = rt.gameObject.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
            var button = rt.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = image;
            NoNavigation(button);
            button.onClick.AddListener(action);
        }

        static void NoNavigation(Selectable selectable)
        {
            var nav = selectable.navigation;
            nav.mode = Navigation.Mode.None;
            selectable.navigation = nav;
        }

        Text Label(RectTransform rt, int size, TextAnchor anchor, Color color, bool bold = false)
        {
            var text = rt.gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.alignment = anchor;
            text.color = color;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>패널 아트 좌상단 기준 픽셀 좌표(x0,y0)-(x1,y1)로 배치.</summary>
        static RectTransform Place(string name, Transform parent, float x0, float y0, float x1, float y1)
        {
            return Rect(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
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
