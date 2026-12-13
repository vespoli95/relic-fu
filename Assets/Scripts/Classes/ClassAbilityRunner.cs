using RelicFu.Arena;
using RelicFu.Combat;
using RelicFu.Config;
using RelicFu.Core;
using RelicFu.UI;
using UnityEngine;

namespace RelicFu.Classes
{
    /// <summary>
    /// Executes the active ability for each mystical medieval class using values from game_config.json.
    /// No XP, no leveling — pure couch-party tactical flavor!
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
            SoundFX.Play(SfxType.Ability, 0.85f);

            switch (_fighter.ClassDef.Id)
            {
                case ClassId.Templar:
                    ActivateAegisWard(tuning);
                    return true;
                case ClassId.Druid:
                    ActivateBrambleSnare(tuning);
                    return true;
                case ClassId.Necromancer:
                    ActivateSoulBlink(tuning);
                    return true;
                case ClassId.Pyromancer:
                    ActivateCinderNova(tuning);
                    return true;
                case ClassId.Shadowblade:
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
            VisualFactory.SpawnBurst(_fighter.transform.position + Vector3.up * 0.9f, new Color(1f, 0.85f, 0.25f), 10, 6f, 0.28f, 0.16f);

            var fighters = MatchManager.Instance?.Fighters;
            if (fighters != null)
            {
                for (int i = 0; i < fighters.Count; i++)
                {
                    var other = fighters[i];
                    if (other == null || other == _fighter || _fighter.IsProtectedAlly(other) || other.Boomerang == null || !other.Boomerang.IsAirborne) continue;
                    float dist = Vector3.Distance(_fighter.transform.position, other.Boomerang.transform.position);
                    if (dist <= tuning.abilityRadius)
                    {
                        Vector3 away = (other.Boomerang.transform.position - _fighter.transform.position).normalized;
                        other.Boomerang.Deflect(_fighter, away, tuning.abilityPower);
                    }
                }
            }
        }

        private void ActivateBrambleSnare(ClassTuning tuning)
        {
            Vector3 center = (!_fighter.HasBoomerang && _fighter.Boomerang != null)
                ? _fighter.Boomerang.transform.position
                : _fighter.transform.position;

            FloatingTextOverlay.Spawn(center, "BRAMBLE SNARE!", _fighter.ClassDef.AccentColor, 0.85f);
            HazardZone.SpawnBrambleSnare(center, _fighter, tuning.abilityRadius, tuning.abilityDuration, tuning.abilityPower);
            VisualFactory.SpawnRingPulse(center, new Color(0.35f, 0.95f, 0.4f, 0.75f), 0.3f, tuning.abilityRadius, 0.32f);
        }

        private void ActivateSoulBlink(ClassTuning tuning)
        {
            Vector3 origin = _fighter.transform.position;
            HazardZone.SpawnWraithDecoy(origin, _fighter, tuning.abilityDuration);
            VisualFactory.SpawnBurst(origin + Vector3.up * 0.8f, new Color(0.65f, 0.35f, 1f), 10, 6f, 0.3f, 0.18f);

            Vector3 target;
            if (!_fighter.HasBoomerang && _fighter.Boomerang != null)
            {
                target = _fighter.Boomerang.transform.position;
                _fighter.CatchBoomerang();
            }
            else
            {
                target = origin + _fighter.FacingDirection * tuning.abilityRadius;
            }

            target = ArenaBuilder.ClampToSafeArenaPoint(target);
            _fighter.TeleportTo(target);

            FloatingTextOverlay.Spawn(target, "SOUL BLINK!", _fighter.ClassDef.AccentColor, 0.8f);
            VisualFactory.SpawnBurst(target + Vector3.up * 0.8f, new Color(0.75f, 0.45f, 1f), 12, 7f, 0.32f, 0.2f);
            VisualFactory.SpawnRingPulse(target, new Color(0.65f, 0.35f, 1f, 0.75f), 0.2f, 1.8f, 0.25f);
        }

        private void ActivateCinderNova(ClassTuning tuning)
        {
            Vector3 center = _fighter.transform.position;
            if (_fighter.Boomerang != null)
            {
                _fighter.Boomerang.Ignite(tuning.abilityDuration);
                if (!_fighter.HasBoomerang)
                {
                    center = _fighter.Boomerang.transform.position;
                }
            }

            FloatingTextOverlay.Spawn(center, "CINDER NOVA!", _fighter.ClassDef.AccentColor, 0.85f);
            VisualFactory.SpawnRingPulse(center, new Color(1f, 0.42f, 0.1f, 0.9f), 0.4f, tuning.abilityRadius, 0.34f);
            VisualFactory.SpawnBurst(center + Vector3.up * 0.7f, new Color(1f, 0.55f, 0.12f), 14, 9f, 0.35f, 0.22f);
            CameraRig.Instance?.AddShake(0.65f, 0.14f);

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
                        other.ReceiveLethalHit(_fighter, diff.normalized, "Cinder Nova");
                    }
                }
            }
        }

        private void ActivateVeilOfMist(ClassTuning tuning)
        {
            _fighter.ActivateStealth(tuning.abilityDuration);
            FloatingTextOverlay.Spawn(_fighter.transform.position, "VEIL OF MIST!", _fighter.ClassDef.AccentColor, 0.85f);
            VisualFactory.SpawnRingPulse(_fighter.transform.position, new Color(0.35f, 0.88f, 1f, 0.75f), 0.2f, tuning.abilityRadius * 1.4f, 0.3f);
            VisualFactory.SpawnBurst(_fighter.transform.position + Vector3.up * 0.8f, new Color(0.55f, 0.92f, 1f), 10, 5.5f, 0.3f, 0.18f);
        }
    }
}
