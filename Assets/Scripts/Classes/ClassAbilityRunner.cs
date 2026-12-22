using RelicFu.Arena;
using RelicFu.Combat;
using RelicFu.Config;
using RelicFu.Core;
using RelicFu.UI;
using UnityEngine;

namespace RelicFu.Classes
{
    /// <summary>
    /// Executes each class's distinct signature ability:
    /// - Templar: Aegis Ward (4 orbiting golden shields blocking 1 hit & reflecting projectiles)
    /// - Ranger: Hunter's Volley (wide 3-arrow fan volley)
    /// - Necromancer: Soul Blink (cursor-targeted teleport through pillars/moats + Wraith Decoy)
    /// - Pyromancer: Cinder Nova (blazing 2-dmg AoE eruption + scattered burning ember pools)
    /// - Bandit: Smoke Bomb (slow, haste and stealth ambush)
    /// - Witch: Winter Hex (pull and slow)
    /// - Priest: Holy Volley (seven bolts and haste)
    /// </summary>
    public class ClassAbilityRunner : MonoBehaviour
    {
        private FighterController _fighter;

        public void Initialize(FighterController fighter)
        {
            _fighter = fighter;
        }

        public bool TryActivate()
        {
            if (_fighter == null || !_fighter.IsAlive) return false;
            var tuning = _fighter.Tuning;

            switch (_fighter.ClassDef.Id)
            {
                case ClassId.Templar:
                    SoundFX.Play(SfxType.AbilityTemplar, 0.85f);
                    ActivateAegisWard(tuning);
                    return true;
                case ClassId.Ranger:
                    SoundFX.Play(SfxType.AbilityRanger, 0.90f);
                    ActivateHuntersVolley(tuning);
                    return true;
                case ClassId.Necromancer:
                    SoundFX.Play(SfxType.AbilityNecromancer, 0.85f);
                    ActivateSoulBlink(tuning);
                    return true;
                case ClassId.Pyromancer:
                    SoundFX.Play(SfxType.AbilityPyromancer, 0.90f);
                    ActivateCinderNova(tuning);
                    return true;
                case ClassId.Witch:
                    SoundFX.Play(SfxType.AbilityNecromancer, 0.84f);
                    ActivateWinterHex(tuning);
                    return true;
                case ClassId.Priest:
                    SoundFX.Play(SfxType.AbilityTemplar, 0.84f);
                    ActivateHolyVolley(tuning);
                    return true;
                case ClassId.Bandit:
                    SoundFX.Play(SfxType.AbilityBandit, 0.85f);
                    ActivateSmokeBomb(tuning);
                    return true;
                default:
                    return false;
            }
        }

        private void ActivateAegisWard(ClassTuning tuning)
        {
            _fighter.GrantAegisWard(tuning.abilityDuration);
            FloatingTextOverlay.Spawn(_fighter.transform.position, "AEGIS WARD!", _fighter.ClassDef.AccentColor, 0.85f);
            VisualFactory.SpawnRingPulse(_fighter.transform.position, new Color(1f, 0.85f, 0.25f, 0.85f), 0.4f, tuning.abilityRadius, 0.35f);
            VisualFactory.SpawnBurst(_fighter.transform.position + Vector3.up * (0.9f * _fighter.FighterScale), new Color(1f, 0.85f, 0.25f), 10, 6f, 0.28f, 0.16f);

            var projs = CombatProjectile.AllActive;
            for (int i = projs.Count - 1; i >= 0; i--)
            {
                var p = projs[i];
                if (p == null || p.LethalAttacker == _fighter) continue;
                if (p.LethalAttacker != null && _fighter.IsProtectedAlly(p.LethalAttacker)) continue;

                float dist = Vector3.Distance(_fighter.transform.position, p.transform.position);
                if (dist <= tuning.abilityRadius)
                {
                    Vector3 away = (p.transform.position - _fighter.transform.position).normalized;
                    p.Deflect(_fighter, away, tuning.abilityPower);
                }
            }
        }

        private void ActivateHuntersVolley(ClassTuning tuning)
        {
            _fighter.BreakStealth();
            var cCfg = ConfigManager.Current.combat;
            float speed = Mathf.Lerp(cCfg.arrowMinSpeed, cCfg.arrowMaxSpeed, 0.72f);
            float range = Mathf.Max(tuning.abilityRadius, cCfg.arrowRange * 0.9f);
            Vector3 origin = _fighter.MuzzleWorldPosition;
            Vector3 fwd = _fighter.FacingDirection;

            float[] spreadAngles = { -15f, 0f, 15f };
            for (int i = 0; i < spreadAngles.Length; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, spreadAngles[i], 0f) * fwd;
                CombatProjectile.Spawn(_fighter, ProjectileKind.Arrow, origin, dir, speed, range, 1, "Hunter's Volley");
            }

            FloatingTextOverlay.Spawn(_fighter.transform.position, "HUNTER'S VOLLEY!", _fighter.ClassDef.AccentColor, 0.85f);
            VisualFactory.SpawnBurst(origin, _fighter.ClassDef.AccentColor, 10, 6.5f, 0.24f, 0.14f);
            VisualFactory.SpawnRingPulse(_fighter.transform.position + fwd * 0.6f, new Color(0.52f, 0.96f, 0.42f, 0.7f), 0.3f, 2.1f, 0.25f);
        }

        private void ActivateSoulBlink(ClassTuning tuning)
        {
            Vector3 origin = _fighter.transform.position;
            HazardZone.SpawnWraithDecoy(origin, _fighter, tuning.abilityDuration);
            VisualFactory.SpawnBurst(origin + Vector3.up * (0.8f * _fighter.FighterScale), new Color(0.65f, 0.35f, 1f), 10, 6f, 0.3f, 0.16f);

            Vector3 target;
            if (_fighter.HasCursorTarget)
            {
                Vector3 toCursor = _fighter.CursorTargetWorldPos - origin;
                toCursor.y = 0f;
                float dist = Mathf.Min(toCursor.magnitude, tuning.abilityRadius);
                Vector3 dir = toCursor.sqrMagnitude > 0.04f ? toCursor.normalized : _fighter.FacingDirection;
                target = origin + dir * Mathf.Max(1.4f, dist);
            }
            else
            {
                target = origin + _fighter.FacingDirection * tuning.abilityRadius;
            }

            target = ArenaBuilder.ClampToSafeArenaPoint(target);
            _fighter.TeleportTo(target);

            AbilityVisuals.SpawnSoulBlinkTether(origin, target, _fighter.FighterScale);
            FloatingTextOverlay.Spawn(target, "SOUL BLINK!", _fighter.ClassDef.AccentColor, 0.85f);
            VisualFactory.SpawnBurst(target + Vector3.up * (0.8f * _fighter.FighterScale), new Color(0.75f, 0.45f, 1f), 12, 7f, 0.32f, 0.18f);
            VisualFactory.SpawnRingPulse(target, new Color(0.65f, 0.35f, 1f, 0.8f), 0.2f, 2.0f, 0.28f);
        }

        private void ActivateCinderNova(ClassTuning tuning)
        {
            Vector3 center = _fighter.transform.position;

            FloatingTextOverlay.Spawn(center, "CINDER NOVA!", _fighter.ClassDef.AccentColor, 0.9f);
            AbilityVisuals.SpawnCinderNovaBurst(center, tuning.abilityRadius);
            VisualFactory.SpawnRingPulse(center, new Color(1f, 0.55f, 0.12f, 0.9f), 0.4f, tuning.abilityRadius, 0.38f);
            VisualFactory.SpawnBurst(center + Vector3.up * 0.7f, new Color(1f, 0.55f, 0.12f), 16, 9f, 0.36f, 0.20f);
            CameraRig.Instance?.AddShake(0.65f, 0.14f);

            // Scatter 5 burning ember pools around the nova ring
            for (int i = 0; i < 5; i++)
            {
                float a = (i / 5f) * Mathf.PI * 2f;
                Vector3 emberPos = ArenaBuilder.ClampToSafeArenaPoint(center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (tuning.abilityRadius * 0.72f));
                HazardZone.SpawnFireEmber(emberPos, _fighter, 1.15f, tuning.abilityDuration);
            }

            var fighters = MatchManager.Instance?.Fighters;
            if (fighters != null)
            {
                for (int i = 0; i < fighters.Count; i++)
                {
                    var other = fighters[i];
                    if (other == null || other == _fighter || !other.IsAlive || _fighter.IsProtectedAlly(other)) continue;
                    Vector3 diff = other.transform.position - center;
                    diff.y = 0f;
                    if (diff.magnitude <= tuning.abilityRadius)
                    {
                        other.ReceiveHit(_fighter, diff.normalized, 2, "Cinder Nova");
                    }
                }
            }
        }

        // Obstacles use layer 0. Elevated platforms use the arena's separate sweep.
        public static bool IsBlocked(Vector3 start, Vector3 end, float scale)
        {
            Vector3 height = Vector3.up * (.85f * scale);
            start += height;
            end += height;
            return Physics.Linecast(start, end, 1 << 0, QueryTriggerInteraction.Ignore) ||
                (ArenaBuilder.Instance != null && ArenaBuilder.Instance.SweepElevatedWalls(start, end, 0f, start.y, out _));
        }

        private void ActivateHolyVolley(ClassTuning tuning)
        {
            var origin = _fighter.MuzzleWorldPosition;
            var color = _fighter.ClassDef.AccentColor;
            _fighter.GrantHaste(tuning.abilityDuration);
            FloatingTextOverlay.Spawn(transform.position, tuning.abilityName.ToUpper(), color, .85f);
            VisualFactory.SpawnRingPulse(transform.position, color, .35f, 2.7f, .32f);
            for (int i = -3; i <= 3; i++)
            {
                var direction = Quaternion.Euler(0, i * 180f / 14f, 0) * _fighter.FacingDirection;
                CombatProjectile.Spawn(_fighter, ProjectileKind.HolyBolt, origin, direction, 19f, tuning.abilityRadius, 1, tuning.abilityName);
            }
        }

        private void ActivateWinterHex(ClassTuning tuning)
        {
            Vector3 start = transform.position;
            Vector3 toCursor = _fighter.CursorTargetWorldPos - start;
            toCursor.y = 0f;
            float distance = _fighter.HasCursorTarget ? Mathf.Min(7f, toCursor.magnitude) : 5f;
            Vector3 center = start;
            for (int i = 1; i <= 12; i++)
            {
                Vector3 next = start + _fighter.FacingDirection * (distance * i / 12f);
                if (IsBlocked(start, next, _fighter.FighterScale)) break;
                center = next;
            }
            var color = _fighter.ClassDef.AccentColor;
            FloatingTextOverlay.Spawn(start, tuning.abilityName.ToUpper(), color, .85f);
            VisualFactory.SpawnRingPulse(center, color, tuning.abilityRadius, .12f, .46f);
            VisualFactory.SpawnBurst(center, color, 25, 7f, .4f, .21f);
            AffectNearbyRivals(center, tuning, true);
        }

        private void ActivateSmokeBomb(ClassTuning tuning)
        {
            _fighter.ActivateStealth(tuning.abilityDuration);
            FloatingTextOverlay.Spawn(transform.position, "SMOKE BOMB! (AMBUSH READY)", _fighter.ClassDef.AccentColor, .9f);
            VisualFactory.SpawnRingPulse(transform.position, _fighter.ClassDef.AccentColor, .25f, tuning.abilityRadius, .38f);
            VisualFactory.SpawnBurst(transform.position + Vector3.up * (.7f * _fighter.FighterScale), new Color(.48f, .92f, 1f), 20, 7.2f, .42f, .24f);
            AffectNearbyRivals(transform.position, tuning, false);
        }

        private void AffectNearbyRivals(Vector3 center, ClassTuning tuning, bool pull)
        {
            var fighters = MatchManager.Instance?.Fighters;
            if (fighters == null) return;
            foreach (var other in fighters)
            {
                if (other == null || !other.IsAlive || other == _fighter || _fighter.IsProtectedAlly(other)) continue;
                Vector3 offset = center - other.transform.position;
                offset.y = 0f;
                float distance = offset.magnitude;
                if (distance > tuning.abilityRadius || IsBlocked(center, other.transform.position, _fighter.FighterScale)) continue;
                if (!pull)
                {
                    other.ApplySlow(.65f, 1f);
                    continue;
                }

                int health = other.CurrentHealth;
                Vector3 direction = offset.normalized;
                other.ReceiveHit(_fighter, direction, 1, tuning.abilityName);
                if (!other.IsAlive || other.CurrentHealth == health) continue;
                // Stop at the hex center, accounting for the impulse already applied on hit.
                float speed = Mathf.Sqrt(2f * FighterController.KnockbackDeceleration * distance) * tuning.abilityPower;
                float hitSpeed = ConfigManager.Current.movement.knockbackForce * .75f;
                other.ApplyKnockback(direction * (speed - hitSpeed));
                other.ApplySlow(.42f, tuning.abilityDuration);
            }
        }
    }
}
