using System.Collections.Generic;
using RelicFu.Combat;
using RelicFu.Core;
using UnityEngine;

namespace RelicFu.Combat
{
    public enum HazardType
    {
        BrambleSnare,
        FireEmber,
        WraithDecoy
    }

    /// <summary>
    /// Persistent arena effects spawned by class abilities (Druid thorns, Pyromancer embers, Necromancer wraith decoys).
    /// </summary>
    public class HazardZone : MonoBehaviour
    {
        private static readonly List<HazardZone> _activeZones = new List<HazardZone>();

        private HazardType _type;
        private FighterController _owner;
        private float _radius;
        private float _duration;
        private float _power;
        private float _elapsed;
        private Transform _animRoot;
        private FireVisual _fire;
        private bool _puppet; // Online: the host decides when it hurts and when it goes.
        private static int _spawned;
        private int _id;

        // See CombatShapes.Symbol for the letters.
        private static readonly string[] Thorn = { "..O.", ".OO.", ".OOL", "LOO.", ".OOL", "OOO.", "OOOO" };
        private static readonly string[] Vine = { ".E..", "EGE.", ".EL.", ".LL.", "LL..", ".LL.", ".LLL" };
        private static readonly string[] Wraith = {
            "...VVV.....",
            "..VVVVV..NN",
            ".VV###VVN.O",
            ".V#W#W#V..O",
            ".VV###VV..O",
            "VVVVVVVVVVO",
            "VV#VVV#VVVO",
            ".V#VVV#V..O",
            ".VVVVVVV..O",
            ".VV#VV#V..O",
            "VV.VV.VV..O",
            "V..V...V..." };

        internal static void Capture(List<Net.ThingFrame> into)
        {
            foreach (var zone in _activeZones)
                if (zone != null)
                    into.Add(new Net.ThingFrame {
                        Id = zone._id, Kind = (int)zone._type, Owner = zone._owner != null ? zone._owner.SlotIndex : -1,
                        Position = zone.transform.position, Radius = zone._radius, Duration = zone._duration, Elapsed = zone._elapsed
                    });
        }

        internal static HazardZone SpawnPuppet(Net.ThingFrame thing, FighterController owner)
        {
            float duration = Mathf.Max(.2f, thing.Duration);
            var zone = thing.Kind == (int)HazardType.WraithDecoy ? SpawnWraithDecoy(thing.Position, owner, duration)
                : thing.Kind == (int)HazardType.FireEmber ? SpawnFireEmber(thing.Position, owner, thing.Radius, duration)
                : SpawnBrambleSnare(thing.Position, owner, thing.Radius, duration, 1);
            zone._puppet = true;
            zone._elapsed = thing.Elapsed;
            return zone;
        }

        public static void ClearAll()
        {
            for (int i = _activeZones.Count - 1; i >= 0; i--)
            {
                if (_activeZones[i] != null) Destroy(_activeZones[i].gameObject);
            }
            _activeZones.Clear();
        }

        public static HazardZone SpawnBrambleSnare(Vector3 pos, FighterController owner, float radius, float duration, float slowFactor)
        {
            var go = new GameObject("Hazard_BrambleSnare");
            go.transform.position = new Vector3(pos.x, 0.04f, pos.z);

            InkRing.Create(go.transform, "Danger", InkRing.Kind.Danger, Inks.Danger, .02f, radius);

            var animRoot = new GameObject("BriarCrown").transform;
            animRoot.SetParent(go.transform, false);
            animRoot.localScale = new Vector3(1f, 0.05f, 1f);
            const int thorns = 14;
            for (int i = 0; i < thorns; i++)
            {
                float a = (i / (float)thorns) * Mathf.PI * 2f;
                float r = radius * (i % 2 == 0 ? 0.86f : 0.6f);
                CombatShapes.Symbol(animRoot, $"BriarThorn_{i}", i % 2 == 0 ? Thorn : Vine, .11f).localPosition =
                    new Vector3(Mathf.Cos(a) * r, 0.4f, Mathf.Sin(a) * r);
            }

            var zone = go.AddComponent<HazardZone>();
            zone._animRoot = animRoot;
            zone.Init(HazardType.BrambleSnare, owner, radius, duration, slowFactor);
            return zone;
        }

        public static HazardZone SpawnFireEmber(Vector3 pos, FighterController owner, float radius, float duration)
        {
            var go = new GameObject("Hazard_FireEmber");
            go.transform.position = new Vector3(pos.x, 0.05f, pos.z);

            var zone = go.AddComponent<HazardZone>();
            zone._fire = FireVisual.Attach(go.transform, FireVisual.Kind.Pool, radius);
            zone.Init(HazardType.FireEmber, owner, radius, duration, 1f);
            return zone;
        }

        public static HazardZone SpawnWraithDecoy(Vector3 pos, FighterController owner, float duration)
        {
            var go = new GameObject("Hazard_WraithDecoy");
            go.transform.position = new Vector3(pos.x, 0f, pos.z);

            float scale = owner != null ? owner.FighterScale : 1f;
            var spirit = new GameObject("WraithSpirit").transform;
            spirit.SetParent(go.transform, false);
            CombatShapes.Symbol(spirit, "Wraith", Wraith, .13f * scale).localPosition = Vector3.up * (.95f * scale);

            if (owner != null)
            {
                go.transform.rotation = owner.transform.rotation;
            }

            var zone = go.AddComponent<HazardZone>();
            zone._animRoot = spirit;
            zone.Init(HazardType.WraithDecoy, owner, 2.8f, duration, 2f);
            InkRing.Create(go.transform, "Danger", InkRing.Kind.Danger, Inks.Danger, .06f, zone._radius);
            return zone;
        }

        private void Init(HazardType type, FighterController owner, float radius, float duration, float power)
        {
            _type = type;
            _owner = owner;
            _radius = radius;
            _duration = Mathf.Max(0.2f, duration);
            _power = power;
            _id = _spawned = (_spawned + 1) & 0xffff;
            _activeZones.Add(this);
        }

        private void Update()
        {
            if (MatchManager.Instance == null || !MatchManager.Instance.IsGameplayActive) return;
            _elapsed += Time.deltaTime;
            if (_type == HazardType.WraithDecoy)
            {
                float fuse = _elapsed / Mathf.Max(.01f, _duration);
                _animRoot.localPosition = Vector3.up * (Mathf.Sin(Inks.Step(_elapsed) * (6 + fuse * 14)) * .16f);
                if (_puppet || (fuse < 1 && (_elapsed < .3f || !EnemyNearby()))) return;
                VisualFactory.SpawnRingPulse(transform.position, new Color(.76f, .38f, 1), .3f, _radius, .34f);
                VisualFactory.SpawnBurst(transform.position, Inks.Violet, 18, 8, .36f, .24f);
                Classes.ClassAbilityRunner.Blast(_owner, transform.position, _radius, 2, "Wraith Bomb", 5);
                Destroy(gameObject);
                return;
            }
            if (_elapsed >= _duration && !_puppet)
            {
                Destroy(gameObject);
                return;
            }

            if (_type == HazardType.BrambleSnare && _animRoot != null)
            {
                float sprout = Mathf.Clamp01(_elapsed / 0.22f);
                float ease = 1f - (1f - sprout) * (1f - sprout);
                float shrinkOut = _elapsed > (_duration - 0.35f) ? Mathf.Clamp01((_duration - _elapsed) / 0.35f) : 1f;
                _animRoot.localScale = new Vector3(1f, Mathf.Max(0.05f, ease * shrinkOut), 1f);
            }
            else if (_type == HazardType.FireEmber)
            {
                _fire.Progress(1 - (_duration - _elapsed) / .3f);
            }

            if (_puppet) return;
            var fighters = MatchManager.Instance?.Fighters;
            if (fighters == null) return;

            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive || f == _owner) continue;
                if (_owner != null && _owner.IsProtectedAlly(f)) continue;

                Vector3 diff = f.transform.position - transform.position;
                diff.y = 0f;
                if (diff.magnitude <= _radius)
                {
                    if (_type == HazardType.BrambleSnare)
                    {
                        f.ApplySlow(_power, 0.25f);
                    }
                    else if (_type == HazardType.FireEmber)
                    {
                        f.ReceiveHit(_owner, diff.normalized, 1, "Cinder Ember");
                    }
                }
            }
        }

        private bool EnemyNearby()
        {
            foreach (var fighter in MatchManager.Instance.Fighters)
            {
                if (!fighter.IsAlive || fighter == _owner || _owner.IsProtectedAlly(fighter)) continue;
                var delta = fighter.transform.position - transform.position;
                if (delta.x * delta.x + delta.z * delta.z <= 2.15f * 2.15f) return true;
            }
            return false;
        }

        private void OnDestroy()
        {
            _activeZones.Remove(this);
        }
    }
}
