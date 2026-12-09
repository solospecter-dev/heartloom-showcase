using System.Collections.Generic;
using PixelMyth.Combat;
using UnityEngine;

namespace PixelMyth.Levels
{
    /// <summary>
    /// Phase 29: a walkability grid of the current level, sampled from the real colliders with the same wall rule as
    /// combat (WallCheck.IsWall: level walls, solid blocks, gates). A* on it gives NavGuide a path that goes around
    /// walls instead of an arrow that points through them.
    ///
    /// Cost: one OverlapBox per cell at build time (a 40x24 level at 0.5 u = 3,840 cells, about a millisecond), then
    /// A* in O(n log n) on a few thousand cells, run a few times a second. The search core is a pure static function
    /// on a bool grid so the self-test can run it without a scene.
    /// </summary>
    public sealed class NavGrid
    {
        public const float Cell = 0.5f;
        public readonly int W, H;
        public readonly Vector2 Origin;              // world position of cell (0,0)'s lower-left corner
        public bool[,] Walkable;

        private static readonly Collider2D[] Hits = new Collider2D[16];

        public NavGrid(Rect bounds)
        {
            W = Mathf.Max(1, Mathf.CeilToInt(bounds.width / Cell));
            H = Mathf.Max(1, Mathf.CeilToInt(bounds.height / Cell));
            Origin = bounds.min;
            Walkable = new bool[W, H];
        }

        /// <summary>Samples the physics scene. Rook's body is ~0.35 u, so a cell counts as blocked if a wall touches
        /// a 0.6 u box around its centre: paths keep a small clearance from walls and corners.</summary>
        public void Rebuild()
        {
            Physics2D.SyncTransforms();
            Vector2 box = new Vector2(0.6f, 0.6f);
            for (int x = 0; x < W; x++)
                for (int y = 0; y < H; y++)
                {
                    int n = Physics2D.OverlapBoxNonAlloc(CellCenter(x, y), box, 0f, Hits);
                    bool wall = false;
                    for (int i = 0; i < n && !wall; i++) wall = WallCheck.IsWall(Hits[i]);
                    Walkable[x, y] = !wall;
                }
        }

        public Vector2 CellCenter(int x, int y) => Origin + new Vector2((x + 0.5f) * Cell, (y + 0.5f) * Cell);

        public Vector2Int ToCell(Vector2 world) =>
            new Vector2Int(Mathf.Clamp(Mathf.FloorToInt((world.x - Origin.x) / Cell), 0, W - 1),
                           Mathf.Clamp(Mathf.FloorToInt((world.y - Origin.y) / Cell), 0, H - 1));

        private readonly AStar _solver = new AStar();
        private readonly List<Vector2Int> _cells = new List<Vector2Int>(256);

        /// <summary>World-space path from a to b (b's nearest walkable cell), smoothed into straight runs, written into
        /// `result` (cleared first). Phase 34: no allocations per call — the solver reuses its buffers.</summary>
        public void Path(Vector2 a, Vector2 b, List<Vector2> result)
        {
            result.Clear();
            Vector2Int s = Nearest(ToCell(a)), g = Nearest(ToCell(b));
            if (s.x < 0 || g.x < 0) return;
            if (!_solver.Solve(Walkable, s, g, _cells)) return;
            // string-pull: keep only the corners, so the thread runs in straight lines instead of cell stair-steps
            int i = 0;
            result.Add(CellCenter(_cells[0].x, _cells[0].y));
            while (i < _cells.Count - 1)
            {
                int j = _cells.Count - 1;
                while (j > i + 1 && !Clear(_cells[i], _cells[j])) j--;
                result.Add(CellCenter(_cells[j].x, _cells[j].y));
                i = j;
            }
        }

        /// <summary>Kept for callers that want a fresh list.</summary>
        public List<Vector2> Path(Vector2 a, Vector2 b) { var l = new List<Vector2>(); Path(a, b, l); return l; }

        /// <summary>Every cell on the straight line between two cells is walkable (supercover-ish DDA).</summary>
        public bool Clear(Vector2Int a, Vector2Int b)
        {
            int n = Mathf.Max(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y)) * 2;
            for (int k = 0; k <= n; k++)
            {
                float t = n == 0 ? 0f : (float)k / n;
                float fx = Mathf.Lerp(a.x, b.x, t), fy = Mathf.Lerp(a.y, b.y, t);
                int x0 = Mathf.FloorToInt(fx + 0.5f - 0.3f), x1 = Mathf.FloorToInt(fx + 0.5f + 0.3f);
                int y0 = Mathf.FloorToInt(fy + 0.5f - 0.3f), y1 = Mathf.FloorToInt(fy + 0.5f + 0.3f);
                for (int x = x0; x <= x1; x++)
                    for (int y = y0; y <= y1; y++)
                        if (x < 0 || y < 0 || x >= W || y >= H || !Walkable[x, y]) return false;
            }
            return true;
        }

        /// <summary>Nearest walkable cell (spiral search up to 6 cells), or (-1,-1).</summary>
        public Vector2Int Nearest(Vector2Int c)
        {
            if (Walkable[c.x, c.y]) return c;
            for (int r = 1; r <= 6; r++)
                for (int dx = -r; dx <= r; dx++)
                    for (int dy = -r; dy <= r; dy++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                        int x = c.x + dx, y = c.y + dy;
                        if (x >= 0 && y >= 0 && x < W && y < H && Walkable[x, y]) return new Vector2Int(x, y);
                    }
            return new Vector2Int(-1, -1);
        }

        // ------------------------------------------------------------ pure A* (8-way, no corner cutting)

        private static readonly Vector2Int[] Dirs =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
        };

        /// <summary>Pure entry point (self-test): a fresh solver, a fresh list.</summary>
        public static List<Vector2Int> FindPath(bool[,] walk, Vector2Int start, Vector2Int goal)
        {
            var path = new List<Vector2Int>();
            new AStar().Solve(walk, start, goal, path);
            return path;
        }

        /// <summary>
        /// A* with reusable buffers: arrays sized to the grid once, "generation" stamps instead of clearing them,
        /// one heap list. After the first call a search allocates nothing (no GC hitches on phones).
        /// </summary>
        private sealed class AStar
        {
            private float[] _g; private int[] _came, _seen, _closed; private int _gen, _w, _h;
            private readonly MinHeap _open = new MinHeap();

            public bool Solve(bool[,] walk, Vector2Int start, Vector2Int goal, List<Vector2Int> path)
            {
                path.Clear();
                int w = walk.GetLength(0), h = walk.GetLength(1);
                if (!In(start, w, h) || !In(goal, w, h) || !walk[start.x, start.y] || !walk[goal.x, goal.y]) return false;
                if (start == goal) { path.Add(start); return true; }
                if (_g == null || _w != w || _h != h)
                {
                    _w = w; _h = h;
                    _g = new float[w * h]; _came = new int[w * h]; _seen = new int[w * h]; _closed = new int[w * h]; _gen = 0;
                }
                if (++_gen == int.MaxValue) { System.Array.Clear(_seen, 0, _seen.Length); System.Array.Clear(_closed, 0, _closed.Length); _gen = 1; }
                _open.Clear();
                int si = start.x + start.y * w, gi = goal.x + goal.y * w;
                _g[si] = 0f; _came[si] = -1; _seen[si] = _gen;
                _open.Push(start, Octile(start, goal));
                bool found = false;
                while (_open.Count > 0)
                {
                    Vector2Int c = _open.Pop();
                    int ci = c.x + c.y * w;
                    if (_closed[ci] == _gen) continue;
                    _closed[ci] = _gen;
                    if (ci == gi) { found = true; break; }
                    for (int i = 0; i < Dirs.Length; i++)
                    {
                        Vector2Int d = Dirs[i], n = c + d;
                        if (!In(n, w, h) || !walk[n.x, n.y]) continue;
                        int ni = n.x + n.y * w;
                        if (_closed[ni] == _gen) continue;
                        if (d.x != 0 && d.y != 0 && (!walk[c.x + d.x, c.y] || !walk[c.x, c.y + d.y])) continue;   // no corner cutting
                        float ng = _g[ci] + (d.x != 0 && d.y != 0 ? 1.41421f : 1f);
                        if (_seen[ni] == _gen && ng >= _g[ni]) continue;
                        _g[ni] = ng; _came[ni] = ci; _seen[ni] = _gen;
                        _open.Push(n, ng + Octile(n, goal));
                    }
                }
                if (!found) return false;
                for (int k = gi; k >= 0; k = _came[k]) path.Add(new Vector2Int(k % w, k / w));
                path.Reverse();
                return true;
            }
        }

        private static bool In(Vector2Int c, int w, int h) => c.x >= 0 && c.y >= 0 && c.x < w && c.y < h;

        private static float Octile(Vector2Int a, Vector2Int b)
        {
            int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
            return Mathf.Max(dx, dy) + 0.41421f * Mathf.Min(dx, dy);
        }

        /// <summary>Binary min-heap of cells by priority (no allocations per push beyond list growth).</summary>
        private sealed class MinHeap
        {
            private readonly List<(Vector2Int c, float f)> _a = new List<(Vector2Int, float)>(256);
            public int Count => _a.Count;
            public void Clear() => _a.Clear();

            public void Push(Vector2Int c, float f)
            {
                _a.Add((c, f));
                int i = _a.Count - 1;
                while (i > 0)
                {
                    int p = (i - 1) >> 1;
                    if (_a[p].f <= _a[i].f) break;
                    (_a[p], _a[i]) = (_a[i], _a[p]);
                    i = p;
                }
            }

            public Vector2Int Pop()
            {
                Vector2Int top = _a[0].c;
                int last = _a.Count - 1;
                _a[0] = _a[last];
                _a.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, m = i;
                    if (l < _a.Count && _a[l].f < _a[m].f) m = l;
                    if (r < _a.Count && _a[r].f < _a[m].f) m = r;
                    if (m == i) break;
                    (_a[m], _a[i]) = (_a[i], _a[m]);
                    i = m;
                }
                return top;
            }
        }
    }
}
