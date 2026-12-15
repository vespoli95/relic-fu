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
  private chargeGoal = 0;
  private chargingBow = false;
  private chargeElapsed = 0;
  private strafeSign = 1;
  private abilityThinkCooldown = 1.6;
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
    this.abilityThinkCooldown -= dt;
    if (this.decisionTimer <= 0) {
      this.decisionTimer = 0.28 + Math.random() * (0.65 - 0.28);
      if (Math.random() < 0.35) this.strafeSign = -this.strafeSign;
    }

    // 1. Dodge or deflect incoming projectiles
    const threat = this.findIncomingThreat(self, world.projectiles);
    if (threat) {
      const spd = Math.hypot(threat.velocityX, threat.velocityZ) || 1;
      const vx = threat.velocityX / spd;
      const vz = threat.velocityZ / spd;
      // Perpendicular in XZ: cross((0,1,0), (vx, 0, vz)) = (vz, 0, -vx)
      frame.moveX = vz * this.strafeSign;
      frame.moveZ = -vx * this.strafeSign;

      if (Math.random() < diff * 0.8) {
        if (self.classDef.id === ClassId.Templar && self.abilityCooldownNormalized <= 0) {
          frame.abilityPressed = true;
        } else {
          frame.dashPressed = true;
        }
      }
      return frame;
    }

    // 2. Find nearest visible enemy
    const target = this.findTarget(self, world.fighters);
    if (!target) {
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

    // Aim with difficulty-scaled jitter
    const aimJitterDeg = (1 - diff) * 16;
    const yawDeg = Math.sin(world.elapsedTime * 3 + self.slotIndex) * aimJitterDeg;
    const yawRad = (yawDeg * Math.PI) / 180;
    const cos = Math.cos(yawRad);
    const sin = Math.sin(yawRad);
    frame.aimX = dirX * cos + dirZ * sin;
    frame.aimZ = -dirX * sin + dirZ * cos;

    // 3. Movement tailored to Melee vs Ranged
    const strafeX = dirZ * this.strafeSign;
    const strafeZ = -dirX * this.strafeSign;
    let mx = 0;
    let mz = 0;

    if (self.classDef.isMelee) {
      mx = dirX + strafeX * 0.42;
      mz = dirZ + strafeZ * 0.42;
      if (
        distToTarget > 5.5 &&
        distToTarget < 11 &&
        self.dashCooldownNormalized <= 0 &&
        Math.random() < diff * 0.03
      ) {
        frame.dashPressed = true;
      }
    } else {
      mx = strafeX * 0.72;
      mz = strafeZ * 0.72;
      if (distToTarget > 10.5) {
        mx += dirX * 0.75;
        mz += dirZ * 0.75;
      } else if (distToTarget < 4.8) {
        mx -= dirX * 0.7;
        mz -= dirZ * 0.7;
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
      frame.moveX = mx / moveLen;
      frame.moveZ = mz / moveLen;
    }

    // 4. Class-specific Primary Attack
    const cCfg = ConfigManager.current.combat;
    if (self.classDef.isMelee) {
      const strikeRange = cCfg.meleeRange * 1.25;
      if (distToTarget <= strikeRange && Math.random() < 0.12 + diff * 0.3) {
        frame.throwPressed = true;
        frame.throwHeld = true;
      }
    } else if (self.classDef.archetype === AttackArchetype.RangedBow) {
      const engageDist = Math.max(15, ConfigManager.current.arena.arenaWidth * 0.62);
      if (!this.chargingBow) {
        if (distToTarget < engageDist && Math.random() < 0.04 + diff * 0.08) {
          this.chargingBow = true;
          this.chargeElapsed = 0;
          this.chargeGoal = 0.18 + Math.random() * (cCfg.arrowMaxChargeTime * 0.95 - 0.18);
        }
      } else {
        this.chargeElapsed += dt;
        if (this.chargeElapsed < this.chargeGoal) {
          frame.throwHeld = true;
        } else {
          this.chargingBow = false;
          frame.throwReleased = true;
        }
      }
    } else {
      const engageDist = Math.max(14, ConfigManager.current.arena.arenaWidth * 0.56);
      if (distToTarget < engageDist && Math.random() < 0.035 + diff * 0.075) {
        frame.throwPressed = true;
        frame.throwHeld = true;
      }
    }

    // 5. Tactical Class Ability usage
    if (this.abilityThinkCooldown <= 0 && self.abilityCooldownNormalized <= 0) {
      let shouldCast = false;
      switch (self.classDef.id) {
        case ClassId.Templar:
          shouldCast = distToTarget < 6.0;
          break;
        case ClassId.Ranger:
          shouldCast = distToTarget > 3.5 && distToTarget < 14;
          break;
        case ClassId.Necromancer:
          shouldCast = distToTarget < 4.5 || (distToTarget > 6 && distToTarget < 12);
          break;
        case ClassId.Pyromancer:
          shouldCast = distToTarget < self.tuning.abilityRadius * 1.15;
          break;
        case ClassId.Shadowblade:
          shouldCast = distToTarget > 3.5 && distToTarget < 11;
          break;
      }

      if (shouldCast && Math.random() < diff * 0.65) {
        frame.abilityPressed = true;
        this.abilityThinkCooldown = 1.2 + Math.random() * 1.3;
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
      if (dist > 4.8 || dist < 0.05) continue;

      const pSpd = Math.hypot(p.velocityX, p.velocityZ);
      if (pSpd < 0.01) continue;
      const dot = (p.velocityX / pSpd) * (dx / dist) + (p.velocityZ / pSpd) * (dz / dist);
      if (dot > 0.75) {
        return p;
      }
    }
    return null;
  }
}
