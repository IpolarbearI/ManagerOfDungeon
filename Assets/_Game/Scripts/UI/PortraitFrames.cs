using UnityEngine;
using UnityEngine.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// UI 그림을 프레임으로 돌린다 (교감 화면 웨어울프 숨쉬기, 2026-11-30).
    /// 시간 정지(timeScale 0)와 상관없이 실제 시간으로 움직인다. frames가 비면 아무것도 안 한다.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public sealed class PortraitFrames : MonoBehaviour
    {
        Image _image;
        Sprite[] _frames;
        float _fps = 10f;
        float _clock;

        public void Play(Sprite[] frames, float fps)
        {
            _image = GetComponent<Image>();
            _frames = frames;
            _fps = fps > 0f ? fps : 10f;
            _clock = 0f;
            enabled = frames != null && frames.Length > 0;
            if (enabled && _image != null && frames[0] != null)
                _image.sprite = frames[0];
        }

        public void Stop()
        {
            _frames = null;
            enabled = false;
        }

        void Update()
        {
            if (_frames == null || _frames.Length == 0 || _image == null)
                return;
            _clock += Time.unscaledDeltaTime;
            int index = Mathf.FloorToInt(_clock * _fps) % _frames.Length;
            var sprite = _frames[index];
            if (sprite != null && _image.sprite != sprite)
                _image.sprite = sprite;
        }
    }
}
