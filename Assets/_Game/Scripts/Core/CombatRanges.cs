namespace ManagerOfDungeon
{
    public static class CombatRanges
    {
        public const float Melee = 2.2f;
        public const float Ranged = 7.5f;
        public const float AttackMotionLock = 0.4f;
        public const float HeroRetargetInterval = 1.2f;
        public const float ProjectileSpeed = 14f;
        public const float ProjectileHitRadius = 0.28f;
        public const float SpikeRadius = 0.7f;
        public const float SpikeHeroMaxHealthPercent = 0.02f;
        public const float SpikeCooldown = 1.5f;

        // Beta 함정·지형 (5.5). 반경·크기는 월드 단위(가시 바닥 0.7 기준), 넉백 거리 = 함정 폭 50% 제안값.
        public const float SpiritRadius = 0.7f;
        public const float SpiritManaPercent = 0.20f;
        public const float MineRadius = 0.7f;
        public const float MineHeroMaxHealthPercent = 0.20f;
        public const float MineKnockbackDistance = 1.2f;
        public const float KnockbackDuration = 0.18f;
        public const float StickyRadius = 0.9f;
        public const float StickySlowPercent = 0.35f;
        public const float WallSize = 1.1f;
        // 벽 (2026-12-09): 벽돌 그림(InternalAssets/Traps/Wall_*_NoFringe, 409×243)에 맞춘 직사각형.
        // 가로 벽 = 길이(가로) × 두께(세로), 세로 벽은 90도 돌린 것. 두께 ≈ 길이 × 243/409
        public const float WallLength = 1.8f;
        public const float WallThickness = 1.07f;

        // 이동속도 스탯 → 실제 이동(월드 단위/초) 배율. 스탯 숫자(고블린 10 · 전사 8 …)는 그대로 두고
        // 화면에서 움직이는 빠르기만 바꾼다. 2026-11-27: 1.0 → 0.5 (절반)
        public static float MoveSpeedScale = 0.5f;

        // 벽 회피 이동
        public const float UnitRadius = 0.3f;
        public const float NavCellSize = 0.3f;
        public const float RepathInterval = 0.4f;
    }
}
