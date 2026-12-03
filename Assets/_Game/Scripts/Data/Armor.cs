namespace ManagerOfDungeon
{
    /// <summary>방어구. 장비 정의(EquipmentDef)에서 만들면 능력치 · 효과를 Def로 읽는다.</summary>
    public sealed class Armor
    {
        public string Id { get; }
        public string Name { get; }
        /// <summary>고정 HP 보너스 (예전 용사 데모용). 장비 정의 방어구는 Def.HpPercent를 쓴다.</summary>
        public int HealthBonus { get; }
        public EquipmentDef Def { get; }

        public Armor(string name, int healthBonus)
        {
            Id = string.Empty;
            Name = name ?? string.Empty;
            HealthBonus = healthBonus;
        }

        public Armor(EquipmentDef def)
        {
            Def = def;
            Id = def != null ? def.Id : string.Empty;
            Name = def != null ? def.DisplayName : string.Empty;
            HealthBonus = 0;
        }
    }
}
