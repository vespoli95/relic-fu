using System.Collections.Generic;
using RelicFu.Core;
using UnityEngine;

namespace RelicFu.Classes
{
    /// <summary>
    /// Procedural animated 3D VFX builders for every class's signature ability and PC aim feedback,
    /// so each ability has an unmistakable silhouette and clear gameplay readability.
    /// </summary>
    public static class AbilityVisuals
    {
        /// <summary>
        /// Templar's Aegis Ward: 4 orbiting golden kite-shields + glowing floor sigil ring + subtle barrier dome.
        /// </summary>
        public static GameObject CreateAegisWardRig(Transform parent)
        {
            var root = new GameObject("AegisWardRig");
            root.transform.SetParent(parent, false);

            Color gold = new Color(1.0f, 0.84f, 0.25f);
            Color warmWhite = new Color(1.0f, 0.96f, 0.72f);
            var shieldMat = VisualFactory.CreateLitMaterial(gold, 0.55f, 0.8f, gold * 0.85f);
            var trimMat = VisualFactory.CreateLitMaterial(warmWhite, 0.3f, 0.9f, warmWhite * 1.1f);
            var domeMat = VisualFactory.SharedTransparentMaterial(new Color(1.0f, 0.85f, 0.28f, 0.16f));
            var ringMat = VisualFactory.SharedTransparentMaterial(new Color(1.0f, 0.88f, 0.35f, 0.55f));

            // Ground golden sigil
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, root.transform, "WardSigilOuter", new Vector3(0f, 0.05f, 0f), new Vector3(2.35f, 0.03f, 2.35f), ringMat);

            // Subtle inner protective dome
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, root.transform, "WardDome", new Vector3(0f, 0.9f, 0f), Vector3.one * 2.0f, domeMat);

            // Orbiting ring of 4 sacred shields
            var orbit = new GameObject("ShieldOrbit").transform;
            orbit.SetParent(root.transform, false);
            orbit.localPosition = new Vector3(0f, 0.95f, 0f);

            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f;
                var holder = new GameObject($"ShieldHolder_{i}").transform;
                holder.SetParent(orbit, false);
                holder.localRotation = Quaternion.Euler(0f, angle, 0f);

                var plate = VisualFactory.CreatePrimitiveVisual(
                    PrimitiveType.Cube, holder, "ShieldPlate",
                    new Vector3(0f, 0f, 1.12f), new Vector3(0.58f, 0.82f, 0.08f), shieldMat);
                plate.transform.localRotation = Quaternion.Euler(-10f, 0f, 0f);

                // Cross crest on each shield
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, plate.transform, "CrestV", new Vector3(0f, 0f, 0.55f), new Vector3(0.18f, 0.72f, 0.45f), trimMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, plate.transform, "CrestH", new Vector3(0f, 0.14f, 0.55f), new Vector3(0.62f, 0.18f, 0.45f), trimMat);
            }

            var spinner = root.AddComponent<OrbitSpinner>();
            spinner.Target = orbit;
            spinner.DegreesPerSecond = 135f;
            spinner.BobAmplitude = 0.07f;
            spinner.BobSpeed = 5f;
            return root;
        }

        /// <summary>
        /// Bandit's Smoke Bomb: swirling translucent cyan-indigo mist wisps + misty ground halo.
        /// </summary>
        public static GameObject CreateShadowMistRig(Transform parent)
        {
            var root = new GameObject("ShadowMistRig");
            root.transform.SetParent(parent, false);

            var mistMat = VisualFactory.SharedTransparentMaterial(new Color(0.32f, 0.88f, 1.0f, 0.34f));
            var darkMistMat = VisualFactory.SharedTransparentMaterial(new Color(0.14f, 0.36f, 0.62f, 0.30f));

            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, root.transform, "MistFloor", new Vector3(0f, 0.05f, 0f), new Vector3(2.2f, 0.04f, 2.2f), darkMistMat);

            var orbit = new GameObject("MistOrbit").transform;
            orbit.SetParent(root.transform, false);
            orbit.localPosition = new Vector3(0f, 0.75f, 0f);

            for (int i = 0; i < 6; i++)
            {
                float a = (i / 6f) * Mathf.PI * 2f;
                float r = 0.78f + (i % 2) * 0.22f;
                float y = (i % 3 - 1) * 0.28f;
                var puff = VisualFactory.CreatePrimitiveVisual(
                    PrimitiveType.Sphere, orbit, $"MistWisp_{i}",
                    new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r),
                    new Vector3(0.46f, 0.30f, 0.46f),
                    i % 2 == 0 ? mistMat : darkMistMat);
                puff.transform.localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
            }

            var spinner = root.AddComponent<OrbitSpinner>();
            spinner.Target = orbit;
            spinner.DegreesPerSecond = 210f;
            spinner.BobAmplitude = 0.10f;
            spinner.BobSpeed = 7f;
            return root;
        }

        /// <summary>
        /// Necromancer's Soul Blink: glowing spectral ribbon connecting origin -> destination so teleports are unmistakable.
        /// </summary>
        public static void SpawnSoulBlinkTether(Vector3 start, Vector3 end, float scale = 1f)
        {
            if (!Net.OnlineFx.Tether(start, end, scale)) return;
            var go = new GameObject("VFX_SoulBlinkTether");
            var fx = go.AddComponent<SoulBlinkTetherEffect>();
            fx.Init(start, end, scale);
        }

        /// <summary>
        /// Pyromancer's Cinder Nova: dramatic multi-ring fire eruption with rising flame tongues around the exact lethal blast radius.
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
        /// Sleek ground cursor reticle for PC mouse aiming so the player always knows their exact aim target.
        /// </summary>
        public static GameObject CreateMouseReticle(Color accentColor)
        {
            var root = new GameObject("PC_AimReticle");
            var ringMat = VisualFactory.SharedTransparentMaterial(new Color(accentColor.r, accentColor.g, accentColor.b, 0.75f));
            var dotMat = VisualFactory.CreateLitMaterial(Color.white, 0.1f, 0.9f, accentColor * 1.4f);

            // Center glowing dot
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, root.transform, "CenterDot", new Vector3(0f, 0.06f, 0f), new Vector3(0.22f, 0.025f, 0.22f), dotMat);

            // 4 crosshair brackets around a ring
            var ticks = new GameObject("ReticleTicks").transform;
            ticks.SetParent(root.transform, false);
            ticks.localPosition = new Vector3(0f, 0.055f, 0f);

            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f;
                var arm = new GameObject($"Tick_{i}").transform;
                arm.SetParent(ticks, false);
                arm.localRotation = Quaternion.Euler(0f, a, 0f);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, arm, "Bar", new Vector3(0f, 0f, 0.44f), new Vector3(0.08f, 0.025f, 0.26f), ringMat);
            }

            var spinner = root.AddComponent<OrbitSpinner>();
            spinner.Target = ticks;
            spinner.DegreesPerSecond = 65f;
            return root;
        }
    }

    public class OrbitSpinner : MonoBehaviour
    {
        public Transform Target;
        public float DegreesPerSecond = 120f;
        public float BobAmplitude;
        public float BobSpeed = 4f;

        private Vector3 _baseLocalPos;
        private bool _captured;

        private void Update()
        {
            if (Target == null) return;
            if (!_captured)
            {
                _baseLocalPos = Target.localPosition;
                _captured = true;
            }

            Target.Rotate(0f, DegreesPerSecond * Time.unscaledDeltaTime, 0f, Space.Self);
            if (BobAmplitude > 0.001f)
            {
                Target.localPosition = _baseLocalPos + Vector3.up * (Mathf.Sin(Time.unscaledTime * BobSpeed) * BobAmplitude);
            }
        }
    }

    public class SoulBlinkTetherEffect : MonoBehaviour
    {
        private readonly List<Material> _mats = new List<Material>();
        private Transform _beam;
        private float _elapsed;
        private const float Duration = 0.48f;

        public void Init(Vector3 start, Vector3 end, float scale)
        {
            Vector3 pA = new Vector3(start.x, 0.65f * scale, start.z);
            Vector3 pB = new Vector3(end.x, 0.65f * scale, end.z);
            Vector3 diff = pB - pA;
            float dist = diff.magnitude;

            var beamMat = VisualFactory.CreateTransparentMaterial(new Color(0.68f, 0.34f, 1.0f, 0.82f));
            var coreMat = VisualFactory.CreateTransparentMaterial(new Color(0.88f, 0.72f, 1.0f, 0.90f));
            _mats.Add(beamMat);
            _mats.Add(coreMat);

            if (dist > 0.1f)
            {
                Vector3 mid = (pA + pB) * 0.5f;
                var beamObj = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, transform, "SoulBeam", mid, new Vector3(0.32f * scale, 0.14f * scale, dist), beamMat);
                beamObj.transform.rotation = Quaternion.LookRotation(diff.normalized, Vector3.up);
                _beam = beamObj.transform;

                var coreObj = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, beamObj.transform, "SoulBeamCore", Vector3.zero, new Vector3(0.45f, 0.55f, 1.0f), coreMat);
                coreObj.transform.localRotation = Quaternion.identity;

                // Floating wraith trail wisps along the blink line
                int wisps = Mathf.Clamp(Mathf.RoundToInt(dist * 1.1f), 3, 8);
                for (int i = 1; i < wisps; i++)
                {
                    float frac = i / (float)wisps;
                    Vector3 wp = Vector3.Lerp(pA, pB, frac) + new Vector3(Random.Range(-0.22f, 0.22f), Random.Range(-0.1f, 0.25f), Random.Range(-0.22f, 0.22f));
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, transform, $"Wisp_{i}", wp, Vector3.one * (0.28f * scale), coreMat);
                }
            }

            // Arrival rift pillar
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, transform, "ArrivalPillar", new Vector3(end.x, 0.9f * scale, end.z), new Vector3(1.1f * scale, 0.95f * scale, 1.1f * scale), beamMat);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / Duration);

            if (_beam != null)
            {
                Vector3 s = _beam.localScale;
                s.x = Mathf.Lerp(s.x, 0.02f, Time.deltaTime * 9f);
                _beam.localScale = s;
            }

            for (int i = 0; i < _mats.Count; i++)
            {
                if (_mats[i] == null) continue;
                Color c = _mats[i].color;
                c.a = Mathf.Lerp(0.85f, 0f, t);
                _mats[i].color = c;
                if (_mats[i].HasProperty("_BaseColor")) _mats[i].SetColor("_BaseColor", c);
            }

            if (_elapsed >= Duration)
            {
                for (int i = 0; i < _mats.Count; i++)
                {
                    if (_mats[i] != null) Destroy(_mats[i]);
                }
                Destroy(gameObject);
            }
        }
    }

    public class CinderNovaEffect : MonoBehaviour
    {
        private FireVisual _fire;
        private Transform _core, _dome;
        private Material _coreMat, _domeMat;
        private float _radius, _elapsed;

        public void Init(float radius)
        {
            _radius = Mathf.Max(1,radius);
            _coreMat = VisualFactory.CreateTransparentMaterial(new Color(1,.94f,.5f,.92f));
            _domeMat = VisualFactory.CreateTransparentMaterial(new Color(1,.62f,.14f,.42f));
            _core = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, transform, "NovaCore",
                Vector3.up*.55f, Vector3.one*.9f, _coreMat).transform;
            _dome = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, transform, "NovaBlastDome",
                Vector3.up*.25f, Vector3.one, _domeMat).transform;
            _fire = FireVisual.Attach(transform,FireVisual.Kind.Nova,_radius);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed/.62f);
            float ease = 1-(1-t)*(1-t);
            float c = Mathf.Lerp(.9f,_radius*1.25f,ease)*(1-t*.55f);
            float d = Mathf.Lerp(.8f,_radius*2,ease);
            _core.localScale = new Vector3(c,c*.72f,c);
            _dome.localScale = new Vector3(d,d*.48f,d);
            _fire.Progress(t);
            _coreMat.color = new Color(1,.94f,.5f,.92f*(1-t*t));
            _domeMat.color = new Color(1,.62f,.14f,.42f*(1-t*t));
            if (t>=1) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            Destroy(_coreMat);
            Destroy(_domeMat);
        }
    }
}
