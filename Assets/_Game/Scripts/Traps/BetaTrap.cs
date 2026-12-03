using System.Collections.Generic;
using UnityEngine;

namespace ManagerOfDungeon
{
    /// <summary>
    /// Beta 함정·지형 (5.5 · 5.6 · 04-16).
    /// - 원령의 한: 처음 밟은 용사 1명의 현재 마나 20% 감소. 마나가 0이어도 발동·소모된다(기존안). 전투당 1회.
    /// - 지뢰: 처음 밟은 용사 1명에게 공격 시점 최대 HP 20% 피해 + 넉백. 전투당 1회.
    /// - 끈끈이: 위에 있는 용사 이동속도 −35%. 중첩 없음, 소모되지 않음(🔴5 결정 전 유지형).
    /// 동시 진입은 함정 중심에 가장 가까운 용사가 우선(기존안).
    /// 가시 바닥은 기존 SpikeFloor가 그대로 맡는다.
    /// </summary>
    public sealed class BetaTrap : MonoBehaviour
    {
        SpriteRenderer _body;
        float _flash;
        Color _baseColor = Color.white;

        public string TrapId { get; private set; } = string.Empty;
        public string Kind { get; private set; } = string.Empty;
        /// <summary>이번 전투에서 발동했는가 → 정산 때 소모 처리(소모형만).</summary>
        public bool Triggered { get; private set; }
        /// <summary>이미 소모된 함정(실루엣). 발동하지 않는다.</summary>
        public bool Spent { get; private set; }
        public bool Consumable { get; private set; }
        public float Radius { get; private set; }

        public void Setup(string kind, Vector3 worldPosition, string trapId, bool spent)
        {
            Kind = kind ?? string.Empty;
            TrapId = trapId ?? string.Empty;
            Spent = spent;
            Triggered = false;
            var def = GameDefs.GetTrap(Kind);
            Consumable = def != null && def.Consumable;
            transform.position = new Vector3(worldPosition.x, worldPosition.y, 0f);
            name = "Trap_" + Kind;

            _body = gameObject.GetComponent<SpriteRenderer>();
            if (_body == null)
                _body = gameObject.AddComponent<SpriteRenderer>();
            PackAssets.ApplySpriteMaterial(_body);

            switch (Kind)
            {
                case GameDefs.SpiritTrap:
                    Radius = CombatRanges.SpiritRadius;
                    _body.sprite = PackAssets.LoadSprite(PackAssets.SpiritTrapArt);
                    _baseColor = new Color(0.72f, 0.62f, 1f, 1f);
                    _body.sortingOrder = 2;
                    transform.localScale = Vector3.one * 1.5f;
                    break;
                case GameDefs.Mine:
                    Radius = CombatRanges.MineRadius;
                    _body.sprite = PackAssets.LoadSprite(PackAssets.MineArt);
                    _baseColor = new Color(1f, 0.82f, 0.7f, 1f);
                    _body.sortingOrder = 2;
                    transform.localScale = Vector3.one * 1.4f;
                    break;
                default: // 끈끈이
                    Radius = CombatRanges.StickyRadius;
                    _body.sprite = PackAssets.LoadSprite(PackAssets.StickyArt);
                    _baseColor = new Color(0.55f, 0.85f, 0.45f, 0.85f);
                    _body.sortingOrder = 1;
                    transform.localScale = Vector3.one * 1.8f;
                    break;
            }

            if (_body.sprite == null)
                _body.sprite = Square();
            _body.color = spent ? new Color(_baseColor.r, _baseColor.g, _baseColor.b, 0.3f) : _baseColor;
        }

        public bool Contains(Vector3 point)
        {
            return Vector2.Distance(transform.position, point) <= Radius;
        }

        /// <summary>끈끈이: 이번 프레임에 이 위에 있는 용사의 이동 배율을 낮춘다(중첩 없음 = 최솟값).</summary>
        public void ApplySlow(IReadOnlyList<CombatUnit> units)
        {
            if (Kind != GameDefs.Sticky || Spent || units == null)
                return;

            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit == null || !unit.IsAlive || unit.Team != CombatTeam.Attacker)
                    continue;
                if (Contains(unit.transform.position))
                    unit.ApplySlow(1f - CombatRanges.StickySlowPercent);
            }
        }

        /// <summary>원령의 한·지뢰: 처음 밟은 용사 1명에게 한 번만.</summary>
        public void Tick(IReadOnlyList<CombatUnit> units, float deltaTime)
        {
            if (_flash > 0f)
            {
                _flash -= deltaTime;
                if (_flash <= 0f && _body != null)
                    _body.color = Spent || Triggered ? new Color(_baseColor.r, _baseColor.g, _baseColor.b, 0.3f) : _baseColor;
            }

            if (Spent || Triggered || units == null || Kind == GameDefs.Sticky)
                return;

            CombatUnit victim = null;
            float best = float.MaxValue;
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit == null || !unit.IsAlive || unit.Team != CombatTeam.Attacker)
                    continue;
                float dist = Vector2.Distance(transform.position, unit.transform.position);
                if (dist <= Radius && dist < best)
                {
                    best = dist;
                    victim = unit;
                }
            }

            if (victim == null)
                return;

            Triggered = true;
            if (Kind == GameDefs.SpiritTrap)
            {
                victim.DrainManaPercent(CombatRanges.SpiritManaPercent);
                victim.ShowFloatingText("마나 -20%", new Color(0.7f, 0.6f, 1f, 1f));
            }
            else if (Kind == GameDefs.Mine)
            {
                victim.TakeHit(victim.MaxHealth * CombatRanges.MineHeroMaxHealthPercent);
                Vector3 away = victim.transform.position - transform.position;
                if (away.sqrMagnitude < 0.0001f)
                    away = Vector3.left;   // 정중앙이면 입구 쪽으로
                victim.Knockback(away, CombatRanges.MineKnockbackDistance);
            }

            _flash = 0.35f;
            if (_body != null)
                _body.color = Color.white;
        }

        static Sprite _square;

        static Sprite Square()
        {
            if (_square == null)
                _square = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            return _square;
        }
    }
}
