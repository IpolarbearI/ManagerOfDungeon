using UnityEngine;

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

            if (applyFocus && (combat.UseFocusFire || FocusFireEnabled) && !IsRanged && Team == CombatTeam.Defender)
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

            float interval = AttackSpeed <= 0f ? 1f : 1f / AttackSpeed;
            _attackCooldown = interval;
            _motionLock = CombatRanges.AttackMotionLock;
            PlayAttack();

            if (IsRanged)
                combat.SpawnProjectile(this, CurrentTarget, AttackPower);
            else if (CurrentTarget.ReceiveAttack(this, AttackPower))
                OnAttackLanded(CurrentTarget);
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

            TakeHit(amount);
            return true;
        }

        /// <summary>내 기본공격이 target에 적중했을 때: 무기의 적중 상태이상.</summary>
        public void OnAttackLanded(CombatUnit target)
        {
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

        public void SetWorryIcon(bool show)
        {
            if (show && _worryIcon == null)
                _worryIcon = CreateHeadText("WorryIcon", "?", new Color(1f, 0.82f, 0.25f, 1f), 0.11f);
            if (_worryIcon != null)
                _worryIcon.gameObject.SetActive(show);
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
