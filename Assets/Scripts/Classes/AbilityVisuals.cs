using System.Collections.Generic;
using RelicRumble.Core;
using UnityEngine;

namespace RelicRumble.Classes
{
    /// <summary>
    /// Procedural animated 3D VFX builders for every class's signature ability and PC aim feedback,
    /// so each ability has an unmistakable silhouette and clear gameplay readability.
    /// </summary>
    public static class AbilityVisuals
    {
        private static readonly string[] Shield = {
            "GGGGG",
            "GWWWG",
            "GWEWG",
            "GEEEG",
            "GWEWG",
            ".GEG.",
            "..G.." };
        private static readonly string[] Puff = {
            ".TT..",
            "TTTT.",
            "TTNTT",
            "NTNNT",
            ".NNN." };
        private static readonly string[] SmallPuff = {
            ".NN.",
            "NTTN",
            "NNTN",
            ".NN." };
        private static readonly string[] Reticle = {
            "...***...",
            "....*....",
            ".........",
            "*.......*",
            "**.....**",
            "*.......*",
            ".........",
            "....*....",
            "...***..." };
        private static readonly string[] SoulDart = {
            "...V...",
            "..VVV..",
            "..VWV..",
            ".VVWVV.",
            ".VVWVV.",
            "VVV.VVV",
            "VV...VV" };

        /// <summary>
        /// Templar's Aegis Ward: four golden kite shields circling inside an open ring.
        /// </summary>
        public static GameObject CreateAegisWardRig(Transform parent)
        {
            var root = new GameObject("AegisWardRig");
            root.transform.SetParent(parent, false);
            InkRing.Create(root.transform, "WardRing", InkRing.Kind.Ring, Inks.Gold, .06f, 1.35f);

            var orbit = new GameObject("ShieldOrbit").transform;
            orbit.SetParent(root.transform, false);
            orbit.localPosition = new Vector3(0f, 0.95f, 0f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI / 2f;
                CombatShapes.Symbol(orbit, $"Shield_{i}", Shield, .11f).localPosition = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.12f;
            }

            var spinner = root.AddComponent<OrbitSpinner>();
            spinner.Target = orbit;
            spinner.DegreesPerSecond = 135f;
            spinner.BobAmplitude = 0.07f;
            spinner.BobSpeed = 5f;
            return root;
        }

        /// <summary>
        /// Bandit's Smoke Bomb: puffs of iron and teal smoke turning around him.
        /// </summary>
        public static GameObject CreateShadowMistRig(Transform parent)
        {
            var root = new GameObject("ShadowMistRig");
            root.transform.SetParent(parent, false);
            var orbit = new GameObject("MistOrbit").transform;
            orbit.SetParent(root.transform, false);
            orbit.localPosition = new Vector3(0f, 0.75f, 0f);
            for (int i = 0; i < 6; i++)
            {
                float a = (i / 6f) * Mathf.PI * 2f;
                float r = 0.78f + (i % 2) * 0.22f;
                CombatShapes.Symbol(orbit, $"Puff_{i}", i % 2 == 0 ? Puff : SmallPuff, .12f).localPosition =
                    new Vector3(Mathf.Cos(a) * r, (i % 3 - 1) * 0.28f, Mathf.Sin(a) * r);
            }

            var spinner = root.AddComponent<OrbitSpinner>();
            spinner.Target = orbit;
            spinner.DegreesPerSecond = 210f;
            spinner.BobAmplitude = 0.10f;
            spinner.BobSpeed = 7f;
            return root;
        }

        /// <summary>
        /// Necromancer's Soul Blink: a line of violet darts from start to end so teleports are unmistakable.
        /// </summary>
        public static void SpawnSoulBlinkTether(Vector3 start, Vector3 end, float scale = 1f)
        {
            if (!Net.OnlineFx.Tether(start, end, scale)) return;
            var go = new GameObject("VFX_SoulBlinkTether");
            var fx = go.AddComponent<SoulBlinkTetherEffect>();
            fx.Init(start, end, scale);
        }

        /// <summary>
        /// Pyromancer's Cinder Nova: a ring of rising flames that runs out to the exact lethal blast radius.
        /// </summary>
        public static void SpawnCinderNovaBurst(Vector3 center, float radius)
        {
            if (!Net.OnlineFx.Nova(center, radius)) return;
            var go = new GameObject("VFX_CinderNova");
            go.transform.position = new Vector3(center.x, 0f, center.z);
            var fx = go.AddComponent<CinderNovaEffect>();
            fx.Init(radius);
        }

        /// <summary>
        /// Ground cursor for PC mouse aiming: four darts around the exact aim point, like the seals in the arena floors.
        /// </summary>
        public static GameObject CreateMouseReticle(Color accentColor)
        {
            var root = new GameObject("PC_AimReticle");
            var darts = CombatShapes.Symbol(root.transform, "ReticleDarts", Reticle, .11f, true, accentColor);
            darts.localPosition = Vector3.up * .06f;
            var spinner = root.AddComponent<OrbitSpinner>();
            spinner.Target = darts;
            spinner.DegreesPerSecond = 65f;
            return root;
        }

        internal static Transform CreateSoulDart(Transform parent, float scale) => CombatShapes.Symbol(parent, "SoulDart", SoulDart, .12f * scale, true);
    }

    public class OrbitSpinner : MonoBehaviour
    {
        public Transform Target;
        public float DegreesPerSecond = 120f;
        public float BobAmplitude;
        public float BobSpeed = 4f;

        private Vector3 _baseLocalPos;
        private bool _captured;
        private float _time, _shown;

        private void Update()
        {
            if (Target == null) return;
            if (!_captured)
            {
                _baseLocalPos = Target.localPosition;
                _captured = true;
            }

            _time += Time.unscaledDeltaTime;
            float step = Inks.Step(_time);
            Target.Rotate(0f, DegreesPerSecond * (step - _shown), 0f, Space.Self);
            _shown = step;
            if (BobAmplitude > 0.001f)
            {
                Target.localPosition = _baseLocalPos + Vector3.up * (Mathf.Sin(step * BobSpeed) * BobAmplitude);
            }
        }
    }

    public class SoulBlinkTetherEffect : MonoBehaviour
    {
        private readonly List<Transform> _darts = new List<Transform>();
        private float _elapsed;
        private const float Duration = 0.48f;

        public void Init(Vector3 start, Vector3 end, float scale)
        {
            Vector3 pA = new Vector3(start.x, 0.65f * scale, start.z);
            Vector3 pB = new Vector3(end.x, 0.65f * scale, end.z);
            Vector3 diff = pB - pA;
            int count = Mathf.Clamp(Mathf.RoundToInt(diff.magnitude / 0.85f), 0, 12);
            for (int i = 0; i < count; i++)
            {
                var dart = AbilityVisuals.CreateSoulDart(transform, scale);
                dart.SetPositionAndRotation(Vector3.Lerp(pA, pB, (i + 0.5f) / count), Quaternion.LookRotation(diff));
                _darts.Add(dart);
            }
            TransientRingPulse.Spawn(new Vector3(end.x, 0.08f, end.z), Inks.Violet, 0.4f * scale, 1.5f * scale, Duration);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            // They go out one after another, toward the arrival.
            int gone = Mathf.FloorToInt(Mathf.Clamp01(Inks.Step(_elapsed) / Duration * 1.5f - 0.5f) * _darts.Count);
            for (int i = 0; i < gone; i++) _darts[i].gameObject.SetActive(false);
            if (_elapsed >= Duration) Destroy(gameObject);
        }
    }

    public class CinderNovaEffect : MonoBehaviour
    {
        private FireVisual _fire;
        private InkRing _ring;
        private float _radius, _elapsed;

        public void Init(float radius)
        {
            _radius = Mathf.Max(1,radius);
            _ring = InkRing.Create(transform, "NovaRing", InkRing.Kind.Ring, Inks.Gold, .09f, .5f);
            _fire = FireVisual.Attach(transform,FireVisual.Kind.Nova,_radius);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed/.62f);
            // Runs with the flames, which end at the edge of the blast.
            _ring.SetRadius(_radius*(1-.78f*(1-t)*(1-t)));
            _ring.SetFade(Mathf.Clamp01(t*2-1));
            _fire.Progress(t);
            if (t>=1) Destroy(gameObject);
        }
    }
}
