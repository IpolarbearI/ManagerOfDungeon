using UnityEngine;

namespace ManagerOfDungeon
{
    public sealed class Projectile : MonoBehaviour
    {
        CombatDirector _combat;
        CombatUnit _owner;
        CombatUnit _target;
        float _damage;
        float _speed;
        bool _notified;

        /// <summary>발밑이 아니라 몸통을 노리도록 대상 위치에 더하는 높이(화살).</summary>
        public float AimHeight;

        public void Launch(CombatDirector combat, CombatUnit owner, CombatUnit target, float damage, float speed)
        {
            _combat = combat;
            _owner = owner;
            _target = target;
            _damage = damage;
            _speed = speed;
            name = ResourceIds.ObjArrow;

            // 지형전 · 엄폐: 맞을 대상에게 '날아오는 중'을 알린다(막히거나 맞으면 OnDestroy에서 해제)
            if (owner != null && target != null && owner.Team != target.Team)
            {
                target.NotifyProjectileLaunched(owner);
                _notified = true;
            }
        }

        void OnDestroy()
        {
            if (_notified && _target != null)
                _target.NotifyProjectileGone();
            _notified = false;
        }

        void Update()
        {
            if (!Application.isPlaying || _combat == null || _owner == null || !_owner.IsAlive || _target == null || !_target.IsAlive)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 toTarget = _target.transform.position + new Vector3(0f, AimHeight, 0f) - transform.position;
            toTarget.z = 0f;
            float step = _speed * Time.deltaTime;
            if (toTarget.magnitude <= CombatRanges.ProjectileHitRadius || toTarget.magnitude <= step)
            {
                // 기본공격 판정: 공격 무시(가죽 갑옷류) → 맞으면 무기 상태이상(독화살 · 화염포션 · 궁수의 활)
                if (_target.ReceiveAttack(_owner, _damage))
                    _owner.OnAttackLanded(_target);
                Destroy(gameObject);
                return;
            }

            // 벽/지형이 경로를 막으면 최초 충돌한 장애물에 맞고 사라진다 (8.7)
            Vector3 next = transform.position + toTarget.normalized * step;
            var nav = _combat.Nav;
            if (nav != null && nav.HasWalls && nav.FirstWallHit(transform.position, next, out _))
            {
                Destroy(gameObject);
                return;
            }

            float angle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
            transform.position = next;
        }
    }
}
