using System.Collections.Generic;
using RelicRumble.Arena;
using RelicRumble.Combat;
using UnityEngine;

namespace RelicRumble.Core
{
    /// <summary>
    /// Before the first round, the fighters walk over the drawbridge two by two and spread out to where they start. Whoever has
    /// the furthest to go is in front, and hurries a little, so that everyone stands ready at the end.
    /// </summary>
    internal sealed class Entrance
    {
        private const float BridgeMoves = .8f; // Seconds, both ways
        private const float March = 5.5f, Slowest = 4.2f; // Metres a second, on the bridge and inside
        private const float RowGap = .3f, Aside = .65f, Ready = .25f, Inside = 1f;
        private const float OnBridge = Drawbridge.Hinge + Drawbridge.Length;

        private sealed class Walker
        {
            public FighterController Fighter;
            public Vector3 Spawn;
            public readonly List<Vector3> Way = new();
            /// <summary>All of it, and the part before the arena's floor.</summary>
            public float Length, Outside;
            /// <summary>When it is inside, and how fast it goes from there.</summary>
            public float InsideAt, Pace;
        }

        private readonly List<Walker> _walkers = new();
        private readonly float _gate;
        private float _shown = -1;

        /// <summary>When the last of them is off the bridge.</summary>
        private static float RaisesAt(int fighters) => BridgeMoves + RowGap * ((fighters + 1) / 2) + (OnBridge + Inside) / March;

        /// <summary>How far down the bridge is, from 0 to 1. It falls, bounces a little, and is pulled up again behind them.</summary>
        internal static float BridgeAt(float elapsed, int fighters)
        {
            if (elapsed < BridgeMoves) return elapsed * elapsed / (BridgeMoves * BridgeMoves);
            float after = elapsed - BridgeMoves, up = elapsed - RaisesAt(fighters);
            if (after < .16f) return 1 - .05f * Mathf.Sin(after / .16f * Mathf.PI);
            return up <= 0 ? 1 : 1 - Mathf.SmoothStep(0, 1, up / BridgeMoves);
        }

        public Entrance(List<FighterController> fighters, ArenaBuilder arena, float seconds)
        {
            var gate = arena.Gate;
            _gate = gate.z;
            foreach (var fighter in fighters)
            {
                var walker = new Walker { Fighter = fighter, Spawn = fighter.transform.position };
                walker.Length = LengthOf(arena.WayIn(gate + Vector3.forward * Inside, walker.Spawn));
                _walkers.Add(walker);
            }
            _walkers.Sort((a, b) => b.Length.CompareTo(a.Length));
            for (int i = 0; i < _walkers.Count; i++)
            {
                var walker = _walkers[i];
                int row = i / 2, other = i ^ 1;
                bool alone = other >= _walkers.Count, first = i % 2 == 0;
                // The one who goes left walks on the left.
                bool left = !alone && (_walkers[other].Spawn.x == walker.Spawn.x ? first : walker.Spawn.x < _walkers[other].Spawn.x);
                float x = gate.x + (alone ? 0 : left ? -Aside : Aside);
                float onto = BridgeMoves + RowGap * row; // When it steps on the bridge
                var inside = new Vector3(x, 0, gate.z + Inside);
                walker.Outside = onto * March + OnBridge + Inside;
                walker.InsideAt = walker.Outside / March;
                walker.Way.Add(inside + Vector3.back * walker.Outside);
                walker.Way.AddRange(arena.WayIn(inside, walker.Spawn));
                walker.Length = LengthOf(walker.Way);
                walker.Pace = Mathf.Max(Slowest, (walker.Length - walker.Outside) / Mathf.Max(.5f, seconds - Ready - walker.InsideAt));
            }
        }

        /// <summary>Puts everyone where they are at this moment, and plays what that sounds like.</summary>
        public void Show(float elapsed, float dt)
        {
            float raises = RaisesAt(_walkers.Count);
            if (_shown < 0 || (_shown < raises && elapsed >= raises)) SoundFX.Play(SfxType.Drawbridge, _shown < 0 ? .8f : .5f, .02f);
            if (_shown < BridgeMoves && elapsed >= BridgeMoves) CameraRig.Instance?.AddShake(.3f, .14f);
            _shown = elapsed;
            foreach (var walker in _walkers)
            {
                float gone = elapsed < walker.InsideAt ? elapsed * March : walker.Outside + (elapsed - walker.InsideAt) * walker.Pace;
                bool there = gone >= walker.Length;
                var (at, heading) = Along(walker.Way, gone);
                bool step = walker.Fighter.WalkIn(at, there ? Vector3.zero : heading, there ? 0 : elapsed < walker.InsideAt ? March : walker.Pace, dt);
                float before = _gate - at.z;
                if (step && before < OnBridge + 4) SoundFX.Play(before > Drawbridge.Hinge && before < OnBridge ? SfxType.BridgeStep : SfxType.Footstep, .34f, .16f);
            }
        }

        private static float LengthOf(List<Vector3> way)
        {
            float length = 0;
            for (int i = 1; i < way.Count; i++) length += (way[i] - way[i - 1]).magnitude;
            return length;
        }

        private static (Vector3 at, Vector3 heading) Along(List<Vector3> way, float distance)
        {
            for (int i = 1; i < way.Count; i++)
            {
                var part = way[i] - way[i - 1];
                float length = part.magnitude;
                if (distance <= length && length > 0) return (way[i - 1] + part * (distance / length), part / length);
                distance -= length;
            }
            return (way[way.Count - 1], Vector3.zero);
        }

        public void Finish()
        {
            foreach (var walker in _walkers) walker.Fighter.StandReady(walker.Spawn);
        }
    }
}
