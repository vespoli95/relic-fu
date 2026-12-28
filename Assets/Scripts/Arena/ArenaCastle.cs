using System;
using System.Collections.Generic;
using UnityEngine;

namespace RelicRumble.Arena
{
    /// <summary>
    /// Makes an arena look like a castle: battlements along its walls, towers on its corners, a gatehouse and the buildings its layout
    /// lists. The models are the arena's own, from factory/props/make_props.py. It is only for show: nothing here has a collider,
    /// and everything keeps its size in a small arena.
    /// </summary>
    internal static class ArenaCastle
    {
        /// <summary>How long a piece of battlements is, and how much wall the gatehouse takes on each side of its middle.</summary>
        private const float PieceLength = 2.4f, GatehouseSide = 3.3f;
        private const float DrawbridgeSide = Drawbridge.HalfWidth + 1.1f;
        /// <summary>From the edge of the floor to the middle of the wall, before the arena is stretched.</summary>
        private const float ToWall = .57f;
        private const float Aside = 2f;

        private static readonly string[] OldGatehouse = { "GateRecess", "CrestOuter", "CrestInner", "Roof_", "Druid" };
        private static readonly string[] Walls = { "Wall_Edge_", "WallCornice_" };
        private static readonly string[] Ornaments = { "Battlements", "Relief_", "WallDraping_", "Brazier", "Standard" };
        internal static readonly string[] Outside = { "Horizon_", "OuterTree_", "AncientOak_", "Flowers_", "OuterShroom", "CoastalReef_", "FloatingIsland_",
            "TimberPier_", "PierPiling_", "HarborBuoy_" };

        internal static Vector3 PlaceOf(CastlePlacement part, float w, float d) => new(part.Nx * w + part.X, 0, -part.Nz * d + part.Z);

        /// <param name="stretched">Holds the old surroundings. It has the arena's stretching.</param>
        public static void Build(Transform arena, Transform stretched, ArenaThemeBlueprint bp, float w, float d, Material paint)
        {
            var castle = new GameObject("Castle").transform;
            castle.SetParent(arena, false);
            Transform Part(string model, Vector3 at, Quaternion turn)
            {
                var part = new GameObject(model).transform;
                part.SetParent(castle, false);
                part.localPosition = at;
                part.localRotation = turn;
                ArenaProps.Show(part, ArenaProps.Model(bp.Id, model), paint);
                return part;
            }
            var old = new List<Transform>();
            foreach (Transform t in stretched) old.Add(t);
            var scale = stretched.localScale;

            foreach (var t in old)
            {
                if (!t.name.StartsWith("CornerTower_", StringComparison.Ordinal)) continue;
                t.gameObject.SetActive(false);
                Part("corner", new Vector3(t.localPosition.x * scale.x, 0, t.localPosition.z * scale.z), Quaternion.identity);
            }

            var openings = new List<(Vector3 at, float side)> { (ArenaBuilder.GateOf(bp, w, d), DrawbridgeSide) };
            foreach (var building in bp.Castle)
            {
                var at = PlaceOf(building, w, d);
                var part = Part(building.Model, at, Quaternion.Euler(0, building.Turn, 0));
                if (building.Model == "gatehouse")
                {
                    openings.Add((at, GatehouseSide));
                    foreach (var t in old)
                    {
                        float x = Mathf.Abs(t.localPosition.x * scale.x - at.x), z = t.localPosition.z * scale.z - at.z;
                        if (Mathf.Abs(z) < 3 && (x < GatehouseSide + .5f && (Named(t, OldGatehouse) || z > 1 && Named(t, Walls)) || x < GatehouseSide + .9f && Named(t, Ornaments)))
                            t.gameObject.SetActive(false);
                    }
                    // Its towers stand in the wall, and the coping would cross them and the portcullis.
                    Drawbridge.CutWall(stretched, at.x, at.z + ToWall * scale.z, 2.2f, 3);
                }
                else if (building.Model != "barbican" && building.Model != "bartizan") // Those have nothing around them.
                {
                    var room = part.GetComponent<MeshRenderer>().bounds;
                    room.Expand(Aside * 2);
                    foreach (var t in old)
                    {
                        float x = t.localPosition.x * scale.x, z = t.localPosition.z * scale.z;
                        if (Named(t, Outside) && x > room.min.x && x < room.max.x && z > room.min.z && z < room.max.z) t.gameObject.SetActive(false);
                    }
                }
            }
            foreach (var (at, outward, length, deep, second) in Battlements(bp, scale, w, d, openings))
                Part(second ? "curtain1" : "curtain0", at, Quaternion.LookRotation(outward)).localScale = new Vector3(length / PieceLength, 1, deep);
        }

        /// <summary>
        /// The pieces of battlements along every wall, with gaps for the drawbridge and the gatehouse. Two kinds take turns, except on the
        /// walls below the arena: the second kind can be taller, and would hide the floor there.
        /// </summary>
        private static IEnumerable<(Vector3 at, Vector3 outward, float length, float deep, bool second)> Battlements(
            ArenaThemeBlueprint bp, Vector3 scale, float w, float d, List<(Vector3 at, float side)> openings)
        {
            int count = bp.Polygon.Length;
            Vector3 Point(int i) => new(bp.Polygon[(i + count) % count].x * w / scale.x, 0, -bp.Polygon[(i + count) % count].y * d / scale.z);
            Vector3 Outward(Vector3 from, Vector3 to) => Vector3.Cross((to - from).normalized, Vector3.up);
            // Where the middles of two walls meet.
            Vector3 Corner(int i)
            {
                Vector3 before = Outward(Point(i - 1), Point(i)), after = Outward(Point(i), Point(i + 1));
                return Vector3.Scale(Point(i) + (before + after) * (ToWall / (1 + Vector3.Dot(before, after))), scale);
            }
            for (int i = 0; i < count; i++)
            {
                Vector3 from = Corner(i), to = Corner(i + 1), along = (to - from).normalized, outward = Outward(from, to), flat = Outward(Point(i), Point(i + 1));
                float length = (to - from).magnitude, deep = scale.x * Mathf.Abs(flat.x) + scale.z * Mathf.Abs(flat.z);
                var gaps = new List<(float from, float to)>();
                foreach (var (at, side) in openings)
                {
                    float middle = Vector3.Dot(at - from, along);
                    if (Mathf.Abs(Vector3.Dot(at - from, outward)) < 1.6f && middle > -side && middle < length + side) gaps.Add((middle - side, middle + side));
                }
                gaps.Sort();
                gaps.Add((length, length));
                float start = 0;
                foreach (var gap in gaps)
                {
                    float room = gap.from - start;
                    int pieces = Mathf.Max(1, Mathf.RoundToInt(room / PieceLength));
                    for (int k = 0; k < pieces && room > .6f; k++)
                        yield return (from + along * (start + (k + .5f) * room / pieces), outward, room / pieces, deep, k % 2 == 1 && outward.z >= -.5f);
                    start = Mathf.Max(start, gap.to);
                }
            }
        }

        private static bool Named(Transform t, string[] starts) => Array.Exists(starts, s => t.name.StartsWith(s, StringComparison.Ordinal));
    }
}
