using System.Collections.Generic;
using UnityEngine;

namespace ManagerOfDungeon
{
    /// <summary>
    /// 벽(지형) 장애물 · 시야 · 경로 (5.5, 8.7).
    /// - 벽은 축 정렬 사각형. 유닛은 반지름만큼 부풀린 사각형 안으로 들어가지 못한다.
    /// - 경로: 방 바닥을 칸으로 나눈 8방향 A*. 벽이 없으면 쓰지 않는다(직선 이동).
    /// - 시야: 두 점을 잇는 선분이 벽과 겹치면 막힘 → 원거리 공격 불가, 투사체는 벽에 맞고 사라진다.
    /// - 배치 검사: 입구 → 코어 쪽 경로가 남는지(통로 완전 봉쇄 금지).
    /// </summary>
    public sealed class NavGrid
    {
        readonly List<Rect> _walls = new List<Rect>();
        Rect _bounds;
        float _cell;
        int _cols;
        int _rows;
        bool[] _blocked;
        bool _dirty = true;

        public IReadOnlyList<Rect> Walls => _walls;
        public bool HasWalls => _walls.Count > 0;
        public Rect Bounds => _bounds;

        public NavGrid(Rect bounds, float cellSize)
        {
            _bounds = bounds;
            _cell = cellSize < 0.1f ? 0.1f : cellSize;
        }

        public void SetBounds(Rect bounds)
        {
            _bounds = bounds;
            _dirty = true;
        }

        public void Clear()
        {
            _walls.Clear();
            _dirty = true;
        }

        public void AddWall(Rect rect)
        {
            _walls.Add(rect);
            _dirty = true;
        }

        public static Rect WallRect(Vector2 center, float size)
        {
            return new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size);
        }

        /// <summary>가로 · 세로 벽의 판정 사각형 (2026-12-09).</summary>
        public static Rect WallRect(Vector2 center, bool vertical)
        {
            Vector2 size = WallExtents(vertical);
            return new Rect(center.x - size.x * 0.5f, center.y - size.y * 0.5f, size.x, size.y);
        }

        /// <summary>벽 크기 (가로 폭, 세로 높이).</summary>
        public static Vector2 WallExtents(bool vertical)
        {
            return vertical
                ? new Vector2(CombatRanges.WallThickness, CombatRanges.WallLength)
                : new Vector2(CombatRanges.WallLength, CombatRanges.WallThickness);
        }

        // ───────── 충돌 ─────────

        public bool InsideWall(Vector2 point, float radius)
        {
            for (int i = 0; i < _walls.Count; i++)
            {
                if (Inflate(_walls[i], radius).Contains(point))
                    return true;
            }

            return false;
        }

        /// <summary>from에서 delta만큼 움직일 때 벽에 막히면 축 하나로 미끄러진다.</summary>
        public Vector2 ResolveMove(Vector2 from, Vector2 delta, float radius)
        {
            if (_walls.Count == 0)
                return from + delta;

            Vector2 to = from + delta;
            if (!InsideWall(to, radius))
                return to;

            Vector2 slideX = new Vector2(from.x + delta.x, from.y);
            if (Mathf.Abs(delta.x) > 0.0001f && !InsideWall(slideX, radius))
                return slideX;

            Vector2 slideY = new Vector2(from.x, from.y + delta.y);
            if (Mathf.Abs(delta.y) > 0.0001f && !InsideWall(slideY, radius))
                return slideY;

            return from;
        }

        /// <summary>선분 a→b가 (radius만큼 부풀린) 벽과 겹치지 않으면 true.</summary>
        public bool LineOfSight(Vector2 a, Vector2 b, float radius = 0f)
        {
            for (int i = 0; i < _walls.Count; i++)
            {
                if (SegmentHitsRect(a, b, Inflate(_walls[i], radius), out _))
                    return false;
            }

            return true;
        }

        /// <summary>선분 a→b에서 처음 닿는 벽까지의 비율(0~1). 없으면 false.</summary>
        public bool FirstWallHit(Vector2 a, Vector2 b, out float t)
        {
            t = 1f;
            bool hit = false;
            for (int i = 0; i < _walls.Count; i++)
            {
                if (SegmentHitsRect(a, b, _walls[i], out float enter) && enter < t)
                {
                    t = enter;
                    hit = true;
                }
            }

            return hit;
        }

        // ───────── 경로 ─────────

        /// <summary>from → to 경로의 점 목록(첫 점 = 다음 목표). 직선으로 갈 수 있으면 [to].</summary>
        public List<Vector2> FindPath(Vector2 from, Vector2 to, float radius)
        {
            var path = new List<Vector2>();
            if (_walls.Count == 0 || LineOfSight(from, to, radius))
            {
                path.Add(to);
                return path;
            }

            Build(radius);
            int start = NearestOpen(CellOf(from));
            int goal = NearestOpen(CellOf(to));
            if (start < 0 || goal < 0)
            {
                path.Add(to);
                return path;
            }

            var cells = AStar(start, goal);
            if (cells == null)
            {
                path.Add(to);
                return path;
            }

            // 칸 중심을 이어 붙인 뒤, 보이는 점까지 건너뛰어 꺾임을 줄인다
            var points = new List<Vector2>(cells.Count + 1);
            for (int i = 0; i < cells.Count; i++)
                points.Add(CenterOf(cells[i]));
            points.Add(to);

            Vector2 anchor = from;
            int index = 0;
            while (index < points.Count)
            {
                int far = index;
                for (int k = points.Count - 1; k > index; k--)
                {
                    if (LineOfSight(anchor, points[k], radius))
                    {
                        far = k;
                        break;
                    }
                }

                path.Add(points[far]);
                anchor = points[far];
                index = far + 1;
            }

            return path;
        }

        /// <summary>extra 벽을 더했을 때도 from → to가 이어지는가(배치 검사).</summary>
        public bool PathExistsWith(Rect? extra, Vector2 from, Vector2 to, float radius)
        {
            if (extra.HasValue)
                _walls.Add(extra.Value);
            _dirty = true;
            bool ok;
            try
            {
                Build(radius);
                int start = NearestOpen(CellOf(from));
                int goal = NearestOpen(CellOf(to));
                ok = start >= 0 && goal >= 0 && AStar(start, goal) != null;
            }
            finally
            {
                if (extra.HasValue)
                    _walls.RemoveAt(_walls.Count - 1);
                _dirty = true;
            }

            return ok;
        }

        float _builtRadius = -1f;

        void Build(float radius)
        {
            if (!_dirty && Mathf.Approximately(radius, _builtRadius) && _blocked != null)
                return;

            _builtRadius = radius;
            _dirty = false;
            _cols = Mathf.Max(1, Mathf.CeilToInt(_bounds.width / _cell));
            _rows = Mathf.Max(1, Mathf.CeilToInt(_bounds.height / _cell));
            _blocked = new bool[_cols * _rows];
            for (int y = 0; y < _rows; y++)
            {
                for (int x = 0; x < _cols; x++)
                    _blocked[y * _cols + x] = InsideWall(CenterOf(y * _cols + x), radius);
            }
        }

        int CellOf(Vector2 p)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt((p.x - _bounds.xMin) / _cell), 0, _cols - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt((p.y - _bounds.yMin) / _cell), 0, _rows - 1);
            return y * _cols + x;
        }

        Vector2 CenterOf(int cell)
        {
            int x = cell % _cols;
            int y = cell / _cols;
            return new Vector2(_bounds.xMin + (x + 0.5f) * _cell, _bounds.yMin + (y + 0.5f) * _cell);
        }

        int NearestOpen(int cell)
        {
            if (!_blocked[cell])
                return cell;

            int cx = cell % _cols;
            int cy = cell / _cols;
            for (int r = 1; r < Mathf.Max(_cols, _rows); r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r)
                            continue;
                        int x = cx + dx;
                        int y = cy + dy;
                        if (x < 0 || y < 0 || x >= _cols || y >= _rows)
                            continue;
                        int c = y * _cols + x;
                        if (!_blocked[c])
                            return c;
                    }
                }
            }

            return -1;
        }

        static readonly int[] Dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        static readonly int[] Dy = { 0, 0, 1, -1, 1, -1, 1, -1 };

        List<int> AStar(int start, int goal)
        {
            int count = _cols * _rows;
            var g = new float[count];
            var came = new int[count];
            var closed = new bool[count];
            for (int i = 0; i < count; i++)
            {
                g[i] = float.MaxValue;
                came[i] = -1;
            }

            var open = new List<int> { start };
            g[start] = 0f;
            while (open.Count > 0)
            {
                int bestIndex = 0;
                float bestF = float.MaxValue;
                for (int i = 0; i < open.Count; i++)
                {
                    float f = g[open[i]] + Heuristic(open[i], goal);
                    if (f < bestF)
                    {
                        bestF = f;
                        bestIndex = i;
                    }
                }

                int current = open[bestIndex];
                open.RemoveAt(bestIndex);
                if (current == goal)
                    return Rebuild(came, current);
                if (closed[current])
                    continue;
                closed[current] = true;

                int cx = current % _cols;
                int cy = current / _cols;
                for (int d = 0; d < 8; d++)
                {
                    int nx = cx + Dx[d];
                    int ny = cy + Dy[d];
                    if (nx < 0 || ny < 0 || nx >= _cols || ny >= _rows)
                        continue;
                    int next = ny * _cols + nx;
                    if (_blocked[next] || closed[next])
                        continue;
                    // 대각선은 양옆이 모두 열려 있을 때만 (모서리 끼임 방지)
                    if (d >= 4 && (_blocked[cy * _cols + nx] || _blocked[ny * _cols + cx]))
                        continue;

                    float cost = g[current] + (d >= 4 ? 1.4142f : 1f);
                    if (cost < g[next])
                    {
                        g[next] = cost;
                        came[next] = current;
                        open.Add(next);
                    }
                }
            }

            return null;
        }

        float Heuristic(int a, int b)
        {
            int ax = a % _cols, ay = a / _cols, bx = b % _cols, by = b / _cols;
            int dx = Mathf.Abs(ax - bx), dy = Mathf.Abs(ay - by);
            return (dx + dy) + (1.4142f - 2f) * Mathf.Min(dx, dy);
        }

        static List<int> Rebuild(int[] came, int current)
        {
            var list = new List<int>();
            while (current >= 0)
            {
                list.Add(current);
                current = came[current];
            }

            list.Reverse();
            if (list.Count > 0)
                list.RemoveAt(0);   // 출발 칸은 빼고 다음 칸부터
            return list;
        }

        static Rect Inflate(Rect r, float by)
        {
            return new Rect(r.xMin - by, r.yMin - by, r.width + by * 2f, r.height + by * 2f);
        }

        /// <summary>선분과 사각형의 교차(슬랩 방식). enter = 처음 들어가는 비율.</summary>
        static bool SegmentHitsRect(Vector2 a, Vector2 b, Rect r, out float enter)
        {
            enter = 0f;
            float tMin = 0f;
            float tMax = 1f;
            Vector2 d = b - a;

            if (!Slab(a.x, d.x, r.xMin, r.xMax, ref tMin, ref tMax))
                return false;
            if (!Slab(a.y, d.y, r.yMin, r.yMax, ref tMin, ref tMax))
                return false;

            enter = tMin;
            return true;
        }

        static bool Slab(float origin, float dir, float min, float max, ref float tMin, ref float tMax)
        {
            if (Mathf.Abs(dir) < 1e-6f)
                return origin >= min && origin <= max;

            float t1 = (min - origin) / dir;
            float t2 = (max - origin) / dir;
            if (t1 > t2)
            {
                float tmp = t1;
                t1 = t2;
                t2 = tmp;
            }

            if (t1 > tMin)
                tMin = t1;
            if (t2 < tMax)
                tMax = t2;
            return tMin <= tMax;
        }
    }
}
