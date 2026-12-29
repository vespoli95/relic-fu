using System.Collections.Generic;
using RelicRumble.Core;
using UnityEngine;

namespace RelicRumble.Arena
{
    /// <summary>
    /// One section of a low wall. It stops fighters and shots until three hits have broken it. Fighters can jump over it or stand on it.
    /// ArenaBuilder treats it as a platform without stairs, and forgets it once it breaks.
    /// </summary>
    public sealed class BreakableWall : MonoBehaviour
    {
        public const float Depth = .9f, Height = 1.3f;
        public const int Strength = 3;
        // Area attacks can touch the wall on several frames, or shoot and explode at once. That counts as one hit.
        private const float Pause = .25f;

        // In the order the arena places them, which is the same on every PC.
        private static readonly List<BreakableWall> Placed = new();
        internal static void Forget() => Placed.Clear();

        private Rect _ground;
        private Mesh[] _stages;
        private MeshFilter _shown;
        private Color _burst;
        private float _nextHit;

        public bool Short { get; private set; }
        public float Length => LengthOf(Short);
        internal static float LengthOf(bool small) => small ? 2.7f : 4.5f;

        /// <summary>The hits it can still take.</summary>
        public int Left { get; private set; } = Strength;

        internal static BreakableWall Create(Transform root, string name, Rect ground, WallSection section)
        {
            var wall = new GameObject(name).AddComponent<BreakableWall>();
            wall.transform.SetParent(root, false);
            wall.transform.localPosition = new Vector3(ground.center.x, 0, ground.center.y);
            wall.transform.localRotation = Quaternion.Euler(0, section.AlongZ ? 90 : 0, 0);
            wall._ground = ground;
            wall.Short = section.Short;
            Placed.Add(wall);
            return wall;
        }

        /// <param name="stages">Whole, after one hit and after two.</param>
        internal void Dress(Mesh[] stages, Material paint, Color burst)
        {
            _stages = stages;
            _burst = burst;
            _shown = gameObject.AddComponent<MeshFilter>();
            _shown.sharedMesh = stages[0];
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = paint;
        }

        /// <summary>How far a point is from the wall.</summary>
        internal float Distance(Vector3 point) => new Vector3(
            Mathf.Max(0, _ground.xMin - point.x, point.x - _ground.xMax),
            Mathf.Max(0, -point.y, point.y - Height),
            Mathf.Max(0, _ground.yMin - point.z, point.z - _ground.yMax)).magnitude;

        /// <summary>Hits every wall within reach of an attack.</summary>
        public static void HitNear(Vector3 center, float radius, int damage = 1)
        {
            foreach (var wall in Placed)
                if (wall != null && wall.Left > 0 && wall.Distance(center) <= radius) wall.Hit(damage);
        }

        private void Hit(int damage)
        {
            if (Time.time < _nextHit) return;
            _nextHit = Time.time + Pause;
            Weaken(Mathf.Max(0, Left - damage));
            var middle = transform.position + Vector3.up * (Height * .5f);
            if (Left > 0)
            {
                VisualFactory.SpawnBurst(middle, _burst, 8, 6f, .3f, .18f);
                SoundFX.Play(SfxType.CrateBreak, .5f);
                return;
            }
            for (int i = -1; i <= 1; i++)
                VisualFactory.SpawnBurst(middle + transform.right * (i * Length / 3), _burst, 12, 8.5f, .4f, .24f);
            SoundFX.Play(SfxType.CrateBreak, 1f);
            CameraRig.Instance?.AddShake(.35f, .1f);
        }

        // Damage only goes one way, so a late message from the host can't mend a wall.
        private void Weaken(int left)
        {
            if (left >= Left) return;
            Left = left;
            if (left > 0) _shown.sharedMesh = _stages[Strength - left];
            else
            {
                ArenaBuilder.Instance.RemoveWall(this);
                gameObject.SetActive(false);
            }
        }

        /// <summary>Two bits for each section: the hits it can still take. No arena has more than ten.</summary>
        internal static uint Capture()
        {
            uint bits = 0;
            for (int i = 0; i < Placed.Count && i < 16; i++) bits |= (uint)Placed[i].Left << (i * 2);
            return bits;
        }

        /// <summary>Online guests copy the host's walls. The sparks and sounds arrive by themselves.</summary>
        internal static void Follow(uint bits)
        {
            for (int i = 0; i < Placed.Count && i < 16; i++) Placed[i].Weaken((int)(bits >> (i * 2) & 3));
        }
    }
}
