using RelicFu.Config;
using RelicFu.Core;
using UnityEngine;

namespace RelicFu.Classes
{
    // Parent to the defeated fighter so a new round clears any surviving props.
    public sealed class DefeatEffect : MonoBehaviour
    {
        private Transform _prop;
        private Vector3 _velocity, _spin;
        private ClassId _id;
        private float _time;

        public static void Spawn(Transform fighter, ClassDefinition hero, float scale)
        {
            var root = new GameObject(hero.Id + " defeat");
            root.transform.SetParent(fighter, false);
            root.transform.localScale = Vector3.one * scale;
            root.AddComponent<DefeatEffect>().Build(hero);
        }

        private void Build(ClassDefinition hero)
        {
            _id = hero.Id;
            _prop = new GameObject("Relic").transform;
            _prop.SetParent(transform, false);
            _prop.localPosition = Vector3.up * 1.1f;
            _velocity = new Vector3(Random.Range(-2.5f, 2.5f), 5.8f, -1.9f);
            _spin = new Vector3(260f, 150f, 80f);
            var glow = VisualFactory.CreateLitMaterial(hero.AccentColor, .24f, .75f, hero.AccentColor);
            var baseMat = VisualFactory.CreateLitMaterial(hero.PrimaryColor);
            void Part(PrimitiveType shape, Vector3 center, Vector3 size, Material paint)
            {
                VisualFactory.CreatePrimitiveVisual(shape, _prop, "Fragment", center, size, paint);
            }
            switch (_id)
            {
                case ClassId.Templar:
                    Part(PrimitiveType.Cylinder, Vector3.zero, new Vector3(.67f,.32f,.68f), baseMat);
                    Part(PrimitiveType.Cube, Vector3.forward * .34f, new Vector3(.53f,.08f,.06f), glow);
                    Part(PrimitiveType.Cube, Vector3.up * .41f, new Vector3(.14f,.32f,.5f), glow);
                    break;
                case ClassId.Ranger:
                    for (int i = 0; i < 6; i++)
                    {
                        var arrow = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _prop, "Arrow",
                            Vector3.zero, new Vector3(.055f, 1.45f, .055f), baseMat);
                        arrow.transform.localRotation = Quaternion.Euler(i * 11, 0, i * 23);
                        VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, arrow.transform, "Fletching",
                            Vector3.up * .42f, new Vector3(2,.15f,2), glow);
                    }
                    break;
                case ClassId.Necromancer:
                    Part(PrimitiveType.Sphere, Vector3.zero, Vector3.one * .62f, glow);
                    for (int i = -1; i <= 1; i++)
                        Part(PrimitiveType.Capsule, new Vector3(i * .16f, -.28f, 0), new Vector3(.15f,.36f,.15f), glow);
                    break;
                case ClassId.Pyromancer:
                    AbilityVisuals.SpawnCinderNovaBurst(transform.position, 1.85f);
                    Part(PrimitiveType.Cylinder, Vector3.zero, new Vector3(1.18f,.05f,1.18f), baseMat);
                    Part(PrimitiveType.Cylinder, Vector3.up * .16f, new Vector3(.65f,.14f,.65f), glow);
                    Part(PrimitiveType.Cylinder, Vector3.up * .42f, new Vector3(.42f,.16f,.42f), baseMat);
                    _spin = new Vector3(30, 180, 45);
                    break;
                case ClassId.Bandit:
                    for (int i = -1; i <= 1; i += 2)
                    {
                        var blade = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _prop, "Dagger",
                            Vector3.right * i * .17f, new Vector3(.1f,.84f,.06f), glow);
                        blade.transform.localRotation = Quaternion.Euler(0, 0, 35 * i);
                    }
                    break;
                default:
                    Part(PrimitiveType.Cylinder, Vector3.zero, Vector3.one, glow);
                    VisualFactory.SpawnBurst(transform.position + Vector3.up, hero.AccentColor, 9, 6f, .62f, .14f);
                    break;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _time += dt;
            if (_time > 2.2f) { Destroy(gameObject); return; }
            float fade = Mathf.Clamp01((2.2f - _time) * 3);
            if (_id == ClassId.Warlord || _id == ClassId.Witch || _id == ClassId.Priest)
            {
                float t = Mathf.Clamp01(_time / .85f);
                _prop.localPosition = Vector3.up * (3.5f * t);
                _prop.localScale = new Vector3(1 - t, 3.5f * t, 1 - t);
                if (t == 1f) Destroy(gameObject);
                return;
            }
            if (_id == ClassId.Necromancer)
                _prop.localPosition = new Vector3(Mathf.Sin(8 * _time) * .5f, 1 + 3 * _time, Mathf.Cos(8 * _time) * .5f);
            else
            {
                _velocity.y -= 18 * dt;
                Vector3 next = _prop.localPosition + _velocity * dt;
                if (next.y < .28f)
                {
                    next.y = .28f;
                    _velocity = new Vector3(_velocity.x * .65f, -_velocity.y * .38f, _velocity.z * .65f);
                    _spin *= .55f;
                }
                _prop.localPosition = next;
            }
            _prop.Rotate(_spin * dt);
            _prop.localScale = Vector3.one * fade;
        }
    }
}
