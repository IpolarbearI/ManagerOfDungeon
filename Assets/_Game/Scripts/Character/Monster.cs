using UnityEngine;

namespace ManagerOfDungeon
{
    public class Monster
    {
        readonly int _baseMaxHealth;
        readonly int _baseAttackPower;
        float _bondHpBonus;
        float _bondAtkBonus;

        /// <summary>유대감 레벨. HP·공격력 누적 보너스는 BondRules.HpBonus / AtkBonus (7.2).</summary>
        public int BondLevel { get; private set; } = 1;

        public string Name { get; }
        public int Health { get; private set; }
        readonly float _baseAttackSpeed;
        readonly float _baseMoveSpeed;
        /// <summary>공격속도 = 기본 × (1 + 무기 · 방어구 공격속도 보정)</summary>
        public float AttackSpeed => _baseAttackSpeed * (1f + EquipPercent(d => d.AtkSpeedPercent));
        /// <summary>이동속도 = 기본 × (1 + 무기 · 방어구 이동속도 보정)</summary>
        public float MoveSpeed => _baseMoveSpeed * (1f + EquipPercent(d => d.MoveSpeedPercent));
        public float BaseAttackRange { get; }
        public int AssetValue { get; }
        public Weapon Weapon { get; private set; }
        public Armor Armor { get; private set; }
        public bool IsRanged => Weapon != null && Weapon.IsRanged;
        public float AttackRange => IsRanged ? Weapon.AttackRange : BaseAttackRange;

        /// <summary>HP = (기본 + 고정 보너스) × (1 + 장비 HP 보정) × (1 + 유대감). 장비 HP 보정은 장비_수정.xlsx 비율값.</summary>
        public int MaxHealth
        {
            get
            {
                float equip = Mathf.Max(-0.9f, EquipPercent(d => d.HpPercent));
                return Mathf.Max(1, (int)((_baseMaxHealth + (Armor != null ? Armor.HealthBonus : 0)) * (1f + equip) * (1f + _bondHpBonus)));
            }
        }

        public int AttackPower
        {
            get
            {
                float percent = Weapon != null ? Weapon.AttackPowerPercent : 0f;
                if (Armor != null && Armor.Def != null)
                    percent += Armor.Def.AtkPercent;
                return (int)(_baseAttackPower * (1f + percent) * (1f + _bondAtkBonus));
            }
        }

        /// <summary>무기 · 방어구 정의의 비율 보정 합.</summary>
        float EquipPercent(System.Func<EquipmentDef, float> pick)
        {
            float total = 0f;
            var w = Weapon != null ? Weapon.Def : null;
            if (w != null)
                total += pick(w);
            var a = Armor != null ? Armor.Def : null;
            if (a != null)
                total += pick(a);
            return total;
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
