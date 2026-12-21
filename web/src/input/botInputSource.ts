import { ArenaBuilder } from '../arena/arenaBuilder';
import { ConfigManager } from '../config/configManager';
import { AttackArchetype, ClassId } from '../config/types';
import { AllyComparable, createEmptyInputFrame, FighterInputFrame, FighterInputView, IInputSource } from './types';

export interface BotProjectileThreat {
  readonly positionX: number;
  readonly positionZ: number;
  readonly velocityX: number;
  readonly velocityZ: number;
  readonly lethalAttacker: AllyComparable | null;
}

export interface BotWorldSnapshot {
  fighters: readonly FighterInputView[];
  projectiles: readonly BotProjectileThreat[];
  suddenDeathRadius: number;
  elapsedTime: number;
}

const STEER_ANGLES_RAD = [
  0,
  0.38,
  -0.38,
  0.78,
  -0.78,
  1.22,
  -1.22,
  1.74,
  -1.74,
  2.35,
  -2.35,
  Math.PI,
];

export class BotInputSource implements IInputSource {
  readonly kind = 'bot' as const;

  private decisionTimer = 0;
  private attackThinkCooldown = 0.35;
  private dodgeThinkCooldown = 0.35;
  private abilityThinkCooldown = 1.6;
  private hesitationTimer = 0;
  private aimOffsetDeg = 0;
  private smoothedAimX = 0;
  private smoothedAimZ = 1;
  private prevMoveDirX = 0;
  private prevMoveDirZ = 1;
  private chargeGoal = 0;
  private chargingBow = false;
  private chargeElapsed = 0;
  private strafeSign = 1;

  // Anti-stuck tracking
  private stuckCheckTimer = 0.35;
  private lastCheckX = 0;
  private lastCheckZ = 0;
  private hasLastCheckPos = false;
  private lastIntendedMove = false;
  private stuckAccum = 0;
  private unstickTimer = 0;
  private unstickDirX = 0;
  private unstickDirZ = 1;

  private readonly getWorld: () => BotWorldSnapshot;

  constructor(getWorld: () => BotWorldSnapshot) {
    this.getWorld = getWorld;
  }

  pollInput(self: FighterInputView, dt: number): FighterInputFrame {
    const frame = createEmptyInputFrame();
    if (!self.isAlive) return frame;

    const world = this.getWorld();
    const diff = Math.max(0.1, Math.min(1, ConfigManager.current.match.botDifficulty));

    this.decisionTimer -= dt;
    this.attackThinkCooldown -= dt;
    this.dodgeThinkCooldown -= dt;
    this.abilityThinkCooldown -= dt;
    if (this.hesitationTimer > 0) this.hesitationTimer -= dt;
    if (this.unstickTimer > 0) this.unstickTimer -= dt;

    // Periodic progress check for stuck recovery
    if (!this.hasLastCheckPos) {
      this.lastCheckX = self.position.x;
      this.lastCheckZ = self.position.z;
      this.hasLastCheckPos = true;
    }
    this.stuckCheckTimer -= dt;
    if (this.stuckCheckTimer <= 0) {
      this.stuckCheckTimer = 0.35;
      const moved = Math.hypot(self.position.x - this.lastCheckX, self.position.z - this.lastCheckZ);
      this.lastCheckX = self.position.x;
      this.lastCheckZ = self.position.z;

      if (this.lastIntendedMove && moved < 0.3) {
        this.stuckAccum += 0.35;
        if (this.stuckAccum >= 0.55) {
          this.strafeSign = -this.strafeSign;
          const escape = this.pickBestSteeringDir(
            self,
            -this.prevMoveDirX,
            -this.prevMoveDirZ,
            world.suddenDeathRadius,
            true
          );
          this.unstickDirX = escape.x;
          this.unstickDirZ = escape.z;
          this.unstickTimer = 0.65;
          frame.jumpPressed = true;
          if (this.stuckAccum >= 1.0 && self.dashCooldownNormalized <= 0) {
            frame.dashPressed = true;
            this.stuckAccum = 0.3;
          }
        }
      } else {
        this.stuckAccum = Math.max(0, this.stuckAccum - 0.35);
      }
    }

    let decisionTick = false;
    if (this.decisionTimer <= 0) {
      decisionTick = true;
      this.decisionTimer = 0.35 + Math.random() * 0.35;
      if (Math.random() < 0.3) this.strafeSign = -this.strafeSign;
      const maxErrDeg = (1 - diff) * 24;
      this.aimOffsetDeg = (Math.random() * 2 - 1) * maxErrDeg;
      if (Math.random() < (1 - diff) * 0.16) {
        this.hesitationTimer = 0.12 + Math.random() * 0.16;
      }
    }

    // 1. Dodge or deflect close incoming projectiles
    if (this.dodgeThinkCooldown <= 0) {
      const threat = this.findIncomingThreat(self, world.projectiles);
      if (threat) {
        this.dodgeThinkCooldown = 0.42 + (1 - diff) * 0.5;
        if (Math.random() < 0.38 + diff * 0.52) {
          const spd = Math.hypot(threat.velocityX, threat.velocityZ) || 1;
          const vx = threat.velocityX / spd;
          const vz = threat.velocityZ / spd;
          const side = this.pickBestSteeringDir(
            self,
            vz * this.strafeSign,
            -vx * this.strafeSign,
            world.suddenDeathRadius,
            false
          );
          frame.moveX = side.x;
          frame.moveZ = side.z;
          frame.aimX = -vx;
          frame.aimZ = -vz;

          if (Math.random() < 0.25 + diff * 0.35) {
            if (self.classDef.id === ClassId.Templar && self.abilityCooldownNormalized <= 0) {
              frame.abilityPressed = true;
            } else if (self.dashCooldownNormalized <= 0) {
              frame.dashPressed = true;
            }
          }
          this.lastIntendedMove = true;
          return frame;
        }
      }
    }

    // 2. Find nearest visible enemy
    const target = this.findTarget(self, world.fighters);
    if (!target) {
      const toCenterLen = Math.hypot(self.position.x, self.position.z);
      if (toCenterLen > 2) {
        const steered = this.pickBestSteeringDir(
          self,
          -self.position.x / toCenterLen,
          -self.position.z / toCenterLen,
          world.suddenDeathRadius,
          false
        );
        frame.moveX = steered.x * 0.85;
        frame.moveZ = steered.z * 0.85;
        this.lastIntendedMove = true;
      } else {
        this.lastIntendedMove = false;
      }
      return frame;
    }

    const tx = target.position.x - self.position.x;
    const tz = target.position.z - self.position.z;
    const distToTarget = Math.hypot(tx, tz);
    const dirX = distToTarget > 0.01 ? tx / distToTarget : 0;
    const dirZ = distToTarget > 0.01 ? tz / distToTarget : 1;

    // Aim with difficulty-scaled offset; tighten accuracy sharply inside melee strike range
    const cCfg = ConfigManager.current.combat;
    const meleeEngageRange =
      cCfg.meleeRange *
      (self.isShadowStrikeEmpowered ? 2.15 : self.classDef.id === ClassId.Templar ? 1.32 : 1.25);
    const effectiveAimErrDeg =
      self.classDef.isMelee && distToTarget <= meleeEngageRange * 1.1
        ? this.aimOffsetDeg * 0.25
        : this.aimOffsetDeg;
    const yawRad = (effectiveAimErrDeg * Math.PI) / 180;
    const cos = Math.cos(yawRad);
    const sin = Math.sin(yawRad);
    const desiredAimX = dirX * cos + dirZ * sin;
    const desiredAimZ = -dirX * sin + dirZ * cos;
    const trackRate = Math.min(1, (5.0 + diff * 9.0) * dt);
    this.smoothedAimX += (desiredAimX - this.smoothedAimX) * trackRate;
    this.smoothedAimZ += (desiredAimZ - this.smoothedAimZ) * trackRate;
    const aimLen = Math.hypot(this.smoothedAimX, this.smoothedAimZ) || 1;
    frame.aimX = this.smoothedAimX / aimLen;
    frame.aimZ = this.smoothedAimZ / aimLen;

    const hasLos = ArenaBuilder.hasLineOfSight(
      self.position.x,
      self.position.z,
      target.position.x,
      target.position.z,
      true
    );

    // 3. Goal heading (handles elevated target staircases & ranged flanking)
    let goalDirX = dirX;
    let goalDirZ = dirZ;

    if (target.position.y > self.position.y + 0.55) {
      const accessPoints = ArenaBuilder.getElevatedAccessPoints();
      const plat = accessPoints.find(
        (p) =>
          target.position.x >= p.platMinX - 0.5 &&
          target.position.x <= p.platMaxX + 0.5 &&
          target.position.z >= p.platMinZ - 0.5 &&
          target.position.z <= p.platMaxZ + 0.5
      );
      if (plat) {
        const edgeX = Math.max(plat.platMinX, Math.min(plat.platMaxX, self.position.x));
        const edgeZ = Math.max(plat.platMinZ, Math.min(plat.platMaxZ, self.position.z));
        const distToEdge = Math.hypot(self.position.x - edgeX, self.position.z - edgeZ);
        if (distToEdge < 2.35 && decisionTick) {
          frame.jumpPressed = true;
        } else {
          const sx = plat.stairEntryX - self.position.x;
          const sz = plat.stairEntryZ - self.position.z;
          const sLen = Math.hypot(sx, sz);
          if (sLen > 0.3) {
            goalDirX = sx / sLen;
            goalDirZ = sz / sLen;
          }
        }
      }
    }

    const strafeX = dirZ * this.strafeSign;
    const strafeZ = -dirX * this.strafeSign;
    let desiredX = 0;
    let desiredZ = 0;

    if (this.unstickTimer > 0) {
      desiredX = this.unstickDirX;
      desiredZ = this.unstickDirZ;
    } else if (this.hesitationTimer <= 0) {
      if (self.classDef.isMelee) {
        const strafeWeight = distToTarget > 2.4 ? 0.16 : 0.35;
        desiredX = goalDirX + strafeX * strafeWeight;
        desiredZ = goalDirZ + strafeZ * strafeWeight;

        if (
          distToTarget > 3.5 &&
          distToTarget < 9.5 &&
          self.dashCooldownNormalized <= 0 &&
          hasLos &&
          (decisionTick ? Math.random() < 0.38 + diff * 0.42 : Math.random() < 0.04 * diff)
        ) {
          frame.dashPressed = true;
        }
      } else {
        const strafeWeight = hasLos ? 0.65 : 0.95;
        desiredX = strafeX * strafeWeight;
        desiredZ = strafeZ * strafeWeight;
        if (distToTarget > 10.5 || !hasLos) {
          desiredX += goalDirX * (hasLos ? 0.72 : 0.65);
          desiredZ += goalDirZ * (hasLos ? 0.72 : 0.65);
        } else if (distToTarget < 3.6) {
          desiredX -= dirX * 0.68;
          desiredZ -= dirZ * 0.68;
        }
      }
    }

    // Sudden Death containment pull
    const maxR = world.suddenDeathRadius - 2.0;
    const selfDist = Math.hypot(self.position.x, self.position.z);
    if (selfDist > maxR && selfDist > 0.01) {
      desiredX += (-self.position.x / selfDist) * 1.8;
      desiredZ += (-self.position.z / selfDist) * 1.8;
    }

    const desiredLen = Math.hypot(desiredX, desiredZ);
    if (desiredLen > 0.01) {
      const steered =
        this.unstickTimer > 0
          ? { x: desiredX / desiredLen, z: desiredZ / desiredLen }
          : this.pickBestSteeringDir(
              self,
              desiredX / desiredLen,
              desiredZ / desiredLen,
              world.suddenDeathRadius,
              false
            );
      const moveScale = self.classDef.isMelee ? 0.9 + diff * 0.1 : 0.76 + diff * 0.22;
      frame.moveX = steered.x * moveScale;
      frame.moveZ = steered.z * moveScale;
      this.prevMoveDirX = steered.x;
      this.prevMoveDirZ = steered.z;
      this.lastIntendedMove = true;

      if (decisionTick && Math.random() < 0.08 + diff * 0.08) {
        frame.jumpPressed = true;
      }
    } else {
      this.lastIntendedMove = false;
    }

    // 4. Class-specific Primary Attack
    const resetAttackThink = (fastMelee = false) => {
      this.attackThinkCooldown = fastMelee
        ? 0.18 + (1 - diff) * 0.34
        : (0.42 + (1 - diff) * 0.72) * (0.8 + Math.random() * 0.4);
    };

    if (self.classDef.isMelee) {
      if (distToTarget <= meleeEngageRange && this.attackThinkCooldown <= 0) {
        frame.throwPressed = true;
        frame.throwHeld = true;
        resetAttackThink(true);
      }
    } else if (self.classDef.archetype === AttackArchetype.RangedBow) {
      const engageDist = Math.max(15, ConfigManager.current.arena.arenaWidth * 0.62);
      if (!this.chargingBow) {
        if (this.attackThinkCooldown <= 0 && distToTarget < engageDist && hasLos) {
          if (Math.random() < 0.55 + diff * 0.4) {
            this.chargingBow = true;
            this.chargeElapsed = 0;
            const maxG = cCfg.arrowMaxChargeTime * (0.55 + diff * 0.35);
            this.chargeGoal = 0.15 + Math.random() * Math.max(0.05, maxG - 0.15);
          } else {
            resetAttackThink();
          }
        }
      } else {
        this.chargeElapsed += dt;
        if (this.chargeElapsed < this.chargeGoal) {
          frame.throwHeld = true;
        } else {
          this.chargingBow = false;
          frame.throwReleased = true;
          resetAttackThink();
        }
      }
    } else {
      const engageDist = Math.max(14, ConfigManager.current.arena.arenaWidth * 0.56);
      if (this.attackThinkCooldown <= 0 && distToTarget < engageDist && hasLos) {
        if (Math.random() < 0.55 + diff * 0.4) {
          frame.throwPressed = true;
          frame.throwHeld = true;
        }
        resetAttackThink();
      }
    }

    // 5. Tactical Class Ability usage
    if (this.abilityThinkCooldown <= 0) {
      this.abilityThinkCooldown = 1.3 + (1 - diff) * 1.8 + Math.random() * 0.9;
      if (self.abilityCooldownNormalized <= 0) {
        let shouldCast = false;
        switch (self.classDef.id) {
          case ClassId.Templar:
            shouldCast = distToTarget < 4.5;
            break;
          case ClassId.Ranger:
            shouldCast = distToTarget > 3.0 && distToTarget < 16.0 && hasLos;
            break;
          case ClassId.Necromancer:
            shouldCast = distToTarget < 4.5 || (distToTarget > 5.5 && distToTarget < 12.0);
            if (shouldCast) {
              // Blink away when crowded, or flank diagonally when engaging
              const blinkSign = distToTarget < 4.5 ? -1 : 1;
              frame.hasCursorWorldPos = true;
              frame.cursorWorldX =
                self.position.x + (dirX * blinkSign + strafeX * 0.65) * 5.2;
              frame.cursorWorldZ =
                self.position.z + (dirZ * blinkSign + strafeZ * 0.65) * 5.2;
            }
            break;
          case ClassId.Pyromancer:
            shouldCast = distToTarget < self.tuning.abilityRadius * 1.02;
            break;
          case ClassId.Oracle:
            shouldCast = distToTarget < 10 && hasLos;
            frame.hasCursorWorldPos = true;
            frame.cursorWorldX = self.position.x + dirX * distToTarget;
            frame.cursorWorldZ = self.position.z + dirZ * distToTarget;
            break;
          case ClassId.Warlord:
          case ClassId.Kitsune:
            shouldCast = distToTarget < self.tuning.abilityRadius && hasLos;
            break;
          case ClassId.Shadowblade:
            shouldCast = distToTarget > 2.8 && distToTarget < 11.5;
            break;
        }

        if (shouldCast && Math.random() < 0.45 + diff * 0.45) {
          frame.abilityPressed = true;
        }
      }
    }

    return frame;
  }

  private pickBestSteeringDir(
    self: FighterInputView,
    goalX: number,
    goalZ: number,
    suddenDeathRadius: number,
    escapeMode: boolean
  ): { x: number; z: number } {
    const sx = self.position.x;
    const sz = self.position.z;
    const sy = self.position.y + 0.5;
    const moats = ArenaBuilder.getMoatBounds();

    let bestScore = -Infinity;
    let bestX = goalX;
    let bestZ = goalZ;

    for (const angle of STEER_ANGLES_RAD) {
      const cos = Math.cos(angle);
      const sin = Math.sin(angle);
      const cx = goalX * cos - goalZ * sin;
      const cz = goalX * sin + goalZ * cos;

      let score = (escapeMode ? 0.8 : 2.2) * (cx * goalX + cz * goalZ);
      score += 0.35 * (cx * this.prevMoveDirX + cz * this.prevMoveDirZ);

      // Lookahead obstacle sweep at 1.5m and 3.0m
      const nearHit = ArenaBuilder.sweepCircleObstacles(
        sx,
        sz,
        sx + cx * 1.5,
        sz + cz * 1.5,
        0.64,
        false,
        sy
      );
      if (nearHit.hit) score -= 3.6;

      const farHit = ArenaBuilder.sweepCircleObstacles(
        sx,
        sz,
        sx + cx * 3.0,
        sz + cz * 3.0,
        0.60,
        false,
        sy
      );
      if (farHit.hit) score -= 1.6;

      // Floor polygon containment lookahead
      const p1x = sx + cx * 1.6;
      const p1z = sz + cz * 1.6;
      if (!ArenaBuilder.isPointInsidePlayableFloor(p1x, p1z, 0.75)) {
        score -= 4.2;
      }

      // Moat avoidance
      for (const m of moats) {
        if (p1x >= m.minX - 0.35 && p1x <= m.maxX + 0.35 && p1z >= m.minZ - 0.35 && p1z <= m.maxZ + 0.35) {
          score -= 4.5;
          break;
        }
      }

      // Sudden Death boundary avoidance
      if (Math.hypot(p1x, p1z) > suddenDeathRadius - 1.2) {
        score -= 3.5;
      }

      if (score > bestScore) {
        bestScore = score;
        bestX = cx;
        bestZ = cz;
      }
    }

    return { x: bestX, z: bestZ };
  }

  private findTarget(
    self: FighterInputView,
    fighters: readonly FighterInputView[]
  ): FighterInputView | null {
    let best: FighterInputView | null = null;
    let bestDist = Infinity;

    for (const other of fighters) {
      if (!other.isAlive || other === self || self.isProtectedAlly(other)) continue;
      const d = Math.hypot(
        self.position.x - other.position.x,
        self.position.z - other.position.z
      );
      if (other.isStealthed && d > 2.6) continue;
      if (d < bestDist) {
        bestDist = d;
        best = other;
      }
    }
    return best;
  }

  private findIncomingThreat(
    self: FighterInputView,
    projectiles: readonly BotProjectileThreat[]
  ): BotProjectileThreat | null {
    for (const p of projectiles) {
      if (p.lethalAttacker === self) continue;
      if (p.lethalAttacker && self.isProtectedAlly(p.lethalAttacker)) continue;

      const dx = self.position.x - p.positionX;
      const dz = self.position.z - p.positionZ;
      const dist = Math.hypot(dx, dz);
      if (dist > 3.8 || dist < 0.05) continue;

      const pSpd = Math.hypot(p.velocityX, p.velocityZ);
      if (pSpd < 0.01) continue;
      const dot = (p.velocityX / pSpd) * (dx / dist) + (p.velocityZ / pSpd) * (dz / dist);
      if (dot > 0.8) {
        return p;
      }
    }
    return null;
  }
}
