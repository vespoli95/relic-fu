using RelicRumble.Config;
using System.Collections.Generic;
using RelicRumble.Combat;
using RelicRumble.Core;
using UnityEngine;

namespace RelicRumble.Arena
{
    /// <summary>A seal that erupts every few seconds and hurts or slows whoever stands on it. Only relics help a fighter.</summary>
    public sealed class ArenaRune : MonoBehaviour
    {
        private ArenaThemeBlueprint _arena;
        private float _radius, _remaining;
        private Transform _disc;
        private Material _paint;

        // In the order the arena places them, which is the same on every PC.
        private static readonly List<ArenaRune> Placed = new();
        private void OnEnable() => Placed.Add(this);
        private void OnDisable() => Placed.Remove(this);

        internal static bool IsNear(Vector3 spot, float distance) =>
            Placed.Exists(rune => rune != null && (rune.transform.position - spot).sqrMagnitude < distance * distance);

        internal static void Capture(List<float> into)
        {
            foreach (var rune in Placed) into.Add(rune._remaining);
        }

        /// <summary>Online guests copy the host's timers. A timer jumps back up when its seal erupts.</summary>
        internal static void Follow(List<float> remaining)
        {
            for (int i = 0; i < Placed.Count && i < remaining.Count; i++)
            {
                var rune = Placed[i];
                if (remaining[i] > rune._remaining + 1) rune.StartCoroutine(rune.Erupt());
                rune._remaining = remaining[i];
            }
        }

        public static void Create(Transform parent, Vector3 center, ArenaThemeBlueprint bp, float radius, int index)
        {
            var root = new GameObject(bp.Rune + " seal");
            root.transform.SetParent(parent, false);
            root.transform.position = center + Vector3.up * .062f;
            var rune = root.AddComponent<ArenaRune>();
            rune._arena = bp;
            rune._radius = radius;
            rune._remaining = 3 + index * 1.15f;
            rune._paint = CombatShapes.Ink(bp.RuneColor.linear);
            rune._disc = CombatShapes.Ring(root.transform, "Seal", 0, .88f, 1, rune._paint, 40);
            rune._crystalPaint = CombatShapes.Ink(bp.RuneColor.linear);
        }

        private Material _crystalPaint;
        private Transform[] _shards;
        private void OnDestroy()
        {
            Destroy(_paint);
            Destroy(_crystalPaint);
        }

        private System.Collections.IEnumerator Erupt()
        {
            bool bolt = _arena.Rune == "storm", dust = _arena.Rune == "sand";
            if (_shards == null)
            {
                _shards = new Transform[bolt ? 6 : 12];
                for (int i=0; i<_shards.Length; i++) _shards[i] = CombatShapes.Diamond(transform, _crystalPaint);
            }
            foreach (var shard in _shards) shard.gameObject.SetActive(true);
            bool calm = PersonalSettings.Current.reducedFlashing;
            float width = Mathf.Min(.26f,_radius*.2f), boltWidth = calm ? .1f : .23f;
            for (float t=0; t<1; t+=Time.deltaTime*(bolt && !calm ? 3.6f : 2.3f))
            {
                float h = Mathf.Sin(Mathf.PI*t);
                for (int i=0; i<_shards.Length; i++)
                {
                    var shard = _shards[i];
                    bool odd = i%2 != 0;
                    if (bolt)
                    {
                        shard.localPosition = new Vector3(.25f,i*1.28f+.64f,0);
                        shard.localRotation = Quaternion.Euler(0,0,(odd ? 1 : -1)*.39f*Mathf.Rad2Deg);
                        shard.localScale = new Vector3(boltWidth*h,.97f,(boltWidth+.01f)*h);
                    }
                    else
                    {
                        float a = i*Mathf.PI/6 + (dust ? t*4 : .04f);
                        float r = _radius*(dust ? .93f*(1-t) : odd ? .79f : .44f);
                        shard.localPosition = new Vector3(Mathf.Cos(a)*r,dust ? t*1.4f : .18f,-Mathf.Sin(a)*r);
                        shard.localScale = new Vector3(width,h*(dust ? .64f : _arena.Rune=="lava" ? 2.9f : 1.43f),width);
                    }
                }
                yield return null;
            }
            foreach (var shard in _shards) shard.gameObject.SetActive(false);
        }

        private bool InRange(Vector3 p)
        {
            var offset = p - transform.position;
            return offset.x * offset.x + offset.z * offset.z <= _radius * _radius;
        }

        private void Update()
        {
            var match = MatchManager.Instance;
            bool active = match != null && match.IsGameplayActive;
            if (active) _remaining = Mathf.Max(0, _remaining - Time.deltaTime);
            bool warn = _remaining < 1.35f;
            _paint.color = warn ? ((Color)(PersonalSettings.Current.reducedFlashing || Mathf.Sin(Time.time * 13) > 0 ? new Color32(255,56,34,255) : new Color32(255,246,206,255))).linear
                : ((Color)new Color32(37,32,56,255)).linear;
            float span = _radius * (warn ? 1 - .65f * _remaining / 1.35f : 1);
            _disc.localScale = Vector3.one * span;
            if (!active || Net.OnlineRoom.IsWatching) return;

            if (_remaining > 0) return;
            string kind = _arena.Rune;
            _remaining = kind == "storm" ? 5.75f : 5;
            StartCoroutine(Erupt());
            SoundFX.Play(SfxType.Clash, .35f);
            foreach (var fighter in match.Fighters)
            {
                var pos = fighter.transform.position;
                if (!fighter.IsAlive || fighter.IsAirborne || fighter.IsSwimming || pos.y > .35f || !InRange(pos)) continue;
                if (fighter.IsDashing || fighter.IsInvulnerable) continue;
                Vector3 dir = pos - transform.position;
                dir.y = 0;
                if (kind == "frost") fighter.ApplySlow(.34f, 1.6f);
                else if (kind == "sand")
                {
                    fighter.ApplyKnockback(dir.normalized * -12);
                    fighter.ApplySlow(.45f, 1);
                }
                else fighter.ReceiveHit(null, dir.normalized, 1, kind == "lava" ? "Furnace vent" : "Lightning");
            }
        }
    }
}
