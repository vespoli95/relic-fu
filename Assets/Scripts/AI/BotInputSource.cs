using RelicFu.Combat;
using RelicFu.Config;
using RelicFu.Core;
using RelicFu.Input;
using UnityEngine;

namespace RelicFu.AI
{
    /// <summary>
    /// Archetype-aware party AI bot:
    /// - Melee bots (Templar, Shadowblade) close distance, flank, deflect incoming shots, and land 1-shot melee kills.
    /// - Ranged bots (Ranger, Pyromancer, Necromancer) kite at ideal spacing and fire bows, fireballs, or soul bolts.
    /// </summary>
    public class BotInputSource : IInputSource
    {
        private float _decisionTimer;
        private float _chargeGoal;
        private bool _chargingBow;
        private float _chargeElapsed;
        private float _strafeSign = 1f;
        private float _abilityThinkCooldown = 1.6f;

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

            // 1. Dodge or deflect incoming enemy projectiles
            CombatProjectile threat = FindIncomingThreat(self);
            if (threat != null)
            {
                Vector3 perp = Vector3.Cross(Vector3.up, threat.Velocity.normalized) * _strafeSign;
                frame.Move = new Vector2(perp.x, perp.z);

                if (Random.value < diff * 0.80f)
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
            float aimJitter = (1f - diff) * 16f;
            Vector3 aimDir = Quaternion.Euler(0f, Mathf.Sin(Time.time * 3f + self.SlotIndex) * aimJitter, 0f) * dirToTarget;
            frame.Aim = new Vector2(aimDir.x, aimDir.z);

            // 3. Movement tailored to Melee (rush/flank) vs Ranged (kite/mid-range)
            Vector3 strafe = Vector3.Cross(Vector3.up, dirToTarget) * _strafeSign;
            Vector3 move;
            if (self.ClassDef.IsMelee)
            {
                move = dirToTarget * 1.0f + strafe * 0.42f;
                if (distToTarget > 5.5f && distToTarget < 11f && self.DashCooldownNormalized <= 0f && Random.value < diff * 0.03f)
                {
                    frame.DashPressed = true;
                }
            }
            else
            {
                move = strafe * 0.72f;
                if (distToTarget > 10.5f) move += dirToTarget * 0.75f;
                else if (distToTarget < 4.8f) move -= dirToTarget * 0.70f;
            }

            // Stay inside sudden death ring
            float maxR = MatchManager.Instance.CurrentSuddenDeathRadius - 1.8f;
            if (self.transform.position.magnitude > maxR)
            {
                move += (-self.transform.position.normalized) * 1.5f;
            }
            if (move.sqrMagnitude > 0.01f)
            {
                move.Normalize();
                frame.Move = new Vector2(move.x, move.z);
            }

            // 4. Class-specific Primary Attack
            var cCfg = ConfigManager.Current.combat;
            if (self.ClassDef.IsMelee)
            {
                float strikeRange = cCfg.meleeRange * 1.25f;
                if (distToTarget <= strikeRange && Random.value < (0.12f + diff * 0.30f))
                {
                    frame.ThrowPressed = true;
                    frame.ThrowHeld = true;
                }
            }
            else if (self.ClassDef.Archetype == AttackArchetype.RangedBow)
            {
                float engageDist = Mathf.Max(15f, ConfigManager.Current.arena.arenaWidth * 0.62f);
                if (!_chargingBow)
                {
                    if (distToTarget < engageDist && Random.value < (0.04f + diff * 0.08f))
                    {
                        _chargingBow = true;
                        _chargeElapsed = 0f;
                        _chargeGoal = Random.Range(0.18f, cCfg.arrowMaxChargeTime * 0.95f);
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
                        _chargingBow = false;
                        frame.ThrowReleased = true;
                    }
                }
            }
            else
            {
                float engageDist = Mathf.Max(14f, ConfigManager.Current.arena.arenaWidth * 0.56f);
                if (distToTarget < engageDist && Random.value < (0.035f + diff * 0.075f))
                {
                    frame.ThrowPressed = true;
                    frame.ThrowHeld = true;
                }
            }

            // 5. Tactical Class Ability usage
            if (_abilityThinkCooldown <= 0f && self.AbilityCooldownNormalized <= 0f)
            {
                bool shouldCast = false;
                switch (self.ClassDef.Id)
                {
                    case ClassId.Templar:
                        shouldCast = distToTarget < 6.0f;
                        break;
                    case ClassId.Ranger:
                        shouldCast = distToTarget > 3.5f && distToTarget < 14f;
                        break;
                    case ClassId.Necromancer:
                        shouldCast = distToTarget < 4.5f || (distToTarget > 6f && distToTarget < 12f);
                        break;
                    case ClassId.Pyromancer:
                        shouldCast = distToTarget < self.Tuning.abilityRadius * 1.15f;
                        break;
                    case ClassId.Shadowblade:
                        shouldCast = distToTarget > 3.5f && distToTarget < 11f;
                        break;
                }

                if (shouldCast && Random.value < diff * 0.65f)
                {
                    frame.AbilityPressed = true;
                    _abilityThinkCooldown = Random.Range(1.2f, 2.5f);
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
                if (other.IsStealthed && d > 2.6f) continue;

                if (d < bestDist)
                {
                    bestDist = d;
                    best = other;
                }
            }

            return best;
        }

        private CombatProjectile FindIncomingThreat(FighterController self)
        {
            var projs = CombatProjectile.AllActive;
            for (int i = 0; i < projs.Count; i++)
            {
                var p = projs[i];
                if (p == null || p.LethalAttacker == self) continue;
                if (p.LethalAttacker != null && self.IsProtectedAlly(p.LethalAttacker)) continue;

                Vector3 toSelf = self.transform.position - p.transform.position;
                toSelf.y = 0f;
                float dist = toSelf.magnitude;
                if (dist > 4.8f || dist < 0.05f) continue;

                if (Vector3.Dot(p.Velocity.normalized, toSelf / dist) > 0.75f)
                {
                    return p;
                }
            }
            return null;
        }
    }
}
