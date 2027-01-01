using System.Collections.Generic;
using System.Linq;
using RelicRumble.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace RelicRumble.Arena
{
    /// <summary>
    /// Puts an arena's own models in place of some of the props every arena shares. They are ordinary .obj files with one small
    /// color image, in Resources/Props/(arena id), made by factory/props/make_props.py. An arena without that folder
    /// keeps the shared props. Colliders and gameplay stay the same.
    /// </summary>
    internal static class ArenaProps
    {
        // What a breakable wall scatters, for each arena. The same as WALLS in make_props.py.
        private static readonly Color[] WallInks =
            { Inks.Oak, Inks.Oak, Inks.Oak, Inks.Leaf, Inks.Ember, Inks.Ice, Inks.Gold, Inks.Gold, Inks.Iron, Inks.Teal,
              Inks.Oak, Inks.Ice, Inks.Leaf, Inks.Gold };

        internal static Color WallInk(int arena) => WallInks[arena - 1];

        internal static Mesh Model(int arena, string name) => Model(arena.ToString(), name);

        internal static Mesh Model(string folder, string name) =>
            Resources.Load<GameObject>($"Props/{folder}/{name}").GetComponentInChildren<MeshFilter>(true).sharedMesh;

        private static bool Has(int arena, out Texture2D inks) => (inks = Resources.Load<Texture2D>($"Props/{arena}/inks")) != null;

        private static Material Paint(Texture2D inks, List<Material> paints)
        {
            var paint = new Material(Resources.Load<Shader>("Scenery/Surface")) { mainTexture = inks, enableInstancing = true };
            paints.Add(paint);
            return paint;
        }

        /// <summary>Returns the paint they share, or null if the arena has no models of its own.</summary>
        /// <param name="paints">The arena destroys these with itself.</param>
        public static Material Apply(Transform root, int arena, List<Material> paints)
        {
            if (!Has(arena, out var inks)) return null;
            var paint = Paint(inks, paints);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                if (t.name.StartsWith("ArenaFoliage_"))
                {
                    Clear(t);
                    var plant = new GameObject("Plant").transform;
                    plant.SetParent(t.Find("Sway"), false);
                    Show(plant, Model(arena, "foliage" + Index(t) % 2), paint);
                }
                else if (t.TryGetComponent<BreakableWall>(out var wall))
                {
                    string model = wall.Short ? "short" : "wall";
                    wall.Dress(new[] { Model(arena, model + 0), Model(arena, model + 1), Model(arena, model + 2) }, paint, WallInk(arena));
                }
                else if (t.TryGetComponent<SpikeTrap>(out var trap)) trap.Dress(Model(arena, "grate"), Model(arena, "spikes"), paint);
                else if (t.name.StartsWith("Spout_"))
                {
                    t.localScale = Vector3.one;
                    t.localRotation = Quaternion.LookRotation(-new Vector3(t.localPosition.x, 0, t.localPosition.z));
                    Show(t, Model(arena, "spout"), paint);
                }
                else if (t.name == "SunstoneFountain")
                {
                    // The scenery file still has a floating crystal, which would look like something to pick up.
                    t.Find("Crystal").gameObject.SetActive(false);
                    // Teal would be lost in the Portal arena's bright blue water.
                    FountainJets.Create(t, arena == 3 ? Inks.Violet : Inks.Teal);
                }
                else if (t.name == "Battlements")
                {
                    // The front faces the camera where it can.
                    if (t.forward.z < -.3f) t.localRotation *= Quaternion.Euler(0, 180, 0);
                    Show(t, Model(arena, "merlon"), paint);
                }
                else if (t.name == "BannerCloth" || t.name == "VineBlossom")
                {
                    // The hanger sways a little into the wall, so the cloth leans out by more than that.
                    var hanger = t.parent;
                    Clear(hanger);
                    var cloth = new GameObject("Cloth").transform;
                    cloth.SetParent(hanger, false);
                    cloth.localRotation = Quaternion.Euler(11.5f, 0, 0);
                    Show(cloth, Model(arena, "banner"), paint);
                }
            }
            foreach (var pair in ArenaThemeBlueprints.Get(arena).Portals)
            {
                Doorway(root.Find(pair.Name + "_A"), arena, paint);
                Doorway(root.Find(pair.Name + "_B"), arena, paint);
            }
            return paint;
        }

        /// <summary>A stone doorway onto a starry sky, in place of the scenery file's ring and whirl. It keeps the whirl's color.</summary>
        private static void Doorway(Transform portal, int arena, Material stone)
        {
            var sky = portal.GetComponentsInChildren<MeshRenderer>(true).First(r => r.sharedMaterial.shader.name == "RelicRumble/Portal").sharedMaterial;
            foreach (Transform old in portal) old.gameObject.SetActive(false);
            Transform Part(string name)
            {
                var part = new GameObject(name).transform;
                part.SetParent(portal, false);
                return part;
            }
            Show(Part("Arch"), Model(arena, "portal"), stone);
            var veil = Part("Veil");
            veil.localRotation = Quaternion.Euler(24, 0, 0); // LEAN in make_props.py
            Show(veil, Model("Portal", "veil"), sky);
            veil.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static int Index(Transform t) => int.Parse(t.name.Substring(t.name.IndexOf('_') + 1));

        private static void Clear(Transform t)
        {
            foreach (var renderer in t.GetComponentsInChildren<MeshRenderer>(true)) Object.DestroyImmediate(renderer);
            foreach (var filter in t.GetComponentsInChildren<MeshFilter>(true)) Object.DestroyImmediate(filter);
        }

        internal static void Show(Transform t, Mesh mesh, Material paint)
        {
            if (!t.TryGetComponent<MeshFilter>(out var filter)) filter = t.gameObject.AddComponent<MeshFilter>();
            if (!t.TryGetComponent<MeshRenderer>(out var renderer)) renderer = t.gameObject.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh;
            renderer.sharedMaterial = paint;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }
    }

    /// <summary>Four arcs of water, from the spouts to the middle of the fountain.</summary>
    internal sealed class FountainJets : MonoBehaviour
    {
        private const int Drops = 7;
        private Mesh _mesh;
        private Color _ink;
        private float _shown = -1;

        public static void Create(Transform fountain, Color ink)
        {
            var go = new GameObject("Jets");
            go.transform.SetParent(fountain, false);
            var jets = go.AddComponent<FountainJets>();
            jets._ink = ink;
            jets._mesh = new Mesh();
            jets._mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = jets._mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Inks.Tiles;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void Update()
        {
            float time = Inks.Step(Time.time);
            if (time == _shown) return;
            _shown = time;
            float flow = Mathf.Repeat(time * 3.2f, Drops);
            var tiles = CombatShapes.TileMesh.Shared;
            for (int jet = 0; jet < 4; jet++)
            {
                float turn = jet * Mathf.PI * .5f;
                var side = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn));
                for (int i = 0; i < Drops; i++)
                {
                    float t = Mathf.Repeat(i + flow, Drops) / Drops, half = .1f - .035f * t;
                    tiles.Add(side * (1.5f - 1.25f * t) + Vector3.up * (.16f + 2.2f * t * (1 - t)), Vector2.zero, half,
                        i % 2 == 0 ? _ink : Inks.Ice, false, Mathf.Max(.5f, 1 - .035f / half));
                }
            }
            tiles.Build(_mesh);
        }

        private void OnDestroy() => Destroy(_mesh);
    }
}
