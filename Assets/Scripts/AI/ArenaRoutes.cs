using System;
using UnityEngine;

namespace RelicFu.AI
{
    // Shared, round-local walkability grid. A route is requested only when
    // direct movement would run into a wall or the edge of a raised platform.
    internal sealed class ArenaRoutes
    {
        private const float Step = .72f;
        private readonly int _columns, _rows;
        private readonly Vector3[] _points;
        private readonly bool[] _walkable;
        private readonly int[] _parent, _queue;

        internal ArenaRoutes(float width, float depth, Func<Vector3, bool> canWalk)
        {
            _columns = Mathf.FloorToInt(width / Step);
            _rows = Mathf.FloorToInt(depth / Step);
            int size = _columns * _rows;
            _points = new Vector3[size];
            _walkable = new bool[size];
            _parent = new int[size];
            _queue = new int[size];
            for (int i = 0; i < size; i++)
            {
                var p = new Vector3(i % _columns - (_columns - 1) * .5f, 0, i / _columns - (_rows - 1) * .5f) * Step;
                _points[i] = p;
                _walkable[i] = canWalk(p);
            }
        }

        internal Vector3 Next(Vector3 from, Vector3 to)
        {
            from.y = to.y = 0;
            int start = Nearest(from);
            if (start < 0) return to;
            Array.Fill(_parent, -1);
            int best = start, tail = 1;
            _queue[0] = _parent[start] = start;
            float nearest = (_points[start] - to).sqrMagnitude;
            for (int head = 0; head < tail && nearest > Step * Step * .5f; head++)
            {
                int cell = _queue[head];
                int x = cell % _columns, z = cell / _columns;
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (x + dx < 0 || x + dx >= _columns || z + dz < 0 || z + dz >= _rows) continue;
                    int next = cell + dx + dz * _columns;
                    if (_parent[next] >= 0 || !_walkable[next]) continue;
                    if (!_walkable[cell + dx] || !_walkable[cell + dz * _columns]) continue;
                    _parent[next] = cell;
                    _queue[tail++] = next;
                    float d = (_points[next] - to).sqrMagnitude;
                    if (d >= nearest) continue;
                    nearest = d;
                    best = next;
                }
            }
            while (_parent[best] != start && _parent[_parent[best]] != start) best = _parent[best];
            return _points[best];
        }

        /// <summary>The closest cell that can be walked on, or -1 if there is none.</summary>
        private int Nearest(Vector3 from)
        {
            int column = Mathf.RoundToInt(from.x / Step + (_columns - 1) * .5f), row = Mathf.RoundToInt(from.z / Step + (_rows - 1) * .5f);
            if (column >= 0 && column < _columns && row >= 0 && row < _rows && _walkable[column + row * _columns]) return column + row * _columns;
            int start = -1;
            float nearest = float.MaxValue;
            for (int i = 0; i < _points.Length; i++)
            {
                if (!_walkable[i]) continue;
                float distance = (_points[i] - from).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                start = i;
            }
            return start;
        }
    }
}
