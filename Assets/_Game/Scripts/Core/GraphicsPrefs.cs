using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 화면 · 그래픽 설정. 화면 모드/해상도는 Unity가 자체 저장하고,
    /// 수직동기화 · FPS 제한 · 밝기는 PlayerPrefs에 저장해 게임 시작 시 다시 적용한다.
    /// </summary>
    public static class GraphicsPrefs
    {
        public enum DisplayMode { Fullscreen = 0, Windowed = 1, Borderless = 2 }

        public const bool DefaultVSync = true;
        public const int DefaultFps = 60;
        public const int Unlimited = -1;
        /// <summary>0.5 = 원래 밝기. 낮으면 어둡게, 높으면 밝게.</summary>
        public const float DefaultBrightness = 0.5f;

        public static readonly int[] FpsOptions = { 30, 60, 120, 144, Unlimited };

        const string VSyncKey = "gfx.vsync";
        const string FpsKey = "gfx.fps";
        const string BrightnessKey = "gfx.brightness";

        static Vector2Int _requested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            ApplySaved();
        }

        public static void ApplySaved()
        {
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = Fps;
            BrightnessOverlay.Set(Brightness);
        }

        // ───────── 화면 모드 ─────────

        public static DisplayMode Mode
        {
            get
            {
                switch (Screen.fullScreenMode)
                {
                    case FullScreenMode.Windowed: return DisplayMode.Windowed;
                    case FullScreenMode.FullScreenWindow: return DisplayMode.Borderless;
                    default: return DisplayMode.Fullscreen;
                }
            }
            set
            {
                var res = CurrentResolution;
                Screen.SetResolution(res.x, res.y, ToUnity(value));
            }
        }

        static FullScreenMode ToUnity(DisplayMode mode)
        {
            switch (mode)
            {
                case DisplayMode.Windowed: return FullScreenMode.Windowed;
                case DisplayMode.Borderless: return FullScreenMode.FullScreenWindow;
                default: return FullScreenMode.ExclusiveFullScreen;
            }
        }

        // ───────── 해상도 ─────────

        /// <summary>방금 바꾼 해상도는 다음 프레임에 Screen에 반영되므로 요청값을 우선 보여준다.</summary>
        public static Vector2Int CurrentResolution =>
            _requested.x > 0 ? _requested : new Vector2Int(Screen.width, Screen.height);

        public static void SetResolution(int width, int height)
        {
            _requested = new Vector2Int(width, height);
            Screen.SetResolution(width, height, Screen.fullScreenMode);
        }

        public static List<Vector2Int> ResolutionOptions()
        {
            var list = new List<Vector2Int>();
            var all = Screen.resolutions;
            for (int i = 0; i < all.Length; i++)
            {
                var r = new Vector2Int(all[i].width, all[i].height);
                if (r.x >= 1280 && r.y >= 720 && !list.Contains(r))
                    list.Add(r);
            }

            if (list.Count == 0)
            {
                list.Add(new Vector2Int(2560, 1440));
                list.Add(new Vector2Int(1920, 1080));
                list.Add(new Vector2Int(1600, 900));
                list.Add(new Vector2Int(1366, 768));
                list.Add(new Vector2Int(1280, 720));
            }

            list.Sort((a, b) => (b.x * b.y).CompareTo(a.x * a.y));
            if (list.Count > 8)
                list.RemoveRange(8, list.Count - 8);
            return list;
        }

        public static string Label(Vector2Int r) => r.x + "×" + r.y;

        // ───────── 수직동기화 / FPS / 밝기 ─────────

        public static bool VSync
        {
            get => PlayerPrefs.GetInt(VSyncKey, DefaultVSync ? 1 : 0) == 1;
            set
            {
                PlayerPrefs.SetInt(VSyncKey, value ? 1 : 0);
                QualitySettings.vSyncCount = value ? 1 : 0;
            }
        }

        public static int Fps
        {
            get => PlayerPrefs.GetInt(FpsKey, DefaultFps);
            set
            {
                PlayerPrefs.SetInt(FpsKey, value);
                Application.targetFrameRate = value;
            }
        }

        public static string FpsLabel(int fps) => fps <= 0 ? "무제한" : fps.ToString();

        public static float Brightness
        {
            get => PlayerPrefs.GetFloat(BrightnessKey, DefaultBrightness);
            set
            {
                float v = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(BrightnessKey, v);
                BrightnessOverlay.Set(v);
            }
        }

        public static void ResetAll()
        {
            PlayerPrefs.SetInt(VSyncKey, DefaultVSync ? 1 : 0);
            PlayerPrefs.SetInt(FpsKey, DefaultFps);
            PlayerPrefs.SetFloat(BrightnessKey, DefaultBrightness);
            ApplySaved();

            int w = Display.main.systemWidth;
            int h = Display.main.systemHeight;
            if (w > 0 && h > 0)
            {
                _requested = new Vector2Int(w, h);
                Screen.SetResolution(w, h, FullScreenMode.ExclusiveFullScreen);
            }
        }

        public static void Save()
        {
            PlayerPrefs.Save();
        }
    }

    /// <summary>모든 화면 위에 덮는 밝기 보정 레이어(씬이 바뀌어도 유지).</summary>
    public sealed class BrightnessOverlay : MonoBehaviour
    {
        const float MaxDark = 0.6f;
        const float MaxBright = 0.22f;

        static BrightnessOverlay _instance;
        Image _image;

        public static void Set(float brightness)
        {
            if (!Application.isPlaying)
                return;

            var overlay = Ensure();
            float alpha;
            Color color;
            if (brightness < GraphicsPrefs.DefaultBrightness)
            {
                alpha = (GraphicsPrefs.DefaultBrightness - brightness) / GraphicsPrefs.DefaultBrightness * MaxDark;
                color = Color.black;
            }
            else
            {
                alpha = (brightness - GraphicsPrefs.DefaultBrightness) / (1f - GraphicsPrefs.DefaultBrightness) * MaxBright;
                color = Color.white;
            }

            color.a = alpha;
            overlay._image.color = color;
            overlay._image.enabled = alpha > 0.002f;
        }

        static BrightnessOverlay Ensure()
        {
            if (_instance != null)
                return _instance;

            var go = new GameObject("BrightnessOverlay");
            DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;

            var imageGo = new GameObject("Fill", typeof(RectTransform));
            imageGo.transform.SetParent(go.transform, false);
            var rt = (RectTransform)imageGo.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            _instance = go.AddComponent<BrightnessOverlay>();
            _instance._image = imageGo.AddComponent<Image>();
            _instance._image.raycastTarget = false;
            _instance._image.enabled = false;
            return _instance;
        }

        void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }
    }
}
