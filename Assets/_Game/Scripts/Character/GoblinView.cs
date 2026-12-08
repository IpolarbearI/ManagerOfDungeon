using UnityEngine;

namespace ManagerOfDungeon
{
    public sealed class GoblinView : MonoBehaviour
    {
        Animator _animator;
        SpriteRenderer _spriteRenderer;
        SpriteRenderer _bowRenderer;
        Vector3 _facing = Vector3.left;
        Vector3 _homeFacing = Vector3.left;

        // 프레임 그림 모드 (웨어울프): 애니메이터 없이 WerewolfArt 프레임을 직접 돌린다
        bool _frameMode;
        bool _walking;
        int _dir = WerewolfArt.South;
        float _frameClock;
        float _attackTime;
        float _hurtTime;
        bool _dead;
        bool _lunging;
        Vector3 _lungeBase;
        const float AttackLunge = 0.22f;
        const float HurtFlash = 0.15f;
        // 풀 버전 동작 (2026-12-01): 공격 Bite · Bash 번갈아, 피격 Hurt, 죽음 Death (9프레임씩)
        bool _oneShotOn;
        WerewolfArt.Anim _oneShot;
        float _oneShotClock;
        float _oneShotFps;
        float _deathClock;
        bool _bashNext;
        const float AttackFps = 15f;   // 9프레임 = 0.6초 (공속 1.0보다 짧게)
        const float HurtFps = 18f;     // 0.5초
        const float DeathFps = 10f;

        // 크기 (11-18): 고블린 0.725 → 0.6525, 용사 0.825 → 0.7425 (각각 0.9배)
        public static GoblinView Spawn(Transform parent, Vector3 worldPosition)
        {
            return Spawn(
                parent,
                worldPosition,
                PackAssets.GoblinPrefab,
                PackAssets.GoblinIdle,
                ResourceIds.CharGoblinIdle,
                0.6525f,
                Vector3.left);
        }

        /// <summary>종족별 몬스터 그림 (Beta): 고블린 / 오크 / 웨어울프(Werewolf Berserker). 없으면 고블린 그림.</summary>
        public static GoblinView SpawnMonster(Transform parent, Vector3 worldPosition, string speciesId)
        {
            if (string.IsNullOrEmpty(speciesId) || GameDefs.IsGoblin(speciesId))
                return Spawn(parent, worldPosition);

            if (speciesId == GameDefs.Werewolf)
            {
                var wolf = SpawnWerewolf(parent, worldPosition);
                if (wolf != null)
                    return wolf;
            }

            PackAssets.MonsterArt(speciesId, out var prefab, out var idle);
            float scale = speciesId == GameDefs.Orc ? 0.76f : 0.72f;
            var view = Spawn(parent, worldPosition, prefab, idle, "Monster_" + speciesId, scale, Vector3.left);
            return view != null ? view : Spawn(parent, worldPosition);
        }

        /// <summary>상인 NPC 그림 (Merchant.prefab). 없으면 null.</summary>
        public static GoblinView SpawnMerchant(Transform parent, Vector3 worldPosition)
        {
            return Spawn(parent, worldPosition, PackAssets.MerchantPrefab, PackAssets.MerchantIdle, "Merchant", 0.7425f, Vector3.right);
        }

        public static GoblinView SpawnArcher(Transform parent, Vector3 worldPosition)
        {
            return Spawn(
                parent,
                worldPosition,
                PackAssets.ArcherPrefab,
                PackAssets.ArcherIdle,
                ResourceIds.CharHeroArcher,
                0.7425f,
                Vector3.right);
        }

        /// <summary>
        /// 용사 그림 (Fantasy Mega Pack): 전사 = Hero, 궁수 = Archer, 마법사 = Archer 프리팹에 mage 애니메이터.
        /// 프리팹이 없으면 null (호출한 쪽이 예전 그림으로 대신한다).
        /// </summary>
        public static GoblinView SpawnHero(Transform parent, Vector3 worldPosition, string jobId)
        {
            if (jobId == GameDefs.Mage)
                return Spawn(parent, worldPosition, PackAssets.HeroArcherPrefab, PackAssets.HeroMageIdle,
                    ResourceIds.CharHeroArcher, 0.7425f, Vector3.right, PackAssets.HeroMageController);
            if (jobId == GameDefs.Archer)
                // 11-18: 팩의 궁수는 해골이라 사람(마을 사람)으로. 활 그림은 붙이지 않고 공격은 화살로 보여 준다.
                return Spawn(parent, worldPosition, PackAssets.ArcherPrefab, PackAssets.ArcherIdle,
                    ResourceIds.CharHeroArcher, 0.7425f, Vector3.right);
            return Spawn(parent, worldPosition, PackAssets.HeroWarriorPrefab, PackAssets.HeroWarriorIdle,
                "Warrior", 0.7425f, Vector3.right);
        }

        /// <summary>
        /// 웨어울프: 프리팹 없이 SpriteRenderer 하나 + 프레임 그림. 크기는 오크 그림 키에 맞춘다
        /// (오크 그림을 못 찾으면 약 1.1 유닛).
        /// </summary>
        static GoblinView SpawnWerewolf(Transform parent, Vector3 worldPosition)
        {
            var first = WerewolfArt.Frame(false, WerewolfArt.DirIndex(Vector3.left), 0);
            if (first == null)
                return null;

            var go = new GameObject("Monster_" + GameDefs.Werewolf);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPosition;

            // 12-08: 오크와 같은 키로. 예전에는 오크 그림 캔버스 전체(256px, 위아래 빈칸 포함)에 맞춰서
            // 실제 보이는 오크(옆모습 약 176px)보다 1.6배쯤 컸다. 이제 보이는 키끼리 맞춘다.
            const float OrcVisibleFraction = 176f / 256f;   // orc/idle/left_0.png: 보이는 키 / 캔버스
            const float WerewolfVisiblePixels = 30f;        // Idle/west/frame_00.png: 보이는 키(px)
            float targetHeight = 1.05f;
            var orc = PackAssets.LoadSprite(PackAssets.OrcIdle);
            if (orc != null)
                targetHeight = Mathf.Clamp(orc.bounds.size.y * OrcVisibleFraction * 0.76f, 0.5f, 2.5f);
            float scale = targetHeight / (WerewolfVisiblePixels / 100f);
            go.transform.localScale = new Vector3(scale, scale, 1f);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = first;
            PackAssets.ApplySpriteMaterial(renderer);
            renderer.sortingOrder = 20;

            var view = go.AddComponent<GoblinView>();
            view._frameMode = true;
            view._spriteRenderer = renderer;
            view._homeFacing = Vector3.left;
            view.ResetToIdle(Vector3.left);
            return view;
        }

        void Update()
        {
            if (!_frameMode || _spriteRenderer == null)
                return;

            float dt = Time.deltaTime;
            _frameClock += dt;
            if (_attackTime > 0f) _attackTime -= dt;
            if (_hurtTime > 0f) _hurtTime -= dt;

            if (_dead)
            {
                EndLunge();
                if (WerewolfArt.Has(WerewolfArt.Anim.Death))
                {
                    // 쓰러지는 9프레임을 한 번 보여 주고 마지막 프레임에서 멈춘다
                    _deathClock += dt;
                    int deathFrame = Mathf.Min(WerewolfArt.FrameCount - 1, Mathf.FloorToInt(_deathClock * DeathFps));
                    var deathSprite = WerewolfArt.Frame(WerewolfArt.Anim.Death, _dir, deathFrame);
                    if (deathSprite != null)
                        _spriteRenderer.sprite = deathSprite;
                    _spriteRenderer.color = Color.white;
                }
                else
                {
                    _spriteRenderer.color = new Color(0.35f, 0.35f, 0.38f, 0.75f);
                }
                return;
            }

            // 공격 · 피격 한 번 재생 → 끝나면 Idle/Walk 반복으로
            if (_oneShotOn)
            {
                _oneShotClock += dt;
                int shotFrame = Mathf.FloorToInt(_oneShotClock * _oneShotFps);
                if (shotFrame >= WerewolfArt.FrameCount)
                {
                    _oneShotOn = false;
                }
                else
                {
                    var shotSprite = WerewolfArt.Frame(_oneShot, _dir, shotFrame);
                    if (shotSprite != null)
                        _spriteRenderer.sprite = shotSprite;
                    _spriteRenderer.color = Color.white;
                    return;
                }
            }

            int frame = Mathf.FloorToInt(_frameClock * WerewolfArt.Fps);
            var sprite = WerewolfArt.Frame(_walking, _dir, frame);
            if (sprite != null)
                _spriteRenderer.sprite = sprite;

            // (그림이 없을 때만) 공격: 바라보는 쪽으로 짧게 덤벼들었다 돌아온다
            if (_attackTime > 0f && _lunging)
            {
                float t = 1f - _attackTime / AttackLunge;
                transform.localPosition = _lungeBase + _facing.normalized * (Mathf.Sin(t * Mathf.PI) * 0.18f);
            }
            else
            {
                EndLunge();
            }

            // (그림이 없을 때만) 피격: 붉게 번쩍
            _spriteRenderer.color = _hurtTime > 0f ? new Color(1f, 0.45f, 0.45f, 1f) : Color.white;
        }

        void PlayOnce(WerewolfArt.Anim anim, float fps)
        {
            _oneShot = anim;
            _oneShotFps = fps;
            _oneShotClock = 0f;
            _oneShotOn = true;
        }

        void EndLunge()
        {
            if (!_lunging)
                return;
            _lunging = false;
            transform.localPosition = _lungeBase;
        }

        static GoblinView Spawn(
            Transform parent,
            Vector3 worldPosition,
            string prefabPath,
            string idleSpritePath,
            string objectName,
            float scale,
            Vector3 facing,
            string controllerPath = null)
        {
            var prefab = PackAssets.LoadPrefab(prefabPath);
            if (prefab == null)
                return null;

            var instance = Object.Instantiate(prefab, worldPosition, Quaternion.identity, parent);
            instance.name = objectName;
            instance.transform.localScale = new Vector3(scale, scale, 1f);
            DisablePhysics(instance);

            // 팩 프리팹에 붙은 조작 스크립트(TopDownCharacterController 등)는 끈다
            var behaviours = instance.GetComponents<MonoBehaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] != null && !(behaviours[i] is GoblinView))
                    behaviours[i].enabled = false;
            }

            // 같은 팩의 다른 직업 애니메이터로 바꿔 끼우기 (마법사)
            if (!string.IsNullOrEmpty(controllerPath))
            {
                var controller = PackAssets.LoadController(controllerPath);
                var anim = instance.GetComponent<Animator>();
                if (controller != null && anim != null)
                    anim.runtimeAnimatorController = controller;
                var renderer = instance.GetComponent<SpriteRenderer>();
                var idle = PackAssets.LoadSprite(idleSpritePath);
                if (renderer != null && idle != null)
                    renderer.sprite = idle;
            }

            var view = instance.GetComponent<GoblinView>();
            if (view == null)
                view = instance.AddComponent<GoblinView>();
            view.Bind(idleSpritePath);
            view._homeFacing = facing.sqrMagnitude > 0.0001f ? facing.normalized : Vector3.left;
            view.ResetToIdle(view._homeFacing);
            return view;
        }

        public void ResetToIdle()
        {
            ResetToIdle(_homeFacing);
        }

        public void ResetToIdle(Vector3 facing)
        {
            if (_frameMode)
            {
                _dead = false;
                _walking = false;
                _attackTime = 0f;
                _hurtTime = 0f;
                _oneShotOn = false;
                _deathClock = 0f;
                if (_spriteRenderer != null)
                    _spriteRenderer.color = Color.white;
                EndLunge();
                Face(facing.sqrMagnitude > 0.0001f ? facing : _homeFacing);
                return;
            }

            if (_animator != null)
            {
                ResetTriggerIfExists("Attack");
                ResetTriggerIfExists("Hurt");
                ResetTriggerIfExists("Die");
                _animator.SetBool("IsRunning", false);
                _animator.SetFloat("Speed", 0f);
                int idle = Animator.StringToHash("Idle");
                if (_animator.HasState(0, idle))
                    _animator.Play(idle, 0, 0f);
                else
                    _animator.Play(0, 0, 0f);
            }

            Vector3 dir = facing.sqrMagnitude > 0.0001f ? facing : _homeFacing;
            Face(dir);
            if (_animator != null)
            {
                _animator.SetFloat("Speed", 0f);
                _animator.SetBool("IsRunning", false);
            }

            UpdateHeldBow();
        }

        public void SetMoving(bool moving, Vector3 direction)
        {
            if (_frameMode)
            {
                Face(direction);
                _walking = moving;
                return;
            }

            if (_animator == null)
                return;

            Face(direction);
            _animator.SetFloat("Speed", moving ? 1f : 0f);
            _animator.SetBool("IsRunning", moving);
        }

        /// <summary>걷기(Walk) 애니메이션. SetMoving은 달리기(Run)를 쓴다.</summary>
        public void SetWalking(bool walking, Vector3 direction)
        {
            if (_frameMode)
            {
                Face(direction);
                _walking = walking;
                return;
            }

            if (_animator == null)
                return;

            Face(direction);
            _animator.SetBool("IsRunning", false);
            _animator.SetFloat("Speed", walking ? 1f : 0f);
        }

        public void Face(Vector3 direction)
        {
            if (_frameMode)
            {
                if (direction.sqrMagnitude < 0.0001f)
                    return;
                _facing = direction.normalized;
                _dir = WerewolfArt.DirIndex(_facing);
                return;
            }

            if (_animator == null)
                return;
            if (direction.sqrMagnitude < 0.0001f)
                return;

            Vector3 n = direction.normalized;
            _facing = n;
            _animator.SetFloat("MoveX", n.x);
            _animator.SetFloat("MoveY", n.y);
            UpdateHeldBow();
        }

        public void PlayAttack()
        {
            if (_frameMode)
            {
                if (WerewolfArt.Has(WerewolfArt.Anim.Bite))
                {
                    // 물기 · 후려치기를 번갈아 (Bash가 없으면 물기만)
                    var anim = _bashNext && WerewolfArt.Has(WerewolfArt.Anim.Bash) ? WerewolfArt.Anim.Bash : WerewolfArt.Anim.Bite;
                    _bashNext = !_bashNext;
                    PlayOnce(anim, AttackFps);
                    return;
                }
                if (!_lunging)
                {
                    _lunging = true;
                    _lungeBase = transform.localPosition;
                }
                _attackTime = AttackLunge;
                return;
            }
            SetTriggerIfExists("Attack");
        }

        public void PlayHurt()
        {
            if (_frameMode)
            {
                if (WerewolfArt.Has(WerewolfArt.Anim.Hurt))
                {
                    // 공격 동작 중에는 끊지 않는다 (자주 맞아서 공격이 안 보이게 되므로)
                    if (!_oneShotOn || _oneShot == WerewolfArt.Anim.Hurt)
                        PlayOnce(WerewolfArt.Anim.Hurt, HurtFps);
                    return;
                }
                _hurtTime = HurtFlash;
                return;
            }
            SetTriggerIfExists("Hurt");
        }

        public void PlayDeath()
        {
            if (_frameMode)
            {
                _dead = true;
                _walking = false;
                _oneShotOn = false;
                _deathClock = 0f;
                return;
            }
            SetTriggerIfExists("Die");
        }

        public void ShowBow(bool visible)
        {
            EnsureBow();
            if (_bowRenderer != null)
                _bowRenderer.enabled = visible;
            if (visible)
                UpdateHeldBow();
        }

        void Bind(string idleSpritePath)
        {
            _animator = GetComponent<Animator>();
            _spriteRenderer = GetComponent<SpriteRenderer>();
            if (_spriteRenderer != null)
            {
                if (_spriteRenderer.sprite == null)
                    _spriteRenderer.sprite = PackAssets.LoadSprite(idleSpritePath);
                PackAssets.ApplySpriteMaterial(_spriteRenderer);
                _spriteRenderer.sortingOrder = 20;
            }

            if (_animator != null)
            {
                _animator.SetFloat("Speed", 0f);
                _animator.SetBool("IsRunning", false);
                _animator.SetFloat("MoveX", -1f);
                _animator.SetFloat("MoveY", 0f);
            }
        }

        void EnsureBow()
        {
            if (_bowRenderer != null)
                return;

            var sprite = PackAssets.LoadSprite(PackAssets.HeldBow);
            if (sprite == null)
                sprite = PackAssets.LoadSprite(PackAssets.OldWoodBow);
            if (sprite == null)
                return;

            var go = new GameObject(ResourceIds.ObjOldWoodBow);
            go.transform.SetParent(transform, false);
            _bowRenderer = go.AddComponent<SpriteRenderer>();
            _bowRenderer.sprite = sprite;
            PackAssets.ApplySpriteMaterial(_bowRenderer);
            _bowRenderer.sortingOrder = 21;
            _bowRenderer.enabled = false;
            UpdateHeldBow();
        }

        void UpdateHeldBow()
        {
            if (_bowRenderer == null)
                return;

            Transform bow = _bowRenderer.transform;
            float ax = Mathf.Abs(_facing.x);
            float ay = Mathf.Abs(_facing.y);

            if (ay > ax && _facing.y > 0f)
            {
                bow.localPosition = new Vector3(-0.02f, 0.42f, 0f);
                bow.localRotation = Quaternion.Euler(0f, 0f, 12f);
                bow.localScale = new Vector3(0.34f, 0.34f, 1f);
                _bowRenderer.sortingOrder = 19;
                return;
            }

            if (ay > ax)
            {
                bow.localPosition = new Vector3(0.08f, 0.30f, 0f);
                bow.localRotation = Quaternion.Euler(0f, 0f, -12f);
                bow.localScale = new Vector3(0.36f, 0.36f, 1f);
                _bowRenderer.sortingOrder = 21;
                return;
            }

            if (_facing.x >= 0f)
            {
                bow.localPosition = new Vector3(0.13f, 0.36f, 0f);
                bow.localRotation = Quaternion.Euler(0f, 0f, -22f);
                bow.localScale = new Vector3(0.38f, 0.38f, 1f);
            }
            else
            {
                bow.localPosition = new Vector3(-0.13f, 0.36f, 0f);
                bow.localRotation = Quaternion.Euler(0f, 0f, 22f);
                bow.localScale = new Vector3(-0.38f, 0.38f, 1f);
            }

            _bowRenderer.sortingOrder = 21;
        }

        void SetTriggerIfExists(string parameterName)
        {
            if (!HasParameter(parameterName))
                return;

            _animator.SetTrigger(parameterName);
        }

        void ResetTriggerIfExists(string parameterName)
        {
            if (!HasParameter(parameterName))
                return;

            _animator.ResetTrigger(parameterName);
        }

        bool HasParameter(string parameterName)
        {
            if (_animator == null)
                return false;

            var parameters = _animator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].name == parameterName)
                    return true;
            }

            return false;
        }

        static void DisablePhysics(GameObject instance)
        {
            var body = instance.GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.bodyType = RigidbodyType2D.Kinematic;
                body.gravityScale = 0f;
                body.linearVelocity = Vector2.zero;
                body.simulated = false;
            }

            var colliders = instance.GetComponentsInChildren<Collider2D>(true);
            for (int i = 0; i < colliders.Length; i++)
                colliders[i].enabled = false;
        }
    }
}
