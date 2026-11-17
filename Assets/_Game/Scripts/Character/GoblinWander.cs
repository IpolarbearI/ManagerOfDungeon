using System.Collections.Generic;
using UnityEngine;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 생활 씬에서 몬스터가 방 안을 자연스럽게 돌아다니게 하는 간단한 행동.
    /// 쉬기(가만히 / 주변을 둘러봄 / 가까운 동료 쳐다보기) ↔ 걷기(빈 자리를 골라 이동)를 반복한다.
    /// </summary>
    public sealed class GoblinWander : MonoBehaviour
    {
        const float WalkSpeed = 0.9f;        // 월드 유닛/초
        const float ArriveDistance = 0.05f;
        const float PersonalSpace = 1.1f;    // 다른 몬스터와 목적지 최소 간격
        const float LookAtFriendRange = 2.6f;

        enum Mode { Rest, Walk }

        GoblinView _view;
        SpriteRenderer _renderer;
        Rect _area;
        List<GoblinWander> _flock;

        Mode _mode;
        bool _commanded;
        float _timer;
        float _lookTimer;
        Vector3 _target;

        public Vector3 Target => _mode == Mode.Walk ? _target : transform.position;

        /// <summary>true면 새로 걷지 않고 제자리에서 쉰다(선택해서 살펴보는 중 등). 명령한 이동은 마저 간다.</summary>
        public bool Hold { get; set; }

        /// <summary>지정한 곳으로 걸어가서 한동안 쉰다.</summary>
        public void WalkTo(Vector3 world)
        {
            _target = new Vector3(
                Mathf.Clamp(world.x, _area.xMin, _area.xMax),
                Mathf.Clamp(world.y, _area.yMin, _area.yMax),
                transform.position.z);
            _commanded = true;
            _mode = Mode.Walk;
            _view.SetWalking(true, _target - transform.position);
        }

        public void Init(GoblinView view, Rect walkArea, List<GoblinWander> flock)
        {
            _view = view;
            _renderer = view.GetComponent<SpriteRenderer>();
            _area = walkArea;
            _flock = flock;

            // 다 같이 동시에 움직이지 않도록 처음 쉬는 시간을 흩어 둔다
            StartRest(Random.Range(0.2f, 3.5f));
        }

        void Update()
        {
            if (_view == null)
                return;

            if (Hold && _mode == Mode.Walk && !_commanded)
                StartRest(1f);

            float dt = Time.deltaTime;
            if (_mode == Mode.Walk)
                TickWalk(dt);
            else
                TickRest(dt);

            UpdateSorting();
        }

        // ───────── 쉬기 ─────────

        void StartRest(float duration)
        {
            _mode = Mode.Rest;
            _timer = duration;
            _lookTimer = Random.Range(0.8f, 2.0f);
            _view.SetWalking(false, Vector3.zero);
        }

        void TickRest(float dt)
        {
            _timer -= dt;
            _lookTimer -= dt;

            if (_lookTimer <= 0f)
            {
                LookAround();
                _lookTimer = Random.Range(1.2f, 2.8f);
            }

            if (_timer <= 0f && !Hold)
                StartWalk();
        }

        void LookAround()
        {
            var friend = NearestFriend();
            if (friend != null && Random.value < 0.45f)
            {
                _view.Face(friend.transform.position - transform.position);
                return;
            }

            Vector3[] dirs = { Vector3.left, Vector3.right, Vector3.down, Vector3.up };
            _view.Face(dirs[Random.Range(0, dirs.Length)]);
        }

        GoblinWander NearestFriend()
        {
            GoblinWander best = null;
            float bestDist = LookAtFriendRange;
            for (int i = 0; i < _flock.Count; i++)
            {
                var other = _flock[i];
                if (other == null || other == this)
                    continue;
                float d = Vector2.Distance(other.transform.position, transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = other;
                }
            }

            return best;
        }

        // ───────── 걷기 ─────────

        void StartWalk()
        {
            _target = PickTarget();
            _mode = Mode.Walk;
            _view.SetWalking(true, _target - transform.position);
        }

        void TickWalk(float dt)
        {
            Vector3 pos = transform.position;
            Vector3 to = _target - pos;
            to.z = 0f;

            if (to.magnitude <= ArriveDistance)
            {
                transform.position = new Vector3(_target.x, _target.y, pos.z);
                // 명령받은 자리면 오래, 아니면 가끔은 길게 / 대부분은 잠깐 쉰다
                float rest = _commanded ? Random.Range(8f, 12f)
                    : Random.value < 0.25f ? Random.Range(4f, 7f) : Random.Range(1.2f, 3.5f);
                _commanded = false;
                StartRest(rest);
                return;
            }

            Vector3 step = to.normalized * Mathf.Min(WalkSpeed * dt, to.magnitude);
            transform.position = pos + step;
            _view.SetWalking(true, to);
        }

        Vector3 PickTarget()
        {
            Vector3 pos = transform.position;
            Vector3 best = pos;
            float bestScore = float.NegativeInfinity;

            for (int attempt = 0; attempt < 10; attempt++)
            {
                // 가까운 곳을 더 자주 고른다(짧은 산책 위주, 가끔 방을 가로지름)
                float range = Random.value < 0.7f ? 2.5f : 8f;
                var candidate = new Vector3(
                    Mathf.Clamp(pos.x + Random.Range(-range, range), _area.xMin, _area.xMax),
                    Mathf.Clamp(pos.y + Random.Range(-range * 0.6f, range * 0.6f), _area.yMin, _area.yMax),
                    pos.z);

                float crowd = ClosestOtherTarget(candidate);
                float travel = Vector2.Distance(candidate, pos);
                if (travel < 0.6f)
                    continue;

                float score = Mathf.Min(crowd, PersonalSpace * 2f) + Random.value * 0.3f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }

                if (crowd >= PersonalSpace)
                    break;
            }

            return best;
        }

        float ClosestOtherTarget(Vector3 point)
        {
            float min = float.PositiveInfinity;
            for (int i = 0; i < _flock.Count; i++)
            {
                var other = _flock[i];
                if (other == null || other == this)
                    continue;
                min = Mathf.Min(min, Vector2.Distance(other.Target, point));
                min = Mathf.Min(min, Vector2.Distance(other.transform.position, point));
            }

            return min;
        }

        // 아래쪽(화면 앞)에 있는 몬스터가 위에 그려지도록.
        // 유닛 머리 위 표시(체력바 30~)보다는 항상 아래에 둔다.
        void UpdateSorting()
        {
            if (_renderer != null)
                _renderer.sortingOrder = Mathf.Clamp(20 - Mathf.RoundToInt(transform.position.y * 2f), 11, 29);
        }
    }
}
