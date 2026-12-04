using System.Collections.Generic;

namespace ManagerOfDungeon
{
    public enum DigTool
    {
        Pickaxe,
        Hammer
    }

    /// <summary>
    /// 코인 발굴 한 판의 규칙 (미니게임_파밍 기획서 v1.2 §3). 화면과 분리된 순수 로직.
    /// [확정] 10×8 · 균열 한계 15 · 코인 3~5개 · 코인 가치 10솔 50% / 50솔 30% / 100솔 20% ·
    ///        곡괭이 = 1칸 파괴 · 망치 = 십자 5칸 파괴 · 발견한 코인만 획득
    /// [임시 · 와이어프레임 WF-03 기준 2026-12-04] 균열 곡괭이 +1 / 망치 +2 · 흙 1타 파괴(내구도 없음) ·
    ///        코인 1칸 점유(파면 바로 획득) · 균열 위험 구간 11 이상 · 맵 밖 십자 칸은 무시
    /// [구현 판단] 걷을 흙이 하나도 없는 자리는 눌러도 균열이 오르지 않는다
    /// 끝: 코인을 모두 찾음(성공) 또는 균열이 한계에 닿음(붕괴). 붕괴시킨 마지막 타격의 파괴는 반영한다.
    /// </summary>
    public sealed class CoinDigGame
    {
        public const int Columns = 10;
        public const int Rows = 8;
        public const int CrackLimit = 15;
        public const int PickaxeCrack = 1;
        public const int HammerCrack = 2;
        /// <summary>[임시] 균열이 이 값 이상이면 '균열 위험' (게이지 빨강)</summary>
        public const int DangerCrack = 11;
        public const int MinCoins = 3;
        public const int MaxCoins = 5;
        /// <summary>[임시] 코인 한 개가 차지하는 칸 (한 변). 와이어프레임 기준 1칸</summary>
        public const int CoinSize = 1;

        public sealed class Coin
        {
            public int X;      // 왼쪽 아래 칸 (0 = 왼쪽)
            public int Y;      // 0 = 맨 위 줄
            public int Value;
            public bool Collected;
        }

        public sealed class DigResult
        {
            public bool Valid;
            public readonly List<int> ClearedCells = new List<int>();   // index = y * Columns + x
            public readonly List<Coin> NewCoins = new List<Coin>();
        }

        readonly bool[] _dirt = new bool[Columns * Rows];
        readonly List<Coin> _coins = new List<Coin>();

        public int Crack { get; private set; }
        public bool Over { get; private set; }
        public bool Collapsed { get; private set; }
        public IReadOnlyList<Coin> Coins => _coins;

        public int CollectedSol
        {
            get
            {
                int total = 0;
                for (int i = 0; i < _coins.Count; i++)
                {
                    if (_coins[i].Collected)
                        total += _coins[i].Value;
                }
                return total;
            }
        }

        public int CollectedCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _coins.Count; i++)
                {
                    if (_coins[i].Collected)
                        n++;
                }
                return n;
            }
        }

        public bool AllCollected => CollectedCount == _coins.Count;

        /// <summary>흙이 걷힌 칸 수</summary>
        public int ClearedCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _dirt.Length; i++)
                {
                    if (!_dirt[i])
                        n++;
                }
                return n;
            }
        }

        public int CountCollected(int value)
        {
            int n = 0;
            for (int i = 0; i < _coins.Count; i++)
            {
                if (_coins[i].Collected && _coins[i].Value == value)
                    n++;
            }
            return n;
        }

        /// <summary>이 칸에 있는 코인 (없으면 null)</summary>
        public Coin CoinAt(int x, int y)
        {
            for (int i = 0; i < _coins.Count; i++)
            {
                var c = _coins[i];
                if (x >= c.X && x < c.X + CoinSize && y >= c.Y && y < c.Y + CoinSize)
                    return c;
            }
            return null;
        }

        public CoinDigGame(GameRng rng)
        {
            if (rng == null)
                rng = new GameRng(System.Environment.TickCount);
            for (int i = 0; i < _dirt.Length; i++)
                _dirt[i] = true;
            PlaceCoins(rng);
        }

        public bool HasDirt(int x, int y) => Inside(x, y) && _dirt[y * Columns + x];

        static bool Inside(int x, int y) => x >= 0 && y >= 0 && x < Columns && y < Rows;

        /// <summary>코인 가치 추첨: 10솔 50% / 50솔 30% / 100솔 20%.</summary>
        public static int RollValue(GameRng rng)
        {
            int r = rng.Range(0, 100);
            if (r < 50) return 10;
            if (r < 80) return 50;
            return 100;
        }

        void PlaceCoins(GameRng rng)
        {
            int count = rng.Range(MinCoins, MaxCoins + 1);
            var taken = new bool[Columns * Rows];
            for (int n = 0; n < count; n++)
            {
                // 겹치지 않는 자리를 찾는다 (10×8에 2×2 다섯 개는 항상 들어간다)
                for (int attempt = 0; attempt < 200; attempt++)
                {
                    int x = rng.Range(0, Columns - CoinSize + 1);
                    int y = rng.Range(0, Rows - CoinSize + 1);
                    if (!Free(taken, x, y))
                        continue;
                    for (int dy = 0; dy < CoinSize; dy++)
                    for (int dx = 0; dx < CoinSize; dx++)
                        taken[(y + dy) * Columns + x + dx] = true;
                    _coins.Add(new Coin { X = x, Y = y, Value = RollValue(rng) });
                    break;
                }
            }
        }

        static bool Free(bool[] taken, int x, int y)
        {
            for (int dy = 0; dy < CoinSize; dy++)
            for (int dx = 0; dx < CoinSize; dx++)
            {
                if (taken[(y + dy) * Columns + x + dx])
                    return false;
            }
            return true;
        }

        /// <summary>이 자리에 이 도구를 쓰면 흙이 하나라도 걷히나 (걷힐 흙이 없으면 균열도 오르지 않는다).</summary>
        public bool CanDig(DigTool tool, int x, int y)
        {
            if (Over || !Inside(x, y))
                return false;
            foreach (var cell in Footprint(tool, x, y))
            {
                if (_dirt[cell])
                    return true;
            }
            return false;
        }

        /// <summary>도구가 닿는 칸 (맵 밖은 뺀다).</summary>
        public static List<int> Footprint(DigTool tool, int x, int y)
        {
            var cells = new List<int>();
            Add(cells, x, y);
            if (tool == DigTool.Hammer)
            {
                Add(cells, x, y - 1);
                Add(cells, x, y + 1);
                Add(cells, x - 1, y);
                Add(cells, x + 1, y);
            }
            return cells;
        }

        static void Add(List<int> cells, int x, int y)
        {
            if (Inside(x, y))
                cells.Add(y * Columns + x);
        }

        public DigResult Dig(DigTool tool, int x, int y)
        {
            var result = new DigResult();
            if (!CanDig(tool, x, y))
                return result;

            result.Valid = true;
            foreach (var cell in Footprint(tool, x, y))
            {
                if (!_dirt[cell])
                    continue;
                _dirt[cell] = false;
                result.ClearedCells.Add(cell);
            }

            for (int i = 0; i < _coins.Count; i++)
            {
                var coin = _coins[i];
                if (!coin.Collected && Exposed(coin))
                {
                    coin.Collected = true;
                    result.NewCoins.Add(coin);
                }
            }

            Crack += tool == DigTool.Hammer ? HammerCrack : PickaxeCrack;
            if (AllCollected)
            {
                Over = true;
            }
            else if (Crack >= CrackLimit)
            {
                Crack = CrackLimit;
                Over = true;
                Collapsed = true;
            }
            return result;
        }

        bool Exposed(Coin coin)
        {
            for (int dy = 0; dy < CoinSize; dy++)
            for (int dx = 0; dx < CoinSize; dx++)
            {
                if (_dirt[(coin.Y + dy) * Columns + coin.X + dx])
                    return false;
            }
            return true;
        }
    }
}
