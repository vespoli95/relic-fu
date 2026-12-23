using System.Collections.Generic;
using RelicFu.Classes;
using RelicFu.Combat;
using RelicFu.Core;
using RelicFu.UI;
using UnityEngine;

namespace RelicFu.Arena
{
    public sealed class ArenaRune : MonoBehaviour
    {
        private ArenaThemeBlueprint _arena;
        private float _radius, _remaining;
        private Transform _gem, _disc;
        private Material _paint;
        private readonly HashSet<CombatProjectile> _crossed = new();

        public static void Create(Transform parent, Vector3 center, ArenaThemeBlueprint bp, float radius, int index)
        {
            var root = new GameObject(bp.Rune + " seal");
            root.transform.SetParent(parent, false);
            root.transform.position = center + Vector3.up * .062f;
            var rune = root.AddComponent<ArenaRune>();
            rune._arena = bp;
            rune._radius = radius;
            rune._remaining = bp.Hazard ? 3 + index * 1.15f : 0;
            rune._paint = new Material(VisualFactory.CreateLitMaterial(bp.RuneColor, .1f, .6f, bp.RuneColor * .23f));
            rune._disc = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, root.transform,
                "Outer ring", Vector3.zero, new Vector3(2 * radius, .015f, 2 * radius), rune._paint).transform;
            VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, rune._disc,
                "Inner ring", Vector3.up, new Vector3(.87f, 1, .87f), VisualFactory.CreateLitMaterial(new Color(.14f,.12f,.2f)));
            rune._gem = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, root.transform,
                "Crystal", Vector3.up, Vector3.one * .46f, rune._paint).transform;
        }

        private void OnDestroy() => Destroy(_paint);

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
            bool warn = _arena.Hazard && _remaining < 1.35f;
            _gem.gameObject.SetActive(!_arena.Hazard && _remaining <= 0);
            _gem.localPosition = Vector3.up * (.69f + Mathf.Sin(Time.time * 3 + transform.position.x) * .15f);
            _gem.localRotation = Quaternion.Euler(45, Time.time * 140, 45);
            Color color = _arena.RuneColor;
            _paint.color = warn ? (Mathf.Sin(Time.time * 13) > 0 ? Color.red : Color.white)
                : _remaining > 0 ? color * .15f : color;
            float span = 2 * _radius * (warn ? 1 - .65f * _remaining / 1.35f : 1);
            _disc.localScale = new Vector3(span, .015f, span);
            if (!active) return;

            string kind = _arena.Rune;
            if (kind == "time" || kind == "tide")
            {
                foreach (var shot in CombatProjectile.AllActive)
                {
                    if (shot == null || !InRange(shot.transform.position) || !_crossed.Add(shot)) continue;
                    shot.BoostSpeed(kind == "time" ? .65f : 1.45f);
                    VisualFactory.SpawnBurst(shot.transform.position, color, 5, 3, .2f, .12f);
                }
            }
            if (_remaining > 0) return;
            if (_arena.Hazard)
            {
                _remaining = kind == "storm" ? 5.75f : 5;
                VisualFactory.SpawnRingPulse(transform.position, color, .15f, _radius, .33f);
                VisualFactory.SpawnBurst(transform.position, color, 14, 7, .4f, .24f);
                SoundFX.Play(SfxType.Clash, .35f);
            }
            foreach (var fighter in match.Fighters)
            {
                var pos = fighter.transform.position;
                if (!fighter.IsAlive || fighter.IsAirborne || fighter.IsSwimming || pos.y > .35f || !InRange(pos)) continue;
                if (_arena.Hazard)
                {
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
                    continue;
                }

                string label;
                switch (kind)
                {
                    case "sun":
                        fighter.GrantAegisWard(2.2f);
                        fighter.GrantHaste(2.2f, 1.32f);
                        label = "SUN GUARD";
                        break;
                    case "tide":
                        fighter.LaunchFromRune();
                        label = "HIGH TIDE";
                        break;
                    case "arcane":
                    case "time":
                        if (fighter.AbilityCooldownSecondsRemaining <= 0) continue;
                        fighter.Recharge(kind == "time" ? .5f : 1);
                        label = kind == "time" ? "HALF TIME" : "ABILITY READY";
                        break;
                    case "bloom":
                        if (fighter.CurrentHealth >= fighter.MaxHealth) continue;
                        fighter.Heal();
                        label = "+1 HEART";
                        break;
                    case "thorn":
                        bool caught = false;
                        foreach (var rival in match.Fighters)
                        {
                            if (rival == fighter || !rival.IsAlive || fighter.IsProtectedAlly(rival) || rival.IsInvulnerable ||
                                (rival.transform.position - transform.position).sqrMagnitude > 36 ||
                                ClassAbilityRunner.IsBlocked(pos, rival.transform.position, fighter.FighterScale)) continue;
                            caught = true;
                            rival.ApplySlow(.32f, 1.65f);
                        }
                        if (!caught) continue;
                        VisualFactory.SpawnRingPulse(transform.position, color, .4f, 6, .35f);
                        label = "BRAMBLE SNARE";
                        break;
                    default: continue;
                }
                _remaining = kind == "tide" ? 2.5f : kind == "bloom" ? 14 : 8;
                VisualFactory.SpawnBurst(pos, color, 10, 6, .35f, .16f);
                FloatingTextOverlay.Spawn(pos, label, color, .85f);
                SoundFX.Play(SfxType.ShrinePickup, .65f);
                break;
            }
        }
    }
}
