using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 코어 파괴 연출 (2026-12-04). 이 폴더(Scripts/Effects/CoreBreach)에 연출만 모아 두었다.
    /// - 코어 그림(InternalAssets/Core.png)을 세우고, 몇 번 내려치면(흔들림 · 붉은 번쩍임 · 점점 어두워짐)
    ///   마지막에 산산조각(하얀 번쩍임 · 부풀며 사라짐 · 붉은 수정 / 돌 파편 · 카메라 흔들림)이 난다.
    /// - 본 게임: 가진 방을 모두 뚫리면 CombatDirector.EnterCoreRoom이 Spawn으로 세우고, GameDirector가 용사를 코어 앞까지
    ///   걸어오게 한 뒤 PlayBreak(내려칠 때마다 용사 공격 모션)를 기다렸다가 방어 실패로 넘긴다.
    /// - 미리보기: CoreBreachPreview(같은 폴더) 또는 메뉴 'Manager of Dungeon/연출/코어 파괴 미리보기'.
    ///   인스펙터의 ⋮ 메뉴 '재생'으로도 다시 볼 수 있다.
    /// 수치는 인스펙터에서 바꿔 볼 수 있다. 시간은 Time.deltaTime(전투 중 timeScale 1).
    /// </summary>
    public sealed class CoreBreachEffect : MonoBehaviour
    {
        [Header("크기")]
        [Tooltip("코어 그림 높이 (월드 단위)")]
        public float CoreHeight = 3f;

        [Header("내려치기")]
        public int Hits = 4;
        [Tooltip("공격 모션 시작 → 코어가 맞는 순간까지")]
        public float HitDelay = 0.15f;
        [Tooltip("한 번 맞고 다음 공격까지")]
        public float HitInterval = 0.5f;
        public float HitShakeSeconds = 0.25f;
        [Tooltip("첫 타 흔들림 세기. 칠 때마다 HitShakeGrow씩 커진다")]
        public float HitShakePower = 0.06f;
        public float HitShakeGrow = 0.04f;
        public Color HitFlash = new Color(1f, 0.35f, 0.35f, 1f);
        [Tooltip("마지막 타 뒤 코어 색 (금이 간 느낌)")]
        public Color DamagedTint = new Color(0.6f, 0.45f, 0.45f, 1f);

        [Header("산산조각")]
        public float ShatterSeconds = 0.9f;
        public int ShardCount = 18;
        public float CameraShake = 0.18f;
        public Color CrystalShard = new Color(0.85f, 0.12f, 0.15f, 1f);
        public Color StoneShard = new Color(0.45f, 0.42f, 0.42f, 1f);

        SpriteRenderer _renderer;
        Vector3 _home;
        Vector3 _baseScale;
        bool _playing;
        static Sprite _shardSprite;

        public SpriteRenderer Renderer => _renderer;
        public bool IsPlaying => _playing;
        /// <summary>코어 가로 반폭 (용사가 설 자리 계산용)</summary>
        public float HalfWidth => _renderer != null ? _renderer.bounds.extents.x : 1.2f;

        /// <summary>코어를 세운다 (Core.png 한 장, 유닛보다 뒤에 그림).</summary>
        public static CoreBreachEffect Spawn(Vector3 position, Transform parent = null, float height = 3f)
        {
            var go = new GameObject("Core");
            if (parent != null)
                go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(position.x, position.y, 0f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = PackAssets.CoreSprite();
            renderer.sortingOrder = 3;   // 유닛(5) 뒤
            PackAssets.ApplySpriteMaterial(renderer);

            var effect = go.AddComponent<CoreBreachEffect>();
            effect.CoreHeight = height;
            effect.Setup();
            return effect;
        }

        void Awake()
        {
            Setup();
        }

        void Setup()
        {
            if (_renderer == null)
                _renderer = GetComponent<SpriteRenderer>();
            if (_renderer != null && _renderer.sprite == null)
                _renderer.sprite = PackAssets.CoreSprite();
            if (_renderer != null && _renderer.sprite != null)
            {
                float h = _renderer.sprite.bounds.size.y;
                float k = h > 0.0001f ? CoreHeight / h : 1f;
                transform.localScale = new Vector3(k, k, 1f);
            }
            _home = transform.position;
            _baseScale = transform.localScale;
        }

        /// <summary>처음 모습으로 (다시 재생할 때).</summary>
        public void ResetCore()
        {
            StopAllCoroutines();
            _playing = false;
            gameObject.SetActive(true);
            transform.position = _home;
            transform.localScale = _baseScale;
            if (_renderer != null)
            {
                _renderer.color = Color.white;
                _renderer.enabled = true;
            }
        }

        /// <summary>처음부터 다시 재생 (미리보기 · 인스펙터 메뉴).</summary>
        [ContextMenu("재생")]
        public void Replay()
        {
            if (!Application.isPlaying)
            {
                Debug.Log("[코어 파괴] Play 모드에서 재생할 수 있습니다.");
                return;
            }
            ResetCore();
            StartCoroutine(PlayBreak(null));
        }

        /// <summary>
        /// 내려치기 Hits번 → 산산조각. onHit(타 번호 0~)은 공격 모션을 시작할 때마다 불린다(용사 공격 모션 등).
        /// 끝나면 코어는 보이지 않는다(ResetCore로 되돌림).
        /// </summary>
        public IEnumerator PlayBreak(System.Action<int> onHit)
        {
            _playing = true;
            _home = transform.position;
            _baseScale = transform.localScale;

            for (int hit = 0; hit < Hits; hit++)
            {
                onHit?.Invoke(hit);
                yield return new WaitForSeconds(HitDelay);
                StartCoroutine(Shake(HitShakeSeconds, HitShakePower + HitShakeGrow * hit));
                if (_renderer != null)
                {
                    float damage = (hit + 1) / (float)Mathf.Max(1, Hits);
                    StartCoroutine(Flash(HitFlash, Color.Lerp(Color.white, DamagedTint, damage), 0.2f));
                }
                yield return new WaitForSeconds(HitInterval);
            }

            yield return Shatter();
            _playing = false;
        }

        IEnumerator Shake(float seconds, float power)
        {
            float t = 0f;
            while (t < seconds)
            {
                transform.position = _home + (Vector3)(Random.insideUnitCircle * power);
                t += Time.deltaTime;
                yield return null;
            }
            transform.position = _home;
        }

        IEnumerator Flash(Color flash, Color after, float seconds)
        {
            if (_renderer == null)
                yield break;
            float t = 0f;
            while (t < seconds)
            {
                _renderer.color = Color.Lerp(flash, after, t / seconds);
                t += Time.deltaTime;
                yield return null;
            }
            _renderer.color = after;
        }

        /// <summary>하얗게 번쩍 → 부풀며 사라짐 · 파편 · 카메라 흔들림.</summary>
        IEnumerator Shatter()
        {
            var cam = Camera.main;
            Vector3 camHome = cam != null ? cam.transform.position : Vector3.zero;

            if (_shardSprite == null)
            {
                _shardSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f);
                _shardSprite.hideFlags = HideFlags.DontSave;
            }

            var shards = new List<Shard>();
            for (int i = 0; i < ShardCount; i++)
            {
                var go = new GameObject("CoreShard");
                go.transform.position = _home + (Vector3)(Random.insideUnitCircle * 0.6f);
                go.transform.localScale = Vector3.one * Random.Range(0.12f, 0.32f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _shardSprite;
                sr.sortingOrder = 6;
                PackAssets.ApplySpriteMaterial(sr);
                sr.color = Random.value < 0.6f ? CrystalShard : StoneShard;
                Vector2 dir = Random.insideUnitCircle.normalized;
                shards.Add(new Shard
                {
                    Tr = go.transform,
                    Sr = sr,
                    Vel = new Vector3(dir.x, dir.y + 0.6f, 0f) * Random.Range(3f, 7f),
                    Spin = Random.Range(-540f, 540f)
                });
            }

            float t = 0f;
            while (t < ShatterSeconds)
            {
                float k = t / ShatterSeconds;
                if (_renderer != null)
                    _renderer.color = Color.Lerp(Color.white, new Color(1f, 0.4f, 0.4f, 0f), k);
                transform.localScale = _baseScale * (1f + 0.25f * k);
                if (cam != null)
                    cam.transform.position = camHome + (Vector3)(Random.insideUnitCircle * CameraShake * (1f - k));
                for (int i = 0; i < shards.Count; i++)
                {
                    var s = shards[i];
                    if (s.Tr == null)
                        continue;
                    s.Vel += Vector3.down * 9f * Time.deltaTime;
                    s.Tr.position += s.Vel * Time.deltaTime;
                    s.Tr.Rotate(0f, 0f, s.Spin * Time.deltaTime);
                    var c = s.Sr.color;
                    c.a = 1f - k;
                    s.Sr.color = c;
                }
                t += Time.deltaTime;
                yield return null;
            }

            if (cam != null)
                cam.transform.position = camHome;
            for (int i = 0; i < shards.Count; i++)
            {
                if (shards[i].Tr != null)
                    Destroy(shards[i].Tr.gameObject);
            }
            // 코어는 사라진 채로 둔다 (ResetCore로 다시 보인다)
            if (_renderer != null)
                _renderer.enabled = false;
        }

        sealed class Shard
        {
            public Transform Tr;
            public SpriteRenderer Sr;
            public Vector3 Vel;
            public float Spin;
        }
    }
}
