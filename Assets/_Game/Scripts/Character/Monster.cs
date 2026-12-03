using UnityEngine;

namespace ManagerOfDungeon
{
    public class Monster
    {
        readonly int _baseMaxHealth;
        readonly int _baseAttackPower;
        float _bondHpBonus;
        float _bondAtkBonus;
        // 유대감 전략 (2026-12-03): 장비 활용 패시브 = 장비 증가분 ×1.6, 강건한 육체 · 정밀 연사 = 비율 보너스
        float _equipAmp = 1f;
        float _stratHp;
        float _stratAtk;
        float _stratAspd;

        /// <summary>유대감 레벨. HP·공격력 누적 보너스는 BondRules.HpBonus / AtkBonus (7.2).</summary>
        public int BondLevel { get; private set; } = 1;

        public string Name { get; }
        public int Health { get; private set; }
        readonly float _baseAttackSpeed;
        readonly float _baseMoveSpeed;
        /// <summary>공격속도 = 기본 × (1 + 무기 · 방어구 공격속도 보정)</summary>
        public float AttackSpeed => _baseAttackSpeed * (1f + EquipPercent(d => d.AtkSpeedPercent)) * (1f + _stratAspd);
        /// <summary>이동속도 = 기본 × (1 + 무기 · 방어구 이동속도 보정)</summary>
        public float MoveSpeed => _baseMoveSpeed * (1f + EquipPercent(d => d.MoveSpeedPercent));
        public float BaseAttackRange { get; }
        public int AssetValue { get; }
        public Weapon Weapon { get; private set; }
        public Armor Armor { get; private set; }
        /// <summary>
        /// 원거리형 (2026-12-03): 종족 정의(MonsterDef.Ranged)로 정한다. null이면 예전 방식(원거리 무기를 들면 원거리) — Alpha 시연용.
        /// </summary>
        public bool? RangedType { get; set; }
        public bool IsRanged => RangedType ?? (Weapon != null && Weapon.IsRanged);
        /// <summary>원거리형: 원거리 무기 사거리(없으면 기본 원거리 사거리). 근거리형: 기본 사거리(원거리 무기를 들어도).</summary>
        public float AttackRange => IsRanged
            ? (Weapon != null && Weapon.IsRanged ? Weapon.AttackRange : CombatRanges.Ranged)
            : BaseAttackRange;

        /// <summary>HP = (기본 + 고정 보너스) × (1 + 장비 HP 보정) × (1 + 유대감). 장비 HP 보정은 장비_수정.xlsx 비율값.</summary>
        public int MaxHealth
        {
            get
            {
                float equip = Mathf.Max(-0.9f, EquipPercent(d => d.HpPercent));
                float flat = Armor != null ? Amp(Armor.HealthBonus) : 0f;
                return Mathf.Max(1, (int)((_baseMaxHealth + flat) * (1f + equip) * (1f + _bondHpBonus) * (1f + _stratHp)));
            }
        }

        public int AttackPower
        {
            get
            {
                float percent = Weapon != null ? Amp(Weapon.AttackPowerPercent) : 0f;
                if (Armor != null && Armor.Def != null)
                    percent += Amp(Armor.Def.AtkPercent);
                return (int)(_baseAttackPower * (1f + percent) * (1f + _bondAtkBonus) * (1f + _stratAtk));
            }
        }

        /// <summary>무기 · 방어구 정의의 비율 보정 합 (장비 활용 패시브면 증가분만 ×1.6).</summary>
        float EquipPercent(System.Func<EquipmentDef, float> pick)
        {
            float total = 0f;
            var w = Weapon != null ? Weapon.Def : null;
            if (w != null)
                total += Amp(pick(w));
            var a = Armor != null ? Armor.Def : null;
            if (a != null)
                total += Amp(pick(a));
            return total;
        }

        /// <summary>장비 활용 패시브: 올려 주는 수치(양수)만 증폭, 깎는 수치는 그대로.</summary>
        float Amp(float value)
        {
            return value > 0f ? value * _equipAmp : value;
        }

        /// <summary>능력치형 유대감 전략 반영 (StrategyRules.ApplyStatStrategies). 체력은 가득 채운다.</summary>
        public void SetStrategyModifiers(float equipAmplify, float hpPercent, float atkPercent, float aspdPercent)
        {
            _equipAmp = equipAmplify < 1f ? 1f : equipAmplify;
            _stratHp = hpPercent;
            _stratAtk = atkPercent;
            _stratAspd = aspdPercent;
            Health = MaxHealth;
        }
        public bool IsAlive => Health > 0;

        public Monster(
            string name,
            int maxHealth,
            int baseAttackPower,
            float attackSpeed,
            float moveSpeed,
            int assetValue,
            float attackRange = CombatRanges.Melee)
        {
            Name = name ?? string.Empty;
            _baseMaxHealth = maxHealth < 1 ? 1 : maxHealth;
            _baseAttackPower = baseAttackPower < 0 ? 0 : baseAttackPower;
            _baseAttackSpeed = attackSpeed < 0f ? 0f : attackSpeed;
            _baseMoveSpeed = moveSpeed < 0f ? 0f : moveSpeed;
            BaseAttackRange = attackRange < 0.1f ? CombatRanges.Melee : attackRange;
            AssetValue = assetValue < 0 ? 0 : assetValue;
            Health = MaxHealth;
        }

        public void SetBondLevel(int level)
        {
            BondLevel = level < 1 ? 1 : level;
            _bondHpBonus = BondRules.HpBonus(BondLevel);
            _bondAtkBonus = BondRules.AtkBonus(BondLevel);
            Health = MaxHealth;
        }

        public void RestoreHealth()
        {
            Health = MaxHealth;
        }

        public void EquipWeapon(Weapon weapon)
        {
            Weapon = weapon;
            ClampHealth();
        }

        public void UnequipWeapon()
        {
            Weapon = null;
            ClampHealth();
        }

        public void EquipArmor(Armor armor)
        {
            Armor = armor;
            ClampHealth();
        }

        public void UnequipArmor()
        {
            Armor = null;
            ClampHealth();
        }

        public int TakeDamage(int amount)
        {
            if (!IsAlive || amount <= 0)
                return 0;

            int dealt = amount > Health ? Health : amount;
            Health -= dealt;
            return dealt;
        }

        void ClampHealth()
        {
            if (Health > MaxHealth)
                Health = MaxHealth;
        }
    }
}
