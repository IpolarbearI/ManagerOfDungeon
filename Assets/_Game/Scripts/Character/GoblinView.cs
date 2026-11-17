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
            if (_animator == null)
                return;

            Face(direction);
            _animator.SetFloat("Speed", moving ? 1f : 0f);
            _animator.SetBool("IsRunning", moving);
        }

        /// <summary>걷기(Walk) 애니메이션. SetMoving은 달리기(Run)를 쓴다.</summary>
        public void SetWalking(bool walking, Vector3 direction)
        {
            if (_animator == null)
                return;

            Face(direction);
            _animator.SetBool("IsRunning", false);
            _animator.SetFloat("Speed", walking ? 1f : 0f);
        }

        public void Face(Vector3 direction)
        {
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
            SetTriggerIfExists("Attack");
        }

        public void PlayHurt()
        {
            SetTriggerIfExists("Hurt");
        }

        public void PlayDeath()
        {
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
