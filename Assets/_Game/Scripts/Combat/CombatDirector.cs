using System.Collections.Generic;
using UnityEngine;

namespace ManagerOfDungeon
{
    public sealed class CombatDirector : MonoBehaviour
    {
        readonly List<CombatUnit> _units = new List<CombatUnit>();
        readonly List<SpikeFloor> _spikes = new List<SpikeFloor>();
        readonly List<BetaTrap> _betaTraps = new List<BetaTrap>();
        readonly List<WallBlock> _walls = new List<WallBlock>();
        NavGrid _nav;

        Transform _unitRoot;
        Transform _trapRoot;
        SpriteRenderer _trapZone;
        Sprite _squareSprite;
        Vector2 _trapMin;
        Vector2 _trapMax;
        bool _inBattle;
        bool _battleEnded;
        float _battleTime;

        public IReadOnlyList<CombatUnit> Units => _units;

        // ── 연속 전투 (2026-11-30): 방1 → 방2 → 방3. 코어는 마지막 방 ──
        /// <summary>지금 방 뒤에 남은 방 수. 0이면 마지막 방(수비대가 전멸하면 패배).</summary>
        public int RoomsAhead { get; set; }
        /// <summary>지금 방 수비대가 전멸했고 용사들이 출구에 닿았다 → GameDirector가 다음 방으로 넘긴다.</summary>
        public bool RoomExitReady { get; private set; }
        bool _exiting;
        float _exitTimer;
        const float ExitTimeout = 12f;
        const float HeroFileGap = 0.045f;   // 문 밖에 한 줄로 선 용사 사이 간격(방 폭 비율)
        // 지나온 방의 정산 기록 (참여 몬스터 · 사망 · 발동 함정)
        readonly List<string> _carryParticipants = new List<string>();
        readonly List<string> _carryDead = new List<string>();
        readonly List<string> _carryTriggered = new List<string>();
        public IReadOnlyList<SpikeFloor> Spikes => _spikes;
        public IReadOnlyList<BetaTrap> BetaTraps => _betaTraps;
        /// <summary>벽 장애물·경로. 벽이 없으면 유닛은 직선으로 움직인다.</summary>
        public NavGrid Nav => _nav;

        public bool HasLineOfSight(Vector3 from, Vector3 to)
        {
            return _nav == null || !_nav.HasWalls || _nav.LineOfSight(from, to, 0.05f);
        }
        public bool InBattle => _inBattle;
        public bool BattleEnded => _battleEnded;
        public bool UseFocusFire { get; set; }
        /// <summary>공격 대상을 색 선으로 잇는 표시. 11-18: 전투 화면에서는 끈다.</summary>
        public bool ShowTargetDebug { get; set; } = false;
        public CombatTeam LastWinner { get; private set; }

        public void BuildRoom()
        {
            EnsureRoots();
            ClearChildren(_unitRoot);
            ClearChildren(_trapRoot);
            _units.Clear();
            _spikes.Clear();
            _betaTraps.Clear();
            _walls.Clear();
            _inBattle = false;
            _battleEnded = false;

            var cam = Camera.main;
            RefreshTrapZone(cam);
            ResetNav(cam);
            Vector3 warriorHome = Viewport(cam, 0.21f, 0.56f);
            Vector3 archerHome = Viewport(cam, 0.21f, 0.36f);
            Vector3 goblinAHome = Viewport(cam, 0.78f, 0.56f);
            Vector3 goblinBHome = Viewport(cam, 0.80f, 0.38f);

            var warrior = CreateUnit("hero_warrior");
            warrior.SetupFromCharacter(
                "hero_warrior",
                new Warrior(),
                CombatTeam.Attacker,
                new Color(0.35f, 0.55f, 1f),
                warriorHome);

            var archer = CreateUnit("hero_archer");
            archer.SetupFromCharacter(
                "hero_archer",
                new Archer(),
                CombatTeam.Attacker,
                new Color(0.35f, 0.85f, 0.45f),
                archerHome);

            var goblinA = CreateUnit("goblin_a");
            goblinA.SetupFromMonster(
                "goblin_a",
                new Goblin("고블린 A"),
                CombatTeam.Defender,
                new Color(0.35f, 0.7f, 0.25f),
                goblinAHome);

            var goblinB = CreateUnit("goblin_b");
            goblinB.SetupFromMonster(
                "goblin_b",
                new Goblin("고블린 B"),
                CombatTeam.Defender,
                new Color(0.28f, 0.62f, 0.22f),
                goblinBHome);

            _units.Add(warrior);
            _units.Add(archer);
            _units.Add(goblinA);
            _units.Add(goblinB);
        }

        public void StartBattle(bool focusFire)
        {
            UseFocusFire = focusFire;
            ShowTargetDebug = false;
            _inBattle = true;
            _battleEnded = false;
            _battleTime = 0f;
            GameMusic.PlayBattle();
        }

        public void StopBattle()
        {
            _inBattle = false;
        }

        public bool ConsumeBattleEnd()
        {
            if (!_battleEnded)
                return false;

            _battleEnded = false;
            return true;
        }

        public void RestoreUnits()
        {
            StopBattle();
            _battleEnded = false;
            ClearProjectiles();
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i] != null)
                    _units[i].RestoreForNextBattle();
            }
        }

        public CombatUnit FindUnit(string actorId)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i] != null && _units[i].ActorId == actorId)
                    return _units[i];
            }

            return null;
        }

        public CombatUnit PickUnit(Vector3 worldPoint, float radius)
        {
            CombatUnit best = null;
            float bestDist = radius * radius;
            for (int i = 0; i < _units.Count; i++)
            {
                var unit = _units[i];
                if (unit == null)
                    continue;

                float dist = (unit.transform.position - worldPoint).sqrMagnitude;
                if (dist <= bestDist)
                {
                    bestDist = dist;
                    best = unit;
                }
            }

            return best;
        }

        public bool HasBowEquipped()
        {
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i] != null && _units[i].HasOldWoodBow())
                    return true;
            }

            return false;
        }

        /// <summary>함정을 놓을 수 있는 곳 = 벽 안쪽 바닥 전체 (예전의 가운데 빨간 구역은 없앴다).</summary>
        public bool IsInTrapZone(Vector3 worldPoint)
        {
            return worldPoint.x >= _trapMin.x
                && worldPoint.x <= _trapMax.x
                && worldPoint.y >= _trapMin.y
                && worldPoint.y <= _trapMax.y;
        }

        /// <summary>함정 · 지형 판정 사각형의 반 크기(가로, 세로). 벽은 방향에 따라 직사각형 (2026-12-09).</summary>
        public static Vector2 TrapHalfExtents(string trapId, bool vertical)
        {
            if (trapId == GameDefs.Wall)
                return NavGrid.WallExtents(vertical) * 0.5f;
            float half = TrapHalfSize(trapId);
            return new Vector2(half, half);
        }

        /// <summary>함정 · 지형 판정 정사각형의 반 변 길이(월드 단위). 벽은 긴 쪽 기준.</summary>
        public static float TrapHalfSize(string trapId)
        {
            switch (trapId)
            {
                case GameDefs.Wall: return CombatRanges.WallLength * 0.5f;
                case GameDefs.Sticky: return CombatRanges.StickyRadius;
                case GameDefs.SpiritTrap: return CombatRanges.SpiritRadius;
                case GameDefs.Mine: return CombatRanges.MineRadius;
                default: return CombatRanges.SpikeRadius;
            }
        }

        /// <summary>
        /// 설치 판정. 맵 벽(바닥 테두리)을 넘지 않게 안쪽으로 붙여 placed에 돌려주고,
        /// 이미 설치된 함정 · 지형과 판정 영역이 겹치면 거절한다(경계가 맞닿는 것은 허용).
        /// </summary>
        public bool CanPlaceTrap(GameState state, string trapId, Vector3 world, out Vector3 placed, out string reason)
        {
            return CanPlaceTrap(state, trapId, false, world, out placed, out reason);
        }

        /// <summary>vertical: 세로 벽으로 검사 (벽 말고는 무시).</summary>
        public bool CanPlaceTrap(GameState state, string trapId, bool vertical, Vector3 world, out Vector3 placed, out string reason)
        {
            reason = string.Empty;
            var cam = Camera.main;
            var floor = LivingScene.FloorArea(cam);
            Vector2 half = TrapHalfExtents(trapId, vertical);

            placed = world;
            placed.x = floor.width > half.x * 2f ? Mathf.Clamp(world.x, floor.xMin + half.x, floor.xMax - half.x) : floor.center.x;
            placed.y = floor.height > half.y * 2f ? Mathf.Clamp(world.y, floor.yMin + half.y, floor.yMax - half.y) : floor.center.y;
            placed.z = 0f;

            if (state == null)
                return true;

            const float touch = 0.001f;   // 경계끼리 딱 붙는 건 겹침이 아니다
            for (int i = 0; i < state.traps.Count; i++)
            {
                var other = state.traps[i];
                if (other == null || state.RoomOf(other) != state.activeRoom)
                    continue;   // 다른 방의 함정은 상관없다
                Vector3 at = Viewport(cam, other.posX, other.posY);
                Vector2 otherHalf = TrapHalfExtents(other.trapId, other.vertical);
                if (Mathf.Abs(at.x - placed.x) < half.x + otherHalf.x - touch
                    && Mathf.Abs(at.y - placed.y) < half.y + otherHalf.y - touch)
                {
                    var def = GameDefs.GetTrap(other.trapId);
                    reason = $"{(def != null ? def.DisplayName : "다른 함정")}과(와) 겹쳐서 설치할 수 없습니다.";
                    return false;
                }
            }

            return true;
        }

        // ───────────── 설치 미리보기 (2026-12-09) ─────────────
        // 함정 · 지형을 고른 뒤 마우스를 따라다니는 반투명 그림 + 판정 영역 네모.
        // 놓을 수 있으면 초록, 없으면 빨강 (판정은 GameDirector가 클릭과 같은 검사로 정한다).

        GameObject _ghost;
        string _ghostKind;
        bool _ghostVertical;
        SpriteRenderer[] _ghostArt;
        SpriteRenderer _ghostArea;
        static Sprite _whiteSquare;

        const int GhostSortingOrder = 60;
        static readonly Color GhostOk = new Color(1f, 1f, 1f, 0.62f);
        static readonly Color GhostBad = new Color(1f, 0.42f, 0.42f, 0.62f);
        static readonly Color GhostAreaOk = new Color(0.45f, 1f, 0.55f, 0.24f);
        static readonly Color GhostAreaBad = new Color(1f, 0.3f, 0.3f, 0.28f);

        public void ShowPlacementGhost(string trapId, Vector3 world, bool canPlace, bool vertical = false)
        {
            vertical = vertical && trapId == GameDefs.Wall;
            if (_ghost == null || _ghostKind != trapId || _ghostVertical != vertical)
                BuildPlacementGhost(trapId, vertical);
            if (_ghost == null)
                return;

            _ghost.SetActive(true);
            _ghost.transform.position = new Vector3(world.x, world.y, 0f);
            var tint = canPlace ? GhostOk : GhostBad;
            for (int i = 0; i < _ghostArt.Length; i++)
            {
                if (_ghostArt[i] != null)
                    _ghostArt[i].color = tint;
            }
            if (_ghostArea != null)
                _ghostArea.color = canPlace ? GhostAreaOk : GhostAreaBad;
        }

        public void HidePlacementGhost()
        {
            if (_ghost != null)
                _ghost.SetActive(false);
        }

        void BuildPlacementGhost(string trapId, bool vertical)
        {
            if (_ghost != null)
                Destroy(_ghost);
            EnsureRoots();
            _ghostKind = trapId;
            _ghostVertical = vertical;
            _ghost = new GameObject("PlacementGhost");
            _ghost.transform.SetParent(_trapRoot, false);

            // 판정 영역 (실제 겹침 판정과 같은 사각형, 벽은 방향에 따라 직사각형)
            Vector2 size = TrapHalfExtents(trapId, vertical) * 2f;
            var area = new GameObject("Area");
            area.transform.SetParent(_ghost.transform, false);
            area.transform.localScale = new Vector3(size.x, size.y, 1f);
            _ghostArea = area.AddComponent<SpriteRenderer>();
            _ghostArea.sprite = WhiteSquare();
            _ghostArea.sortingOrder = GhostSortingOrder;

            // 그림: 실제 함정과 같은 설정을 쓰고, 동작(Update · 판정)은 끈다
            var art = new GameObject("Art");
            art.transform.SetParent(_ghost.transform, false);
            switch (trapId)
            {
                case GameDefs.Wall:
                    var wall = art.AddComponent<WallBlock>();
                    wall.Setup(Vector3.zero, string.Empty, vertical);
                    wall.enabled = false;
                    break;
                case GameDefs.SpikeFloor:
                    var spike = art.AddComponent<SpikeFloor>();
                    spike.Setup(Vector3.zero);
                    spike.enabled = false;
                    break;
                default:
                    var trap = art.AddComponent<BetaTrap>();
                    trap.Setup(trapId, Vector3.zero, string.Empty, false);
                    trap.enabled = false;
                    break;
            }
            art.transform.localPosition = Vector3.zero;   // Setup이 월드 위치를 정하므로 부모 기준으로 되돌린다

            _ghostArt = art.GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < _ghostArt.Length; i++)
                _ghostArt[i].sortingOrder = GhostSortingOrder + 1;
            _ghost.SetActive(false);
        }

        static Sprite WhiteSquare()
        {
            if (_whiteSquare == null)
            {
                var tex = Texture2D.whiteTexture;
                _whiteSquare = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
            }
            return _whiteSquare;
        }

        public void SetTrapZoneHighlight(bool placing)
        {
            if (!placing)
                HidePlacementGhost();
            // 설치 가능 구역 = 바닥 전체라 따로 칠하지 않는다
            if (_trapZone != null)
                _trapZone.enabled = false;
        }

        public bool TryPlaceSpike(Vector3 worldPoint)
        {
            if (!IsInTrapZone(worldPoint))
                return false;

            PlaceSpike(worldPoint);
            SetTrapZoneHighlight(false);
            return true;
        }

        public void ApplySession(DemoSession session)
        {
            if (session == null)
                return;

            if (!string.IsNullOrEmpty(session.BowActorId))
            {
                var unit = FindUnit(session.BowActorId);
                unit?.EquipMonsterWeapon(new OldWoodBow());
            }

            for (int i = 0; i < session.SpikePositions.Count; i++)
                PlaceSpike(session.SpikePositions[i]);
        }

        void PlaceSpike(Vector3 worldPoint)
        {
            EnsureRoots();
            var go = new GameObject(ResourceIds.ObjSpikeFloor);
            go.transform.SetParent(_trapRoot, false);
            var spike = go.AddComponent<SpikeFloor>();
            spike.Setup(worldPoint);
            _spikes.Add(spike);
        }

        public void SpawnProjectile(CombatUnit owner, CombatUnit target, float damage)
        {
            if (owner == null || target == null)
                return;

            var go = new GameObject(ResourceIds.ObjArrow);
            go.transform.SetParent(_unitRoot, false);
            go.transform.position = owner.transform.position;
            // 화살: 활 장착 몬스터 + 원거리 고블린(활이 없어도) + 궁수 용사
            bool shootsArrow = owner.HasOldWoodBow()
                || (owner.Team == CombatTeam.Defender && owner.SpeciesId == GameDefs.GoblinRanged) || (owner.Team == CombatTeam.Attacker && owner.HeroJobId == GameDefs.Archer);
            var arrow = shootsArrow ? PackAssets.LoadSprite(PackAssets.ArrowProjectile) : null;
            if (arrow != null)
            {
                // 활: 몸통 높이에서 화살이 날아간다. 그림이 45° 기울어 있어 자식에서 -45° 돌려 진행 방향과 맞춘다.
                go.transform.position = owner.transform.position + new Vector3(0f, 0.45f, 0f);
                var dir = target.transform.position + new Vector3(0f, 0.45f, 0f) - go.transform.position;
                go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                var art = new GameObject("Arrow");
                art.transform.SetParent(go.transform, false);
                art.transform.localRotation = Quaternion.Euler(0f, 0f, -45f);
                art.transform.localScale = new Vector3(0.5f, 0.5f, 1f);
                var arrowBody = art.AddComponent<SpriteRenderer>();
                arrowBody.sprite = arrow;
                arrowBody.color = Color.white;
                PackAssets.ApplySpriteMaterial(arrowBody);
                arrowBody.sortingOrder = 8;
                var flight = go.AddComponent<Projectile>();
                flight.AimHeight = 0.45f;
                flight.Launch(this, owner, target, damage, CombatRanges.ProjectileSpeed);
                return;
            }

            var body = go.AddComponent<SpriteRenderer>();
            {
                go.transform.localScale = new Vector3(0.28f, 0.12f, 1f);
                body.sprite = SquareSprite();
                body.color = new Color(0.92f, 0.78f, 0.28f, 1f);
            }

            PackAssets.ApplySpriteMaterial(body);
            body.sortingOrder = 8;
            var projectile = go.AddComponent<Projectile>();
            projectile.Launch(this, owner, target, damage, CombatRanges.ProjectileSpeed);
        }

        // ───────────── 본 게임(A2): GameState에서 방을 구성 ─────────────

        static readonly Vector2[] HeroSpawnViewport =
        {
            new Vector2(0.21f, 0.56f),
            new Vector2(0.21f, 0.36f),
            new Vector2(0.12f, 0.48f),
            new Vector2(0.12f, 0.28f)
        };

        public float BattleTime => _battleTime;

        /// <summary>
        /// GameState의 몬스터·함정과(침입 중이면) 용사 파티로 방을 다시 만든다.
        /// party가 null이면 일상 화면(몬스터와 함정만).
        /// </summary>
        public void BuildFromState(GameState state, HeroPartyState party)
        {
            EnsureRoots();
            ClearCore();
            ClearProjectiles();
            ClearChildren(_unitRoot);
            ClearChildren(_trapRoot);
            _units.Clear();
            _spikes.Clear();
            _betaTraps.Clear();
            _walls.Clear();
            _inBattle = false;
            _battleEnded = false;
            _battleTime = 0f;
            UseFocusFire = false;

            RoomsAhead = 0;
            RoomExitReady = false;
            _exiting = false;
            _carryParticipants.Clear();
            _carryDead.Clear();
            _carryTriggered.Clear();

            var cam = Camera.main;
            RefreshTrapZone(cam);
            ResetNav(cam);
            if (state == null)
                return;

            BuildRoomContents(state, party == null);

            if (party == null)
                return;

            for (int i = 0; i < party.heroes.Count; i++)
            {
                var spawn = HeroSpawnViewport[i % HeroSpawnViewport.Length];
                string id = "hero_" + i;
                var unit = CreateUnit(id);
                unit.SetupHero(id, party.heroes[i], Viewport(cam, spawn.x, spawn.y));
                _units.Add(unit);
            }
        }

        /// <summary>지금 방(state.activeRoom)의 몬스터 · 함정만 만든다. 방마다 배치가 따로다.</summary>
        void BuildRoomContents(GameState state, bool showWorry)
        {
            var cam = Camera.main;
            int room = state.activeRoom;
            for (int i = 0; i < state.monsters.Count; i++)
            {
                var m = state.monsters[i];
                if (m == null || state.RoomOf(m) != room)
                    continue;
                if (FarmingService.IsAway(state, m))
                    continue;   // 파밍 원정 중: 던전에 없다 (방어전 불참, 2026-12-04)
                var def = GameDefs.GetMonster(m.speciesId);
                var monster = def != null ? def.CreateMonster(m.name) : new Goblin(m.name);
                monster.SetBondLevel(m.bondLevel);
                StrategyRules.ApplyStatStrategies(monster, m);   // 장비 활용 패시브 · 강건한 육체 · 정밀 연사
                var unit = CreateUnit(m.id);
                unit.SetupFromMonster(m.id, monster, CombatTeam.Defender, new Color(0.35f, 0.7f, 0.25f), Viewport(cam, m.posX, m.posY), m.speciesId);
                var weaponDef = GameDefs.GetEquipment(m.weaponId);
                var weapon = weaponDef != null ? weaponDef.CreateWeapon() : null;
                if (weapon != null)
                    unit.EquipMonsterWeapon(weapon);
                var armorDef = GameDefs.GetEquipment(m.armorId);
                var armor = armorDef != null ? armorDef.CreateArmor() : null;
                if (armor != null)
                    unit.EquipMonsterArmor(armor);
                var active = StrategyRules.ActiveSet(m);
                unit.SetStrategies(active);
                unit.FocusFireEnabled = active.Contains(StrategyCatalog.MeleeFocus) || m.focusFire;   // focusFire: 전투 테스트 벤치용
                unit.SetWorryIcon(m.hasWorry && showWorry);
                _units.Add(unit);
            }

            for (int i = 0; i < state.traps.Count; i++)
            {
                var trap = state.traps[i];
                if (trap == null || state.RoomOf(trap) != room)
                    continue;
                Vector3 at = Viewport(cam, trap.posX, trap.posY);
                switch (trap.trapId)
                {
                    case GameDefs.SpikeFloor:
                        PlaceSpike(at, trap.id, trap.used);
                        break;
                    case GameDefs.Wall:
                        PlaceWall(at, trap.id, trap.vertical);
                        break;
                    case GameDefs.SpiritTrap:
                    case GameDefs.Mine:
                    case GameDefs.Sticky:
                        PlaceBetaTrap(trap.trapId, at, trap.id, trap.used);
                        break;
                }
            }
        }

        /// <summary>
        /// 입장 배치: 몬스터는 배치한 자리에서 왼쪽(입구)을 보고, 용사는 왼쪽 입구 밖에 한 줄로 서서
        /// 입구 안쪽 지점을 향해 걷는다(전투가 시작되면 들어오면서 바로 싸운다).
        /// </summary>
        public void StageHeroEntrance()
        {
            int heroIndex = 0;
            for (int i = 0; i < _units.Count; i++)
            {
                var unit = _units[i];
                if (unit == null)
                    continue;

                if (unit.Team != CombatTeam.Attacker)
                {
                    unit.transform.position = unit.HomePosition;
                    unit.EntranceArrive();
                    continue;
                }

                if (!unit.IsAlive)
                    continue;
                int index = heroIndex++;
                float lane = 0.5f + ((index % 3) - 1) * 0.03f;   // 입구 폭(방 높이의 약 10%) 안에서 살짝 엇갈리게
                unit.transform.position = ViewportToWorld(-0.04f - index * HeroFileGap, lane);
                unit.SetEntryPoint(ViewportToWorld(0.10f, lane));
                unit.EntranceMove(Vector3.right);
            }
        }

        /// <summary>방을 옮긴 뒤 전투를 이어 간다(전투 시간은 이어서 센다).</summary>
        public void ResumeBattle()
        {
            _inBattle = true;
            _battleEnded = false;
            RoomExitReady = false;
            _exiting = false;
        }

        /// <summary>
        /// 다음 방으로 (state.activeRoom은 이미 새 방). 지나온 방의 정산 기록을 챙기고,
        /// 그 방의 몬스터 · 함정 · 쓰러진 용사를 치운 뒤 새 방 배치를 만들고 살아남은 용사를 입구 밖에 세운다.
        /// 용사의 남은 HP · 상태는 그대로 이어진다.
        /// </summary>
        public void EnterRoom(GameState state)
        {
            CarryRoomResult();
            ClearProjectiles();
            ClearChildren(_trapRoot);
            _spikes.Clear();
            _betaTraps.Clear();
            _walls.Clear();

            for (int i = _units.Count - 1; i >= 0; i--)
            {
                var unit = _units[i];
                if (unit != null && unit.Team == CombatTeam.Attacker && unit.IsAlive)
                    continue;
                if (unit != null)
                    Destroy(unit.gameObject);
                _units.RemoveAt(i);
            }

            var cam = Camera.main;
            RefreshTrapZone(cam);
            ResetNav(cam);
            if (state != null)
                BuildRoomContents(state, false);
            StageHeroEntrance();
            RoomExitReady = false;
            _exiting = false;
        }

        // ───────── 코어 방 (2026-12-04) ─────────

        // 코어 그림 · 파괴 연출은 Scripts/Effects/CoreBreach/CoreBreachEffect
        CoreBreachEffect _core;

        /// <summary>코어 그림의 높이 (월드 단위)</summary>
        const float CoreHeight = 3.0f;

        /// <summary>
        /// 가진 방을 모두 뚫었다: 코어 방으로. 지나온 방 기록을 챙기고 몬스터 · 함정을 치운 뒤
        /// 방 오른쪽에 코어를 세우고, 살아남은 용사를 왼쪽 입구 밖에 세운다. 돌려주는 것은 코어 연출.
        /// </summary>
        public CoreBreachEffect EnterCoreRoom()
        {
            CarryRoomResult();
            ClearProjectiles();
            ClearChildren(_trapRoot);
            _spikes.Clear();
            _betaTraps.Clear();
            _walls.Clear();

            for (int i = _units.Count - 1; i >= 0; i--)
            {
                var unit = _units[i];
                if (unit != null && unit.Team == CombatTeam.Attacker && unit.IsAlive)
                    continue;
                if (unit != null)
                    Destroy(unit.gameObject);
                _units.RemoveAt(i);
            }

            ClearCore();
            // 코어 방 그림(Core_Map) 오른쪽 가운데. 왼쪽 통로로 용사가 들어온다
            _core = CoreBreachEffect.Spawn(ViewportToWorld(0.70f, 0.52f), _unitRoot != null ? _unitRoot.parent : transform, CoreHeight);

            RoomExitReady = false;
            _exiting = false;
            StageHeroEntrance();
            StageCoreEntrance();
            return _core;
        }

        // 코어 방에서 용사 파티가 나타나는 곳 (2026-12-04): 화면 왼쪽 끝 밖이 아니라 통로 안쪽에서 나와
        // 방 가운데 쪽으로 조금 더 들어온다. 세로는 코어 · 통로 높이(0.52)에 맞춘다.
        public const float CoreHeroStartX = 0.08f;
        public const float CoreHeroEntryX = 0.24f;
        public const float CoreHeroLaneY = 0.52f;

        void StageCoreEntrance()
        {
            int heroIndex = 0;
            for (int i = 0; i < _units.Count; i++)
            {
                var unit = _units[i];
                if (unit == null || unit.Team != CombatTeam.Attacker || !unit.IsAlive)
                    continue;
                int index = heroIndex++;
                float lane = CoreHeroLaneY + ((index % 3) - 1) * 0.03f;
                unit.transform.position = ViewportToWorld(CoreHeroStartX - index * HeroFileGap, lane);
                unit.SetEntryPoint(ViewportToWorld(CoreHeroEntryX, lane));
                unit.EntranceMove(Vector3.right);
            }
        }

        /// <summary>코어 방에 들어온 살아 있는 용사들.</summary>
        public List<CombatUnit> LivingHeroes()
        {
            var list = new List<CombatUnit>();
            for (int i = 0; i < _units.Count; i++)
            {
                var unit = _units[i];
                if (unit != null && unit.Team == CombatTeam.Attacker && unit.IsAlive)
                    list.Add(unit);
            }
            return list;
        }

        /// <summary>코어 파괴 연출이 끝났다: 방어 실패로 전투를 끝낸다(정산에서 코인 −1).</summary>
        public void FinishCoreBreach()
        {
            LastWinner = CombatTeam.Attacker;
            EndBattle();
        }

        /// <summary>코어 오브젝트를 치운다 (전투가 끝나고 방을 다시 그릴 때).</summary>
        public void ClearCore()
        {
            if (_core != null)
                Destroy(_core.gameObject);
            _core = null;
        }

        /// <summary>지금 방에서 생긴 정산 기록을 쌓아 둔다 (방을 떠날 때).</summary>
        void CarryRoomResult()
        {
            for (int i = 0; i < _units.Count; i++)
            {
                var unit = _units[i];
                if (unit == null || unit.Team != CombatTeam.Defender)
                    continue;
                AddOnce(_carryParticipants, unit.ActorId);
                if (!unit.IsAlive)
                    AddOnce(_carryDead, unit.ActorId);
            }

            var triggered = new List<string>();
            CollectTriggeredTraps(triggered);
            for (int i = 0; i < triggered.Count; i++)
                AddOnce(_carryTriggered, triggered[i]);
        }

        static void AddOnce(List<string> list, string id)
        {
            if (!string.IsNullOrEmpty(id) && !list.Contains(id))
                list.Add(id);
        }

        void CollectTriggeredTraps(List<string> into)
        {
            for (int i = 0; i < _spikes.Count; i++)
            {
                var spike = _spikes[i];
                if (spike != null && spike.Triggered && !spike.Spent && !string.IsNullOrEmpty(spike.TrapId))
                    into.Add(spike.TrapId);
            }

            // 소모형만 정산 대상(원령의 한·지뢰). 끈끈이·벽은 소모되지 않는다.
            for (int i = 0; i < _betaTraps.Count; i++)
            {
                var trap = _betaTraps[i];
                if (trap != null && trap.Consumable && trap.Triggered && !trap.Spent && !string.IsNullOrEmpty(trap.TrapId))
                    into.Add(trap.TrapId);
            }
        }

        /// <summary>수비대가 전멸한 방: 살아 있는 용사들이 오른쪽 출구로 걸어 나간다.</summary>
        void BeginExit()
        {
            _exiting = true;
            _exitTimer = 0f;
            int index = 0;
            for (int i = 0; i < _units.Count; i++)
            {
                var unit = _units[i];
                if (unit == null || unit.Team != CombatTeam.Attacker || !unit.IsAlive)
                    continue;
                float lane = 0.5f + ((index++ % 3) - 1) * 0.03f;
                unit.SetEntryPoint(ViewportToWorld(1.04f, lane));
            }
        }

        bool HeroesAtExit()
        {
            for (int i = 0; i < _units.Count; i++)
            {
                var unit = _units[i];
                if (unit != null && unit.Team == CombatTeam.Attacker && unit.IsAlive && unit.HasEntryPoint)
                    return false;
            }
            return true;
        }

        /// <summary>전투 종료 후 정산에 넘길 결과.</summary>
        public BattleResult CollectResult()
        {
            var result = new BattleResult();
            result.DefendersWon = LastWinner == CombatTeam.Defender;
            result.DurationSeconds = _battleTime;
            for (int i = 0; i < _units.Count; i++)
            {
                var unit = _units[i];
                if (unit == null || unit.Team != CombatTeam.Defender)
                    continue;
                result.ParticipantMonsterIds.Add(unit.ActorId);
                if (!unit.IsAlive)
                    result.DeadMonsterIds.Add(unit.ActorId);
            }

            CollectTriggeredTraps(result.TriggeredTrapIds);

            // 연속 전투: 앞서 지나온 방의 기록도 합친다
            for (int i = 0; i < _carryParticipants.Count; i++)
                AddOnce(result.ParticipantMonsterIds, _carryParticipants[i]);
            for (int i = 0; i < _carryDead.Count; i++)
                AddOnce(result.DeadMonsterIds, _carryDead[i]);
            for (int i = 0; i < _carryTriggered.Count; i++)
                AddOnce(result.TriggeredTrapIds, _carryTriggered[i]);

            return result;
        }

        /// <summary>월드 → 방 기준 0~1 비율(저장 좌표). 카메라가 움직여도 값이 바뀌지 않는다.</summary>
        public Vector2 WorldToViewport(Vector3 world)
        {
            return RoomLayout.ToFraction(Camera.main, world);
        }

        public Vector3 ViewportToWorld(float x, float y)
        {
            return Viewport(Camera.main, x, y);
        }

        /// <summary>
        /// 몬스터 전투 시작 위치로 쓸 수 있는 영역 = 지금 방의 바닥 전체 (방 기준 0~1 비율).
        /// 2026-12-02: 예전에는 방 오른쪽(코어 쪽, x 0.55~0.95)만 허용했다.
        /// </summary>
        public static Rect DefenderZoneFraction()
        {
            return RoomLayout.FloorFraction(RoomLayout.ActiveRoom);
        }

        public bool IsInDefenderZone(Vector3 world)
        {
            var v = WorldToViewport(world);
            return DefenderZoneFraction().Contains(v);
        }

        public SpikeFloor PickSpike(Vector3 worldPoint, float radius)
        {
            SpikeFloor best = null;
            float bestDist = radius * radius;
            for (int i = 0; i < _spikes.Count; i++)
            {
                var spike = _spikes[i];
                if (spike == null)
                    continue;
                float dist = (spike.transform.position - worldPoint).sqrMagnitude;
                if (dist <= bestDist)
                {
                    bestDist = dist;
                    best = spike;
                }
            }

            return best;
        }

        /// <summary>클릭한 자리에 있는 설치물(가시·Beta 함정·벽)의 TrapState id. 없으면 빈 문자열.</summary>
        public string PickTrapId(Vector3 worldPoint, float radius)
        {
            string best = string.Empty;
            float bestDist = radius * radius;
            for (int i = 0; i < _spikes.Count; i++)
                Consider(_spikes[i] != null ? _spikes[i].transform : null, _spikes[i] != null ? _spikes[i].TrapId : null);
            for (int i = 0; i < _betaTraps.Count; i++)
                Consider(_betaTraps[i] != null ? _betaTraps[i].transform : null, _betaTraps[i] != null ? _betaTraps[i].TrapId : null);
            for (int i = 0; i < _walls.Count; i++)
                Consider(_walls[i] != null ? _walls[i].transform : null, _walls[i] != null ? _walls[i].TrapId : null);
            return best;

            void Consider(Transform t, string id)
            {
                if (t == null || string.IsNullOrEmpty(id))
                    return;
                float dist = (t.position - worldPoint).sqrMagnitude;
                if (dist <= bestDist)
                {
                    bestDist = dist;
                    best = id;
                }
            }
        }

        // 벽을 못 세우는 입구 · 출구 앞 구역 (방 기준 0~1 비율)
        const float EntranceClearX = 0.22f;
        const float ExitClearX = 0.14f;
        const float DoorClearHalfY = 0.14f;

        /// <summary>방 기준 비율 사각형 → 월드 사각형.</summary>
        Rect ViewportRect(float x0, float x1, float y0, float y1)
        {
            var a = ViewportToWorld(x0, y0);
            var b = ViewportToWorld(x1, y1);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        /// <summary>
        /// 벽을 world에 세워도 되는가 (4.2 · 5.5): 입구 · 출구 앞은 비우고, 입구 → 코어 · 출구 쪽 길이 남고, 몬스터가 갇히지 않아야 한다.
        /// </summary>
        public bool CanPlaceWall(Vector3 world, out string reason)
        {
            return CanPlaceWall(world, false, out reason);
        }

        public bool CanPlaceWall(Vector3 world, bool vertical, out string reason)
        {
            reason = string.Empty;
            if (_nav == null)
                ResetNav(Camera.main);

            var rect = NavGrid.WallRect(world, vertical);
            for (int i = 0; i < _units.Count; i++)
            {
                var u = _units[i];
                if (u != null && rect.Contains((Vector2)u.HomePosition))
                {
                    reason = "몬스터 시작 위치 위에는 벽을 세울 수 없습니다.";
                    return false;
                }
            }

            // 용사 입구 · 출구 앞은 비워 둔다 (2026-12-04): 입구 바로 앞에 벽이 있으면 방에 들어오는 용사가 갇혀
            // 전투가 진행되지 않았다. 용사는 왼쪽 밖(x -0.04)에서 들어와 x 0.10에 서고, 다 이기면 오른쪽 밖(x 1.04)으로 나간다.
            if (rect.Overlaps(ViewportRect(0f, EntranceClearX, 0.5f - DoorClearHalfY, 0.5f + DoorClearHalfY)))
            {
                reason = "용사가 들어오는 입구 앞에는 벽을 세울 수 없습니다.";
                return false;
            }
            if (rect.Overlaps(ViewportRect(1f - ExitClearX, 1f, 0.5f - DoorClearHalfY, 0.5f + DoorClearHalfY)))
            {
                reason = "용사가 나가는 출구 앞에는 벽을 세울 수 없습니다.";
                return false;
            }

            Vector2 entrance = ViewportToWorld(0.08f, 0.5f);
            Vector2 core = ViewportToWorld(0.90f, 0.5f);
            Vector2 exit = ViewportToWorld(0.97f, 0.5f);
            if (!_nav.PathExistsWith(rect, entrance, core, CombatRanges.UnitRadius)
                || !_nav.PathExistsWith(rect, entrance, exit, CombatRanges.UnitRadius))
            {
                reason = "입구에서 코어까지 길을 완전히 막을 수 없습니다.";
                return false;
            }

            for (int i = 0; i < _units.Count; i++)
            {
                var u = _units[i];
                if (u == null || u.Team != CombatTeam.Defender)
                    continue;
                if (!_nav.PathExistsWith(rect, u.HomePosition, entrance, CombatRanges.UnitRadius))
                {
                    reason = "몬스터가 빠져나올 수 없게 가둘 수 없습니다.";
                    return false;
                }
            }

            return true;
        }

        /// <summary>용사 AI Lv.2: 즉시 처치 가능 → HP 낮은 → 가까운 몬스터.</summary>
        public CombatUnit FindHeroLv2Target(CombatUnit self)
        {
            var killable = FindKillableEnemy(self);
            if (killable != null)
                return killable;

            CombatUnit best = null;
            float bestHp = float.MaxValue;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _units.Count; i++)
            {
                var other = _units[i];
                if (other == null || other == self || !other.IsAlive || other.Team == self.Team)
                    continue;

                float dist = (other.transform.position - self.transform.position).sqrMagnitude;
                if (other.Health < bestHp || (Mathf.Approximately(other.Health, bestHp) && dist < bestDist))
                {
                    bestHp = other.Health;
                    bestDist = dist;
                    best = other;
                }
            }

            return best;
        }

        /// <summary>한 번의 기본 공격으로 쓰러뜨릴 수 있는 가장 가까운 적.</summary>
        public CombatUnit FindKillableEnemy(CombatUnit self)
        {
            CombatUnit best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _units.Count; i++)
            {
                var other = _units[i];
                if (other == null || other == self || !other.IsAlive || other.Team == self.Team)
                    continue;
                if (other.Health > self.AttackPower)
                    continue;

                float dist = (other.transform.position - self.transform.position).sqrMagnitude;
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = other;
                }
            }

            return best;
        }

        void PlaceSpike(Vector3 worldPoint, string trapId, bool spent)
        {
            EnsureRoots();
            var go = new GameObject(ResourceIds.ObjSpikeFloor);
            go.transform.SetParent(_trapRoot, false);
            var spike = go.AddComponent<SpikeFloor>();
            spike.Setup(worldPoint, trapId, spent);
            _spikes.Add(spike);
        }

        void PlaceBetaTrap(string kind, Vector3 worldPoint, string trapId, bool spent)
        {
            EnsureRoots();
            var go = new GameObject("Trap_" + kind);
            go.transform.SetParent(_trapRoot, false);
            var trap = go.AddComponent<BetaTrap>();
            trap.Setup(kind, worldPoint, trapId, spent);
            _betaTraps.Add(trap);
        }

        void PlaceWall(Vector3 worldPoint, string trapId, bool vertical)
        {
            EnsureRoots();
            var go = new GameObject("Trap_wall");
            go.transform.SetParent(_trapRoot, false);
            var wall = go.AddComponent<WallBlock>();
            wall.Setup(worldPoint, trapId, vertical);
            _walls.Add(wall);
            if (_nav != null)
                _nav.AddWall(wall.Bounds);
        }

        void ResetNav(Camera cam)
        {
            var area = LivingScene.FloorArea(cam);
            if (_nav == null)
                _nav = new NavGrid(area, CombatRanges.NavCellSize);
            else
                _nav.SetBounds(area);
            _nav.Clear();
        }

        // ───────────────────────────────────────────────────────────────

        public CombatUnit FindNearestEnemy(CombatUnit self)
        {
            CombatUnit nearest = null;
            float best = float.MaxValue;
            for (int i = 0; i < _units.Count; i++)
            {
                var other = _units[i];
                if (other == null || other == self || !other.IsAlive || other.Team == self.Team)
                    continue;

                float dist = (other.transform.position - self.transform.position).sqrMagnitude;
                if (dist < best)
                {
                    best = dist;
                    nearest = other;
                }
            }

            return nearest;
        }

        /// <summary>
        /// 원거리 보호: 같은 편 원거리 몬스터를 노리고 있는 적 중 나와 가장 가까운 적. 없으면 null.
        /// </summary>
        public CombatUnit FindThreatToRangedAlly(CombatUnit self)
        {
            CombatUnit best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < _units.Count; i++)
            {
                var enemy = _units[i];
                if (enemy == null || !enemy.IsAlive || enemy.Team == self.Team)
                    continue;
                var victim = enemy.CurrentTarget;
                if (victim == null || victim == self || !victim.IsAlive || victim.Team != self.Team || !victim.IsRanged)
                    continue;
                float d = Vector3.Distance(self.transform.position, enemy.transform.position);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = enemy;
                }
            }
            return best;
        }

        /// <summary>나를 뺀 같은 편 생존 유닛 중 radius 안에서 가까운 순으로 최대 count명.</summary>
        public List<CombatUnit> NearestAllies(CombatUnit self, int count, float radius)
        {
            var list = new List<CombatUnit>();
            for (int i = 0; i < _units.Count; i++)
            {
                var u = _units[i];
                if (u == null || u == self || !u.IsAlive || u.Team != self.Team)
                    continue;
                if (Vector3.Distance(self.transform.position, u.transform.position) <= radius)
                    list.Add(u);
            }
            list.Sort((a, b) =>
                Vector3.Distance(self.transform.position, a.transform.position)
                    .CompareTo(Vector3.Distance(self.transform.position, b.transform.position)));
            if (list.Count > count)
                list.RemoveRange(count, list.Count - count);
            return list;
        }

        /// <summary>
        /// 아군 지원 전략 (매 프레임, 타겟을 정한 뒤): 전선 지휘 · 화력 공유 · 집중포화 지휘.
        /// 같은 이름의 버프는 여러 명이 걸어 줘도 한 번만 적용된다.
        /// </summary>
        void ApplyStrategyAuras()
        {
            for (int i = 0; i < _units.Count; i++)
            {
                var u = _units[i];
                if (u == null || !u.IsAlive || u.Team != CombatTeam.Defender)
                    continue;

                // 전선 지휘 (근거리 Lv.8): 반경 안 가장 가까운 아군 2명 공속 +12%
                if (u.HasStrategy(StrategyCatalog.MeleeCommand))
                {
                    var near = NearestAllies(u, 2, StrategyCatalog.SupportRadius);
                    for (int k = 0; k < near.Count; k++)
                        near[k].GrantBuffCommand();
                }

                var target = u.CurrentTarget;
                if (target == null || !target.IsAlive)
                    continue;

                // 같은 대상을 공격 중인 아군 (가까운 순)
                bool share = u.HasStrategy(StrategyCatalog.RangedShare);
                bool barrage = u.HasStrategy(StrategyCatalog.RangedBarrage);
                if (!share && !barrage)
                    continue;
                var mates = new List<CombatUnit>();
                for (int k = 0; k < _units.Count; k++)
                {
                    var o = _units[k];
                    if (o != null && o != u && o.IsAlive && o.Team == u.Team && o.CurrentTarget == target)
                        mates.Add(o);
                }
                mates.Sort((a, b) =>
                    Vector3.Distance(u.transform.position, a.transform.position)
                        .CompareTo(Vector3.Distance(u.transform.position, b.transform.position)));

                // 화력 공유 (원거리 Lv.8): 같은 대상을 공격 중인 아군 2명 공격력 +10%
                if (share)
                {
                    for (int k = 0; k < mates.Count && k < 2; k++)
                        mates[k].GrantBuffShare();
                }

                // 집중포화 지휘 (원거리 Lv.10): 자신 포함 3명이 같은 적을 공격하면 셋 모두 공속 +15%
                if (barrage && mates.Count >= 2)
                {
                    u.GrantBuffBarrage();
                    mates[0].GrantBuffBarrage();
                    mates[1].GrantBuffBarrage();
                }
            }
        }

        public CombatUnit FindRangedAllyTarget(CombatUnit self)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                var ally = _units[i];
                if (ally == null || ally == self || !ally.IsAlive || ally.Team != self.Team || !ally.IsRanged)
                    continue;
                if (ally.CurrentTarget != null && ally.CurrentTarget.IsAlive)
                    return ally.CurrentTarget;
            }

            return null;
        }

        void Update()
        {
            if (!Application.isPlaying || !_inBattle)
                return;

            float dt = Time.deltaTime;
            _battleTime += dt;

            // 끈끈이: 이번 프레임 이동 배율을 먼저 정한다
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i] != null)
                    _units[i].ResetFrameModifiers();
            }

            for (int i = 0; i < _betaTraps.Count; i++)
            {
                if (_betaTraps[i] != null)
                    _betaTraps[i].ApplySlow(_units);
            }

            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i] != null)
                    _units[i].PrepareTarget(this, false);
            }

            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i] != null)
                    _units[i].PrepareTarget(this, true);
            }

            ApplyStrategyAuras();

            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i] != null)
                    _units[i].Tick(this, dt);
            }

            for (int i = 0; i < _spikes.Count; i++)
            {
                if (_spikes[i] != null)
                    _spikes[i].Tick(_units, dt);
            }

            for (int i = 0; i < _betaTraps.Count; i++)
            {
                if (_betaTraps[i] != null)
                    _betaTraps[i].Tick(_units, dt);
            }

            if (TeamWiped(CombatTeam.Attacker))
            {
                LastWinner = CombatTeam.Defender;
                EndBattle();
            }
            else if (TeamWiped(CombatTeam.Defender))
            {
                if (RoomsAhead > 0)
                {
                    // 다음 방이 있다: 용사들이 출구로 나가면 GameDirector가 방을 넘긴다
                    if (!_exiting)
                        BeginExit();
                    _exitTimer += dt;
                    if (HeroesAtExit() || _exitTimer >= ExitTimeout)
                    {
                        _inBattle = false;
                        RoomExitReady = true;
                    }
                }
                else
                {
                    // 마지막 방까지 뚫렸다 (2026-12-04): 용사들이 출구로 나가면 GameDirector가 코어 방 · 코어 파괴 연출을 한 뒤
                    // FinishCoreBreach로 방어 실패를 확정한다
                    if (!_exiting)
                        BeginExit();
                    _exitTimer += dt;
                    if (HeroesAtExit() || _exitTimer >= ExitTimeout)
                    {
                        _inBattle = false;
                        RoomExitReady = true;
                    }
                }
            }
        }

        void EndBattle()
        {
            _inBattle = false;
            _battleEnded = true;
            ClearProjectiles();
        }

        bool TeamWiped(CombatTeam team)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i] != null && _units[i].Team == team && _units[i].IsAlive)
                    return false;
            }

            return true;
        }

        CombatUnit CreateUnit(string objectName)
        {
            EnsureRoots();
            var go = new GameObject(objectName);
            go.transform.SetParent(_unitRoot, false);
            return go.AddComponent<CombatUnit>();
        }

        void EnsureRoots()
        {
            if (_unitRoot == null)
            {
                var units = transform.Find("CombatUnits");
                if (units == null)
                {
                    var go = new GameObject("CombatUnits");
                    go.transform.SetParent(transform, false);
                    units = go.transform;
                }

                _unitRoot = units;
            }

            if (_trapRoot == null)
            {
                var traps = transform.Find("Traps");
                if (traps == null)
                {
                    var go = new GameObject("Traps");
                    go.transform.SetParent(transform, false);
                    traps = go.transform;
                }

                _trapRoot = traps;
            }
        }

        void ClearProjectiles()
        {
            if (_unitRoot == null)
                return;

            var projectiles = _unitRoot.GetComponentsInChildren<Projectile>(true);
            for (int i = 0; i < projectiles.Length; i++)
            {
                if (projectiles[i] != null)
                    Destroy(projectiles[i].gameObject);
            }
        }

        static void ClearChildren(Transform root)
        {
            if (root == null)
                return;

            for (int i = root.childCount - 1; i >= 0; i--)
            {
                var child = root.GetChild(i);
                if (Application.isPlaying)
                    Destroy(child.gameObject);
                else
                    DestroyImmediate(child.gameObject);
            }
        }

        Sprite SquareSprite()
        {
            if (_squareSprite == null)
            {
                var tex = Texture2D.whiteTexture;
                _squareSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            }

            return _squareSprite;
        }

        void RefreshTrapZone(Camera cam)
        {
            EnsureRoots();
            // 함정 설치 범위 = 벽 안쪽 바닥 전체 (LivingScene.FloorArea와 같은 테두리)
            var floor = LivingScene.FloorArea(cam);
            _trapMin = new Vector2(floor.xMin, floor.yMin);
            _trapMax = new Vector2(floor.xMax, floor.yMax);

            if (_trapZone == null)
            {
                var go = new GameObject("TrapZone");
                go.transform.SetParent(transform, false);
                _trapZone = go.AddComponent<SpriteRenderer>();
                _trapZone.sprite = SquareSprite();
                _trapZone.sortingOrder = 1;
                PackAssets.ApplySpriteMaterial(_trapZone);
            }

            Vector2 size = _trapMax - _trapMin;
            _trapZone.transform.position = new Vector3((_trapMin.x + _trapMax.x) * 0.5f, (_trapMin.y + _trapMax.y) * 0.5f, 0f);
            _trapZone.transform.localScale = new Vector3(Mathf.Max(0.1f, size.x), Mathf.Max(0.1f, size.y), 1f);
            SetTrapZoneHighlight(false);
        }

        /// <summary>방 기준 0~1 비율 → 월드. (예전에는 카메라 화면 비율이었고, 기본 방에서는 값이 같다.)</summary>
        static Vector3 Viewport(Camera cam, float x, float y)
        {
            return RoomLayout.ToWorld(cam, x, y);
        }
    }
}
