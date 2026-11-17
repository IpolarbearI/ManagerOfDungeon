using System.Collections.Generic;
using UnityEngine;

namespace ManagerOfDungeon
{
    /// <summary>
    /// Alpha 2.01 아이템 목록. 위치: Assets/_Game/Resources/Items/ItemDatabase.asset
    /// 아이콘이 필요한 곳은 ItemDatabase.Icon(id)로 가져온다(에디터 · 빌드 공통, Resources 사용).
    /// </summary>
    [CreateAssetMenu(menuName = "Manager of Dungeon/Item Database", fileName = "ItemDatabase")]
    public sealed class ItemDatabase : ScriptableObject
    {
        public const string ResourcePath = "Items/ItemDatabase";

        [SerializeField] List<ItemDefinition> items = new List<ItemDefinition>();

        static ItemDatabase _instance;
        static bool _loaded;
        Dictionary<string, ItemDefinition> _byId;

        public IReadOnlyList<ItemDefinition> Items => items;

        public static ItemDatabase Instance
        {
            get
            {
                if (!_loaded || _instance == null)
                {
                    _loaded = true;
                    _instance = Resources.Load<ItemDatabase>(ResourcePath);
                }

                return _instance;
            }
        }

        public static ItemDefinition Get(string id)
        {
            var db = Instance;
            if (db == null || string.IsNullOrEmpty(id))
                return null;

            if (db._byId == null)
            {
                db._byId = new Dictionary<string, ItemDefinition>();
                for (int i = 0; i < db.items.Count; i++)
                {
                    var item = db.items[i];
                    if (item != null && !string.IsNullOrEmpty(item.id))
                        db._byId[item.id] = item;
                }
            }

            return db._byId.TryGetValue(id, out var def) ? def : null;
        }

        public static Sprite Icon(string id)
        {
            var def = Get(id);
            return def != null ? def.icon : null;
        }

        void OnValidate()
        {
            _byId = null;
        }
    }
}
