using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 생활 씬: 용사 파티가 쳐들어오지 않은 평소의 던전.
    /// 배경은 전투용 Dungeon 씬과 같은 아트를 쓰고, 몬스터(현재는 고블린)들이 방 안을 자유롭게 돌아다닌다.
    /// 전투는 Dungeon 씬이 맡는다.
    /// </summary>
    [ExecuteAlways]
    public sealed class LivingScene : MonoBehaviour
    {
        const string BackgroundName = "DungeonMapArt";
        const string MonstersName = "Monsters";

        // 방 바닥(벽 안쪽) 영역, 카메라 화면 비율 기준
        static readonly Rect FloorViewport = Rect.MinMaxRect(0.08f, 0.14f, 0.92f, 0.80f);

        /// <summary>몬스터가 돌아다닐 수 있는 바닥 영역(월드 좌표).</summary>
        public static Rect FloorArea(Camera cam)
        {
            if (cam == null)
                return Rect.MinMaxRect(-8f, -4f, 8f, 3.5f);

            Vector3 min = cam.ViewportToWorldPoint(new Vector3(FloorViewport.xMin, FloorViewport.yMin, 10f));
            Vector3 max = cam.ViewportToWorldPoint(new Vector3(FloorViewport.xMax, FloorViewport.yMax, 10f));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        [Tooltip("진행 중인 게임이 없을 때(씬을 바로 실행 등) 띄울 고블린 수")]
        [SerializeField] int fallbackGoblinCount = 4;

        readonly List<GoblinWander> _flock = new List<GoblinWander>();

        void OnEnable()
        {
            EnsureCamera();
            ApplyBackground();

            if (!Application.isPlaying)
                return;

            GameMusic.PlayDungeon();
            EnsureEventSystem();

            if (GameSession.IsGame)
            {
                // 본 게임: 평소 관리 화면(상단 바 · 설계 메뉴 · 유닛 카드)과 하루 진행.
                // Dungeon 씬과 같은 구성을 쓰고, GameDirector가 이 씬에서는 '생활' 역할을 한다.
                // 고블린은 GameDirector가 유닛에 돌아다니기를 붙인다.
                if (GetComponent<CombatDirector>() == null)
                    gameObject.AddComponent<CombatDirector>();
                if (GetComponent<GameDirector>() == null)
                    gameObject.AddComponent<GameDirector>();
                if (GetComponent<DungeonRoomScreen>() == null)
                    gameObject.AddComponent<DungeonRoomScreen>();
                return;
            }

            // 진행 중인 게임 없이 씬만 실행: 고블린 구경용
            SpawnGoblins();
        }

        static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null)
                return;

            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        // ───────── 카메라 / 배경 (Dungeon 씬과 동일) ─────────

        static void EnsureCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                go.transform.position = new Vector3(0f, 0f, -10f);
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.10f, 0.12f, 1f);
            cam.orthographic = true;
            cam.orthographicSize = 5.625f;
        }

        void ApplyBackground()
        {
            var sprite = PackAssets.DungeonMap();
            var cam = Camera.main;
            if (sprite == null || cam == null)
                return;

            var existing = transform.Find(BackgroundName);
            GameObject go;
            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = new GameObject(BackgroundName);
                go.transform.SetParent(transform, false);
                go.AddComponent<SpriteRenderer>();
            }

            var renderer = go.GetComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = Color.white;
            renderer.sortingOrder = -20;
            renderer.drawMode = SpriteDrawMode.Simple;
            PackAssets.ApplySpriteMaterial(renderer);

            float worldHeight = cam.orthographicSize * 2f;
            float worldWidth = worldHeight * cam.aspect;
            float spriteWidth = sprite.rect.width / sprite.pixelsPerUnit;
            float spriteHeight = sprite.rect.height / sprite.pixelsPerUnit;
            if (spriteWidth < 0.01f || spriteHeight < 0.01f)
                return;

            var camPos = cam.transform.position;
            go.transform.position = new Vector3(camPos.x, camPos.y, 1f);
            go.transform.localScale = new Vector3(worldWidth / spriteWidth, worldHeight / spriteHeight, 1f);
        }

        // ───────── 고블린 ─────────

        void SpawnGoblins()
        {
            var cam = Camera.main;
            if (cam == null)
                return;

            var old = transform.Find(MonstersName);
            if (old != null)
                Destroy(old.gameObject);

            var root = new GameObject(MonstersName).transform;
            root.SetParent(transform, false);

            var area = FloorArea(cam);

            _flock.Clear();
            int count = GoblinCount();
            for (int i = 0; i < count; i++)
            {
                var position = SpawnPoint(area, i, count);
                var view = GoblinView.Spawn(root, position);
                if (view == null)
                    continue;

                view.name = "Goblin_" + (i + 1);
                view.ResetToIdle(Random.value < 0.5f ? Vector3.left : Vector3.right);
                var wander = view.gameObject.AddComponent<GoblinWander>();
                _flock.Add(wander);
                wander.Init(view, area, _flock);
            }
        }

        /// <summary>진행 중인 게임이 있으면 보유한 고블린 수만큼, 없으면 기본값.</summary>
        int GoblinCount()
        {
            if (GameSession.IsGame)
            {
                int n = 0;
                var monsters = GameSession.Current.monsters;
                for (int i = 0; i < monsters.Count; i++)
                {
                    if (monsters[i] != null && monsters[i].speciesId == GameDefs.Goblin)
                        n++;
                }

                return n;
            }

            return Mathf.Max(0, fallbackGoblinCount);
        }

        /// <summary>방 안에 고르게 흩어 놓되 약간씩 어긋나게.</summary>
        static Vector3 SpawnPoint(Rect area, int index, int count)
        {
            int cols = Mathf.CeilToInt(Mathf.Sqrt(count * 2f));
            int rows = Mathf.CeilToInt(count / (float)cols);
            int cx = index % cols;
            int cy = index / cols;
            float x = Mathf.Lerp(area.xMin, area.xMax, (cx + 0.5f) / cols) + Random.Range(-0.4f, 0.4f);
            float y = Mathf.Lerp(area.yMin, area.yMax, (cy + 0.5f) / Mathf.Max(1, rows)) + Random.Range(-0.3f, 0.3f);
            return new Vector3(Mathf.Clamp(x, area.xMin, area.xMax), Mathf.Clamp(y, area.yMin, area.yMax), 0f);
        }
    }
}
