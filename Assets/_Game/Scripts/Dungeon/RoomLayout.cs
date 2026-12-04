using UnityEngine;
using UnityEngine.SceneManagement;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 던전 방 배치 기준 (2026-11-30).
    /// 방 그림 3종(InternalAssets/dungeon/*_1 · _2 · _3) × 씬 3종(일상 Daily · 전투 battle · 설계 normal).
    ///  - 0번(_1)이 기본 방: 카메라 화면을 꼭 채운다. 그림 1픽셀 = 화면 기준 크기를 여기서 정한다.
    ///  - 1번(_2) · 2번(_3)은 설계 씬에서 사는 방. 같은 픽셀 비율로 그리므로 화면보다 크면
    ///    RoomCameraPan이 마우스 위치를 따라 카메라를 움직인다.
    /// 저장 좌표(posX/posY)는 카메라 화면이 아니라 '방 그림' 기준 0~1 비율이다.
    /// 기본 방은 방 = 화면이라 예전 저장 좌표와 그대로 같다.
    /// </summary>
    public static class RoomLayout
    {
        public enum SceneKind { Daily, Battle, Design }

        public const int RoomCount = 3;

        /// <summary>
        /// 코어 방 (2026-12-04): 가진 방을 모두 뚫렸을 때 코어 파괴 연출이 벌어지는 방. 그림 InternalAssets/dungeon/Core_Map.png.
        /// 가진 방 목록과는 따로이고, CoreRoomActive인 동안만 ActiveRoom이 이 번호가 된다.
        /// </summary>
        public const int CoreRoomIndex = 3;
        public static bool CoreRoomActive { get; set; }

        /// <summary>방 그림 픽셀 크기(_1 · _2 · _3). 씬마다 1px 차이가 있어 기준값을 고정한다.</summary>
        static readonly Vector2[] RoomPixels =
        {
            new Vector2(1672f, 941f),
            new Vector2(1448f, 1086f),
            new Vector2(1932f, 814f),
            new Vector2(1536f, 1024f),   // 코어 방 (Core_Map)
        };

        // 몬스터가 돌아다니고 함정을 놓는 바닥 = 방 그림 가장자리에서 이만큼(px, 기본 방 기준) 안쪽.
        // 기본 방은 예전 화면 비율(0.08~0.92 × 0.14~0.80)과 같다.
        const float FloorMarginLeftPx = 1672f * 0.08f;
        const float FloorMarginRightPx = 1672f * 0.08f;
        const float FloorMarginBottomPx = 941f * 0.14f;
        const float FloorMarginTopPx = 941f * 0.20f;

        /// <summary>지금 쓰는 방(0 = 기본 방). 진행 중인 게임이 없으면 기본 방.</summary>
        public static int ActiveRoom
        {
            get
            {
                if (CoreRoomActive)
                    return CoreRoomIndex;
                if (!GameSession.IsGame)
                    return 0;
                return Mathf.Clamp(GameSession.Current.activeRoom, 0, RoomCount - 1);
            }
        }

        public static SceneKind CurrentKind
        {
            get
            {
                string name = SceneManager.GetActiveScene().name;
                if (name == GameSession.LivingScene)
                    return SceneKind.Daily;
                if (name == GameSession.DesignScene)
                    return SceneKind.Design;
                return SceneKind.Battle;
            }
        }

        public static Vector2 PixelSize(int room) => RoomPixels[Mathf.Clamp(room, 0, RoomPixels.Length - 1)];

        /// <summary>카메라가 움직이기 전 원래 자리(방 중심).</summary>
        public static Vector2 Center(Camera cam)
        {
            if (cam == null)
                return Vector2.zero;
            if (!Application.isPlaying)
                return cam.transform.position;
            var pan = RoomCameraPan.Ensure(cam);
            return pan != null ? pan.Home : (Vector2)cam.transform.position;
        }

        /// <summary>움직이지 않은 카메라 한 화면의 월드 크기.</summary>
        public static Vector2 ViewSize(Camera cam)
        {
            if (cam == null)
                return new Vector2(20f, 11.25f);
            float h = cam.orthographicSize * 2f;
            return new Vector2(h * cam.aspect, h);
        }

        /// <summary>월드 단위 / 그림 픽셀. 기본 방이 화면을 꼭 채우는 비율.</summary>
        static Vector2 WorldPerPixel(Camera cam)
        {
            var view = ViewSize(cam);
            var basePx = RoomPixels[0];
            return new Vector2(view.x / basePx.x, view.y / basePx.y);
        }

        /// <summary>방 그림 전체가 차지하는 월드 영역.</summary>
        public static Rect WorldRect(Camera cam, int room)
        {
            var scale = WorldPerPixel(cam);
            var px = PixelSize(room);
            var size = new Vector2(px.x * scale.x, px.y * scale.y);
            var center = Center(cam);
            return new Rect(center - size * 0.5f, size);
        }

        public static Rect WorldRect(Camera cam) => WorldRect(cam, ActiveRoom);

        /// <summary>방 기준 0~1 비율 → 월드 좌표.</summary>
        public static Vector3 ToWorld(Camera cam, float x, float y)
        {
            if (cam == null)
                return new Vector3((x - 0.5f) * 12f, (y - 0.5f) * 6f, 0f);
            var r = WorldRect(cam);
            return new Vector3(Mathf.LerpUnclamped(r.xMin, r.xMax, x), Mathf.LerpUnclamped(r.yMin, r.yMax, y), 0f);
        }

        /// <summary>월드 좌표 → 방 기준 0~1 비율.</summary>
        public static Vector2 ToFraction(Camera cam, Vector3 world)
        {
            if (cam == null)
                return new Vector2(world.x / 12f + 0.5f, world.y / 6f + 0.5f);
            var r = WorldRect(cam);
            return new Vector2((world.x - r.xMin) / r.width, (world.y - r.yMin) / r.height);
        }

        /// <summary>바닥 영역(방 기준 0~1 비율).</summary>
        public static Rect FloorFraction(int room)
        {
            var px = PixelSize(room);
            return Rect.MinMaxRect(
                FloorMarginLeftPx / px.x,
                FloorMarginBottomPx / px.y,
                1f - FloorMarginRightPx / px.x,
                1f - FloorMarginTopPx / px.y);
        }

        /// <summary>바닥 영역(월드 좌표).</summary>
        public static Rect FloorArea(Camera cam)
        {
            if (cam == null)
                return Rect.MinMaxRect(-8f, -4f, 8f, 3.5f);
            var f = FloorFraction(ActiveRoom);
            var min = ToWorld(cam, f.xMin, f.yMin);
            var max = ToWorld(cam, f.xMax, f.yMax);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>
        /// 배경 그림을 깐다(이름이 같은 자식이 있으면 다시 쓴다). 지금 씬 · 지금 방 그림을 방 영역에 맞춰 늘린다.
        /// </summary>
        public static void ApplyBackground(Transform parent, string childName, Camera cam)
        {
            if (parent == null || cam == null)
                return;
            int room = ActiveRoom;
            var sprite = PackAssets.RoomBackground(CurrentKind, room);
            if (sprite == null)
                return;

            var existing = parent.Find(childName);
            GameObject go;
            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = new GameObject(childName);
                go.transform.SetParent(parent, false);
            }

            var renderer = go.GetComponent<SpriteRenderer>();
            if (renderer == null)
                renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = Color.white;
            renderer.sortingOrder = -20;
            renderer.drawMode = SpriteDrawMode.Simple;
            PackAssets.ApplySpriteMaterial(renderer);

            float spriteWidth = sprite.rect.width / sprite.pixelsPerUnit;
            float spriteHeight = sprite.rect.height / sprite.pixelsPerUnit;
            if (spriteWidth < 0.01f || spriteHeight < 0.01f)
                return;

            var rect = WorldRect(cam, room);
            go.transform.position = new Vector3(rect.center.x, rect.center.y, 1f);
            go.transform.localScale = new Vector3(rect.width / spriteWidth, rect.height / spriteHeight, 1f);

            if (Application.isPlaying)
                RoomCameraPan.Ensure(cam)?.SetRoom(rect);
        }

        /// <summary>방을 바꿀 때: 저장된 몬스터 · 함정 위치를 새 방 바닥 안으로 넣는다(비율은 유지).</summary>
        public static void ClampStateToRoom(GameState state, int room)
        {
            if (state == null)
                return;
            var f = FloorFraction(room);
            for (int i = 0; i < state.monsters.Count; i++)
            {
                var m = state.monsters[i];
                if (m == null)
                    continue;
                m.posX = Mathf.Clamp(m.posX, f.xMin, f.xMax);
                m.posY = Mathf.Clamp(m.posY, f.yMin, f.yMax);
            }

            for (int i = 0; i < state.traps.Count; i++)
            {
                var t = state.traps[i];
                if (t == null)
                    continue;
                t.posX = Mathf.Clamp(t.posX, f.xMin, f.xMax);
                t.posY = Mathf.Clamp(t.posY, f.yMin, f.yMax);
            }
        }
    }
}
