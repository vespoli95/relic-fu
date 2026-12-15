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

export class BotInputSource implements IInputSource {
  readonly kind = 'bot' as const;

  private decisionTimer = 0;
  private attackThinkCooldown = 0.6;
  private dodgeThinkCooldown = 0.4;
  private abilityThinkCooldown = 2.4;
  private hesitationTimer = 0;
  private meleeWindupTimer = 0;
  private aimOffsetDeg = 0;
  private smoothedAimX = 0;
  private smoothedAimZ = 1;
  private chargeGoal = 0;
  private chargingBow = false;
  private chargeElapsed = 0;
  private strafeSign = 1;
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

    let decisionTick = false;
    if (this.decisionTimer <= 0) {
      decisionTick = true;
      this.decisionTimer = 0.45 + Math.random() * 0.45;
      if (Math.random() < 0.35) this.strafeSign = -this.strafeSign;
      // Refresh random aim inaccuracy offset
      const maxErrDeg = (1 - diff) * 32;
      this.aimOffsetDeg = (Math.random() * 2 - 1) * maxErrDeg;
      // Occasional human-like hesitation / pause
      if (Math.random() < (1 - diff) * 0.28) {
        this.hesitationTimer = 0.22 + Math.random() * 0.23;
      }
    }

    // 1. Occasional dodge or deflect of close incoming projectiles
    if (this.dodgeThinkCooldown <= 0) {
      const threat = this.findIncomingThreat(self, world.projectiles);
      if (threat) {
        this.dodgeThinkCooldown = 0.5 + (1 - diff) * 0.65;
        if (Math.random() < 0.3 + diff * 0.55) {
          const spd = Math.hypot(threat.velocityX, threat.velocityZ) || 1;
          const vx = threat.velocityX / spd;
          const vz = threat.velocityZ / spd;
          frame.moveX = vz * this.strafeSign;
          frame.moveZ = -vx * this.strafeSign;

          if (Math.random() < diff * 0.3) {
            if (self.classDef.id === ClassId.Templar && self.abilityCooldownNormalized <= 0) {
              frame.abilityPressed = true;
            } else {
              frame.dashPressed = true;
            }
          }
          return frame;
        }
      }
    }

    // 2. Find nearest visible enemy
    const target = this.findTarget(self, world.fighters);
    if (!target) {
      this.meleeWindupTimer = 0;
      const distFromCenter = Math.hypot(self.position.x, self.position.z);
      if (distFromCenter > 2) {
        frame.moveX = -self.position.x / distFromCenter;
        frame.moveZ = -self.position.z / distFromCenter;
      }
      return frame;
    }

    const tx = target.position.x - self.position.x;
    const tz = target.position.z - self.position.z;
    const distToTarget = Math.hypot(tx, tz);
    const dirX = distToTarget > 0.01 ? tx / distToTarget : 0;
    const dirZ = distToTarget > 0.01 ? tz / distToTarget : 1;

    // Aim with difficulty-scaled offset and smoothed tracking lag
    const yawRad = (this.aimOffsetDeg * Math.PI) / 180;
    const cos = Math.cos(yawRad);
    const sin = Math.sin(yawRad);
    const desiredAimX = dirX * cos + dirZ * sin;
    const desiredAimZ = -dirX * sin + dirZ * cos;
    const trackRate = Math.min(1, (3.0 + diff * 7.0) * dt);
    this.smoothedAimX += (desiredAimX - this.smoothedAimX) * trackRate;
    this.smoothedAimZ += (desiredAimZ - this.smoothedAimZ) * trackRate;
    const aimLen = Math.hypot(this.smoothedAimX, this.smoothedAimZ) || 1;
    frame.aimX = this.smoothedAimX / aimLen;
    frame.aimZ = this.smoothedAimZ / aimLen;

    // 3. Movement tailored to Melee vs Ranged (slower / hesitating at low diff)
    const strafeX = dirZ * this.strafeSign;
    const strafeZ = -dirX * this.strafeSign;
    let mx = 0;
    let mz = 0;

    if (this.hesitationTimer <= 0) {
      if (self.classDef.isMelee) {
        mx = dirX + strafeX * 0.45;
        mz = dirZ + strafeZ * 0.45;
        if (
          decisionTick &&
          distToTarget > 6.0 &&
          distToTarget < 11 &&
          self.dashCooldownNormalized <= 0 &&
          Math.random() < diff * 0.08
        ) {
          frame.dashPressed = true;
        }
      } else {
        mx = strafeX * 0.65;
        mz = strafeZ * 0.65;
        if (distToTarget > 10.5) {
          mx += dirX * 0.72;
          mz += dirZ * 0.72;
        } else if (distToTarget < 3.4) {
          mx -= dirX * 0.6;
          mz -= dirZ * 0.6;
        }
      }
    }

    // Stay inside Sudden Death ring
    const maxR = world.suddenDeathRadius - 1.8;
    const selfDist = Math.hypot(self.position.x, self.position.z);
    if (selfDist > maxR && selfDist > 0.01) {
      mx += (-self.position.x / selfDist) * 1.5;
      mz += (-self.position.z / selfDist) * 1.5;
    }

    const moveLen = Math.hypot(mx, mz);
    if (moveLen > 0.01) {
      const moveScale = 0.68 + diff * 0.28;
      frame.moveX = (mx / moveLen) * moveScale;
      frame.moveZ = (mz / moveLen) * moveScale;
      if (decisionTick && Math.random() < 0.08 + diff * 0.08) {
        frame.jumpPressed = true;
      }
    }

    // 4. Class-specific Primary Attack (cooldown-gated, readable melee windup)
    const cCfg = ConfigManager.current.combat;
    const resetAttackThink = () => {
      this.attackThinkCooldown = (0.55 + (1 - diff) * 0.95) * (0.75 + Math.random() * 0.5);
    };

    if (self.classDef.isMelee) {
      const strikeRange = cCfg.meleeRange * 1.15;
      if (distToTarget <= strikeRange) {
        if (this.attackThinkCooldown <= 0) {
          if (this.meleeWindupTimer <= 0) {
            this.meleeWindupTimer = 0.18 + (1 - diff) * 0.28;
          } else {
            this.meleeWindupTimer -= dt;
            if (this.meleeWindupTimer <= 0) {
              if (Math.random() < 0.45 + diff * 0.45) {
                frame.throwPressed = true;
                frame.throwHeld = true;
              }
              resetAttackThink();
            }
          }
        }
      } else {
        this.meleeWindupTimer = 0;
      }
    } else if (self.classDef.archetype === AttackArchetype.RangedBow) {
      const engageDist = Math.max(15, ConfigManager.current.arena.arenaWidth * 0.62);
      if (!this.chargingBow) {
        if (this.attackThinkCooldown <= 0 && distToTarget < engageDist) {
          if (Math.random() < 0.45 + diff * 0.45) {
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
      if (this.attackThinkCooldown <= 0 && distToTarget < engageDist) {
        if (Math.random() < 0.45 + diff * 0.45) {
          frame.throwPressed = true;
          frame.throwHeld = true;
        }
        resetAttackThink();
      }
    }

    // 5. Tactical Class Ability usage (always reset think timer)
    if (this.abilityThinkCooldown <= 0) {
      this.abilityThinkCooldown = 2.2 + (1 - diff) * 3.0 + Math.random() * 1.4;
      if (self.abilityCooldownNormalized <= 0) {
        let shouldCast = false;
        switch (self.classDef.id) {
          case ClassId.Templar:
            shouldCast = distToTarget < 5.5;
            break;
          case ClassId.Ranger:
            shouldCast = distToTarget > 3.5 && distToTarget < 14;
            break;
          case ClassId.Necromancer:
            shouldCast = distToTarget < 4.5 || (distToTarget > 6 && distToTarget < 12);
            break;
          case ClassId.Pyromancer:
            shouldCast = distToTarget < self.tuning.abilityRadius * 1.05;
            break;
          case ClassId.Shadowblade:
            shouldCast = distToTarget > 3.5 && distToTarget < 10.5;
            break;
        }

        if (shouldCast && Math.random() < 0.15 + diff * 0.35) {
          frame.abilityPressed = true;
        }
      }
    }

    return frame;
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
      if (dist > 3.5 || dist < 0.05) continue;

      const pSpd = Math.hypot(p.velocityX, p.velocityZ);
      if (pSpd < 0.01) continue;
      const dot = (p.velocityX / pSpd) * (dx / dist) + (p.velocityZ / pSpd) * (dz / dist);
      if (dot > 0.82) {
        return p;
      }
    }
    return null;
  }
}
