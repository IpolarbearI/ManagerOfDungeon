using UnityEngine;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 벽 (5.5): 이동·투사체·시야 차단. 소모되지 않는다. 판정은 NavGrid가 한다.
    /// 2026-12-09: 벽돌 그림으로 교체 + 가로 / 세로 두 방향. 그림을 판정 사각형에 꼭 맞게 늘린다.
    /// </summary>
    public sealed class WallBlock : MonoBehaviour
    {
        public string TrapId { get; private set; } = string.Empty;
        public Rect Bounds { get; private set; }
        public bool Vertical { get; private set; }

        public void Setup(Vector3 worldPosition, string trapId, bool vertical = false)
        {
            TrapId = trapId ?? string.Empty;
            Vertical = vertical;
            name = vertical ? "Trap_wall_v" : "Trap_wall";
            transform.position = new Vector3(worldPosition.x, worldPosition.y, 0f);
            Bounds = NavGrid.WallRect(worldPosition, vertical);
            Vector2 extents = NavGrid.WallExtents(vertical);

            var body = gameObject.GetComponent<SpriteRenderer>();
            if (body == null)
                body = gameObject.AddComponent<SpriteRenderer>();
            body.sprite = PackAssets.LoadSprite(vertical ? PackAssets.WallArtVertical : PackAssets.WallArt);
            PackAssets.ApplySpriteMaterial(body);
            body.sortingOrder = 3;
            if (body.sprite == null)
            {
                body.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
                body.color = new Color(0.32f, 0.3f, 0.3f, 1f);
                transform.localScale = new Vector3(extents.x, extents.y, 1f);
                return;
            }

            // 그림을 벽 판정 사각형에 맞춘다 (그림 비율 ≈ 판정 비율이라 거의 늘어나지 않는다)
            var size = body.sprite.bounds.size;
            float sx = size.x > 0.0001f ? extents.x / size.x : 1f;
            float sy = size.y > 0.0001f ? extents.y / size.y : 1f;
            transform.localScale = new Vector3(sx, sy, 1f);
            body.color = Color.white;
        }
    }
}
