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

        bool _moving;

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
                if (_moving)
                    return $"{target}에게 이동 중";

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

        public void SetHomePosition(Vector3 home)
        {
            HomePosition = home;
            transform.position = home;
        }

        public void SetupFromMonster(string actorId, Monster monster, CombatTeam team, Color color, Vector3 home)
        {
            _monster = monster;
            _character = null;
            ActorId = actorId;
            _heroArtJob = null;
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

            if (CurrentTarget == null)
            {
                SetMoving(false, Vector3.zero);
                return;
            }

            Vector3 toTarget = CurrentTarget.transform.position - transform.position;
            toTarget.z = 0f;
            float distance = toTarget.magnitude;
            Face(toTarget);

            if (distance > AttackRange)
            {
                if (_motionLock > 0f)
                {
                    SetMoving(false, toTarget);
                    return;
                }

                transform.position += toTarget.normalized * MoveSpeed * deltaTime;
                SetMoving(true, toTarget);
                return;
            }

            SetMoving(false, toTarget);
            if (_motionLock > 0f || _attackCooldown > 0f)
                return;

            float interval = AttackSpeed <= 0f ? 1f : 1f / AttackSpeed;
            _attackCooldown = interval;
            _motionLock = CombatRanges.AttackMotionLock;
            PlayAttack();

            if (IsRanged)
                combat.SpawnProjectile(this, CurrentTarget, AttackPower);
            else
                CurrentTarget.TakeHit(AttackPower);
        }

        public void TakeHit(float amount)
        {
            if (!IsAlive)
                return;

            amount = Snap(amount);
            if (amount <= 0f)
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
            }
        }

        public void RestoreForNextBattle()
        {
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

        public bool HasOldWoodBow()
        {
            return _monster != null && _monster.Weapon is OldWoodBow;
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
                    : GoblinView.Spawn(transform, transform.position);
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
