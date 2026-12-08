using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    [ExecuteAlways]
    public sealed class LobbyScreen : MonoBehaviour
    {
        const string CanvasName = "LobbyCanvas";
        const int UiVersion = 7;

        static readonly Color TextColor = new Color(0.90f, 0.84f, 0.68f, 1f);
        static readonly Color Background = Color.black;
        static readonly string[] MenuLabels = { "튜토리얼", "새 게임", "이어하기", "환경설정", "종료" };
        static readonly string[] MenuButtonArt =
        {
            PackAssets.TitleBtnTutorial,
            PackAssets.TitleBtnNewGame,
            PackAssets.TitleBtnContinue,
            PackAssets.TitleBtnSetting,
            PackAssets.TitleBtnQuit,
        };

        static readonly Color ButtonNormal = new Color(0.88f, 0.88f, 0.88f, 1f);
        static readonly Color ButtonPressed = new Color(0.68f, 0.68f, 0.68f, 1f);

        // 원본 픽셀 크기 기준 배율(1920x1080 기준)
        static readonly Vector2 SplashLogoSize = new Vector2(183f, 57f) * 3f;
        static readonly Vector2 TitleLogoSize = new Vector2(473f, 382f) * 1.1f;
        static readonly Vector2 MenuButtonSize = new Vector2(272f, 91f) * 1.15f;
        const float MenuSpacing = -14f; // 버튼 이미지 위아래 투명 여백 보정
        static readonly Vector2 BannerSize = new Vector2(403f, 605f) * 1.25f;
        const float BannerInsetX = 230f;
        const float BannerTopOffset = 28f * 1.25f;

        [SerializeField] int builtVersion;

        Font _font;
        bool _introDone;
        Coroutine _intro;

        void OnEnable()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.EditorApplication.delayCall -= EnsureUi;
                UnityEditor.EditorApplication.delayCall += EnsureUi;
                return;
            }
#endif
            EnsureUi();
        }

        void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall -= EnsureUi;
#endif
        }

        void EnsureUi()
        {
            if (this == null || !isActiveAndEnabled)
                return;

            _font = ResolveFont();
            EnsureCamera();
            EnsureEventSystem();

            if (builtVersion != UiVersion || transform.Find(CanvasName) == null)
                RebuildUi();

            ApplyFonts();
            ApplyArt();
            BindButtons();
            if (Application.isPlaying)
            {
                GameMusic.PlayDungeon();
                StartIntro();
            }
            else
                ShowMenuImmediate();
        }

        void RebuildUi()
        {
            var existing = transform.Find(CanvasName);
            if (existing != null)
            {
                existing.name = CanvasName + "_Old";
                DestroyGo(existing.gameObject);
            }

            BuildUi();
            builtVersion = UiVersion;
#if UNITY_EDITOR
            if (!Application.isPlaying)
                UnityEditor.EditorUtility.SetDirty(this);
#endif
        }

        static void DestroyGo(GameObject go)
        {
            if (Application.isPlaying)
                Destroy(go);
            else
                DestroyImmediate(go);
        }

        void EnsureCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
            cam.orthographic = true;
        }

        static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null)
                return;

            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        void BuildUi()
        {
            var canvasGo = new GameObject(CanvasName);
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<GraphicRaycaster>();

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            CreateFill(canvasGo.transform, Background);

            // 스플래시: 스튜디오 로고(SHIN INTERACTIVE)
            var splash = CreateFillObject(canvasGo.transform, "Splash", Color.black);
            splash.AddComponent<Button>().onClick.AddListener(SkipIntro);
            var logo = CreateArt(splash.transform, "Logo", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, SplashLogoSize);
            logo.raycastTarget = false;
            splash.AddComponent<CanvasGroup>();

            var menuRoot = new GameObject("MenuRoot");
            menuRoot.transform.SetParent(canvasGo.transform, false);
            Stretch(menuRoot.AddComponent<RectTransform>());
            menuRoot.AddComponent<CanvasGroup>();

            // 배경(가장자리가 찢어진 형태라 비율 유지 + 검은 바탕 위에 표시)
            var backdrop = CreateFillObject(menuRoot.transform, "Backdrop", Color.white).GetComponent<Image>();
            backdrop.preserveAspect = true;
            backdrop.raycastTarget = false;

            // 좌우 깃발: 봉 윗부분이 화면 상단에 걸리도록 배치
            CreateArt(menuRoot.transform, "BannerLeft", new Vector2(0f, 1f), new Vector2(0.5f, 1f),
                new Vector2(BannerInsetX, BannerTopOffset), BannerSize).raycastTarget = false;
            CreateArt(menuRoot.transform, "BannerRight", new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-BannerInsetX, BannerTopOffset), BannerSize).raycastTarget = false;

            var center = new GameObject("Center");
            center.transform.SetParent(menuRoot.transform, false);
            var centerRect = center.AddComponent<RectTransform>();
            centerRect.anchorMin = new Vector2(0.5f, 0.5f);
            centerRect.anchorMax = new Vector2(0.5f, 0.5f);
            centerRect.pivot = new Vector2(0.5f, 0.5f);
            centerRect.anchoredPosition = Vector2.zero;
            centerRect.sizeDelta = new Vector2(TitleLogoSize.x, 1000f);

            var layout = center.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.spacing = 16f;
            layout.padding = new RectOffset(0, 0, 0, 0);
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            CreateArt(center.transform, "TitleLogo", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, TitleLogoSize)
                .raycastTarget = false;

            var menu = new GameObject("Menu");
            menu.transform.SetParent(center.transform, false);
            var menuRect = menu.AddComponent<RectTransform>();
            float menuHeight = MenuLabels.Length * MenuButtonSize.y + (MenuLabels.Length - 1) * MenuSpacing;
            menuRect.sizeDelta = new Vector2(MenuButtonSize.x, menuHeight);

            var menuLayout = menu.AddComponent<VerticalLayoutGroup>();
            menuLayout.childAlignment = TextAnchor.UpperCenter;
            menuLayout.spacing = MenuSpacing;
            menuLayout.childControlWidth = false;
            menuLayout.childControlHeight = false;
            menuLayout.childForceExpandWidth = false;
            menuLayout.childForceExpandHeight = false;

            for (int i = 0; i < MenuLabels.Length; i++)
                AddMenuButton(menu.transform, MenuLabels[i]);
        }

        static Image CreateArt(Transform parent, string objectName, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.AddComponent<Image>();
            image.preserveAspect = true;
            return image;
        }

        void AddMenuButton(Transform parent, string label)
        {
            // 버튼 글자는 이미지(Frame 74~78)에 포함되어 있으므로 Text를 따로 만들지 않는다.
            var image = CreateArt(parent, label, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, MenuButtonSize);

            var button = image.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.ColorTint;
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = ButtonNormal;
            colors.highlightedColor = Color.white;
            colors.selectedColor = ButtonNormal;
            colors.pressedColor = ButtonPressed;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            image.gameObject.AddComponent<LobbyButtonHover>();
        }

        void BindButtons()
        {
            // 튜토리얼 (2026-12-08): 고블린 선택 → 고민 · 교감 → 가시 바닥 설치 → 자동전투 (TutorialRun)
            Bind("튜토리얼", StartTutorial);
            Bind("새 게임", OpenNewGameSlots);
            Bind("이어하기", OpenContinueSlots);
            Bind("환경설정", OpenSettings);
            Bind("종료", Quit);
        }

        /// <summary>메뉴 버튼을 누를 수 없게 하고 어둡게 보인다(마우스를 올려도 커지지 않음).</summary>
        void DisableButton(string buttonName)
        {
            var child = transform.Find($"{CanvasName}/MenuRoot/Center/Menu/{buttonName}");
            if (child == null)
                return;

            var button = child.GetComponent<Button>();
            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                var colors = button.colors;
                colors.disabledColor = new Color(0.38f, 0.38f, 0.38f, 0.85f);
                button.colors = colors;
                button.interactable = false;
            }

            var hover = child.GetComponent<LobbyButtonHover>();
            if (hover != null)
                hover.enabled = false;
            child.localScale = Vector3.one;
        }

        void Bind(string buttonName, UnityEngine.Events.UnityAction onClick)
        {
            var child = transform.Find($"{CanvasName}/MenuRoot/Center/Menu/{buttonName}");
            if (child == null)
                return;

            var button = child.GetComponent<Button>();
            if (button == null)
                return;

            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(onClick);
            // 예전에 비활성으로 저장된 버튼(튜토리얼 등)도 다시 누를 수 있게
            button.interactable = true;
            var hover = child.GetComponent<LobbyButtonHover>();
            if (hover != null)
                hover.enabled = true;
        }

        void ApplyFonts()
        {
            var texts = GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                ConfigureText(texts[i], texts[i].text, texts[i].fontSize, texts[i].alignment);
                if (_font != null && !string.IsNullOrEmpty(texts[i].text))
                    _font.RequestCharactersInTexture(texts[i].text, Mathf.Max(16, texts[i].fontSize), FontStyle.Normal);
            }
        }

        void ConfigureText(Text text, string content, int fontSize, TextAnchor alignment)
        {
            text.font = _font;
            text.text = content;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = TextColor;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.supportRichText = true;
        }

        void ApplyArt()
        {
            SetSprite("Splash/Logo", PackAssets.TitleStudioLogo);
            SetSprite("MenuRoot/Backdrop", PackAssets.TitleBackground);
            SetSprite("MenuRoot/BannerLeft", PackAssets.TitleBanner);
            SetSprite("MenuRoot/BannerRight", PackAssets.TitleBanner);
            SetSprite("MenuRoot/Center/TitleLogo", PackAssets.TitleLogo);
            for (int i = 0; i < MenuLabels.Length; i++)
                SetSprite($"MenuRoot/Center/Menu/{MenuLabels[i]}", MenuButtonArt[i]);
        }

        void SetSprite(string relativePath, string assetPath)
        {
            var node = transform.Find($"{CanvasName}/{relativePath}");
            if (node == null)
                return;

            var image = node.GetComponent<Image>();
            var sprite = PackAssets.TitleSprite(assetPath);
            if (image == null || sprite == null)
                return;

            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            if (image.GetComponent<Button>() == null)
                image.color = Color.white;
        }

        // SHIN INTERACTIVE 로고는 게임을 켰을 때 한 번만. 환경설정 · 게임에서 로비로 돌아오면 바로 메뉴.
        static bool _splashShown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSplash()
        {
            _splashShown = false;
        }

        void StartIntro()
        {
            if (_intro != null)
                StopCoroutine(_intro);
            if (_splashShown)
            {
                ShowMenuImmediate();
                return;
            }

            _splashShown = true;
            _introDone = false;
            SetGroup("Splash", 1f, true);
            SetGroup("MenuRoot", 0f, false);
            _intro = StartCoroutine(PlayIntro());
        }

        void ShowMenuImmediate()
        {
            _introDone = true;
            SetGroup("Splash", 0f, false);
            SetGroup("MenuRoot", 1f, true);
        }

        void SkipIntro()
        {
            if (!Application.isPlaying || _introDone)
                return;

            if (_intro != null)
                StopCoroutine(_intro);
            ShowMenuImmediate();
        }

        IEnumerator PlayIntro()
        {
            SetGroup("Splash", 1f, true);
            SetGroup("MenuRoot", 0f, false);
            yield return new WaitForSeconds(1.8f);

            float t = 0f;
            while (t < 0.45f && !_introDone)
            {
                t += Time.unscaledDeltaTime;
                SetGroup("Splash", 1f - Mathf.Clamp01(t / 0.45f), true);
                yield return null;
            }

            ShowMenuImmediate();
        }

        void SetGroup(string name, float alpha, bool visible)
        {
            var node = transform.Find($"{CanvasName}/{name}");
            if (node == null)
                return;

            var group = node.GetComponent<CanvasGroup>();
            if (group == null)
                group = node.gameObject.AddComponent<CanvasGroup>();

            group.alpha = alpha;
            group.interactable = visible && alpha > 0.9f;
            group.blocksRaycasts = visible && alpha > 0.05f;
        }

        void CreateFill(Transform parent, Color color)
        {
            CreateFillObject(parent, "Background", color).GetComponent<Image>().raycastTarget = false;
        }

        GameObject CreateFillObject(Transform parent, string objectName, Color color)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            Stretch(rect);
            var image = go.AddComponent<Image>();
            image.color = color;
            return go;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        static void StartShowcase()
        {
            GameSession.StartShowcase();
            LoadDungeon();
        }

        SaveSlotPicker _slots;

        /// <summary>새 게임: 슬롯 1~3 중 하나를 고른다(점유 슬롯은 덮어쓰기 확인). 그 판은 계속 그 슬롯에 저장된다.</summary>
        void OpenNewGameSlots()
        {
            if (!Application.isPlaying || (_slots != null && _slots.IsOpen))
                return;
            var canvas = transform.Find(CanvasName);
            if (canvas == null)
            {
                StartNewGame(SaveService.FirstSlot);
                return;
            }

            _slots = SaveSlotPicker.Show(canvas, _font, SaveSlotPicker.Mode.NewGame, 0, StartNewGame);
        }

        /// <summary>이어하기: 저장이 있는 슬롯만 고를 수 있다. 저장이 하나도 없으면 안내만.</summary>
        void OpenContinueSlots()
        {
            if (!Application.isPlaying || (_slots != null && _slots.IsOpen))
                return;
            if (!SaveService.HasAnySave())
            {
                Debug.Log("[Lobby] Beta 저장 파일이 없습니다. 새 게임을 시작하세요.");
            }

            var canvas = transform.Find(CanvasName);
            if (canvas == null)
            {
                ContinueGame();
                return;
            }

            _slots = SaveSlotPicker.Show(canvas, _font, SaveSlotPicker.Mode.Continue, SaveService.LatestSlot(), ContinueSlot);
        }

        static void StartTutorial()
        {
            if (!Application.isPlaying)
                return;
            GameSession.StartTutorial();
            LoadScene(GameSession.LivingScene);
        }

        static void StartNewGame(int slot)
        {
            GameSession.StartNewGame(System.Environment.TickCount, slot);
            LoadScene(GameSession.LivingScene);
        }

        static void ContinueSlot(int slot)
        {
            if (!GameSession.LoadSlot(slot))
            {
                Debug.Log($"[Lobby] 슬롯 {slot}을(를) 불러오지 못했습니다.");
                return;
            }

            LoadScene(GameSession.LivingScene);
        }

        static void ContinueGame()
        {
            if (!GameSession.Continue())
            {
                Debug.Log("[Lobby] 저장 파일이 없습니다. 새 게임을 시작하세요.");
                return;
            }

            LoadScene(GameSession.LivingScene);
        }

        static void LoadDungeon()
        {
            LoadScene(GameSession.BattleScene);
        }

        static void LoadScene(string sceneName)
        {
            if (!Application.isPlaying)
                return;

            SceneManager.LoadScene(sceneName);
        }

        /// <summary>환경설정: Setting 씬(검은 화면 + 인게임 환경설정 창)으로 이동.</summary>
        static void OpenSettings()
        {
            if (!Application.isPlaying)
                return;

            SceneManager.LoadScene("Setting");
        }

        static void Quit()
        {
            if (!Application.isPlaying)
                return;

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        static Font ResolveFont()
        {
            var font = PackAssets.KoreanFont();
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            if (font != null)
            {
                font.RequestCharactersInTexture(
                    "던전 입구Manager of Dungeon튜토리얼새 게임이어하기환경설정종료abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ",
                    40,
                    FontStyle.Normal);
                font.RequestCharactersInTexture(
                    "던전 입구Manager of Dungeon튜토리얼새 게임이어하기환경설정종료",
                    48,
                    FontStyle.Normal);
            }

            return font;
        }
    }

    sealed class LobbyButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        const float HoverScale = 1.04f;

        public void OnPointerEnter(PointerEventData eventData)
        {
            transform.localScale = Vector3.one * HoverScale;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            transform.localScale = Vector3.one;
        }

        void OnDisable()
        {
            transform.localScale = Vector3.one;
        }
    }
}
