using UnityEngine;
using System.Collections.Generic;

namespace ManagerOfDungeon
{
    public sealed class CombatUnit : MonoBehaviour
    {
        public string ActorId { get; private set; }
        public CombatTeam Team { get; private set; }
        public string UnitName { get; private set; }
        public float Health { get; private set; }
        public float MaxHealth { get; private set; }
        public float AttackPower { get; private set; }
        public float AttackSpeed { get; private set; }
        public float MoveSpeed { get; private set; }
        public float AttackRange { get; private set; }
        public bool IsRanged { get; private set; }
        public bool IsAlive => Health > 0.001f;
        public int DisplayHealth => Mathf.FloorToInt(Health);
        public int DisplayMaxHealth => Mathf.FloorToInt(MaxHealth);
        public CombatUnit CurrentTarget { get; private set; }
        public Vector3 HomePosition { get; private set; }

        /// <summary>몬스터별 점사 전략(본 게임). 시연은 CombatDirector.UseFocusFire 전역값을 쓴다.</summary>
        public bool FocusFireEnabled { get; set; }
        /// <summary>용사 AI 단계 (04-11 + 11-10). 0 = 기본공격만, 1 = 가까운 적, 2 = 처치 가능 → 낮은 HP → 가까운 적.</summary>
        public int HeroAiLevel { get; private set; }
        public string HeroJobId { get; private set; } = string.Empty;
        /// <summary>몬스터 종족 id (그림 선택용). 용사는 비어 있다.</summary>
        public string SpeciesId { get; private set; } = string.Empty;

        /// <summary>용사 마나 (원령의 한 대상). 용사 스킬이 들어오기 전까지는 표시·함정 판정에만 쓴다.</summary>
        public float Mana { get; private set; }
        public float MaxMana { get; private set; }
        public int DisplayMana => Mathf.FloorToInt(Mana);

        bool _moving;
        bool _pathing;
        // 전투 시작과 함께 문 밖에서 들어오는 용사: 이 점(입구 안쪽)까지는 목표 대신 여기로 걷는다
        bool _hasEntry;
        Vector3 _entry;
        float _slowFactor = 1f;
        Vector3 _knockVelocity;
        float _knockTime;
        System.Collections.Generic.List<Vector2> _path;
        float _repath;

        /// <summary>전투 정보 창에 쓰는 지금 행동 (실제 전투 상태 기준).</summary>
        public string ActionText
        {
            get
            {
                if (!IsAlive)
                    return "쓰러짐";
                if (CurrentTarget == null || !CurrentTarget.IsAlive)
                    return "대기 중";

                string target = CurrentTarget.UnitName;
                if (IsStunned)
                    return "기절";
                if (_knockTime > 0f)
                    return "넉백";
                if (_moving)
                    return _pathing ? $"벽을 돌아 {target}에게 이동 중" : $"{target}에게 이동 중";

                bool focus = Team == CombatTeam.Defender && !IsRanged && FocusFireEnabled;
                string attack = focus ? "점사 공격" : IsRanged ? "원거리 공격" : "기본 공격";
                return $"{attack} 중 · {target}";
            }
        }

        Character _character;
        Monster _monster;
        SpriteRenderer _body;
        SpriteRenderer _selectRing;
        Transform _hpRoot;
        SpriteRenderer _hpBack;
        SpriteRenderer _hpFill;
        TextMesh _label;
        LineRenderer _aimLine;
        GoblinView _goblinView;
        Color _bodyColor;
        float _attackCooldown;
        float _motionLock;
        float _heroRetarget;
        string _heroArtJob;   // 용사 그림 직업 (Fantasy Mega Pack). 비어 있으면 몬스터

        public void SetupFromCharacter(string actorId, Character character, CombatTeam team, Color color, Vector3 home)
        {
            _character = character;
            _monster = null;
            ActorId = actorId;
            _heroArtJob = character is Warrior ? GameDefs.Warrior
                : character is Archer ? GameDefs.Archer
                : character is Mage ? GameDefs.Mage
                : null;
            Setup(
                character.Name,
                character.MaxHealth,
                character.AttackPower,
                character.AttackSpeed,
                character.MoveSpeed,
                character.AttackRange,
                character.IsRanged,
                team,
                color,
                false,
                character is Archer,
                home);
        }

        /// <summary>본 게임 용사: 데이터(HeroState)에서 바로 능력치를 받는다.</summary>
        public void SetupHero(string actorId, HeroState hero, Vector3 home)
        {
            var def = GameDefs.GetHero(hero.jobId);
            _character = null;
            _monster = null;
            ActorId = actorId;
            HeroJobId = hero.jobId;
            HeroAiLevel = hero.aiLevel < 0 ? 0 : hero.aiLevel;
            _heroArtJob = string.IsNullOrEmpty(hero.jobId) ? GameDefs.Warrior : hero.jobId;
            bool ranged = def != null && def.IsRanged;
            MaxMana = hero.MaxMana();
            Mana = MaxMana;
            Setup(
                (def != null ? def.DisplayName : "용사") + (HeroAiLevel >= 2 ? " ★" : string.Empty),
                hero.MaxHealth(),
                hero.AttackPower(),
                hero.AttackSpeed(),
                def != null ? def.MoveSpeed : 5f,
                ranged ? CombatRanges.Ranged : CombatRanges.Melee,
                ranged,
                CombatTeam.Attacker,
                ranged ? new Color(0.35f, 0.85f, 0.45f) : new Color(0.35f, 0.55f, 1f),
                false,
                hero.jobId == GameDefs.Archer,
                home);
        }

        /// <summary>
        /// 입구 지점 지정: 전투가 시작돼도 이 점을 지날 때까지는 목표보다 입구 쪽으로 걷는다
        /// (방 벽을 대각선으로 뚫고 들어오지 않게). 사거리 안에 적이 들어오면 바로 공격한다.
        /// </summary>
        public void SetEntryPoint(Vector3 entry)
        {
            _entry = new Vector3(entry.x, entry.y, 0f);
            _hasEntry = true;
            _path = null;
        }

        public bool HasEntryPoint => _hasEntry;

        public void ClearEntryPoint()
        {
            _hasEntry = false;
        }

        public void SetHomePosition(Vector3 home)
        {
            HomePosition = home;
            transform.position = home;
        }

        public void SetupFromMonster(string actorId, Monster monster, CombatTeam team, Color color, Vector3 home, string speciesId = null)
        {
            _monster = monster;
            _character = null;
            ActorId = actorId;
            _heroArtJob = null;
            SpeciesId = speciesId ?? string.Empty;
            Setup(
                monster.Name,
                monster.MaxHealth,
                monster.AttackPower,
                monster.AttackSpeed,
                monster.MoveSpeed,
                monster.AttackRange,
                monster.IsRanged,
                team,
                color,
                true,
                false,
                home);
        }

        public void PrepareTarget(CombatDirector combat, bool applyFocus)
        {
            if (!IsAlive || combat == null)
                return;

            // 광분(버서커의 투구): 일반 타겟 전략보다 우선. 3초마다 지금 대상 말고 무작위 적, 대상이 죽으면 바로 새로.
            if (_berserk)
            {
                if (CurrentTarget == null || !CurrentTarget.IsAlive)
                {
                    CurrentTarget = RandomEnemy(combat, null);
                    _berserkTimer = _berserkInterval;
                }
                else if (_berserkTimer <= 0f)
                {
                    var next = RandomEnemy(combat, CurrentTarget);
                    if (next != null && next != CurrentTarget)
                    {
                        CurrentTarget = next;
                        _path = null;
                    }
                    _berserkTimer = _berserkInterval;
                }

                UpdateAimLine(combat.ShowTargetDebug);
                return;
            }

            // 생존 우선 (원거리 성향): 나를 노리는 용사 중 가장 가까운 용사를 먼저 쏜다. 없으면 기본 타겟팅.
            if (IsRanged && Team == CombatTeam.Defender && HasStrategy(StrategyCatalog.RangedSurvive))
            {
                var attacker = NearestEnemyTargetingMe(combat);
                CurrentTarget = attacker != null ? attacker : ChooseTarget(combat);
                UpdateAimLine(combat.ShowTargetDebug);
                return;
            }

            // 근거리 대상 선정 우선순위 (유대감전략 v1.1 2.1): 원거리 보호 > 점사 > 전투 우선 > 기본 타겟팅
            CombatUnit guard = applyFocus && HasStrategy(StrategyCatalog.MeleeGuard) && !IsRanged && Team == CombatTeam.Defender
                ? combat.FindThreatToRangedAlly(this)
                : null;
            if (guard != null)
            {
                CurrentTarget = guard;
            }
            else if (applyFocus && (combat.UseFocusFire || FocusFireEnabled) && !IsRanged && Team == CombatTeam.Defender)
            {
                var focus = combat.FindRangedAllyTarget(this);
                CurrentTarget = focus != null ? focus : combat.FindNearestEnemy(this);
            }
            else
            {
                CurrentTarget = ChooseTarget(combat);
            }

            UpdateAimLine(combat.ShowTargetDebug);
        }

        public void Tick(CombatDirector combat, float deltaTime)
        {
            if (!IsAlive || combat == null)
                return;

            _attackCooldown -= deltaTime;
            _motionLock -= deltaTime;
            _heroRetarget -= deltaTime;
            _repath -= deltaTime;

            TickStatus(combat, deltaTime);
            if (!IsAlive)
                return;

            // 지뢰 넉백: 짧게 밀려나는 동안은 다른 행동을 하지 않는다(벽은 통과하지 못함)
            if (_knockTime > 0f)
            {
                _knockTime -= deltaTime;
                StepBy(combat, _knockVelocity * deltaTime);
                SetMoving(false, -_knockVelocity);
                return;
            }

            // 기절: 지속시간 동안 행동 불가
            if (IsStunned)
            {
                SetMoving(false, Vector3.zero);
                return;
            }

            // 이동 전략 (2단계): 함정 유도 > 전략적 후퇴 > (점사 추격 · 기본 접근) / 후퇴 2 > 후퇴 1 > 엄폐 > 기본
            if (TickStrategyMovement(combat, deltaTime))
                return;

            if (_hasEntry)
            {
                Vector3 toEntry = _entry - transform.position;
                toEntry.z = 0f;
                if (toEntry.magnitude <= 0.2f)
                {
                    _hasEntry = false;
                    _path = null;
                }
            }

            if (CurrentTarget == null)
            {
                if (_hasEntry)
                {
                    Vector3 walk = MoveToward(combat, _entry, MoveSpeed * CombatRanges.MoveSpeedScale * _slowFactor * deltaTime);
                    SetMoving(true, walk.sqrMagnitude > 0.000001f ? walk : _entry - transform.position);
                    Face(_entry - transform.position);
                    return;
                }

                SetMoving(false, Vector3.zero);
                return;
            }

            Vector3 toTarget = CurrentTarget.transform.position - transform.position;
            toTarget.z = 0f;
            float distance = toTarget.magnitude;
            Face(toTarget);

            // 벽이 사이를 막으면 사거리 안이어도 공격할 수 없다 → 돌아서 접근
            bool blocked = !combat.HasLineOfSight(transform.position, CurrentTarget.transform.position);
            if (distance > AttackRange || blocked)
            {
                if (_motionLock > 0f)
                {
                    SetMoving(false, toTarget);
                    return;
                }

                Vector3 goal = _hasEntry ? _entry : CurrentTarget.transform.position;
                Vector3 moved = MoveToward(combat, goal, MoveSpeed * CombatRanges.MoveSpeedScale * _slowFactor * deltaTime);
                if (_hasEntry)
                    Face(goal - transform.position);
                SetMoving(true, moved.sqrMagnitude > 0.000001f ? moved : toTarget);
                return;
            }

            _pathing = false;
            SetMoving(false, toTarget);
            if (_motionLock > 0f || _attackCooldown > 0f)
                return;

            DoAttack(combat, CurrentTarget);
        }

        /// <summary>기본 공격 1회 (쿨다운 · 모션 잠금 설정). 사거리 · 시야 확인은 부르는 쪽에서.</summary>
        void DoAttack(CombatDirector combat, CombatUnit victim)
        {
            float speed = AttackSpeed * StrategyAttackSpeedMultiplier();
            float interval = speed <= 0f ? 1f : 1f / speed;
            _attackCooldown = interval;
            _motionLock = CombatRanges.AttackMotionLock;
            PlayAttack();
            OnEngaged(combat);

            float power = AttackPower * StrategyAttackMultiplier(victim);
            if (IsRanged)
                combat.SpawnProjectile(this, victim, power);
            else if (victim.ReceiveAttack(this, power))
                OnAttackLanded(victim);
        }

        /// <summary>목표 쪽으로 stepLength만큼 이동. 벽이 있으면 경로(A*)를 따라 돌아간다. 실제 이동량을 돌려준다.</summary>
        Vector3 MoveToward(CombatDirector combat, Vector3 goal, float stepLength)
        {
            var nav = combat.Nav;
            Vector2 pos = transform.position;
            Vector2 waypoint = goal;
            _pathing = false;

            if (nav != null && nav.HasWalls)
            {
                if (_path == null || _repath <= 0f)
                {
                    _path = nav.FindPath(pos, goal, CombatRanges.UnitRadius);
                    _repath = CombatRanges.RepathInterval;
                }

                while (_path.Count > 1 && Vector2.Distance(pos, _path[0]) < 0.15f)
                    _path.RemoveAt(0);
                if (_path.Count > 0)
                    waypoint = _path[0];
                _pathing = _path.Count > 1;
            }

            Vector2 dir = waypoint - pos;
            if (dir.sqrMagnitude < 0.000001f)
                return Vector3.zero;

            Vector2 delta = dir.normalized * Mathf.Min(stepLength, dir.magnitude);
            return StepBy(combat, delta);
        }

        Vector3 StepBy(CombatDirector combat, Vector2 delta)
        {
            Vector2 pos = transform.position;
            var nav = combat.Nav;
            Vector2 next = nav != null ? nav.ResolveMove(pos, delta, CombatRanges.UnitRadius) : pos + delta;
            transform.position = new Vector3(next.x, next.y, transform.position.z);
            return new Vector3(next.x - pos.x, next.y - pos.y, 0f);
        }

        // ───────────── 장비 효과 · 상태이상 (2026-11-30, 장비_수정.xlsx) ─────────────
        // 1틱 = 0.25초. 중독 = 매 틱 현재 HP 2.5% · 발화 = 매 틱 최대 HP 1.25%.
        // 같은 상태가 다시 걸리면 남은 지속시간에 더한다(명세 5.6 '재적용 시 지속시간 누적').

        const float StatusTick = 0.25f;
        int _poisonTicks;
        int _burnTicks;
        float _dotTimer;
        float _stunTime;
        float _invincibleTime;
        bool _berserk;
        float _berserkInterval = 3f;
        float _berserkTimer;
        int _ignoreHits;
        float _onHitCooldown;
        bool _weaponLowHpUsed;
        bool _armorLowHpUsed;
        CombatDirector _combatRef;
        readonly System.Collections.Generic.HashSet<string> _onceTargets = new System.Collections.Generic.HashSet<string>();

        public bool IsStunned => _stunTime > 0f;
        public bool IsInvincible => _invincibleTime > 0f;
        public bool IsPoisoned => _poisonTicks > 0;
        public bool IsBurning => _burnTicks > 0;

        EquipmentDef WeaponDef => _monster != null && _monster.Weapon != null ? _monster.Weapon.Def : null;
        EquipmentDef ArmorDef => _monster != null && _monster.Armor != null ? _monster.Armor.Def : null;

        static readonly Color StatusPoison = new Color(0.55f, 0.9f, 0.35f, 1f);
        static readonly Color StatusBurn = new Color(1f, 0.55f, 0.2f, 1f);
        static readonly Color StatusStun = new Color(1f, 0.9f, 0.35f, 1f);
        static readonly Color StatusGuard = new Color(0.75f, 0.85f, 1f, 1f);

        /// <summary>전투마다 새로: 상태이상 · 1회 효과 · 공격 무시 횟수를 장비 기준으로 되돌린다.</summary>
        void ResetEquipmentState()
        {
            _poisonTicks = 0;
            _burnTicks = 0;
            _dotTimer = 0f;
            _stunTime = 0f;
            _invincibleTime = 0f;
            _onHitCooldown = 0f;
            _weaponLowHpUsed = false;
            _armorLowHpUsed = false;
            _onceTargets.Clear();
            ResetStrategyState();

            var w = WeaponDef;
            var a = ArmorDef;
            _ignoreHits = (w != null ? w.IgnoreHits : 0) + (a != null ? a.IgnoreHits : 0);
            _berserk = false;
            if (w != null && w.Status == StatusEffect.Berserk) { _berserk = true; _berserkInterval = w.Cooldown > 0f ? w.Cooldown : 3f; }
            if (a != null && a.Status == StatusEffect.Berserk) { _berserk = true; _berserkInterval = a.Cooldown > 0f ? a.Cooldown : 3f; }
            _berserkTimer = _berserkInterval;
        }

        void TickStatus(CombatDirector combat, float dt)
        {
            _combatRef = combat;
            if (_onHitCooldown > 0f) _onHitCooldown -= dt;
            if (_stunTime > 0f) _stunTime -= dt;
            if (_invincibleTime > 0f) _invincibleTime -= dt;
            if (_shieldTime > 0f)
            {
                _shieldTime -= dt;
                if (_shieldTime <= 0f)
                    _shield = 0f;
            }
            if (HasStrategy(StrategyCatalog.RangedSafe))
                _untargetedTime = CountTargetingMe(combat) == 0 ? _untargetedTime + dt : 0f;
            if (_berserk) _berserkTimer -= dt;

            if (_poisonTicks <= 0 && _burnTicks <= 0)
            {
                _dotTimer = 0f;
                return;
            }

            _dotTimer += dt;
            while (_dotTimer >= StatusTick && IsAlive && (_poisonTicks > 0 || _burnTicks > 0))
            {
                _dotTimer -= StatusTick;
                if (_poisonTicks > 0)
                {
                    _poisonTicks--;
                    TakeHit(Health * 0.025f);
                }
                if (_burnTicks > 0 && IsAlive)
                {
                    _burnTicks--;
                    TakeHit(MaxHealth * 0.0125f);
                }
            }
        }

        /// <summary>상태이상을 건다. ticks = 지속 틱(0.25초 단위).</summary>
        public void ApplyStatus(StatusEffect status, int ticks)
        {
            if (!IsAlive || ticks <= 0)
                return;
            switch (status)
            {
                case StatusEffect.Poison:
                    _poisonTicks += ticks;
                    ShowFloatingText("중독", StatusPoison);
                    break;
                case StatusEffect.Burn:
                    _burnTicks += ticks;
                    ShowFloatingText("발화", StatusBurn);
                    break;
                case StatusEffect.Stun:
                    _stunTime = Mathf.Max(0f, _stunTime) + ticks * StatusTick;
                    _path = null;
                    SetMoving(false, Vector3.zero);
                    ShowFloatingText("기절", StatusStun);
                    break;
                case StatusEffect.Invincible:
                    _invincibleTime = Mathf.Max(0f, _invincibleTime) + ticks * StatusTick;
                    ShowFloatingText("무적", StatusGuard);
                    break;
            }
        }

        /// <summary>
        /// 기본공격(근접 · 투사체)을 맞는다. 가죽 갑옷류의 '처음 받는 공격 N회 무시'가 남아 있으면 막고 false.
        /// 맞았으면 true → 공격한 쪽이 무기 효과(상태이상)를 건다.
        /// </summary>
        public bool ReceiveAttack(CombatUnit attacker, float amount)
        {
            if (!IsAlive)
                return false;
            if (_ignoreHits > 0)
            {
                _ignoreHits--;
                ShowFloatingText("막음", StatusGuard);
                return false;
            }

            // 선봉 방어: 용사 2명 이상에게 노려지면 받는 피해 -25%
            if (HasStrategy(StrategyCatalog.MeleeVanguard) && _combatRef != null && CountTargetingMe(_combatRef) >= 2)
                amount *= 0.75f;
            if (_combatRef != null)
                OnEngaged(_combatRef);

            TakeHit(amount);
            return true;
        }

        /// <summary>내 기본공격이 target에 적중했을 때: 무기의 적중 상태이상.</summary>
        public void OnAttackLanded(CombatUnit target)
        {
            if (HasStrategy(StrategyCatalog.RangedAim) && target != null)
            {
                if (target == _aimTarget)
                    _aimHits++;
                else
                {
                    _aimTarget = target;
                    _aimHits = 1;
                }
            }

            var w = WeaponDef;
            if (w == null || target == null || !target.IsAlive || !w.AppliesOnHit)
                return;

            if (w.OncePerTarget)
            {
                if (string.IsNullOrEmpty(target.ActorId) || _onceTargets.Contains(target.ActorId))
                    return;
            }
            else if (_onHitCooldown > 0f)
            {
                return;
            }

            if (w.ProcChance < 1f && Random.value >= w.ProcChance)
                return;

            target.ApplyStatus(w.Status, w.DurationTicks);
            if (w.OncePerTarget)
                _onceTargets.Add(target.ActorId);
            else if (w.Cooldown > 0f)
                _onHitCooldown = w.Cooldown;
        }

        /// <summary>HP 비율 조건 장비(용사의 검 · 용사의 중갑): 처음 조건에 닿을 때 1회.</summary>
        void CheckLowHealthTriggers()
        {
            if (!IsAlive || MaxHealth <= 0f)
                return;
            float ratio = Health / MaxHealth;

            var w = WeaponDef;
            if (w != null && !_weaponLowHpUsed && w.TriggerHpPercent > 0f && ratio <= w.TriggerHpPercent)
            {
                _weaponLowHpUsed = true;
                FireLowHealth(w);
            }

            var a = ArmorDef;
            if (a != null && !_armorLowHpUsed && a.TriggerHpPercent > 0f && ratio <= a.TriggerHpPercent)
            {
                _armorLowHpUsed = true;
                FireLowHealth(a);
            }
        }

        void FireLowHealth(EquipmentDef def)
        {
            if (def.AffectsTargeters)
            {
                // 용사의 중갑: 지금 나를 노리고 있는 적에게
                if (_combatRef == null)
                    return;
                var units = _combatRef.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u != null && u.IsAlive && u.Team != Team && u.CurrentTarget == this)
                        u.ApplyStatus(def.Status, def.DurationTicks);
                }
                return;
            }

            // 용사의 검: 나에게 무적
            ApplyStatus(def.Status, def.DurationTicks);
        }

        CombatUnit RandomEnemy(CombatDirector combat, CombatUnit exclude)
        {
            var units = combat.Units;
            int count = 0;
            CombatUnit only = null;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || u.Team == Team)
                    continue;
                only = u;
                if (u != exclude)
                    count++;
            }

            if (count == 0)
                return exclude != null && exclude.IsAlive ? exclude : only;   // 목표가 하나면 유지

            int pick = Random.Range(0, count);
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || u.Team == Team || u == exclude)
                    continue;
                if (pick-- == 0)
                    return u;
            }

            return only;
        }

        // ───────────── 함정 효과 (Beta) ─────────────

        /// <summary>매 프레임 시작에 CombatDirector가 부른다: 끈끈이 감속을 다시 계산하기 위해 초기화.</summary>
        public void ResetFrameModifiers()
        {
            _slowFactor = 1f;
            _buffCommand = false;
            _buffShare = false;
            _buffBarrage = false;
        }

        /// <summary>이동 배율. 여러 끈끈이가 겹쳐도 중첩하지 않고 가장 강한 하나만.</summary>
        public void ApplySlow(float factor)
        {
            if (factor < _slowFactor)
                _slowFactor = Mathf.Clamp01(factor);
        }

        public bool IsSlowed => _slowFactor < 0.999f;

        /// <summary>원령의 한: 현재 마나의 percent만큼 감소 (5.5 · 04-16 '현재 MP 20%').</summary>
        public void DrainManaPercent(float percent)
        {
            if (MaxMana <= 0f)
                return;
            Mana = Snap(Mathf.Max(0f, Mana - Mana * percent));
        }

        /// <summary>지뢰 넉백: direction 쪽으로 distance만큼 짧게 밀려난다.</summary>
        public void Knockback(Vector3 direction, float distance)
        {
            if (!IsAlive || distance <= 0f)
                return;
            direction.z = 0f;
            if (direction.sqrMagnitude < 0.0001f)
                return;
            _knockTime = CombatRanges.KnockbackDuration;
            _knockVelocity = direction.normalized * (distance / CombatRanges.KnockbackDuration);
            _path = null;
        }

        /// <summary>함정 · 지속 피해처럼 '공격'이 아닌 피해. 무적이면 체력이 줄지 않는다.</summary>
        public void TakeHit(float amount)
        {
            if (!IsAlive)
                return;

            amount = Snap(amount);
            if (amount <= 0f)
                return;
            if (IsInvincible)
                return;

            // 보호막(최후의 방패 · 결전 선봉)이 먼저 받는다
            if (_shield > 0f && _shieldTime > 0f)
            {
                float absorbed = Mathf.Min(_shield, amount);
                _shield -= absorbed;
                amount = Snap(amount - absorbed);
                if (amount <= 0f)
                    return;
            }

            Health = Snap(Mathf.Max(0f, Health - amount));
            RefreshLabel();
            if (!IsAlive)
            {
                PlayDeath();
                if (_aimLine != null)
                    _aimLine.enabled = false;
            }
            else
            {
                PlayHurt();
                CheckLowHealthTriggers();
                CheckStrategyLowHealth();
            }
        }

        public void RestoreForNextBattle()
        {
            _hasEntry = false;
            if (_character != null)
            {
                _character.RestoreHealth();
                Health = _character.MaxHealth;
                MaxHealth = _character.MaxHealth;
            }
            else if (_monster != null)
            {
                _monster.RestoreHealth();
                Health = _monster.MaxHealth;
                MaxHealth = _monster.MaxHealth;
            }

            transform.position = HomePosition;
            Mana = MaxMana;
            _knockTime = 0f;
            _slowFactor = 1f;
            _path = null;
            _pathing = false;
            _attackCooldown = 0f;
            _motionLock = 0f;
            _heroRetarget = 0f;
            CurrentTarget = null;
            if (_body != null && _goblinView == null)
                _body.color = _bodyColor;
            Vector3 homeFacing = Team == CombatTeam.Attacker ? Vector3.right : Vector3.left;
            if (_goblinView != null)
                _goblinView.ResetToIdle(homeFacing);
            else
                SetMoving(false, homeFacing);
            RefreshCombatStats();
            RefreshLabel();
            UpdateAimLine(false);
        }

        public void EquipMonsterWeapon(Weapon weapon)
        {
            if (_monster == null)
                return;

            _monster.EquipWeapon(weapon);
            RefreshCombatStats();
            RefreshLabel();
        }

        public void EquipMonsterArmor(Armor armor)
        {
            if (_monster == null)
                return;

            _monster.EquipArmor(armor);
            RefreshCombatStats();
            RefreshLabel();
        }

        /// <summary>화살을 쏘는 무기(고목 활 · 석궁 · 궁수의 활 · 독화살)를 들었는가. 이름은 예전 그대로.</summary>
        public bool HasOldWoodBow()
        {
            if (_monster == null || _monster.Weapon == null)
                return false;
            var def = _monster.Weapon.Def;
            return _monster.Weapon is OldWoodBow || (def != null && def.ShootsArrow);
        }

        public void SetSelected(bool selected)
        {
            if (_selectRing != null)
                _selectRing.enabled = selected;
        }

        public void ShowIdleAim(bool show)
        {
            if (!show)
            {
                UpdateAimLine(false);
                return;
            }

            UpdateAimLine(CurrentTarget != null);
        }

        void Setup(
            string unitName,
            float maxHealth,
            float attackPower,
            float attackSpeed,
            float moveSpeed,
            float attackRange,
            bool isRanged,
            CombatTeam team,
            Color color,
            bool useGoblin,
            bool useArcher,
            Vector3 home)
        {
            UnitName = unitName;
            MaxHealth = maxHealth < 1f ? 1f : maxHealth;
            Health = MaxHealth;
            AttackPower = attackPower;
            AttackSpeed = attackSpeed < 0.05f ? 0.05f : attackSpeed;
            MoveSpeed = moveSpeed < 0f ? 0f : moveSpeed;
            AttackRange = attackRange < 0.1f ? CombatRanges.Melee : attackRange;
            IsRanged = isRanged;
            Team = team;
            HomePosition = home;
            transform.position = home;
            _bodyColor = color;

            _body = GetComponent<SpriteRenderer>();
            if (_body == null)
                _body = gameObject.AddComponent<SpriteRenderer>();

            if (!string.IsNullOrEmpty(_heroArtJob))
                _goblinView = GoblinView.SpawnHero(transform, transform.position, _heroArtJob);

            if (_goblinView != null)
            {
                // 용사: Fantasy Mega Pack 그림
                _body.enabled = false;
                transform.localScale = Vector3.one;
                _goblinView.transform.localPosition = Vector3.zero;
            }
            else if (useGoblin || useArcher)
            {
                transform.localScale = Vector3.one;
                _goblinView = useArcher
                    ? GoblinView.SpawnArcher(transform, transform.position)
                    : GoblinView.SpawnMonster(transform, transform.position, SpeciesId);
                if (_goblinView != null)
                {
                    _body.enabled = false;
                    _goblinView.transform.localPosition = Vector3.zero;
                }
                else
                {
                    _body.sprite = CreateSquareSprite();
                    _body.color = color;
                    _body.sortingOrder = 5;
                    transform.localScale = new Vector3(0.85f, 0.85f, 1f);
                }
            }
            else
            {
                _body.sprite = CreateSquareSprite();
                _body.color = color;
                _body.sortingOrder = 5;
                transform.localScale = new Vector3(0.85f, 0.85f, 1f);
            }

            EnsureSelectRing();
            EnsureAimLine();
            EnsureHealthBar();
            RefreshLabel();
        }

        void RefreshCombatStats()
        {
            if (_monster != null)
            {
                // 장비 HP · 공속 · 이속 보정 반영 (장착은 전투 전에만 바뀐다 → 체력도 가득 채운다)
                MaxHealth = Mathf.Max(1f, _monster.MaxHealth);
                Health = MaxHealth;
                AttackSpeed = Mathf.Max(0.05f, _monster.AttackSpeed);
                MoveSpeed = Mathf.Max(0f, _monster.MoveSpeed);
                AttackPower = _monster.AttackPower;
                AttackRange = _monster.AttackRange;
                IsRanged = _monster.IsRanged;
                _goblinView?.ShowBow(false);   // 손에 든 활 그림은 쓰지 않는다 (공격은 화살로 보여 줌)
            }
            else if (_character != null)
            {
                AttackPower = _character.AttackPower;
                AttackRange = _character.AttackRange;
                IsRanged = _character.IsRanged;
            }

            ResetEquipmentState();
        }

        // ───────────── 유대감 전략 (유대감전략_자산가치_수정본 v1.1, 2026-12-03) ─────────────
        // 능력치형(장비 활용 패시브 · 강건한 육체 · 정밀 연사)은 Monster 능력치에 이미 들어가 있다(StrategyRules.ApplyStatStrategies).
        // 여기서는 전투 중 조건에 따라 켜지는 것들: 선봉 방어 · 최후의 방패 · 끈질긴 생존 · 결전 선봉 · 전선 지휘 ·
        // 집중 조준 · 화력 공유 · 안전 사격 · 집중포화 지휘, 그리고 원거리 보호 타겟팅.
        // 같은 이름의 버프는 중첩하지 않고(bool), 다른 이름끼리는 공격속도 · 공격력 비율을 더한다.

        HashSet<string> _strategies = new HashSet<string>();
        float _shield;
        float _shieldTime;
        bool _lastShieldUsed;
        bool _tenacityUsed;
        bool _engaged;
        CombatUnit _aimTarget;
        int _aimHits;
        float _untargetedTime;
        bool _buffCommand;   // 전선 지휘 (공속 +12%)
        bool _buffShare;     // 화력 공유 (공격력 +10%)
        bool _buffBarrage;   // 집중포화 지휘 (공속 +15%)

        static readonly Color StrategyColor = new Color(0.65f, 0.85f, 1f, 1f);
        static readonly Color HealColor = new Color(0.55f, 1f, 0.55f, 1f);

        /// <summary>전투에 쓰는 전략 (StrategyRules.ActiveSet). 몬스터만.</summary>
        public void SetStrategies(HashSet<string> active)
        {
            _strategies = active ?? new HashSet<string>();
        }

        public bool HasStrategy(string id)
        {
            return _strategies != null && _strategies.Contains(id);
        }

        void ResetStrategyState()
        {
            _shield = 0f;
            _shieldTime = 0f;
            _lastShieldUsed = false;
            _tenacityUsed = false;
            _engaged = false;
            _aimTarget = null;
            _aimHits = 0;
            _untargetedTime = 0f;
            ResetMovementStrategyState();
        }

        public void GrantBuffCommand() { _buffCommand = true; }
        public void GrantBuffShare() { _buffShare = true; }
        public void GrantBuffBarrage() { _buffBarrage = true; }

        /// <summary>보호막: 남은 보호막보다 크면 바꾸고 시간을 새로 센다.</summary>
        public void GrantShield(float amount, float seconds)
        {
            if (!IsAlive || amount <= 0f)
                return;
            if (_shieldTime <= 0f || amount > _shield)
                _shield = amount;
            _shieldTime = Mathf.Max(_shieldTime, seconds);
            ShowFloatingText("보호막", StrategyColor);
        }

        float StrategyAttackSpeedMultiplier()
        {
            float bonus = 0f;
            if (_buffCommand) bonus += 0.12f;
            if (_buffBarrage) bonus += 0.15f;
            if (HasStrategy(StrategyCatalog.RangedSafe) && _untargetedTime >= 3f) bonus += 0.30f;
            if (_regroupTime > 0f) bonus += 0.20f;   // 후퇴 재정비
            return 1f + bonus;
        }

        float StrategyAttackMultiplier(CombatUnit target)
        {
            float mul = _buffShare ? 1.10f : 1f;
            if (HasStrategy(StrategyCatalog.RangedAim) && target != null && target == _aimTarget && _aimHits >= 3)
                mul *= 1.20f;
            return mul;
        }

        /// <summary>나를 지금 노리고 있는 (살아 있는) 적 수.</summary>
        int CountTargetingMe(CombatDirector combat)
        {
            if (combat == null)
                return 0;
            int n = 0;
            var units = combat.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u != null && u.IsAlive && u.Team != Team && u.CurrentTarget == this)
                    n++;
            }
            return n;
        }

        /// <summary>첫 교전(처음 공격하거나 처음 맞을 때): 결전 선봉.</summary>
        void OnEngaged(CombatDirector combat)
        {
            if (_engaged)
                return;
            _engaged = true;
            if (!HasStrategy(StrategyCatalog.MeleeCharge) || combat == null)
                return;
            GrantShield(MaxHealth * 0.15f, 5f);
            var allies = combat.NearestAllies(this, 2, StrategyCatalog.SupportRadius);
            for (int i = 0; i < allies.Count; i++)
                allies[i].GrantShield(allies[i].MaxHealth * 0.15f, 5f);
        }

        /// <summary>HP 조건 전략: 최후의 방패(40% 이하 · 보호막 25% 5초) · 끈질긴 생존(30% 이하 · 30% 회복). 전투당 1회.</summary>
        void CheckStrategyLowHealth()
        {
            if (!IsAlive || MaxHealth <= 0f)
                return;
            float ratio = Health / MaxHealth;

            if (!_lastShieldUsed && ratio <= 0.40f && HasStrategy(StrategyCatalog.MeleeLastShield))
            {
                _lastShieldUsed = true;
                GrantShield(MaxHealth * 0.25f, 5f);
            }

            if (!_tenacityUsed && ratio <= 0.30f && HasStrategy(StrategyCatalog.MeleeTenacity))
            {
                _tenacityUsed = true;
                Health = Snap(Mathf.Min(MaxHealth, Health + MaxHealth * 0.30f));
                RefreshLabel();
                ShowFloatingText("회복", HealColor);
            }
        }

        // ───────────── 이동 전략 (2단계 · 2026-12-03, 유대감전략 v1.1 B-3 ~ B-5) ─────────────
        // 근거리: 함정 유도 > 전략적 후퇴 > 점사 추격 · 기본 접근(Tick 기본 경로).
        // 원거리: 후퇴 2(거리 벌리기) > 후퇴 1 > 지형전 · 엄폐 > 기본. 둘 이상이 동시에 움직이지 않는다.
        // 이동 전략 중에는 사거리 안의 적만 공격하고 쫓아가지 않는다. 공격 → 멈춤 → 이동이 번갈아 일어난다.

        enum MoveMode { None, Lure, FollowRetreat, Retreat1, Retreat2, Cover }

        MoveMode _moveMode;
        float _moveStuck;
        // 후퇴 1 · 후퇴 2 · 재정비
        bool _retreat1Used;
        bool _retreat1Active;
        bool _retreat2Active;
        float _retreat2Wait;
        float _regroupTime;
        float _regroupCooldown;
        // 함정 유도
        Component _lureTrap;
        float _lureHold;
        readonly HashSet<Component> _lureTried = new HashSet<Component>();
        // 전략적 후퇴
        CombatUnit _followAlly;
        Vector3 _followOffset;
        // 지형전 · 엄폐
        int _incomingProjectiles;
        CombatUnit _lastShooter;
        bool _coverActive;
        bool _coverHiding;
        Vector3 _coverPoint;
        Vector3 _coverReturn;

        /// <summary>후퇴 1 · 후퇴 2로 물러나는 중 (전략적 후퇴가 따라간다).</summary>
        public bool IsRetreating => _moveMode == MoveMode.Retreat1 || _moveMode == MoveMode.Retreat2;

        void ResetMovementStrategyState()
        {
            _moveMode = MoveMode.None;
            _moveStuck = 0f;
            _retreat1Used = false;
            _retreat1Active = false;
            _retreat2Active = false;
            _retreat2Wait = 0f;
            _regroupTime = 0f;
            _regroupCooldown = 0f;
            _lureTrap = null;
            _lureHold = 0f;
            _lureTried.Clear();
            _followAlly = null;
            _incomingProjectiles = 0;
            _lastShooter = null;
            _coverActive = false;
            _coverHiding = false;
        }

        /// <summary>적 투사체가 나를 향해 발사됨 (Projectile.Launch).</summary>
        public void NotifyProjectileLaunched(CombatUnit shooter)
        {
            _incomingProjectiles++;
            _lastShooter = shooter;
        }

        /// <summary>나를 향하던 투사체가 맞았거나 벽에 막혀 사라짐.</summary>
        public void NotifyProjectileGone()
        {
            if (_incomingProjectiles > 0)
                _incomingProjectiles--;
        }

        bool TickStrategyMovement(CombatDirector combat, float dt)
        {
            if (_regroupTime > 0f) _regroupTime -= dt;
            if (_regroupCooldown > 0f) _regroupCooldown -= dt;

            if (Team != CombatTeam.Defender || _strategies == null || _strategies.Count == 0)
                return false;

            MoveMode prev = _moveMode;
            MoveMode next = IsRanged ? TickRangedMovement(combat, dt) : TickMeleeMovement(combat, dt);

            bool wasRetreat = prev == MoveMode.Retreat1 || prev == MoveMode.Retreat2;
            bool isRetreat = next == MoveMode.Retreat1 || next == MoveMode.Retreat2;
            if (wasRetreat && !isRetreat)
                OnRetreatEnded();

            if (next != prev)
            {
                _path = null;
                _moveStuck = 0f;
            }

            _moveMode = next;
            return next != MoveMode.None;
        }

        /// <summary>후퇴 재정비: 후퇴가 끝나면 4초간 공격속도 +20% (재발동 대기 8초).</summary>
        void OnRetreatEnded()
        {
            if (!HasStrategy(StrategyCatalog.RangedRegroup) || _regroupCooldown > 0f)
                return;
            _regroupTime = 4f;
            _regroupCooldown = 8f;
            ShowFloatingText("재정비", StrategyColor);
        }

        // ── 원거리 ──

        MoveMode TickRangedMovement(CombatDirector combat, float dt)
        {
            UpdateRetreat1State(combat);

            if (HasStrategy(StrategyCatalog.RangedRetreat2) && TickRetreat2(combat, dt))
                return MoveMode.Retreat2;

            if (_retreat1Active)
            {
                if (TickRetreat1(combat, dt))
                    return MoveMode.Retreat1;
                _retreat1Active = false;
            }

            if (HasStrategy(StrategyCatalog.RangedCover) && TickCover(combat, dt))
                return MoveMode.Cover;

            return MoveMode.None;
        }

        /// <summary>후퇴 1: HP 50% 이하에서 실제로 노려지고 있을 때 1회 발동. 광역 피해만으로는 발동하지 않는다.</summary>
        void UpdateRetreat1State(CombatDirector combat)
        {
            if (!HasStrategy(StrategyCatalog.RangedRetreat1) || MaxHealth <= 0f)
            {
                _retreat1Active = false;
                return;
            }

            if (!_retreat1Used && Health / MaxHealth <= 0.5f && CountTargetingMe(combat) > 0)
            {
                _retreat1Used = true;
                _retreat1Active = true;
                ShowFloatingText("후퇴", StrategyColor);
            }
        }

        /// <summary>오른쪽 벽(코어 쪽)으로 물러난다. 노리는 적이 없어지거나 벽에 닿으면 끝.</summary>
        bool TickRetreat1(CombatDirector combat, float dt)
        {
            if (CountTargetingMe(combat) == 0)
                return false;

            float right = RightLimit(combat);
            if (transform.position.x >= right - 0.15f)
                return false;

            StrategyAttack(combat, CurrentTarget, true);
            var goal = new Vector3(right, transform.position.y, transform.position.z);
            if (!StrategyMove(combat, goal, dt))
                return false; // 벽에 막혀 더 못 감 = 벽에 닿음
            return true;
        }

        /// <summary>
        /// 후퇴 2 · 거리 벌리기: 사거리가 나보다 짧은 적에게 노려지면 즉시 (그 적 사거리 + 1.5)까지 벌린다.
        /// 기준 적 = 나를 노리는 짧은 사거리 적 중 사거리가 가장 긴 적(같으면 가까운 적).
        /// 벽에 막히면 멈추고, 잠시 뒤 길이 열렸을 때 다시 시도한다.
        /// </summary>
        bool TickRetreat2(CombatDirector combat, float dt)
        {
            if (_retreat2Wait > 0f)
            {
                _retreat2Wait -= dt;
                _retreat2Active = false;
                return false;
            }

            CombatUnit threat = null;
            float bestRange = -1f;
            float bestDist = float.MaxValue;
            var units = combat.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || u.Team == Team || u.CurrentTarget != this || u.AttackRange >= AttackRange)
                    continue;
                float d = Vector3.Distance(transform.position, u.transform.position);
                if (u.AttackRange > bestRange + 0.001f || (Mathf.Abs(u.AttackRange - bestRange) <= 0.001f && d < bestDist))
                {
                    threat = u;
                    bestRange = u.AttackRange;
                    bestDist = d;
                }
            }

            if (threat == null)
            {
                _retreat2Active = false;
                return false;
            }

            float desired = threat.AttackRange + 1.5f;
            // 경계에서 깜빡이지 않도록: 시작은 조금 더 가까울 때, 끝은 desired에 닿을 때
            float start = _retreat2Active ? desired : desired - 0.25f;
            if (bestDist >= start)
            {
                _retreat2Active = false;
                return false;
            }

            Vector3 away = transform.position - threat.transform.position;
            away.z = 0f;
            Vector3 dir = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.right;
            Vector3 goal = ClampToFloor(combat, threat.transform.position + dir * desired);

            StrategyAttack(combat, CurrentTarget, true);
            if (!StrategyMove(combat, goal, dt))
            {
                _retreat2Active = false;
                _retreat2Wait = 1f;
                return false;
            }

            _retreat2Active = true;
            return true;
        }

        /// <summary>
        /// 지형전 · 엄폐: 적 투사체가 나를 향해 날아오면 가장 가까운 '투사체를 막는 벽' 뒤로 숨고,
        /// 막히거나 맞아서 투사체가 사라지면 원래 자리로 돌아온다. 근거리 용사가 다가오면 그만둔다.
        /// </summary>
        bool TickCover(CombatDirector combat, float dt)
        {
            var nav = combat.Nav;
            if (nav == null || !nav.HasWalls || MeleeThreatNear(combat))
            {
                _coverActive = false;
                return false;
            }

            if (!_coverActive && _incomingProjectiles > 0 && _lastShooter != null && _lastShooter.IsAlive)
            {
                if (FindCoverPoint(combat, _lastShooter.transform.position, out var point))
                {
                    _coverActive = true;
                    _coverHiding = true;
                    _coverPoint = point;
                    _coverReturn = transform.position;
                    ShowFloatingText("엄폐", StrategyColor);
                }
            }

            if (!_coverActive)
                return false;

            if (_coverHiding && _incomingProjectiles <= 0)
                _coverHiding = false;

            Vector3 goal = _coverHiding ? _coverPoint : _coverReturn;
            Vector3 to = goal - transform.position;
            to.z = 0f;
            if (to.magnitude <= 0.15f)
            {
                if (!_coverHiding)
                {
                    _coverActive = false;
                    return false;
                }

                // 벽 뒤에서 대기 (사거리 안이면 쏜다)
                StrategyAttack(combat, CurrentTarget, true);
                SetMoving(false, CurrentTarget != null ? CurrentTarget.transform.position - transform.position : to);
                return true;
            }

            StrategyAttack(combat, CurrentTarget, true);
            if (!StrategyMove(combat, goal, dt))
            {
                _coverActive = false;
                return false;
            }
            return true;
        }

        bool MeleeThreatNear(CombatDirector combat)
        {
            var units = combat.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || u.Team == Team || u.IsRanged || u.CurrentTarget != this)
                    continue;
                if (Vector3.Distance(transform.position, u.transform.position) <= u.AttackRange + 2f)
                    return true;
            }
            return false;
        }

        /// <summary>쏘는 쪽에서 볼 때 벽 바로 뒤. 시야가 막히는 칸 중 나와 가장 가까운 곳.</summary>
        bool FindCoverPoint(CombatDirector combat, Vector3 shooter, out Vector3 point)
        {
            point = transform.position;
            var nav = combat.Nav;
            var walls = nav.Walls;
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < walls.Count; i++)
            {
                Rect w = walls[i];
                Vector2 center = w.center;
                Vector2 dir = center - (Vector2)shooter;
                if (dir.sqrMagnitude < 0.0001f)
                    continue;
                dir.Normalize();
                float reach = Mathf.Max(w.width, w.height) * 0.5f + CombatRanges.UnitRadius + 0.25f;
                Vector3 candidate = ClampToFloor(combat, new Vector3(center.x + dir.x * reach, center.y + dir.y * reach, transform.position.z));
                if (nav.InsideWall(candidate, CombatRanges.UnitRadius))
                    continue;
                if (nav.LineOfSight(shooter, candidate, 0.05f))
                    continue; // 막아 주지 못하는 벽
                float d = Vector3.Distance(transform.position, candidate);
                if (d < best)
                {
                    best = d;
                    point = candidate;
                    found = true;
                }
            }
            return found;
        }

        // ── 근거리 ──

        MoveMode TickMeleeMovement(CombatDirector combat, float dt)
        {
            if (HasStrategy(StrategyCatalog.MeleeLure) && TickLure(combat, dt))
                return MoveMode.Lure;
            if (HasStrategy(StrategyCatalog.MeleeRetreat) && TickFollowRetreat(combat, dt))
                return MoveMode.FollowRetreat;
            return MoveMode.None;
        }

        /// <summary>
        /// 함정 유도: 나를 노리는 용사가 있고 쓰지 않은 함정이 있으면, 함정을 밟고 지나가 용사를 그 위로 끌어들인다.
        /// 용사 사거리 밖으로 벗어나지 않게 기다리며 걷고, 사거리 안의 적은 방향을 바꾸지 않고 친다.
        /// 함정이 발동하거나 · 노리는 용사가 없어지거나 · 길이 없으면 끝(→ 조건이 맞으면 전략적 후퇴).
        /// </summary>
        bool TickLure(CombatDirector combat, float dt)
        {
            var pursuer = NearestEnemyTargetingMe(combat);
            if (pursuer == null)
            {
                _lureTrap = null;
                return false;
            }

            if (_lureTrap != null && LureTrapUsed(_lureTrap))
                _lureTrap = null;

            if (_lureTrap == null)
            {
                _lureTrap = PickLureTrap(combat);
                if (_lureTrap == null)
                    return false;
                _lureTried.Add(_lureTrap);
                _lureHold = 0f;

                var nav = combat.Nav;
                if (nav != null && nav.HasWalls
                    && !nav.PathExistsWith(null, transform.position, _lureTrap.transform.position, CombatRanges.UnitRadius))
                {
                    _lureTrap = null;
                    return false;
                }
                ShowFloatingText("유인", StrategyColor);
            }

            Vector3 trapPos = _lureTrap.transform.position;
            Vector3 through = trapPos - pursuer.transform.position;
            through.z = 0f;
            Vector3 dir = through.sqrMagnitude > 0.0001f ? through.normalized : Vector3.right;
            Vector3 goal = ClampToFloor(combat, trapPos + dir * (LureTrapRadius(_lureTrap) + 0.6f));
            goal.z = transform.position.z;

            // 사거리 안의 적은 방향을 바꾸지 않고 친다
            StrategyAttack(combat, CurrentTarget, false);

            Vector3 to = goal - transform.position;
            to.z = 0f;
            bool arrived = to.magnitude <= 0.15f;
            bool tooFar = Vector3.Distance(transform.position, pursuer.transform.position) > pursuer.AttackRange + 0.5f;
            if (arrived || tooFar)
            {
                // 함정 너머에서 (또는 용사가 따라올 때까지) 기다린다
                _lureHold += dt;
                if (_lureHold > 6f)
                {
                    _lureTrap = null;
                    return false;
                }
                SetMoving(false, pursuer.transform.position - transform.position);
                return true;
            }

            if (!StrategyMove(combat, goal, dt))
            {
                _lureTrap = null; // 길이 막힘
                return false;
            }
            return true;
        }

        /// <summary>
        /// 유도할 함정: 용사를 가장 오른쪽(코어 쪽)까지 끌고 지나갈 수 있는 함정 → 가까운 함정 →
        /// 원령의 한 > 가시 > 지뢰 → 먼저 설치한 함정. 끈끈이(지형)와 이미 쓴 함정은 제외.
        /// </summary>
        Component PickLureTrap(CombatDirector combat)
        {
            Component best = null;
            int bestBucket = int.MinValue;
            float bestDist = float.MaxValue;
            int bestKind = int.MaxValue;
            int bestOrder = int.MaxValue;

            void Consider(Component trap, int kind, int order)
            {
                if (trap == null || LureTrapUsed(trap) || _lureTried.Contains(trap))
                    return;
                Vector3 p = trap.transform.position;
                int bucket = Mathf.RoundToInt(p.x / 0.5f);
                float d = Vector3.Distance(transform.position, p);
                bool better = best == null
                    || bucket > bestBucket
                    || (bucket == bestBucket && (d < bestDist - 0.25f
                        || (Mathf.Abs(d - bestDist) <= 0.25f && (kind < bestKind || (kind == bestKind && order < bestOrder)))));
                if (!better)
                    return;
                best = trap;
                bestBucket = bucket;
                bestDist = d;
                bestKind = kind;
                bestOrder = order;
            }

            var beta = combat.BetaTraps;
            for (int i = 0; i < beta.Count; i++)
            {
                var t = beta[i];
                if (t == null || t.Kind == GameDefs.Sticky)
                    continue;
                Consider(t, t.Kind == GameDefs.SpiritTrap ? 0 : 2, i);
            }

            var spikes = combat.Spikes;
            for (int i = 0; i < spikes.Count; i++)
                Consider(spikes[i], 1, i);

            return best;
        }

        static bool LureTrapUsed(Component trap)
        {
            if (trap == null)
                return true;
            if (trap is SpikeFloor spike)
                return spike.Spent || spike.Triggered;
            if (trap is BetaTrap beta)
                return beta.Spent || beta.Triggered;
            return true;
        }

        static float LureTrapRadius(Component trap)
        {
            if (trap is BetaTrap beta)
                return beta.Radius;
            return CombatRanges.SpikeRadius;
        }

        /// <summary>
        /// 전략적 후퇴: 가장 가까운 원거리 아군이 후퇴하기 시작하면 그때의 상대 거리를 유지하며 따라간다.
        /// 그 아군을 쫓는 용사가 사거리 안이면 친다. 아군의 후퇴가 끝나면 끝.
        /// </summary>
        bool TickFollowRetreat(CombatDirector combat, float dt)
        {
            CombatUnit ally = null;
            float best = float.MaxValue;
            var units = combat.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u == this || !u.IsAlive || u.Team != Team || !u.IsRanged)
                    continue;
                float d = Vector3.Distance(transform.position, u.transform.position);
                if (d < best)
                {
                    best = d;
                    ally = u;
                }
            }

            if (ally == null || !ally.IsRetreating)
            {
                _followAlly = null;
                return false;
            }

            if (_followAlly != ally)
            {
                _followAlly = ally;
                _followOffset = transform.position - ally.transform.position;
                _followOffset.z = 0f;
            }

            // 아군을 쫓는 용사를 먼저
            CombatUnit chaser = null;
            float chaserDist = float.MaxValue;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || u.Team == Team || u.CurrentTarget != ally)
                    continue;
                float d = Vector3.Distance(transform.position, u.transform.position);
                if (d < chaserDist)
                {
                    chaserDist = d;
                    chaser = u;
                }
            }
            StrategyAttack(combat, chaser != null ? chaser : CurrentTarget, true);

            Vector3 goal = ClampToFloor(combat, ally.transform.position + _followOffset);
            goal.z = transform.position.z;
            Vector3 to = goal - transform.position;
            to.z = 0f;
            if (to.magnitude <= 0.15f)
            {
                SetMoving(false, chaser != null ? chaser.transform.position - transform.position : to);
                return true;
            }

            StrategyMove(combat, goal, dt);
            return true;
        }

        // ── 공통 ──

        CombatUnit NearestEnemyTargetingMe(CombatDirector combat)
        {
            CombatUnit best = null;
            float bestDist = float.MaxValue;
            var units = combat.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || u.Team == Team || u.CurrentTarget != this)
                    continue;
                float d = Vector3.Distance(transform.position, u.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = u;
                }
            }
            return best;
        }

        bool CanHit(CombatDirector combat, CombatUnit enemy)
        {
            return enemy != null && enemy.IsAlive && enemy.Team != Team
                && Vector3.Distance(transform.position, enemy.transform.position) <= AttackRange
                && combat.HasLineOfSight(transform.position, enemy.transform.position);
        }

        /// <summary>이동 전략 중 공격: 사거리 안의 적만(우선 대상 → 현재 대상 → 가장 가까운 적). 쫓아가지 않는다.</summary>
        void StrategyAttack(CombatDirector combat, CombatUnit preferred, bool face)
        {
            if (_motionLock > 0f || _attackCooldown > 0f)
                return;

            CombatUnit victim = null;
            if (CanHit(combat, preferred))
                victim = preferred;
            else if (CanHit(combat, CurrentTarget))
                victim = CurrentTarget;
            else
            {
                var nearest = combat.FindNearestEnemy(this);
                if (CanHit(combat, nearest))
                    victim = nearest;
            }

            if (victim == null)
                return;
            if (face)
                Face(victim.transform.position - transform.position);
            DoAttack(combat, victim);
        }

        /// <summary>목표로 한 걸음. 공격 모션 중이면 멈춘다. 계속 막혀 움직이지 못하면 false.</summary>
        bool StrategyMove(CombatDirector combat, Vector3 goal, float dt)
        {
            if (_motionLock > 0f)
            {
                SetMoving(false, goal - transform.position);
                return true;
            }

            float step = MoveSpeed * CombatRanges.MoveSpeedScale * _slowFactor * dt;
            Vector3 moved = MoveToward(combat, goal, step);
            SetMoving(true, moved.sqrMagnitude > 0.000001f ? moved : goal - transform.position);
            if (moved.sqrMagnitude > 0.000001f)
                Face(moved);

            if (step > 0f && moved.magnitude < step * 0.2f)
            {
                _moveStuck += dt;
                if (_moveStuck >= 0.4f)
                {
                    _moveStuck = 0f;
                    _path = null;
                    return false;
                }
            }
            else
            {
                _moveStuck = 0f;
            }
            return true;
        }

        float RightLimit(CombatDirector combat)
        {
            var nav = combat.Nav;
            return nav != null ? nav.Bounds.xMax - CombatRanges.UnitRadius - 0.1f : transform.position.x + 100f;
        }

        Vector3 ClampToFloor(CombatDirector combat, Vector3 p)
        {
            var nav = combat.Nav;
            if (nav == null)
                return p;
            Rect b = nav.Bounds;
            float m = CombatRanges.UnitRadius + 0.1f;
            p.x = Mathf.Clamp(p.x, b.xMin + m, b.xMax - m);
            p.y = Mathf.Clamp(p.y, b.yMin + m, b.yMax - m);
            return p;
        }

        CombatUnit ChooseTarget(CombatDirector combat)
        {
            if (Team == CombatTeam.Attacker)
            {
                bool outOfRange = CurrentTarget == null
                    || !CurrentTarget.IsAlive
                    || Vector3.Distance(transform.position, CurrentTarget.transform.position) > AttackRange;
                if (outOfRange && _heroRetarget <= 0f)
                {
                    _heroRetarget = CombatRanges.HeroRetargetInterval;
                    return HeroPick(combat);
                }

                if (CurrentTarget != null && CurrentTarget.IsAlive)
                {
                    // Lv.2: 사거리 안에서도 즉시 처치 가능한 적이 생기면 갈아탄다.
                    if (HeroAiLevel >= 2)
                    {
                        var killable = combat.FindKillableEnemy(this);
                        if (killable != null)
                            return killable;
                    }

                    return CurrentTarget;
                }

                return HeroPick(combat);
            }

            return combat.FindNearestEnemy(this);
        }

        CombatUnit HeroPick(CombatDirector combat)
        {
            return HeroAiLevel >= 2 ? combat.FindHeroLv2Target(this) : combat.FindNearestEnemy(this);
        }

        void EnsureSelectRing()
        {
            if (_selectRing != null)
                return;

            var go = new GameObject("Select");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = new Vector3(0.7f, 0.7f, 1f);
            _selectRing = go.AddComponent<SpriteRenderer>();
            _selectRing.sprite = CreateSquareSprite();
            _selectRing.color = new Color(1f, 0.92f, 0.2f, 0.35f);
            _selectRing.sortingOrder = 4;
            _selectRing.enabled = false;
        }

        void EnsureAimLine()
        {
            if (_aimLine != null)
                return;

            _aimLine = gameObject.AddComponent<LineRenderer>();
            _aimLine.positionCount = 2;
            _aimLine.widthMultiplier = 0.06f;
            _aimLine.numCapVertices = 2;
            var shader = Shader.Find("Sprites/Default");
            if (shader != null)
                _aimLine.material = new Material(shader);
            _aimLine.startColor = Team == CombatTeam.Attacker
                ? new Color(0.3f, 0.55f, 1f, 0.85f)
                : new Color(0.95f, 0.35f, 0.2f, 0.85f);
            _aimLine.endColor = _aimLine.startColor;
            _aimLine.enabled = false;
            _aimLine.sortingOrder = 6;
        }

        void UpdateAimLine(bool show)
        {
            if (_aimLine == null)
                return;

            bool visible = show && IsAlive && CurrentTarget != null && CurrentTarget.IsAlive;
            _aimLine.enabled = visible;
            if (!visible)
                return;

            _aimLine.SetPosition(0, transform.position);
            _aimLine.SetPosition(1, CurrentTarget.transform.position);
        }

        // ───────────── 머리 위 표시: 고민 아이콘 · '♥ Lv.N ↑' ─────────────

        TextMesh _worryIcon;
        TextMesh _floatText;
        float _floatStart;
        const float FloatDuration = 2.2f;

        // 고민 ? 는 체력바 숫자 바로 위에 붙인다 (12-08: 0.55 → 0.27, 몬스터에 더 가깝게)
        const float WorryIconY = 0.27f;

        public void SetWorryIcon(bool show)
        {
            if (show && _worryIcon == null)
            {
                _worryIcon = CreateHeadText("WorryIcon", "?", new Color(1f, 0.82f, 0.25f, 1f), 0.11f);
                _worryIcon.transform.localPosition = new Vector3(0f, WorryIconY, 0f);
            }
            if (_worryIcon != null)
                _worryIcon.gameObject.SetActive(show);
        }

        public bool WorryIconVisible => _worryIcon != null && _worryIcon.gameObject.activeInHierarchy;

        /// <summary>월드 좌표가 머리 위 ? 를 눌렀는지. 글자가 작아서 판정은 넉넉하게 잡는다.</summary>
        public bool HitWorryIcon(Vector3 world)
        {
            if (!WorryIconVisible)
                return false;
            var renderer = _worryIcon.GetComponent<MeshRenderer>();
            if (renderer == null)
                return false;
            var bounds = renderer.bounds;
            bounds.Expand(new Vector3(Mathf.Max(0f, 0.5f - bounds.size.x), Mathf.Max(0f, 0.5f - bounds.size.y), 10f));
            world.z = bounds.center.z;
            return bounds.Contains(world);
        }

        // ───────────── 이름표 (생활 씬: 유저가 정한 몬스터 이름, 발밑) ─────────────

        TextMesh _nameTag;
        TextMesh _nameShadow;

        public void SetNameTag(string text)
        {
            bool show = !string.IsNullOrEmpty(text);
            if (!show)
            {
                if (_nameTag != null)
                {
                    _nameTag.gameObject.SetActive(false);
                    _nameShadow.gameObject.SetActive(false);
                }
                return;
            }

            if (_nameTag == null)
            {
                _nameShadow = CreateNameText("NameTagShadow", new Color(0f, 0f, 0f, 0.85f), 33, new Vector3(0.018f, -0.1f - 0.018f, 0f));
                _nameTag = CreateNameText("NameTag", Color.white, 34, new Vector3(0f, -0.1f, 0f));
            }

            if (_nameTag.text != text)
            {
                _nameTag.text = text;
                _nameShadow.text = text;
            }
            _nameTag.gameObject.SetActive(true);
            _nameShadow.gameObject.SetActive(true);
        }

        TextMesh CreateNameText(string objectName, Color color, int order, Vector3 localPosition)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = new Vector3(0.06f, 0.06f, 1f);
            var mesh = go.AddComponent<TextMesh>();
            mesh.anchor = TextAnchor.UpperCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.fontSize = 42;
            mesh.characterSize = 0.45f;
            mesh.color = color;
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
                renderer.sortingOrder = order;
            ApplyWorldFont(mesh, renderer, PackAssets.KoreanFont());
            return mesh;
        }

        public void ShowFloatingText(string text, Color color)
        {
            if (_floatText == null)
                _floatText = CreateHeadText("FloatText", text, color, 0.07f);
            _floatText.text = text;
            _floatText.color = color;
            _floatText.gameObject.SetActive(true);
            _floatStart = Time.unscaledTime;
        }

        TextMesh CreateHeadText(string objectName, string content, Color color, float scale)
        {
            EnsureHealthBar();
            var go = new GameObject(objectName);
            go.transform.SetParent(_hpRoot, false);
            go.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var mesh = go.AddComponent<TextMesh>();
            mesh.anchor = TextAnchor.LowerCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.fontSize = 48;
            mesh.characterSize = 0.45f;
            mesh.text = content;
            mesh.color = color;
            var renderer = go.GetComponent<MeshRenderer>();
            ApplyWorldFont(mesh, renderer, PackAssets.BoldFont());
            if (renderer != null)
                renderer.sortingOrder = 40;
            return mesh;
        }

        void AnimateHeadTexts()
        {
            if (_floatText == null || !_floatText.gameObject.activeSelf)
                return;

            float t = (Time.unscaledTime - _floatStart) / FloatDuration;
            if (t >= 1f)
            {
                _floatText.gameObject.SetActive(false);
                return;
            }

            _floatText.transform.localPosition = new Vector3(0f, 0.55f + t * 0.5f, 0f);
            var c = _floatText.color;
            c.a = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
            _floatText.color = c;
        }

        void LateUpdate()
        {
            if (_hpRoot == null)
                return;

            AnimateHeadTexts();

            float top = 1.7f;
            var sprite = VisualSprite();
            bool hasSprite = sprite != null && sprite.enabled && sprite.sprite != null;
            if (hasSprite)
                top = sprite.bounds.max.y - transform.position.y + 0.22f;

            float y = Mathf.Max(top, 1.2f);

            // 캐릭터 머리(실제로 그려진 부분 맨 위)와 체력바 사이 간격을 HpGapScale만큼 줄인다 (11-17: 거의 붙임)
            if (hasSprite)
            {
                float head = VisualTop(sprite) - transform.position.y;
                if (head < y)
                    y = head + (y - head) * HpGapScale;
            }

            _hpRoot.localPosition = new Vector3(0f, y, 0f);
        }

        /// <summary>월드 TextMesh에 게임 폰트(Galmuri) 적용. TextMesh는 폰트 머티리얼도 같이 바꿔야 글자가 보인다.</summary>
        static void ApplyWorldFont(TextMesh mesh, MeshRenderer renderer, Font font)
        {
            if (mesh == null || font == null)
                return;
            int order = renderer != null ? renderer.sortingOrder : 0;
            mesh.font = font;
            if (renderer != null)
            {
                renderer.sharedMaterial = font.material;
                renderer.sortingOrder = order;
            }
        }

        const float HpGapScale = 0.08f;
        static readonly System.Collections.Generic.Dictionary<Sprite, float> SpriteTopCache =
            new System.Collections.Generic.Dictionary<Sprite, float>();

        /// <summary>스프라이트에서 투명하지 않은 부분의 맨 위(월드 y). Tight 메시 꼭짓점 기준, 프레임별로 캐시.</summary>
        static float VisualTop(SpriteRenderer renderer)
        {
            var sprite = renderer.sprite;
            if (!SpriteTopCache.TryGetValue(sprite, out float localTop))
            {
                localTop = float.MinValue;
                var vertices = sprite.vertices;
                for (int i = 0; i < vertices.Length; i++)
                {
                    if (vertices[i].y > localTop)
                        localTop = vertices[i].y;
                }

                if (vertices.Length == 0)
                    localTop = sprite.bounds.max.y;
                SpriteTopCache[sprite] = localTop;
            }

            return renderer.transform.TransformPoint(new Vector3(0f, localTop, 0f)).y;
        }

        SpriteRenderer VisualSprite()
        {
            if (_goblinView != null)
            {
                var pack = _goblinView.GetComponent<SpriteRenderer>();
                if (pack != null)
                    return pack;
            }

            return _body != null && _body.enabled ? _body : null;
        }

        void EnsureHealthBar()
        {
            if (_hpFill != null)
                return;

            var root = new GameObject("HealthBar");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            _hpRoot = root.transform;

            _hpBack = CreateBarPiece(root.transform, "Back", new Vector3(0f, 0f, 0f), new Vector3(1.05f, 0.12f, 1f), new Color(0.1f, 0.1f, 0.1f, 0.92f), 30, new Vector2(0.5f, 0.5f));
            _hpFill = CreateBarPiece(root.transform, "Fill", new Vector3(-0.5f, 0f, 0f), new Vector3(1f, 0.08f, 1f), new Color(0.28f, 0.86f, 0.32f, 1f), 31, new Vector2(0f, 0.5f));

            var labelGo = new GameObject("Value");
            labelGo.transform.SetParent(root.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            labelGo.transform.localScale = new Vector3(0.055f, 0.055f, 1f);
            _label = labelGo.AddComponent<TextMesh>();
            _label.anchor = TextAnchor.MiddleCenter;
            _label.alignment = TextAlignment.Center;
            _label.fontSize = 42;
            _label.characterSize = 0.45f;
            _label.color = Color.white;
            ApplyWorldFont(_label, labelGo.GetComponent<MeshRenderer>(), PackAssets.KoreanFont());
            var labelRenderer = labelGo.GetComponent<MeshRenderer>();
            if (labelRenderer != null)
                labelRenderer.sortingOrder = 32;   // 체력바(30~31) 위
        }

        SpriteRenderer CreateBarPiece(
            Transform parent,
            string objectName,
            Vector3 localPosition,
            Vector3 scale,
            Color color,
            int order,
            Vector2 pivot)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = scale;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = CreateBarSprite(pivot);
            renderer.color = color;
            renderer.sortingOrder = order;
            PackAssets.ApplySpriteMaterial(renderer);
            renderer.color = color;
            return renderer;
        }

        void RefreshLabel()
        {
            if (_label != null)
                _label.text = $"{DisplayHealth}/{DisplayMaxHealth}";

            if (_hpFill == null)
                return;

            float ratio = MaxHealth <= 0f ? 0f : Mathf.Clamp01(Health / MaxHealth);
            _hpFill.transform.localScale = new Vector3(Mathf.Max(0.001f, ratio), 0.08f, 1f);
        }

        // ───────── 코어 파괴 연출용 (GameDirector가 직접 움직인다, 전투 판정 없음) ─────────

        /// <summary>연출: 목표 지점으로 한 프레임 걷는다. 도착하면 true.</summary>
        public bool ScriptWalkTo(Vector3 target, float deltaTime)
        {
            target.z = transform.position.z;
            Vector3 to = target - transform.position;
            float step = MoveSpeed * CombatRanges.MoveSpeedScale * deltaTime;
            if (to.magnitude <= Mathf.Max(0.05f, step))
            {
                transform.position = target;
                SetMoving(false, to);
                return true;
            }
            Vector3 dir = to.normalized;
            transform.position += dir * step;
            Face(dir);
            SetMoving(true, dir);
            return false;
        }

        /// <summary>연출: 그 방향으로 한 번 공격 모션.</summary>
        public void ScriptAttack(Vector3 direction)
        {
            Face(direction);
            SetMoving(false, direction);
            PlayAttack();
        }

        /// <summary>연출: 제자리에서 그 방향을 본다.</summary>
        public void ScriptIdle(Vector3 direction)
        {
            Face(direction);
            SetMoving(false, direction);
        }

        /// <summary>입장 연출: 해당 방향으로 달리는 모습.</summary>
        public void EntranceMove(Vector3 direction)
        {
            Face(direction);
            SetMoving(true, direction);
        }

        /// <summary>입장 연출 끝: 제자리에서 상대 진영을 바라본다.</summary>
        public void EntranceArrive()
        {
            Vector3 facing = Team == CombatTeam.Attacker ? Vector3.right : Vector3.left;
            Face(facing);
            SetMoving(false, facing);
        }

        void Face(Vector3 direction)
        {
            _goblinView?.Face(direction);
        }

        void SetMoving(bool moving, Vector3 direction)
        {
            _moving = moving;
            _goblinView?.SetMoving(moving, direction);
        }

        void PlayAttack()
        {
            _goblinView?.PlayAttack();
        }

        void PlayHurt()
        {
            // 11-18: 용사는 맞는 모션 없이 HP 바만 줄어든다 (공격 모션은 그대로)
            if (Team == CombatTeam.Attacker)
                return;
            _goblinView?.PlayHurt();
        }

        void PlayDeath()
        {
            if (_goblinView != null)
                _goblinView.PlayDeath();
            else if (_body != null)
                _body.color = new Color(0.25f, 0.25f, 0.25f, 1f);
        }

        static float Snap(float value)
        {
            return Mathf.Round(value * 100f) / 100f;
        }

        static Sprite CreateSquareSprite()
        {
            return CreateBarSprite(new Vector2(0.5f, 0.5f));
        }

        static Sprite CreateBarSprite(Vector2 pivot)
        {
            var tex = Texture2D.whiteTexture;
            return Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), pivot, 1f);
        }
    }
}
