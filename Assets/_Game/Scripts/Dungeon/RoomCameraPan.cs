using UnityEngine;
using UnityEngine.InputSystem;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 방이 화면보다 클 때 마우스 위치를 따라 카메라를 움직인다.
    /// 마우스가 화면 왼쪽 끝 → 방 왼쪽 끝, 오른쪽 끝 → 방 오른쪽 끝 (위아래도 같다).
    /// 화면보다 작은 축은 가운데에 고정한다. 기본 방(_1)은 화면과 크기가 같아 움직이지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoomCameraPan : MonoBehaviour
    {
        // 화면 가장자리 이만큼(비율)은 '끝'으로 본다. 손이 화면 끝까지 가지 않아도 방 끝이 보이게.
        const float EdgeDeadZone = 0.08f;
        const float SmoothTime = 0.18f;

        Camera _cam;
        Vector2 _home;
        Rect _room;
        bool _hasRoom;
        Vector2 _velocity;

        /// <summary>카메라가 움직이기 전 원래 자리.</summary>
        public Vector2 Home => _home;

        public static RoomCameraPan Ensure(Camera cam)
        {
            if (cam == null)
                return null;
            var pan = cam.GetComponent<RoomCameraPan>();
            if (pan == null)
            {
                pan = cam.gameObject.AddComponent<RoomCameraPan>();
                pan.Init(cam);
            }

            return pan;
        }

        void Init(Camera cam)
        {
            _cam = cam;
            _home = cam.transform.position;
        }

        void Awake()
        {
            if (_cam == null)
                Init(GetComponent<Camera>());
        }

        public void SetRoom(Rect room)
        {
            _room = room;
            _hasRoom = true;
            _velocity = Vector2.zero;
            SnapTo(Target(MouseViewport()));
        }

        void LateUpdate()
        {
            if (!_hasRoom || _cam == null)
                return;

            Vector2 target = Target(MouseViewport());
            Vector2 current = _cam.transform.position;
            Vector2 next = Vector2.SmoothDamp(current, target, ref _velocity, SmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            SnapTo(next);
        }

        /// <summary>마우스 위치(0~1). 창 밖이거나 마우스가 없으면 가운데.</summary>
        static Vector2 MouseViewport()
        {
            var mouse = Mouse.current;
            if (mouse == null || !Application.isFocused || Screen.width <= 0 || Screen.height <= 0)
                return new Vector2(0.5f, 0.5f);
            Vector2 p = mouse.position.ReadValue();
            return new Vector2(Mathf.Clamp01(p.x / Screen.width), Mathf.Clamp01(p.y / Screen.height));
        }

        Vector2 Target(Vector2 mouse)
        {
            var view = RoomLayout.ViewSize(_cam);
            return new Vector2(
                Axis(_room.xMin, _room.xMax, view.x, mouse.x),
                Axis(_room.yMin, _room.yMax, view.y, mouse.y));
        }

        static float Axis(float min, float max, float view, float mouse)
        {
            float slack = (max - min) - view;
            float center = (min + max) * 0.5f;
            if (slack <= 0.001f)
                return center;
            float t = Mathf.InverseLerp(EdgeDeadZone, 1f - EdgeDeadZone, mouse);
            return center + (t - 0.5f) * slack;
        }

        void SnapTo(Vector2 p)
        {
            var t = _cam.transform;
            t.position = new Vector3(p.x, p.y, t.position.z);
        }
    }
}
