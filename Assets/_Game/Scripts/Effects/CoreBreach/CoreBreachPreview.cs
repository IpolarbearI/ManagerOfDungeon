using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 코어 파괴 연출 미리보기 (2026-12-04). 빈 씬의 아무 오브젝트에 붙이고 Play하면 바로 재생된다.
    /// 메뉴 'Manager of Dungeon/연출/코어 파괴 미리보기'가 이 폴더에 미리보기 씬을 만들어 열고 Play까지 해 준다.
    /// - 용사 3명(전사 · 궁수 · 마법사 그림)이 왼쪽에서 걸어와 코어를 내려치고 → 코어가 산산조각.
    /// - Space 또는 R: 처음부터 다시. 인스펙터 ⋮ 메뉴 '재생'도 같다.
    /// - 연출 수치는 만들어진 Core 오브젝트의 CoreBreachEffect 인스펙터에서 바꿔 보며 확인할 수 있다.
    /// </summary>
    public sealed class CoreBreachPreview : MonoBehaviour
    {
        [Tooltip("Play하면 바로 재생")]
        public bool PlayOnStart = true;
        [Tooltip("용사 그림도 함께 (끄면 코어만)")]
        public bool WithHeroes = true;
        [Tooltip("용사 걷는 속도 (월드 단위/초)")]
        public float HeroSpeed = 3.5f;
        [Tooltip("코어 방 배경(InternalAssets/dungeon/Core_Map.png)을 깐다")]
        public bool WithCoreMap = true;
        [Tooltip("코어 위치 (방 기준 0~1 비율). 게임과 같은 값")]
        public Vector2 CoreFraction = new Vector2(0.70f, 0.52f);

        static readonly string[] HeroJobs = { GameDefs.Warrior, GameDefs.Archer, GameDefs.Mage };

        CoreBreachEffect _core;
        readonly List<GoblinView> _heroes = new List<GoblinView>();
        readonly List<Vector3> _starts = new List<Vector3>();
        readonly List<Vector3> _spots = new List<Vector3>();
        Coroutine _run;

        void Start()
        {
            if (!Application.isPlaying)
                return;
            EnsureCamera();
            Build();
            if (PlayOnStart)
                Replay();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.rKey.wasPressedThisFrame))
                Replay();
        }

        void OnGUI()
        {
            GUI.Label(new Rect(16f, 12f, 700f, 24f), "코어 파괴 연출 미리보기 · Space / R: 다시 재생");
        }

        static void EnsureCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.orthographic = true;
            cam.orthographicSize = 5.625f;   // 게임과 같은 화면 크기
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.12f, 0.12f, 1f);
            EnsureGlobalLight();
        }

        /// <summary>
        /// 빈 씬에는 2D 조명이 없어 URP 2D의 '빛 받는' 스프라이트(용사 그림 등)가 검게 보일 수 있다.
        /// URP가 있으면 전역 2D 조명을 하나 둔다(리플렉션: URP 패키지가 없어도 컴파일되게).
        /// </summary>
        static void EnsureGlobalLight()
        {
            var type = System.Type.GetType("UnityEngine.Rendering.Universal.Light2D, Unity.RenderPipelines.Universal.Runtime");
            if (type == null || Object.FindAnyObjectByType(type) != null)
                return;
            var go = new GameObject("Global Light 2D (미리보기)");
            var light = go.AddComponent(type);
            var prop = type.GetProperty("lightType");
            if (prop != null && prop.CanWrite)
            {
                try
                {
                    prop.SetValue(light, System.Enum.Parse(prop.PropertyType, "Global"));
                }
                catch (System.Exception)
                {
                }
            }
        }

        void OnDestroy()
        {
            RoomLayout.CoreRoomActive = false;
        }

        void Build()
        {
            var cam = Camera.main;
            if (WithCoreMap)
            {
                RoomLayout.CoreRoomActive = true;   // 게임의 코어 방과 같은 배경 · 좌표
                RoomLayout.ApplyBackground(transform, "CoreMap", cam);
            }
            Vector3 corePos = WithCoreMap ? RoomLayout.ToWorld(cam, CoreFraction.x, CoreFraction.y) : new Vector3(4.5f, 0f, 0f);
            _core = CoreBreachEffect.Spawn(corePos, transform);

            if (!WithHeroes)
                return;
            float half = _core.HalfWidth;
            for (int i = 0; i < HeroJobs.Length; i++)
            {
                float lane = (i - 1) * 0.9f;
                // 왼쪽 통로 안쪽에서 나와 코어로 걸어간다 (게임의 코어 방과 같은 자리)
                var start = WithCoreMap ? RoomLayout.ToWorld(cam, CombatDirector.CoreHeroStartX - i * 0.045f, CombatDirector.CoreHeroLaneY) + new Vector3(0f, lane * 0.3f, 0f)
                    : new Vector3(-9.5f - i * 0.8f, corePos.y + lane, 0f);
                var spot = new Vector3(corePos.x - half - 0.6f, corePos.y + lane, 0f);
                var view = GoblinView.SpawnHero(transform, start, HeroJobs[i]);
                if (view == null)
                    continue;
                _heroes.Add(view);
                _starts.Add(start);
                _spots.Add(spot);
            }
        }

        /// <summary>처음부터 다시.</summary>
        [ContextMenu("재생")]
        public void Replay()
        {
            if (!Application.isPlaying || _core == null)
                return;
            if (_run != null)
                StopCoroutine(_run);
            _core.ResetCore();
            for (int i = 0; i < _heroes.Count; i++)
            {
                if (_heroes[i] == null)
                    continue;
                _heroes[i].transform.position = _starts[i];
                _heroes[i].ResetToIdle(Vector3.right);
            }
            _run = StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            // 걸어오기
            bool all = _heroes.Count == 0;
            float t = 0f;
            while (!all && t < 8f)
            {
                all = true;
                for (int i = 0; i < _heroes.Count; i++)
                {
                    var view = _heroes[i];
                    if (view == null)
                        continue;
                    Vector3 to = _spots[i] - view.transform.position;
                    float step = HeroSpeed * Time.deltaTime;
                    if (to.magnitude <= step)
                    {
                        view.transform.position = _spots[i];
                        view.SetMoving(false, Vector3.right);
                        continue;
                    }
                    all = false;
                    view.transform.position += to.normalized * step;
                    view.Face(to);
                    view.SetMoving(true, to);
                }
                t += Time.deltaTime;
                yield return null;
            }
            for (int i = 0; i < _heroes.Count; i++)
                _heroes[i]?.SetMoving(false, Vector3.right);

            yield return new WaitForSeconds(0.3f);

            // 내려치기 → 산산조각
            yield return _core.PlayBreak(hit =>
            {
                for (int i = 0; i < _heroes.Count; i++)
                {
                    if (_heroes[i] == null)
                        continue;
                    _heroes[i].Face(Vector3.right);
                    _heroes[i].PlayAttack();
                }
            });
            _run = null;
        }
    }
}
