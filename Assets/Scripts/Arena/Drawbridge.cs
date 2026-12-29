using System;
using System.Collections.Generic;
using RelicRumble.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RelicRumble.Arena
{
    /// <summary>
    /// The gate in an arena's bottom wall. Its bridge comes down while the fighters walk in before the first round, and is up
    /// the rest of the time. It is only for show: the arena's border stays closed, and the walk goes through it.
    /// </summary>
    public sealed class Drawbridge : MonoBehaviour
    {
        /// <summary>Half the opening, where the bridge hangs outside the floor's edge, and how far it reaches from there.</summary>
        public const float HalfWidth = 1.5f, Hinge = 1.45f, Length = 2.6f;
        private const float Raised = 88, TowerWidth = 1.1f;

        private Transform _bridge;
        private readonly Transform[] _chains = new Transform[2];

        /// <summary>From 0, which is up, to 1, which is down.</summary>
        public float Open { get; private set; } = -1;

        private static readonly string[] Bricks = { "Wall_Edge_", "WallCornice_" };
        private static readonly string[] Ornaments = { "Battlements", "Relief_", "WallDraping_", "Standard", "Brazier" };
        private static readonly string[] Outside = { "OuterTree_", "AncientOak_", "Flowers_", "OuterShroom", "CoastalReef_", "Horizon_" };

        /// <summary>Makes a hole in the wall and puts the gate in it.</summary>
        /// <param name="stretched">Holds the walls. It has the arena's stretching, and the gate keeps its size.</param>
        internal static void Build(Transform arena, Transform stretched, Vector3 at, int id, Material paint)
        {
            OpenWall(stretched, at);
            Transform Part(Transform parent, string model, Vector3 place)
            {
                var part = new GameObject(model).transform;
                part.SetParent(parent, false);
                part.localPosition = place;
                ArenaProps.Show(part, ArenaProps.Model(id, model), paint);
                return part;
            }
            var gate = new GameObject("Drawbridge").AddComponent<Drawbridge>();
            var root = gate.transform;
            root.SetParent(arena, false);
            root.localPosition = at;
            Part(root, "step", Vector3.zero);
            Part(root, "road", Vector3.back * (Hinge + Length));
            gate._bridge = Part(root, "bridge", Vector3.back * Hinge);
            for (int i = 0; i < 2; i++)
            {
                float side = i * 2 - 1;
                Part(root, "tower", new Vector3(side * (HalfWidth + TowerWidth * .5f), 0, -.75f));
                gate._chains[i] = Part(root, "chain", Vector3.zero);
            }
            gate.Show(0);
        }

        private static void OpenWall(Transform stretched, Vector3 at)
        {
            float sx = stretched.localScale.x, sz = stretched.localScale.z;
            float wall = at.z - .57f * sz; // The middle of the wall
            CutWall(stretched, at.x, wall, HalfWidth, HalfWidth);
            foreach (Transform t in stretched)
            {
                float x = t.localPosition.x * sx, z = t.localPosition.z * sz;
                bool inTheWay = Named(t, Ornaments) ? Mathf.Abs(z - wall) <= 1.25f && Mathf.Abs(x - at.x) <= HalfWidth + TowerWidth + .58f
                    : z < at.z - 1 && Mathf.Abs(x - at.x) < 4 && Named(t, Outside); // It stands on the road.
                if (inTheWay) t.gameObject.SetActive(false);
            }
        }

        /// <summary>The wall is made of bricks around a long core, with a thin coping on top. Bricks in the way go, and what is long is cut in two.</summary>
        /// <param name="wall">Where the middle of the wall is, along Z.</param>
        /// <param name="reach">Half the hole's width, and in the same way for the coping.</param>
        internal static void CutWall(Transform stretched, float middle, float wall, float reach, float copingReach)
        {
            float sx = stretched.localScale.x, sz = stretched.localScale.z;
            var parts = new List<Transform>();
            foreach (Transform t in stretched) parts.Add(t);
            foreach (var t in parts)
            {
                if (t.name != "" && !Named(t, Bricks)) continue;
                float x = t.localPosition.x * sx, half = t.localScale.x * sx * .5f, hole = t.localScale.y < .2f ? copingReach : reach;
                if (Mathf.Abs(t.localPosition.z * sz - wall) > 1.25f || Mathf.Abs(x - middle) > hole + half - .02f) continue;
                if (half > 2)
                {
                    Piece(t, x - half, middle - hole, sx);
                    Piece(t, middle + hole, x + half, sx);
                }
                t.gameObject.SetActive(false);
            }
        }

        private static bool Named(Transform t, string[] starts) => Array.Exists(starts, s => t.name.StartsWith(s, StringComparison.Ordinal));

        private static void Piece(Transform whole, float from, float to, float sx)
        {
            if (to - from < .05f) return;
            var piece = Object.Instantiate(whole.gameObject, whole.parent).transform;
            piece.name = whole.name;
            var (place, size) = (whole.localPosition, whole.localScale);
            piece.localPosition = new Vector3((from + to) * .5f / sx, place.y, place.z);
            piece.localScale = new Vector3((to - from) / sx, size.y, size.z);
        }

        internal void Show(float open)
        {
            if (open == Open) return;
            Open = open;
            _bridge.localRotation = Quaternion.Euler((1 - open) * Raised, 0, 0);
            for (int i = 0; i < 2; i++)
            {
                float side = i * 2 - 1;
                var end = _bridge.localPosition + _bridge.localRotation * new Vector3(side * 1.2f, .03f, .2f - Length);
                var ring = new Vector3(side * 1.62f, 2.2f, -1.75f);
                var way = end - ring;
                _chains[i].localPosition = ring;
                _chains[i].localRotation = Quaternion.LookRotation(-way);
                _chains[i].localScale = new Vector3(1, 1, way.magnitude);
            }
        }

        // Online guests get the entrance's clock from the host, so this needs no messages of its own.
        // Late, so that the bridge is never a frame behind the fighters.
        private void LateUpdate()
        {
            var match = MatchManager.Instance;
            Show(match != null && match.EntranceRemaining > 0 ? Entrance.BridgeAt(match.EntranceElapsed, match.Fighters.Count) : 0);
        }
    }
}
