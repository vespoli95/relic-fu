import { playtest } from './host.mjs';

const repeats = Number(process.env.REPEATS ?? 2);
if (!Number.isInteger(repeats) || repeats < 1) throw Error('REPEATS must be a positive integer');

// Replay identical seeds with both spawn orders. Bots plan, but actions go
// through the phone input buffer at 25 Hz, with no mouse cursor targeting.
await playtest(async ({ host }) => {
  const results = await host.evaluate(async ({ repeats, charged }) => {
    const { BotInputSource } = await import('/src/input/botInputSource.ts');
    const { ClassCatalog } = await import('/src/classes/classCatalog.ts');
    const { ClassId } = await import('/src/config/types.ts');
    const names = ClassCatalog.all.map(c => c.tuning.displayName);
    const rows = [];
    for (let i = 0; i < 2; i++) match.assignPhoneToSlot('test' + i);
    for (let a = 0; a < names.length; a++) {
      for (let b = a + 1; b < names.length; b++) {
        const scores = { pair: names[a] + ' / ' + names[b], first: 0, second: 0, draw: 0, timeout: 0 };
        for (let map = 1; map <= 4; map++) {
          cfg.arena.arenaPreset = map;
          for (let trial = 0; trial < repeats; trial++) {
            for (const ids of [[a,b], [b,a]]) {
              let seed = 1234 + map * 100 + trial;
              Math.random = () => ((seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0) / 2 ** 32);
              ids.forEach((id, i) => match.setSlotClass(i, id));
              match.startNewMatch();
              while (match.state === 'Countdown') tick();
              let elapsedTime = 0;
              const players = match.fighters.map(() => new BotInputSource(() => ({
                fighters: match.fighters, projectiles: projectiles.allActive,
                suddenDeathRadius: match.currentSuddenDeathRadius, elapsedTime,
              })));
              let seq = 0;
              for (let step = 0; step < 180 * 60 && match.isGameplayActive; step++) {
                if (step * 25 >= seq * 60) {
                  seq++;
                  match.fighters.forEach((fighter, i) => {
                    const frame = players[i].pollInput(fighter, match.timeScale / 25);
                    // A second strategy tests whether low Ranger win rates are
                    // just an artifact of the standard bot choosing short draws.
                    if (charged && fighter.classDef.id === ClassId.Ranger) {
                      const ready = fighter.primaryCooldownNormalized <= 0;
                      frame.throwReleased = fighter.chargeNormalized >= 0.8;
                      frame.throwHeld = ready && !frame.throwReleased &&
                        (fighter.chargeNormalized > 0 || frame.throwHeld);
                    }
                    room.getInputSourceForSlot(i).applyPacket({
                      type: 'input', seq, moveX: frame.moveX, moveZ: frame.moveZ,
                      aimX: frame.aimX, aimZ: frame.aimZ, attackHeld: frame.throwHeld,
                      attackPressed: frame.throwPressed, attackReleased: frame.throwReleased,
                      jumpPressed: frame.jumpPressed, dashPressed: frame.dashPressed,
                      abilityPressed: frame.abilityPressed,
                    });
                  });
                }
                elapsedTime += match.timeScale / 60;
                tick();
              }
              const winner = match.standings.find(s => s.wonRound);
              if (match.isGameplayActive) scores.timeout++;
              else if (!winner) scores.draw++;
              else scores[winner.classId === a ? 'first' : 'second']++;
              match.returnToLobby();
            }
          }
        }
        rows.push(scores);
      }
    }
    return rows;
  }, { repeats, charged: process.env.CHARGED === '1' });
  console.table(results);
  if (results.some(row => row.timeout)) throw Error('Duel failed to finish in 180 seconds');
});
