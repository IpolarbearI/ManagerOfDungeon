using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 화면 전체 검은 막 (2026-11-30). 씬을 넘어가도 남아 있어서
    /// '검게 → 씬 전환 → 서서히 밝게'를 이어서 할 수 있다. 시간 정지(timeScale 0)와 상관없이 실제 시간으로 움직인다.
    /// 막은 클릭을 막지 않는다(raycastTarget = false).
    /// </summary>
    public sealed class ScreenFader : MonoBehaviour
    {
        static ScreenFader _instance;

        Image _image;
        Coroutine _running;

        static ScreenFader Instance
        {
            get
            {
                if (_instance != null)
                    return _instance;

                var go = new GameObject("ScreenFader");
                DontDestroyOnLoad(go);
                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 32000;

                var imageGo = new GameObject("Black", typeof(RectTransform));
                imageGo.transform.SetParent(go.transform, false);
                var rect = (RectTransform)imageGo.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;

                _instance = go.AddComponent<ScreenFader>();
                _instance._image = imageGo.AddComponent<Image>();
                _instance._image.color = new Color(0f, 0f, 0f, 0f);
                _instance._image.raycastTarget = false;
                return _instance;
            }
        }

        /// <summary>지금 막의 진하기(0 = 투명, 1 = 완전히 검정).</summary>
        public static float Alpha => _instance != null && _instance._image != null ? _instance._image.color.a : 0f;

        public static void SetAlpha(float alpha)
        {
            var fader = Instance;
            fader.Stop();
            fader.Apply(alpha);
        }

        /// <summary>지금 진하기에서 target까지 seconds 동안 바꾼다. 다 끝날 때까지 기다리려면 yield return.</summary>
        public static Coroutine FadeTo(float target, float seconds)
        {
            var fader = Instance;
            fader.Stop();
            fader._running = fader.StartCoroutine(fader.Run(target, seconds));
            return fader._running;
        }

        void Stop()
        {
            if (_running != null)
                StopCoroutine(_running);
            _running = null;
        }

        IEnumerator Run(float target, float seconds)
        {
            float from = _image.color.a;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                Apply(Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds))));
                yield return null;
            }

            Apply(target);
            _running = null;
        }

        void Apply(float alpha)
        {
            if (_image == null)
                return;
            _image.color = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha));
            _image.enabled = alpha > 0.001f;
        }
    }
}
