using RelicRumble.Arena;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.Input;
using UnityEngine;

namespace RelicRumble.AI
{
    /// <summary>
    /// Archetype-aware party AI bot with human-like reaction timers, aim tracking lag,
    /// and readable windups scaled cleanly by botDifficulty.
    /// </summary>
    public class BotInputSource : IInputSource
    {
        private float _decisionTimer, _routeTimer;
        private bool _detour, _careful = true;
        private Vector3 _waypoint;
        private float _attackThinkCooldown = 0.6f;
        private float _dodgeThinkCooldown = 0.4f;
        private float _abilityThinkCooldown = 2.4f;
        private float _hesitationTimer;
        private float _meleeWindupTimer;
        private float _aimOffsetDeg;
        private Vector2 _smoothedAim = Vector2.up;
        private float _chargeGoal;
        private bool _chargingBow;
        private float _chargeElapsed;
        private float _strafeSign = 1f;
        private RelicShrine _considered;
        private bool _wantsIt;

        public FighterInputFrame PollInput(FighterController self)
        {
            var frame = Decide(self);
            var arena = ArenaBuilder.Instance;
            if (self == null || !self.IsAlive || arena == null || arena.Fall == FallKind.None) return frame;

            // Include early decisions such as a projectile dodge.
            var move = new Vector3(frame.Move.x, 0, frame.Move.y).normalized;
            var at = self.transform.position;
            if (move != Vector3.zero && arena.OverGap(at + move * 1.35f, .35f))
            {
                var next = arena.Routes.Next(at, Vector3.zero);
                frame.Move = new Vector2(next.x - at.x, next.z - at.z).normalized;
                frame.LeapPressed = false;
            }
            if (frame.LeapPressed) frame.LeapPressed = CanLeap(self, move);
            return frame;
        }

        /// <summary>
        /// Whether there is floor all the way to where a leap could land. Bots steer in the air and may stop early, so they never leap across a gap.
        /// </summary>
        internal static bool CanLeap(FighterController self, Vector3 way)
        {
            float end = FighterController.LeapMeters(self.RunSpeed) + .5f;
            for (float step = .5f; step < end; step += .5f)
                if (ArenaBuilder.Instance.OverGap(self.transform.position + way * step, .45f)) return false;
            return true;
        }

        private FighterInputFrame Decide(FighterController self)
        {
            FighterInputFrame frame = default;
            if (self == null || !self.IsAlive || MatchManager.Instance == null)
                return frame;

            float dt = Time.deltaTime;
            float diff = Mathf.Clamp(ConfigManager.Current.match.botDifficulty, 0.1f, 1f);

            _decisionTimer -= dt;
            _attackThinkCooldown -= dt;
            _dodgeThinkCooldown -= dt;
            _abilityThinkCooldown -= dt;
            if (_hesitationTimer > 0f) _hesitationTimer -= dt;

            bool decisionTick = false;
            if (_decisionTimer <= 0f)
            {
                decisionTick = true;
                _decisionTimer = Random.Range(0.45f, 0.90f);
                if (Random.value < 0.35f) _strafeSign = -_strafeSign;
                float maxErr = (1f - diff) * 32f;
                _aimOffsetDeg = Random.Range(-maxErr, maxErr);
                // Now and then a bot doesn't look where it's going, and walks onto a spike trap.
                _careful = Random.value < .6f + diff * .4f;
                if (Random.value < (1f - diff) * 0.28f)
                {
                    _hesitationTimer = Random.Range(0.22f, 0.45f);
                }
            }

            // 1. Occasional dodge or deflect of close incoming projectiles
            if (_dodgeThinkCooldown <= 0f)
            {
                CombatProjectile threat = FindIncomingThreat(self);
                if (threat != null)
                {
                    _dodgeThinkCooldown = 0.50f + (1f - diff) * 0.65f;
                    if (Random.value < 0.30f + diff * 0.55f)
                    {
                        Vector3 perp = Vector3.Cross(Vector3.up, threat.Velocity.normalized) * _strafeSign;
                        frame.Move = new Vector2(perp.x, perp.z);

                        if (Random.value < diff * 0.30f)
                        {
                            if (self.ClassDef.Id == ClassId.Templar && self.AbilityCooldownNormalized <= 0f)
                                frame.AbilityPressed = true;
                            else
                                frame.LeapPressed = true;
                        }
                        return frame;
                    }
                }
            }

            // 2. Find nearest visible enemy
            FighterController target = FindTarget(self);
            if (target == null)
            {
                _meleeWindupTimer = 0f;
                Vector3 toCenter = -self.transform.position;
                if (toCenter.magnitude > 2f)
                    frame.Move = new Vector2(toCenter.x, toCenter.z).normalized;
                return frame;
            }

            Vector3 toTarget = target.transform.position - self.transform.position;
            toTarget.y = 0f;
            float distToTarget = toTarget.magnitude;
            Vector3 dirToTarget = distToTarget > 0.01f ? toTarget / distToTarget : Vector3.forward;

            // Aim with difficulty-scaled offset and smoothed tracking lag
            Vector3 desiredDir = Quaternion.Euler(0f, _aimOffsetDeg, 0f) * dirToTarget;
            float trackRate = Mathf.Min(1f, (3.0f + diff * 7.0f) * dt);
            _smoothedAim = Vector2.Lerp(_smoothedAim, new Vector2(desiredDir.x, desiredDir.z), trackRate);
            if (_smoothedAim.sqrMagnitude > 0.0001f)
                frame.Aim = _smoothedAim.normalized;
            else
                frame.Aim = new Vector2(desiredDir.x, desiredDir.z);

            // 3. Movement tailored to Melee vs Ranged
            Vector3 strafe = Vector3.Cross(Vector3.up, dirToTarget) * _strafeSign;
            Vector3 move = Vector3.zero;
            // Go for a relic, unless a rival is close enough to fight.
            var relic = distToTarget > 2.8f ? FindRelic(self, diff) : null;
            Vector3 goal = relic != null ? relic.transform.position : target.transform.position;
            if (_hesitationTimer <= 0f && relic != null)
            {
                move = goal - self.transform.position;
                move.y = 0f;
                move.Normalize();
            }
            else if (_hesitationTimer <= 0f)
            {
                if (self.ClassDef.IsMelee)
                {
                    move = dirToTarget * 1.0f + strafe * 0.45f;
                    if (decisionTick && distToTarget > 6.0f && distToTarget < 11f && self.DashCooldownNormalized <= 0f && Random.value < diff * 0.08f)
                    {
                        frame.LeapPressed = true;
                    }
                }
                else
                {
                    move = strafe * 0.65f;
                    if (distToTarget > 10.5f) move += dirToTarget * 0.72f;
                    else if (distToTarget < 3.4f) move -= dirToTarget * 0.60f;
                }
                // With the Golden Foot, a leap is an attack.
                if (decisionTick && self.ActiveRelic == RelicKind.GoldenFoot && distToTarget < 3.2f && self.DashCooldownNormalized <= 0f && Random.value < diff)
                {
                    move = dirToTarget;
                    frame.LeapPressed = true;
                }
            }

            // Route around the cutouts in the arenas and leap onto high ground.
            _routeTimer -= dt;
            if (_routeTimer <= 0 && Arena.ArenaBuilder.Instance != null)
            {
                _routeTimer = .18f + Random.value * .08f;
                Vector3 start = self.transform.position, toGoal = goal - start;
                toGoal.y = 0f;
                _detour = Arena.ArenaBuilder.Instance.OverGap(start + toGoal.normalized * Mathf.Min(2.8f, toGoal.magnitude), .5f) ||
                    Classes.ClassAbilityRunner.IsBlocked(start, goal, self.FighterScale) ||
                    Physics.SphereCast(start + Vector3.up * .55f, self.FighterScale * .47f, toGoal.sqrMagnitude > .0001f ? toGoal.normalized : Vector3.forward,
                        out _, Mathf.Min(toGoal.magnitude, 1.6f), 1 << 0, QueryTriggerInteraction.Ignore);
                if (_detour) _waypoint = Arena.ArenaBuilder.Instance.Routes.Next(start, goal);
            }
            if (_detour)
            {
                var turn = _waypoint - self.transform.position;
                turn.y = 0;
                if (turn.sqrMagnitude > .08f) move = turn.normalized;
                if (goal.y > .8f && LandsHigh(self, move)) frame.LeapPressed = true;
            }

            if (_careful) move = SpikeTrap.WayAround(self.transform.position, move);

            // Stay inside sudden death ring
            float maxR = MatchManager.Instance.CurrentSuddenDeathRadius - 1.8f;
            if (self.transform.position.magnitude > maxR)
            {
                move += (-self.transform.position.normalized) * 1.5f;
            }
            var arena = Arena.ArenaBuilder.Instance;
            if (arena != null && arena.OverGap(self.transform.position + move.normalized * 1.6f, .45f))
            {
                var next = arena.Routes.Next(self.transform.position, goal);
                move = next - self.transform.position;
                move.y = 0;
            }
            if (move.sqrMagnitude > 0.01f)
            {
                move.Normalize();
                float moveScale = 0.68f + diff * 0.28f;
                frame.Move = new Vector2(move.x, move.z) * moveScale;
            }

            // 4. Class-specific Primary Attack
            var cCfg = ConfigManager.Current.combat;
            if (self.ClassDef.IsMelee)
            {
                float strikeRange = self.MeleeReach;
                if (distToTarget <= strikeRange)
                {
                    if (_attackThinkCooldown <= 0f)
                    {
                        if (_meleeWindupTimer <= 0f)
                        {
                            _meleeWindupTimer = 0.18f + (1f - diff) * 0.28f;
                        }
                        else
                        {
                            _meleeWindupTimer -= dt;
                            if (_meleeWindupTimer <= 0f)
                            {
                                if (Random.value < 0.45f + diff * 0.45f)
                                {
                                    frame.ThrowPressed = true;
                                    frame.ThrowHeld = true;
                                }
                                _attackThinkCooldown = AttackPause(self, diff);
                            }
                        }
                    }
                }
                else
                {
                    _meleeWindupTimer = 0f;
                }
            }
            else if (self.ClassDef.Archetype == AttackArchetype.RangedBow)
            {
                float engageDist = Mathf.Max(15f, ArenaBuilder.Width * 0.62f);
                if (!_chargingBow)
                {
                    if (_attackThinkCooldown <= 0f && distToTarget < engageDist)
                    {
                        if (Random.value < 0.45f + diff * 0.45f)
                        {
                            _chargingBow = true;
                            _chargeElapsed = 0f;
                            // Three quarters of a full draw makes a Power Arrow. Better bots wait for it more often.
                            _chargeGoal = cCfg.arrowMaxChargeTime * (Random.value < 0.2f + diff * 0.5f
                                ? 0.8f : Random.Range(0.25f, 0.6f));
                        }
                        else
                        {
                            _attackThinkCooldown = AttackPause(self, diff);
                        }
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
                        // Drawing already took part of the wait.
                        _attackThinkCooldown = AttackPause(self, diff) * 0.6f;
                    }
                }
            }
            else
            {
                float engageDist = Mathf.Max(14f, ArenaBuilder.Width * 0.56f);
                if (_attackThinkCooldown <= 0f && distToTarget < engageDist)
                {
                    if (Random.value < 0.45f + diff * 0.45f)
                    {
                        frame.ThrowPressed = true;
                        frame.ThrowHeld = true;
                    }
                    _attackThinkCooldown = AttackPause(self, diff);
                }
            }

            // 5. Tactical Class Ability usage
            if (_abilityThinkCooldown <= 0f)
            {
                _abilityThinkCooldown = 2.2f + (1f - diff) * 3.0f + Random.Range(0f, 1.4f);
                if (self.AbilityCooldownNormalized <= 0f)
                {
                    bool shouldCast = false;
                    switch (self.ClassDef.Id)
                    {
                        case ClassId.Templar:
                            shouldCast = distToTarget < 5.5f;
                            break;
                        case ClassId.Ranger:
                            shouldCast = distToTarget > 3.5f && distToTarget < 14f;
                            break;
                        case ClassId.Necromancer:
                            shouldCast = distToTarget < 4.5f || (distToTarget > 6f && distToTarget < 12f);
                            break;
                        case ClassId.Pyromancer:
                            shouldCast = distToTarget < self.Tuning.abilityRadius * 1.05f;
                            break;
                        case ClassId.Bandit:
                            shouldCast = distToTarget > 2.8f && distToTarget < 11.5f;
                            break;
                        case ClassId.Warlord:
                        case ClassId.Priest:
                            shouldCast = distToTarget < self.Tuning.abilityRadius;
                            break;
                        case ClassId.Witch:
                            shouldCast = distToTarget < 10f;
                            break;
                    }

                    if (shouldCast && Random.value < 0.15f + diff * 0.35f)
                    {
                        if (self.ClassDef.Id == ClassId.Warlord || self.ClassDef.Id == ClassId.Witch || self.ClassDef.Id == ClassId.Priest)
                        {
                            if (Classes.ClassAbilityRunner.IsBlocked(self.transform.position, target.transform.position, self.FighterScale))
                                return frame;
                            frame.HasCursorWorldPos = self.ClassDef.Id == ClassId.Witch;
                            frame.CursorWorldPos = target.transform.position;
                        }
                        frame.AbilityPressed = true;
                    }
                }
            }

            return frame;
        }

        /// <summary>The wait before the next attack. Quick classes attack more often, like they do for players.</summary>
        /// <summary>Whether a leap this way would end on a platform or a wall, and not beyond it.</summary>
        private static bool LandsHigh(FighterController self, Vector3 way)
        {
            if (self.DashCooldownNormalized > 0f || way.sqrMagnitude < .01f) return false;
            Vector3 end = self.transform.position + way.normalized * FighterController.LeapMeters(self.RunSpeed);
            return Arena.ArenaBuilder.Instance.SampleGroundElevation(end.x, end.z, 10f) > .8f;
        }

        private static float AttackPause(FighterController self, float diff) =>
            (0.55f + (1f - diff) * 0.95f) * Random.Range(0.75f, 1.25f) / Mathf.Max(0.4f, self.Tuning.attackSpeedMultiplier);

        /// <summary>The closest relic this bot wants. It makes up its mind once for each, and better bots want them more often.</summary>
        private RelicShrine FindRelic(FighterController self, float diff)
        {
            if (self.ActiveRelic != RelicKind.None) return null;
            RelicShrine best = null;
            float bestDist = 16f;
            foreach (var shrine in RelicShrine.Active)
            {
                if (shrine == null) continue;
                Vector3 at = shrine.transform.position;
                if (new Vector2(at.x, at.z).magnitude > MatchManager.Instance.CurrentSuddenDeathRadius - 1.8f) continue;
                float d = Vector3.Distance(self.transform.position, at);
                if (d >= bestDist) continue;
                bestDist = d;
                best = shrine;
            }
            if (best == null) return null;
            if (best != _considered)
            {
                _considered = best;
                _wantsIt = Random.value < .4f + diff * .5f;
            }
            return _wantsIt ? best : null;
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
                if (dist > 3.5f || dist < 0.05f) continue;

                if (Vector3.Dot(p.Velocity.normalized, toSelf / dist) > 0.82f)
                {
                    return p;
                }
            }
            return null;
        }
    }
}
