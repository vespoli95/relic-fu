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
    /// - Shadowblade: Veil of Mist (swirling mist stealth + burst speed + long-range empowered lunge)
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
                case ClassId.Shadowblade:
                    SoundFX.Play(SfxType.AbilityShadowblade, 0.85f);
                    ActivateVeilOfMist(tuning);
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

        private void ActivateVeilOfMist(ClassTuning tuning)
        {
            _fighter.ActivateStealth(tuning.abilityDuration);
            FloatingTextOverlay.Spawn(_fighter.transform.position, "VEIL OF MIST! (+LUNGE)", _fighter.ClassDef.AccentColor, 0.9f);
            VisualFactory.SpawnRingPulse(_fighter.transform.position, new Color(0.35f, 0.88f, 1f, 0.8f), 0.2f, tuning.abilityRadius * 1.6f, 0.34f);
            VisualFactory.SpawnBurst(_fighter.transform.position + Vector3.up * (0.7f * _fighter.FighterScale), new Color(0.48f, 0.92f, 1f), 14, 5.5f, 0.36f, 0.20f);
        }
    }
}
