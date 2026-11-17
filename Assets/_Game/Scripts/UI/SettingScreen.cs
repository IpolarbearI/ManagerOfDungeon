using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// Setting 씬(로비 → 환경설정): 검은 화면 위에 인게임 환경설정 창(PauseWindow, 로비 모드)을 띄운다.
    /// X 또는 ESC로 닫으면 설정을 저장하고 로비로 돌아간다.
    /// 씬 파일을 고치지 않도록 Setting 씬이 열리면 자동으로 생성된다.
    /// </summary>
    public sealed class SettingScreen : MonoBehaviour
    {
        const string SceneName = "Setting";
        const string LobbyScene = "Lobby";

        PauseWindow _window;
        bool _leaving;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SpawnIfNeeded(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SpawnIfNeeded(scene);
        }

        static void SpawnIfNeeded(Scene scene)
        {
            if (scene.name != SceneName || FindAnyObjectByType<SettingScreen>() != null)
                return;

            var go = new GameObject("SettingScreen");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<SettingScreen>();
        }

        void Start()
        {
            EnsureCamera();
            EnsureEventSystem();

            var font = PackAssets.KoreanFont();
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject("SettingCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<GraphicRaycaster>();
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 검은 배경
            var back = new GameObject("Black", typeof(RectTransform));
            back.transform.SetParent(canvasGo.transform, false);
            var rect = back.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = back.AddComponent<Image>();
            image.color = Color.black;

            _window = new PauseWindow();
            _window.Build(canvasGo.transform, null, font, Color.black);
            _window.Closed = BackToLobby;
            _window.Show();
        }

        void Update()
        {
            if (_window == null || !_window.IsOpen)
                return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                _window.Hide();
        }

        void BackToLobby()
        {
            if (_leaving)
                return;
            _leaving = true;
            SceneManager.LoadScene(LobbyScene);
        }

        static void EnsureCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
            }

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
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
    }
}
