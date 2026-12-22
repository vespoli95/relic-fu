// Open /tests/expansion.html on the Vite dev server. No WebGL or external services required.
import { Scene } from 'three';
import { ArenaBuilder as arena } from '../src/arena/arenaBuilder';
import { ARENA_THEME_BLUEPRINTS as maps } from '../src/arena/arenaThemeBlueprints';
import { ClassCatalog } from '../src/classes/classCatalog';
import { ConfigManager as config } from '../src/config/configManager';
import { createDefaultConfig, ClassId, ARENA_COUNT } from '../src/config/types';
import { MatchManager as match } from '../src/core/matchManager';
import { VisualFactory } from '../src/core/visualFactory';
import { CombatProjectile as projectiles } from '../src/combat/combatProjectile';

function check(condition, message) {
  if (!condition) throw Error(message);
}

function checkSealPlacement(bp) {
  const { arenaWidth: w, arenaDepth: d } = config.current.arena;
  const label = bp.name + ' ' + w + 'x' + d;
  check(arena.runes.length === bp.pads.length, label + ' missing seal');
  for (const [i, { center: p, radius }] of arena.runes.entries()) {
    check(arena.isPointInsidePlayableFloor(p.x,p.z,radius) &&
      !arena.overlapsAnyObstacle(p.x,p.z,radius), label + ' seal access');
    for (const { center: q } of arena.runes.slice(0,i)) {
      check(p.distanceTo(q) > radius * 2, label + ' overlapping seals');
    }
    for (const spawn of arena.spawnPoints) {
      check(Math.hypot(spawn.x-p.x, spawn.z-p.z) > radius + .7, label + ' seal on spawn');
    }
    // The swim trigger is inset .25 and stone corners extend a further .4.
    for (const m of arena.getMoatBounds()) {
      const dx = Math.max(0, m.minX - p.x - .65, p.x - m.maxX - .65);
      const dz = Math.max(0, m.minZ - p.z - .65, p.z - m.maxZ - .65);
      check(Math.hypot(dx,dz) > radius * 1.065, label + ' seal on pool rim');
    }
  }
}

function checkRune(bp) {
  const [f, rival] = match.fighters;
  const seal = arena.runes[0];
  f.position.copy(seal.center);
  f.position.x += .4;
  rival.position.copy(f.position);
  rival.position.z += .5;
  f.abilityCooldownTimer = 4;
  f.currentHealth = 2;
  const shots = [];
  let speed = 1;
  shots.push({ position: seal.center, boostSpeed: k => speed *= k });
  const step = (dt, active = true) => seal.update(dt, dt, active, [f, rival], shots, arena.runeBlocked);
  const initial = seal.remaining;
  step(5, false);
  check(initial === seal.remaining && speed === 1, bp.name + ' countdown');
  if (seal.hazard) {
    rival.airborneState = true;
    step(initial - .5);
    check(f.currentHealth === 2 && f.slowTimer <= 0, bp.name + ' warning');
  }
  step(seal.hazard ? .51 : .016);
  step(.016);
  check(seal.remaining > 0, bp.name + ' failed to trigger');
  if (seal.hazard) check(rival.currentHealth === rival.maxHealth && rival.slowTimer <= 0, bp.name + ' jump');
  const effects = {
    sun: f.hasAegisWard && f.speedBuffMult > 1,
    tide: f.isAirborne && speed === 1.45,
    arcane: f.abilityCooldownTimer === 0,
    thorn: rival.slowTimer > 0,
    lava: f.currentHealth === 1,
    frost: f.slowTimer > 0,
    sand: f.knockbackVel.x < 0,
    bloom: f.currentHealth === 3,
    time: speed === .65 && f.abilityCooldownTimer === 2,
    storm: f.currentHealth === 1,
  };
  check(effects[bp.rune], bp.name + ' effect');
}

function checkAttack(id, special, teams = false) {
  config.current.match.teamMode = teams;
  match.startNewMatch();
  const caster = match.fighters[id];
  const target = match.fighters[id % 2];
  caster.position.set(0,0,-2);
  caster.facing.set(0,0,1);
  target.position.set(0,0,special && id !== ClassId.Bandit ? 1 : -.5);
  if (special) {
    caster.handleAbilityInput({abilityPressed:true});
    check(caster.abilityCooldownNormalized === 1, 'Ability cooldown');
    caster.handleAbilityInput({abilityPressed:true});
    if (id === ClassId.Priest) {
      check(projectiles.allActive.length === 7, 'Holy bolt count');
      check(caster.speedBuffMult > 1, 'Holy Volley haste');
    }
    if (id === ClassId.Bandit) {
      check(caster.isStealthed && caster.isAmbushReady, 'Smoke Bomb stealth');
      check((target.slowTimer > 0) === !teams, 'Smoke Bomb slow or friendly fire');
      caster.handlePrimaryAttackInput({throwPressed:true}, 1/60);
      check(!caster.isStealthed && target.isAlive === teams, 'Ambush KO or friendly fire');
      return;
    }
  } else {
    caster.handlePrimaryAttackInput({throwPressed:true}, 1/60);
  }
  for (let i=0;i<18;i++) projectiles.updateAll(1/60,match.fighters);
  const damage = id === ClassId.Witch || (special && id === ClassId.Priest) ? 1 : 2;
  check(target.currentHealth === target.maxHealth - (teams ? 0 : damage), caster.tuning.displayName + ' damage or friendly fire');
  if (special && !teams && id === ClassId.Witch) check(target.slowTimer > 0, 'Winter Hex slow');
}

function run() {
  const scene = new Scene();
  VisualFactory.attachScene(scene);
  arena.attachScene(scene);
  match.init(scene);
  const old = createDefaultConfig();
  delete old.classes.witch;
  config.sanitize(old);
  check(old.classes.witch.abilityName === 'Winter Hex', 'Legacy config');
  check(maps.length === 10 && ARENA_COUNT === 10 && ClassCatalog.all.length === 8, 'Catalog counts');
  for (const def of ClassCatalog.all) {
    match.addBotToFirstOpenSlot();
    match.setSlotClass(def.id, def.id);
  }
  for (const bp of maps) {
    match.startNextRound();
    check(arena.currentArenaThemeIndex === bp.id, bp.name + ' rotation');
    for (const [x,z] of arena.arenaPolygon) {
      check(arena.arenaPolygon.some(([a,b]) => a === -x && b === -z), bp.name + ' opposing walls');
    }
    check(match.fighters.every(f => f.currentHealth === 5), bp.name + ' starting health');
    check(match.fighters.length === 8, bp.name + ' fighter count');
    for (const f of match.fighters) {
      const p = f.position;
      check(arena.isPointInsidePlayableFloor(p.x,p.z,.7) && !arena.isInMoat(p) &&
        !arena.overlapsAnyObstacle(p.x,p.z,.7), bp.name + ' spawn ' + f.slotIndex);
    }
    checkSealPlacement(bp);
    checkRune(bp);
  }
  match.startNextRound();
  check(arena.currentArenaThemeIndex === 1, 'Rotation wrap');
  for (const id of [ClassId.Bandit, ClassId.Warlord, ClassId.Witch, ClassId.Priest]) {
    checkAttack(id,false);
    checkAttack(id,true);
    checkAttack(id,true,true);
  }
  match.returnToLobby();
  config.current.match.teamMode = false;
  match.initializeDefaultSlots();
  match.assignPhoneToSlot('one');
  match.assignPhoneToSlot('two');
  match.startNewMatch();
  const tick = n => { for (let i = 0; i < n; i++) match.update(1/60); };
  tick(240);
  const [first, second] = match.fighters;
  const dash = { dashPressed: true, moveX: 1, moveZ: 0 };
  first.handleDashInput(dash);
  check(first.isDashing, 'Dash start');
  tick(40);
  first.handleDashInput(dash);
  check(!first.isDashing && first.dashCooldownNormalized > 0, 'Dash blocked during cooldown');
  tick(40);
  first.handleDashInput(dash);
  check(first.isDashing, 'Dash recharged');
  second.receiveLethalHit(first, first.facingDirection, 'test');
  for (let i = 0; i < 180 && match.state !== 'Standings'; i++) tick(1);
  check(match.state === 'Standings' && match.countdownRemaining === 3, 'Standings countdown');
  tick(179);
  check(match.state === 'Standings', 'No early start');
  tick(1);
  check(match.state === 'Playing' && match.roundNumber === 2, 'Automatic round without phone votes');
  match.returnToLobby();
  const saved = { ...config.current.arena };
  for (const [arenaWidth, arenaDepth] of [[14,10], [16,12], [28,18], [52,36]]) {
    for (const bp of maps.filter(map => map.interactables.moats)) {
      Object.assign(config.current.arena, { arenaWidth, arenaDepth, arenaPreset: bp.id });
      arena.buildArena();
      checkSealPlacement(bp);
    }
  }
  Object.assign(config.current.arena, saved);
}

const results = document.getElementById('results');
try {
  run();
  results.textContent = 'PASS — 10 arenas, 80 spawns, pool clearance at 5 sizes, 10 seal powers, 8 fighters and new attacks in solo and team combat.';
} catch (error) {
  results.textContent = 'FAIL — ' + error.message;
  throw error;
}
