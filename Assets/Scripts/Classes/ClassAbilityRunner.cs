using RelicFu.Arena;
using RelicFu.Combat;
using RelicFu.Config;
using RelicFu.Core;
using RelicFu.UI;
using UnityEngine;

namespace RelicFu.Classes
{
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
                    ActivateAegisSlam(tuning);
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
                case ClassId.Warlord:
                    SoundFX.Play(SfxType.HeavySlash, .9f);
                    ActivateFaultLine(tuning);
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

        private void ActivateFaultLine(ClassTuning tuning)
        {
            var start = transform.position;
            var forward = _fighter.FacingDirection;
            var color = _fighter.ClassDef.AccentColor;
            FloatingTextOverlay.Spawn(start, "FAULT LINE!", color);
            CameraRig.Instance?.AddShake(.66f, .18f);
            float reach = 0f;
            for (int i = 1; i <= 8; i++)
            {
                float distance = tuning.abilityRadius * i / 8f;
                Vector3 point = start + forward * distance;
                if (IsBlocked(start, point, _fighter.FighterScale)) break;
                reach = distance;
                _fighter.SmashCratesInSphere(point, 1.18f);
                VisualFactory.SpawnBurst(point, color, 5, 4 + i * .44f, .18f + i * .026f, .29f);
                if (i % 2 == 0) VisualFactory.SpawnRingPulse(point, color, .1f, 1.25f, .26f);
            }
            foreach (var rival in RivalsInSight(_fighter, start))
            {
                Vector3 offset = rival.transform.position - start;
                float along = Vector3.Dot(offset, forward);
                if (along < 0 || along > reach || Mathf.Abs(offset.x * forward.z - offset.z * forward.x) > 1.3f) continue;
                int health = rival.CurrentHealth;
                rival.ReceiveHit(_fighter, forward, 2, tuning.abilityName);
                if (!rival.IsAlive || rival.CurrentHealth == health) continue;
                rival.ApplyKnockback(forward * (10 * tuning.abilityPower));
                rival.ApplySlow(.68f, tuning.abilityDuration);
            }
        }

        private static System.Collections.Generic.IEnumerable<FighterController> RivalsInSight(FighterController owner, Vector3 center)
        {
            foreach (var rival in MatchManager.Instance.Fighters)
            {
                if (rival == null || rival == owner || !rival.IsAlive || rival.IsInvulnerable || owner.IsProtectedAlly(rival)) continue;
                if (!IsBlocked(center, rival.transform.position, owner.FighterScale)) yield return rival;
            }
        }

        public static void Blast(FighterController owner, Vector3 center, float radius, int damage, string label, float impulse, bool slow = false)
        {
            if (!slow) owner.SmashCratesInSphere(center, radius);
            foreach (var rival in RivalsInSight(owner, center))
            {
                Vector3 delta = rival.transform.position - center;
                delta.y = 0;
                if (delta.magnitude > radius) continue;
                rival.ApplyKnockback(delta.normalized * impulse);
                if (slow) rival.ApplySlow(.55f, 1.8f);
                rival.ReceiveHit(owner, delta.normalized, damage, label);
            }
        }

        private void ActivateAegisSlam(ClassTuning tuning)
        {
            _fighter.GrantAegisWard(tuning.abilityDuration);
            _fighter.GrantHaste(tuning.abilityDuration, 1.12f);
            Blast(_fighter, transform.position, tuning.abilityRadius, 1, tuning.abilityName, 6.5f);
            FloatingTextOverlay.Spawn(_fighter.transform.position, "AEGIS SLAM!", _fighter.ClassDef.AccentColor, 0.85f);
            float size = tuning.abilityRadius / 4;
            CombatClip.Play("Slam", null, transform.position, Vector3.forward, new Vector3(size,1,size));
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
            float speed = cCfg.arrowMaxSpeed * .96f;
            float range = Mathf.Max(tuning.abilityRadius, cCfg.arrowRange);
            Vector3 origin = _fighter.MuzzleWorldPosition;
            Vector3 fwd = _fighter.FacingDirection;

            // The strong center arrow goes first. Up close they all land at once, and only the first one counts.
            float[] spreadAngles = { 0f, -12f, 12f, -24f, 24f };
            for (int i = 0; i < spreadAngles.Length; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, spreadAngles[i], 0f) * fwd;
                bool center = i == 0;
                CombatProjectile.Spawn(_fighter, center ? ProjectileKind.ChargedArrow : ProjectileKind.Arrow,
                    origin, dir, center ? speed * 1.08f : speed, range, center ? 2 : 1, tuning.abilityName, true);
            }
            _fighter.ApplyKnockback(fwd * -9.5f);

            FloatingTextOverlay.Spawn(_fighter.transform.position, "HUNTER'S VOLLEY!", _fighter.ClassDef.AccentColor, 0.85f);
            CombatClip.Play("Volley", null, origin, fwd, Vector3.one);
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
            Blast(_fighter, target, 2.8f, 1, tuning.abilityName, 0f, true);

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

            _fighter.GrantHaste(1.2f, 1.2f);
            for (int i = 0; i < 6; i++)
            {
                float a = (i / 6f) * Mathf.PI * 2f;
                Vector3 emberPos = ArenaBuilder.ClampToSafeArenaPoint(center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (tuning.abilityRadius * 0.72f));
                HazardZone.SpawnFireEmber(emberPos, _fighter, 1.45f, tuning.abilityDuration);
            }

            Blast(_fighter, center, tuning.abilityRadius, 2, tuning.abilityName, 5.5f);
        }

        private static readonly RaycastHit[] Hits = new RaycastHit[32];

        // Obstacles use layer 0. Elevated platforms use the arena's separate sweep.
        public static bool IsBlocked(Vector3 start, Vector3 end, float scale)
        {
            Vector3 height = Vector3.up * (.85f * scale);
            start += height;
            end += height;
            Vector3 ray = end - start;
            int count = Physics.RaycastNonAlloc(start, ray.normalized, Hits, ray.magnitude, 1 << 0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!Hits[i].collider.TryGetComponent<DestructibleCrate>(out _) && !Hits[i].collider.TryGetComponent<AlchemistBarrel>(out _)) return true;
            return ArenaBuilder.Instance != null && ArenaBuilder.Instance.SweepElevatedWalls(start, end, 0f, start.y, out _);
        }

        private void ActivateHolyVolley(ClassTuning tuning)
        {
            var origin = _fighter.MuzzleWorldPosition;
            var color = _fighter.ClassDef.AccentColor;
            _fighter.GrantHaste(tuning.abilityDuration, 1 + .33f * tuning.abilityPower);
            FloatingTextOverlay.Spawn(transform.position, Words.Upper(tuning.abilityName), color, .85f);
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
            FloatingTextOverlay.Spawn(start, Words.Upper(tuning.abilityName), color, .85f);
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
                other.ReceiveHit(_fighter, direction, 2, tuning.abilityName);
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
