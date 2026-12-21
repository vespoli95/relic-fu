import * as THREE from 'three';
import { SfxType, SoundFX } from '../audio/soundFX';
import { VisualFactory } from '../core/visualFactory';
import { FloatingTextOverlay } from '../ui/floatingTextOverlay';
import type { ArenaFighterRef, ArenaProjectileRef } from './arenaInteractables';
import type { RuneKind } from './arenaThemeBlueprints';

export const runeHints: Record<RuneKind, string> = {
  sun: 'Step on a sun seal for a shield and a burst of speed.',
  tide: 'Ride a tide seal to leap forward. Shots crossing it speed up.',
  arcane: 'Violet seals instantly recharge your special ability.',
  thorn: 'Step on a leaf seal to snare nearby rivals.',
  lava: 'Jump clear when the furnace vents flash red.',
  frost: 'Flashing ice slows fighters. Dash or jump over the freeze.',
  sand: 'Flashing sand traps pull grounded fighters toward the center.',
  bloom: 'Collect a blossom to recover one heart.',
  time: 'Clock seals halve ability time remaining and slow passing shots.',
  storm: 'Lightning strikes flashing seals. Jump clear or dash through.',
};

export function isHazard(kind: RuneKind): boolean {
  return kind === 'lava' || kind === 'sand' || kind === 'storm' || kind === 'frost';
}

export function runeRadius(kind: RuneKind, width: number, depth: number): number {
  return (isHazard(kind) ? 1.85 : 1.1) * Math.min(1, width / 36, depth / 22);
}

export const runeColors: Record<RuneKind, number> = {
  sun: 0xffb52a, tide: 0x16edff, arcane: 0xd57aff, thorn: 0x97ff44,
  lava: 0xff4b0c, frost: 0x2cbaff, sand: 0xffaf35, bloom: 0xff68b1,
  time: 0xffcc46, storm: 0x6dffff,
};

const ring = new THREE.RingGeometry(.88, 1, 40);
const diamond = new THREE.OctahedronGeometry(1);
const white = new THREE.MeshBasicMaterial({color: 0xfff6ce});
const warning = new THREE.MeshBasicMaterial({color: 0xff3822});
const ink = new THREE.MeshBasicMaterial({color: 0x252038});
const palette = new Map<RuneKind, THREE.MeshBasicMaterial>();

export class ArenaRune {
  readonly center: THREE.Vector3;
  private readonly gem: THREE.Mesh;
  private readonly halo: THREE.Mesh;
  private readonly material: THREE.MeshBasicMaterial;
  private readonly hazard: boolean;
  private readonly crossed = new WeakSet<ArenaProjectileRef>();
  private remaining: number;

  constructor(root: THREE.Group, private kind: RuneKind, x: number, z: number, index: number, readonly radius: number) {
    this.center = new THREE.Vector3(x, .062, z);
    this.hazard = isHazard(kind);
    this.remaining = this.hazard ? 3 + index * 1.15 : 0;
    if (!palette.has(kind)) palette.set(kind, new THREE.MeshBasicMaterial({color: runeColors[kind]}));
    this.material = palette.get(kind)!;
    this.halo = new THREE.Mesh(ring, this.material);
    this.halo.rotation.x = -Math.PI / 2;
    this.halo.position.copy(this.center);
    this.gem = new THREE.Mesh(diamond, this.material);
    this.gem.scale.set(.36,.55,.36);
    this.gem.position.copy(this.center);
    root.add(this.halo, this.gem);
  }

  private erupt(): void {
    const parent = this.halo.parent;
    if (!parent) return;
    const bolt = this.kind === 'storm';
    const dust = this.kind === 'sand';
    const shards = new THREE.InstancedMesh(diamond, this.material, bolt ? 6 : 12);
    shards.position.copy(this.center);
    shards.frustumCulled = false;
    parent.add(shards);
    const pose = new THREE.Object3D();
    let t = 0;
    VisualFactory.registerEffect({
      update: dt => {
        t += dt * (bolt ? 3.6 : 2.3);
        if (t >= 1) return false;
        const h = Math.sin(Math.PI*t);
        for (let i=0; i<shards.count; i++) {
          if (bolt) {
            pose.position.set(.25, i*1.28+.64, 0);
            pose.rotation.z = (i%2 ? 1 : -1)*.39;
            pose.scale.set(.23*h,.97,.24*h);
          } else {
            const a = i*Math.PI/6 + (dust ? t*4 : .04);
            const r = dust ? this.radius*.93*(1-t) : this.radius*(i%2 ? .79 : .44);
            pose.position.set(Math.cos(a)*r, dust ? t*1.4 : .18, Math.sin(a)*r);
            const width = Math.min(.26, this.radius * .2);
            pose.scale.set(width, h*(dust ? .64 : this.kind==='lava' ? 2.9 : 1.43),width);
          }
          pose.updateMatrix();
          shards.setMatrixAt(i,pose.matrix);
        }
        shards.instanceMatrix.needsUpdate = true;
        return true;
      },
      dispose: () => { shards.removeFromParent(); shards.dispose(); },
    });
  }

  update(dt: number, time: number, active: boolean, fighters: readonly ArenaFighterRef[],
    shots: readonly ArenaProjectileRef[], blocked: (a: ArenaFighterRef, b: ArenaFighterRef) => boolean): void {
    const pos = this.center;
    if (active) this.remaining = Math.max(0, this.remaining - dt);
    const flashing = this.hazard && this.remaining < 1.35;
    this.gem.visible = !this.hazard && this.remaining === 0;
    this.gem.rotation.y = time * 2.4;
    this.gem.position.y = .69 + Math.sin(time * 3 + pos.x) * .15;
    this.halo.material = flashing ? (Math.sin(time * 13) > 0 ? warning : white)
      : this.remaining ? ink : this.material;
    this.halo.scale.setScalar(this.radius * (flashing ? .35 + .65 * (1 - this.remaining / 1.35) : 1));
    if (!active) return;

    if (this.kind === 'time' || this.kind === 'tide') {
      for (const p of shots) {
        if (this.crossed.has(p) || Math.hypot(p.position.x-pos.x,p.position.z-pos.z) > this.radius) continue;
        this.crossed.add(p);
        p.boostSpeed(this.kind === 'time' ? .65 : 1.45);
        VisualFactory.spawnBurst(p.position, this.material.color, 5, 3, .2, .12);
      }
    }
    if (this.remaining > 0) return;
    const color = this.material.color;
    if (this.hazard) {
      this.remaining = this.kind === 'storm' ? 5.75 : 5;
      VisualFactory.spawnRingPulse(pos, color, .15, this.radius, .33);
      this.erupt();
      VisualFactory.spawnBurst(pos, color, 10, 6, .35, .18);
      SoundFX.play(SfxType.Clash, .35, .12, pos.x);
    }
    for (const f of fighters) {
      if (!f.isAlive || f.isAirborne || f.isSwimming || f.position.y > .35) continue;
      const dx = f.position.x - pos.x, dz = f.position.z - pos.z;
      if (Math.hypot(dx, dz) > this.radius) continue;
      if (this.hazard) {
        if (f.isDashing || f.isInvulnerable) continue;
        const dir = new THREE.Vector3(dx, 0, dz).normalize();
        if (this.kind === 'frost') f.applySlow(.34, 1.6);
        else if (this.kind === 'sand') {
          f.applyKnockback(dir.multiplyScalar(-12));
          f.applySlow(.45, 1);
        } else f.receiveHit(null, dir, 1, this.kind === 'lava' ? 'Furnace vent' : 'Lightning');
        continue;
      }

      let label: string;
      switch (this.kind) {
        case 'sun':
          f.grantAegisWard(2.2);
          f.applySpeedBuff(1.32, 2.2);
          label = 'SUN GUARD';
          break;
        case 'tide':
          f.launchFromRune();
          label = 'HIGH TIDE';
          break;
        case 'arcane':
        case 'time':
          if (!f.reduceAbilityCooldown(this.kind === 'time' ? .5 : 1)) continue;
          label = this.kind === 'time' ? 'HALF TIME' : 'ABILITY READY';
          break;
        case 'bloom':
          if (!f.restoreHeart()) continue;
          label = '+1 HEART';
          break;
        case 'thorn': {
          let caught = false;
          for (const other of fighters) {
            if (other === f || !other.isAlive || f.isProtectedAlly(other) || other.isInvulnerable ||
                other.position.distanceToSquared(pos) > 36 || blocked(f,other)) continue;
            caught = true;
            other.applySlow(.32, 1.65);
          }
          if (!caught) continue;
          VisualFactory.spawnRingPulse(pos, color, .4, 6, .35);
          label = 'BRAMBLE SNARE';
          break;
        }
        default: continue;
      }
      this.remaining = this.kind === 'tide' ? 2.5 : this.kind === 'bloom' ? 14 : 8;
      VisualFactory.spawnBurst(this.gem.position, color, 10, 6, .35, .16);
      SoundFX.play(SfxType.ShrinePickup, .65, .07, pos.x);
      FloatingTextOverlay.spawn(f.position, label, color, .85);
      break;
    }
  }
}
