using RelicFu.Combat;
using RelicFu.Config;
using RelicFu.Core;
using RelicFu.Input;
using UnityEngine;

namespace RelicFu.AI
{
    /// <summary>
    /// Lightweight party-game AI bot so a solo developer can immediately playtest 4-player chaos.
    /// Scales reaction & accuracy from match.botDifficulty in game_config.json.
    /// </summary>
    public class BotInputSource : IInputSource
    {
        private float _decisionTimer;
        private float _chargeGoal;
        private bool _chargingThrow;
        private float _chargeElapsed;
        private float _strafeSign = 1f;
        private float _abilityThinkCooldown = 1.5f;

        public FighterInputFrame PollInput(FighterController self)
        {
            FighterInputFrame frame = default;
            if (self == null || !self.IsAlive || MatchManager.Instance == null)
                return frame;

            float dt = Time.deltaTime;
            float diff = Mathf.Clamp(ConfigManager.Current.match.botDifficulty, 0.1f, 1f);

            _decisionTimer -= dt;
            _abilityThinkCooldown -= dt;
            if (_decisionTimer <= 0f)
            {
                _decisionTimer = Random.Range(0.28f, 0.65f);
                if (Random.value < 0.35f) _strafeSign = -_strafeSign;
            }

            // 1. Dodge incoming enemy boomerangs
            RelicBoomerang threat = FindIncomingThreat(self);
            if (threat != null)
            {
                Vector3 perp = Vector3.Cross(Vector3.up, threat.Velocity.normalized) * _strafeSign;
                frame.Move = new Vector2(perp.x, perp.z);

                if (Random.value < diff * 0.85f)
                {
                    if (self.ClassDef.Id == ClassId.Templar && self.AbilityCooldownNormalized <= 0f)
                    {
                        frame.AbilityPressed = true;
                    }
                    else
                    {
                        frame.DashPressed = true;
                    }
                }
                return frame;
            }

            // 2. Find nearest visible enemy
            FighterController target = FindTarget(self);
            if (target == null)
            {
                // Stay near arena center
                Vector3 toCenter = -self.transform.position;
                if (toCenter.magnitude > 2f)
                    frame.Move = new Vector2(toCenter.x, toCenter.z).normalized;
                return frame;
            }

            Vector3 toTarget = target.transform.position - self.transform.position;
            toTarget.y = 0f;
            float distToTarget = toTarget.magnitude;
            Vector3 dirToTarget = distToTarget > 0.01f ? toTarget / distToTarget : Vector3.forward;

            // Aim with slight inaccuracy inversely scaled by difficulty
            float aimJitter = (1f - diff) * 18f;
            Vector3 aimDir = Quaternion.Euler(0f, Mathf.Sin(Time.time * 3f + self.SlotIndex) * aimJitter, 0f) * dirToTarget;
            frame.Aim = new Vector2(aimDir.x, aimDir.z);

            // 3. Movement: keep ideal mid-range, strafe, or fetch grounded boomerang
            if (!self.HasBoomerang && self.Boomerang != null)
            {
                if (self.Boomerang.State == BoomerangState.Grounded)
                {
                    // Recall or walk toward grounded weapon
                    if (Random.value < 0.12f)
                        frame.RecallPressed = true;
                    Vector3 toWeap = (self.Boomerang.transform.position - self.transform.position).normalized;
                    frame.Move = new Vector2(toWeap.x, toWeap.z);
                }
                else
                {
                    // Strafe while weapon flies, and recall when weapon passes behind enemy
                    Vector3 strafe = Vector3.Cross(Vector3.up, dirToTarget) * _strafeSign;
                    frame.Move = new Vector2(strafe.x, strafe.z);

                    if (self.Boomerang.State == BoomerangState.Hovering && Random.value < 0.25f)
                        frame.RecallPressed = true;
                }
            }
            else
            {
                Vector3 strafe = Vector3.Cross(Vector3.up, dirToTarget) * _strafeSign;
                Vector3 move = strafe * 0.65f;
                if (distToTarget > 7.5f) move += dirToTarget * 0.75f;
                else if (distToTarget < 3.0f) move -= dirToTarget * 0.45f;

                // Pull back inside sudden death ring if near edge
                float maxR = MatchManager.Instance.CurrentSuddenDeathRadius - 1.8f;
                if (self.transform.position.magnitude > maxR)
                {
                    move += (-self.transform.position.normalized) * 1.4f;
                }

                frame.Move = new Vector2(move.x, move.z).normalized;
            }

            // 4. Close-range Melee Slash
            if (distToTarget <= ConfigManager.Current.boomerang.meleeRange * 1.05f && Random.value < diff * 0.22f)
            {
                frame.MeleePressed = true;
                _chargingThrow = false;
                return frame;
            }

            // 5. Charge and throw boomerang
            if (self.HasBoomerang)
            {
                if (!_chargingThrow)
                {
                    if (distToTarget < 13f && Random.value < (0.04f + diff * 0.08f))
                    {
                        _chargingThrow = true;
                        _chargeElapsed = 0f;
                        _chargeGoal = Random.Range(0.12f, ConfigManager.Current.boomerang.maxChargeTime * 0.9f);
                    }
                }
                else
                {
                    _chargeElapsed += dt;
                    if (_chargeElapsed < _chargeGoal)
                    {
                        frame.ThrowHeld = true;
                    }
                    else
                    {
                        _chargingThrow = false;
                        frame.ThrowReleased = true;
                    }
                }
            }
            else
            {
                _chargingThrow = false;
            }

            // 6. Tactical Class Ability usage
            if (_abilityThinkCooldown <= 0f && self.AbilityCooldownNormalized <= 0f)
            {
                bool shouldCast = false;
                switch (self.ClassDef.Id)
                {
                    case ClassId.Druid:
                        shouldCast = distToTarget < 6.5f || (!self.HasBoomerang && Vector3.Distance(self.Boomerang.transform.position, target.transform.position) < self.Tuning.abilityRadius);
                        break;
                    case ClassId.Pyromancer:
                        shouldCast = (!self.HasBoomerang && Vector3.Distance(self.Boomerang.transform.position, target.transform.position) < self.Tuning.abilityRadius * 1.15f) || distToTarget < 3.4f;
                        break;
                    case ClassId.Necromancer:
                        shouldCast = distToTarget > 4.5f && distToTarget < 9f;
                        break;
                    case ClassId.Shadowblade:
                        shouldCast = distToTarget > 4f && distToTarget < 11f;
                        break;
                    case ClassId.Templar:
                        shouldCast = distToTarget < 4.5f;
                        break;
                }

                if (shouldCast && Random.value < diff * 0.7f)
                {
                    frame.AbilityPressed = true;
                    _abilityThinkCooldown = Random.Range(1.0f, 2.2f);
                }
            }

            return frame;
        }

        private FighterController FindTarget(FighterController self)
        {
            var fighters = MatchManager.Instance.Fighters;
            FighterController best = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < fighters.Count; i++)
            {
                var other = fighters[i];
                if (other == null || other == self || !other.IsAlive || self.IsProtectedAlly(other)) continue;
                float d = Vector3.Distance(self.transform.position, other.transform.position);
                if (other.IsStealthed && d > 2.4f) continue;

                if (d < bestDist)
                {
                    bestDist = d;
                    best = other;
                }
            }

            return best;
        }

        private RelicBoomerang FindIncomingThreat(FighterController self)
        {
            var fighters = MatchManager.Instance.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                var other = fighters[i];
                if (other == null || other.Boomerang == null || !other.Boomerang.IsAirborne) continue;
                if (other.Boomerang.LethalAttacker == self) continue;

                Vector3 toSelf = self.transform.position - other.Boomerang.transform.position;
                toSelf.y = 0f;
                float dist = toSelf.magnitude;
                if (dist > 4.2f) continue;

                if (Vector3.Dot(other.Boomerang.Velocity.normalized, toSelf.normalized) > 0.72f)
                {
                    return other.Boomerang;
                }
            }
            return null;
        }
    }
}
