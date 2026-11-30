using UnityEngine;

namespace ManagerOfDungeon
{
    /// <summary>벽 (5.5): 이동·투사체·시야 차단. 소모되지 않는다. 판정은 NavGrid가 한다.</summary>
    public sealed class WallBlock : MonoBehaviour
    {
        public string TrapId { get; private set; } = string.Empty;
        public Rect Bounds { get; private set; }

        public void Setup(Vector3 worldPosition, string trapId)
        {
            TrapId = trapId ?? string.Empty;
            name = "Trap_wall";
            transform.position = new Vector3(worldPosition.x, worldPosition.y, 0f);
            Bounds = NavGrid.WallRect(worldPosition, CombatRanges.WallSize);

            var body = gameObject.GetComponent<SpriteRenderer>();
            if (body == null)
                body = gameObject.AddComponent<SpriteRenderer>();
            body.sprite = PackAssets.LoadSprite(PackAssets.WallArt);
            PackAssets.ApplySpriteMaterial(body);
            body.sortingOrder = 3;
            if (body.sprite == null)
            {
                body.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
                body.color = new Color(0.32f, 0.3f, 0.3f, 1f);
                transform.localScale = new Vector3(CombatRanges.WallSize, CombatRanges.WallSize, 1f);
                return;
            }

            // 그림 크기를 벽 판정 크기에 맞춘다
            var size = body.sprite.bounds.size;
            float scale = size.x > 0.0001f ? CombatRanges.WallSize / Mathf.Max(size.x, size.y) : 1f;
            transform.localScale = new Vector3(scale, scale, 1f);
            body.color = Color.white;
        }
    }
}
