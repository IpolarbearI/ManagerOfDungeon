using UnityEngine;

namespace ManagerOfDungeon
{
    /// <summary>값 순서는 에셋에 숫자로 저장되므로 뒤에만 추가한다.</summary>
    public enum ItemCategory
    {
        Weapon,
        Armor,
        Trap,
        Food,
        Gift,
        Other
    }

    /// <summary>
    /// 아이템 한 종의 데이터(이름 · 아이콘 · 가격 · 효과). Resources/Items 폴더에 1종 1에셋.
    /// id는 GameDefs의 id와 같아야 한다(저장 데이터 · 전투 코드가 id로 찾는다).
    /// 값은 현행 시스템명세서 v3.2(11-11) 기준. 여기서 고치면 GameDefs에도 반영된다(GameDefs.SyncFromItems).
    /// </summary>
    [CreateAssetMenu(menuName = "Manager of Dungeon/Item", fileName = "Item_New")]
    public sealed class ItemDefinition : ScriptableObject
    {
        [Tooltip("코드에서 쓰는 id (GameDefs와 동일)")]
        public string id;
        [Tooltip("기획서 ID (예: EQP-001). 없으면 비움")]
        public string specId;
        public string displayName;
        public ItemCategory category;
        public Sprite icon;

        [Header("경제")]
        [Tooltip("자산가치(총자산 · 보상 계산)")]
        public int assetValue;
        [Tooltip("구매가(솔)")]
        public int buyPrice;
        [Tooltip("상인 매입가(솔). 함정은 0")]
        public int sellPrice;
        [Tooltip("소모형 함정 재설치비(솔) = 구매가 × 10%. 장비는 0")]
        public int reinstallPrice;

        [Header("효과")]
        [Tooltip("공격력 증가 비율 (0.15 = +15%)")]
        public float attackBonus;
        [Tooltip("장착 시 원거리 공격으로 전환")]
        public bool ranged;
        [TextArea(2, 4)]
        public string effect;

        [Tooltip("도입 버전 (A1 / A2 / Beta)")]
        public string version;
    }
}
