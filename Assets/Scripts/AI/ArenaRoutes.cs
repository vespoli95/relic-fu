using System;
using System.Collections.Generic;
using UnityEngine;

namespace RelicRumble.AI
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
            int best = Search(start, to);
            while (_parent[best] != start && _parent[_parent[best]] != start) best = _parent[best];
            return _points[best];
        }

        /// <summary>The whole way, from the first point to the second, with as few corners as possible.</summary>
        internal List<Vector3> Way(Vector3 from, Vector3 to)
        {
            from.y = to.y = 0;
            var way = new List<Vector3> { to };
            int start = Nearest(from);
            if (start >= 0)
                for (int cell = Search(start, to); cell != start; cell = _parent[cell]) way.Add(_points[cell]);
            way.Add(from);
            way.Reverse();
            for (int i = 0; i < way.Count - 2; i++)
            {
                int far = way.Count - 1;
                while (far > i + 1 && !IsOpen(way[i], way[far])) far--;
                way.RemoveRange(i + 1, far - i - 1);
            }
            return way;
        }

        private bool IsOpen(Vector3 from, Vector3 to)
        {
            int count = Mathf.CeilToInt((to - from).magnitude / .2f);
            for (int i = 1; i < count; i++)
                if (Cell(Vector3.Lerp(from, to, i / (float)count)) < 0) return false;
            return true;
        }

        /// <summary>Finds the cell closest to a point that can be reached. The parents lead back from there.</summary>
        private int Search(int start, Vector3 to)
        {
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
            return best;
        }

        /// <summary>The cell a point is in, or -1 if it can't be walked on.</summary>
        private int Cell(Vector3 at)
        {
            int column = Mathf.RoundToInt(at.x / Step + (_columns - 1) * .5f), row = Mathf.RoundToInt(at.z / Step + (_rows - 1) * .5f);
            return column >= 0 && column < _columns && row >= 0 && row < _rows && _walkable[column + row * _columns] ? column + row * _columns : -1;
        }

        /// <summary>The closest cell that can be walked on, or -1 if there is none.</summary>
        private int Nearest(Vector3 from)
        {
            int start = Cell(from);
            if (start >= 0) return start;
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
