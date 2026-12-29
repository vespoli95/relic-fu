using System.Collections.Generic;
using RelicRumble.Combat;
using RelicRumble.Core;
using UnityEngine;

namespace RelicRumble.Arena
{
    /// <summary>
    /// A grate in the floor. Whoever walks onto it sets it off: it clicks, and a moment later spikes shoot up and hurt everyone on it.
    /// A fighter who keeps running just gets across. Then it rests before it can go off again.
    /// </summary>
    public sealed class SpikeTrap : MonoBehaviour
    {
        /// <summary>How wide the square grate is, in metres.</summary>
        public const float Size = 2.4f;
        public const int Damage = 2;
        /// <summary>Seconds from the click to the spikes, how long they stay up, and the rest after that.</summary>
        internal const float Fuse = .5f, Stay = 1f, Rest = 3f, Cycle = Fuse + Stay + Rest;
        // The spikes' length, and how much of it shows after the click.
        private const float Length = .9f, Tips = .28f;
        /// <summary>How far from its middle bots walk around it. The corners are 1.7 m away, and a bot takes steps of up to 0.15 m.</summary>
        private const float Berth = 1.87f;

        // In the order the arena places them, which is the same on every PC.
        private static readonly List<SpikeTrap> Placed = new();
        internal static void Forget() => Placed.Clear();

        private float _left; // What is left of the cycle. At 0 it is ready.
        private Transform _spikes;
        private readonly List<FighterController> _hurt = new(); // Each fighter gets hurt once each time it goes off.

        public bool IsReady => _left <= 0;
        public bool IsUp => _left > Rest && _left <= Rest + Stay;

        internal static SpikeTrap Create(Transform root, string name, Vector3 at)
        {
            var trap = new GameObject(name).AddComponent<SpikeTrap>();
            trap.transform.SetParent(root, false);
            trap.transform.localPosition = at;
            Placed.Add(trap);
            return trap;
        }

        internal void Dress(Mesh grate, Mesh spikes, Material paint)
        {
            ArenaProps.Show(transform, grate, paint);
            _spikes = new GameObject("Spikes").transform;
            _spikes.SetParent(transform, false);
            ArenaProps.Show(_spikes, spikes, paint);
            Show();
        }

        /// <param name="margin">How far around the grate still counts.</param>
        internal bool Covers(Vector3 spot, float margin = 0)
        {
            var off = spot - transform.position;
            return Mathf.Max(Mathf.Abs(off.x), Mathf.Abs(off.z)) <= Size * .5f + margin;
        }

        internal static bool IsNear(Vector3 spot, float distance) =>
            Placed.Exists(trap => trap != null && (trap.transform.position - spot).sqrMagnitude < distance * distance);

        /// <summary>For bots: the same way, or one along the edge of a trap that is in the way. On a trap, it is the way off it.</summary>
        internal static Vector3 WayAround(Vector3 at, Vector3 way)
        {
            foreach (var trap in Placed)
            {
                if (trap == null) continue;
                var off = at - trap.transform.position;
                off.y = 0;
                float far = off.magnitude;
                if (trap.Covers(at)) return far > .1f ? off / far : way;
                if (far > Berth || Vector3.Dot(way, off) >= 0) continue;
                var side = Vector3.Cross(Vector3.up, off / far);
                float along = Vector3.Dot(way.normalized, side);
                // Straight ahead, only what is on the trap can be the goal, so wait beside it.
                return Mathf.Abs(along) < .1f ? Vector3.zero : side * Mathf.Sign(along);
            }
            return way;
        }

        internal static void Capture(List<float> into)
        {
            foreach (var trap in Placed) into.Add(trap._left);
        }

        /// <summary>Online guests copy the host's traps. Sounds, sparks and damage arrive by themselves.</summary>
        internal static void Follow(List<float> left)
        {
            for (int i = 0; i < Placed.Count && i < left.Count; i++) Placed[i]._left = left[i];
        }

        private bool Touches(FighterController fighter) => fighter.IsAlive && !fighter.IsAirborne && !fighter.IsSwimming &&
            fighter.transform.position.y <= .35f && Covers(fighter.transform.position);

        private void Update()
        {
            var match = MatchManager.Instance;
            bool active = match != null && match.IsGameplayActive;
            bool wasUp = IsUp;
            if (active) _left = Mathf.Max(0, _left - Time.deltaTime);
            Show();
            if (!active || Net.OnlineRoom.IsWatching) return;

            if (IsReady)
            {
                if (!match.Fighters.Exists(Touches)) return;
                _left = Cycle;
                _hurt.Clear();
                SoundFX.Play(SfxType.TrapClick, .9f);
            }
            if (!IsUp) return;
            if (!wasUp) SoundFX.Play(SfxType.TrapSpikes, .9f);
            foreach (var fighter in match.Fighters)
            {
                if (!Touches(fighter) || fighter.IsDashing || fighter.IsInvulnerable || _hurt.Contains(fighter)) continue;
                _hurt.Add(fighter);
                var away = fighter.transform.position - transform.position;
                away.y = 0;
                fighter.ReceiveHit(null, away.normalized, Damage, "Spikes");
            }
        }

        /// <summary>How much of the spikes shows, from 0 to 1. The tips peep out at the click.</summary>
        internal static float Shown(float left)
        {
            float since = Cycle - left;
            if (left <= 0) return 0;
            if (since < Fuse) return Tips * Mathf.Clamp01(since / .06f);
            if (since < Fuse + Stay) return Mathf.Lerp(Tips, 1, (since - Fuse) / .07f);
            return 1 - Mathf.Clamp01((since - Fuse - Stay) / .35f);
        }

        private void Show()
        {
            if (_spikes == null) return;
            float shown = Shown(_left);
            _spikes.gameObject.SetActive(shown > 0);
            _spikes.localPosition = Vector3.up * ((shown - 1) * Length);
        }
    }
}
