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
  if (seal.hazard) check(rival.currentHealth === 3 && rival.slowTimer <= 0, bp.name + ' jump');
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
  target.position.set(0,0,special ? 1 : -.5);
  if (special) {
    caster.handleAbilityInput({abilityPressed:true});
    check(caster.abilityCooldownNormalized === 1, 'Ability cooldown');
    caster.handleAbilityInput({abilityPressed:true});
    if (id === ClassId.Kitsune) check(projectiles.allActive.length === 7, 'Petal count');
  } else {
    caster.handlePrimaryAttackInput({throwPressed:true}, 1/60);
  }
  for (let i=0;i<18;i++) projectiles.updateAll(1/60,match.fighters);
  const damage = id === ClassId.Oracle || (special && id === ClassId.Kitsune) ? 1 : 2;
  check(target.currentHealth === (teams ? 3 : 3-damage), caster.tuning.displayName + ' damage or friendly fire');
  if (special && !teams && id === ClassId.Oracle) check(target.slowTimer > 0, 'Polar Star slow');
}

function run() {
  const scene = new Scene();
  VisualFactory.attachScene(scene);
  arena.attachScene(scene);
  match.init(scene);
  const old = createDefaultConfig();
  delete old.classes.oracle;
  config.sanitize(old);
  check(old.classes.oracle.abilityName === 'Polar Star', 'Legacy config');
  check(maps.length === 10 && ARENA_COUNT === 10 && ClassCatalog.all.length === 8, 'Catalog counts');
  for (const def of ClassCatalog.all) {
    match.addBotToFirstOpenSlot();
    match.setSlotClass(def.id, def.id);
  }
  for (const bp of maps) {
    match.startNextRound();
    check(arena.currentArenaThemeIndex === bp.id, bp.name + ' rotation');
    check(match.fighters.length === 8, bp.name + ' fighter count');
    for (const f of match.fighters) {
      const p = f.position;
      check(arena.isPointInsidePlayableFloor(p.x,p.z,.7) && !arena.isInMoat(p) &&
        !arena.overlapsAnyObstacle(p.x,p.z,.7), bp.name + ' spawn ' + f.slotIndex);
    }
    for (const { center: p } of arena.runes) {
      check(!arena.overlapsAnyObstacle(p.x,p.z,.9) && !arena.isInMoat(p), bp.name + ' seal access');
    }
    checkRune(bp);
  }
  match.startNextRound();
  check(arena.currentArenaThemeIndex === 1, 'Rotation wrap');
  for (const id of [ClassId.Warlord, ClassId.Oracle, ClassId.Kitsune]) {
    checkAttack(id,false);
    checkAttack(id,true);
    checkAttack(id,true,true);
  }
  match.returnToLobby();
}

const results = document.getElementById('results');
try {
  run();
  results.textContent = 'PASS — 10 arenas, 80 spawns, 10 seal powers, 8 fighters and new attacks in solo and team combat.';
} catch (error) {
  results.textContent = 'FAIL — ' + error.message;
  throw error;
}
