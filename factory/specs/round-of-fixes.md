# Round of fixes

**Status:** look approved on 2027-01-01, on main, waiting for the staging run

> -in champ select, the champ turning animation has a hard cut when the animation resets - fix
> -in champ select, there should be a short summary of what the champ does, and then you can go to "more details"
> -make the ranger and warlord lighter skin
> -change warlord name to dwarf
> -make the bandit more medieval-lore accuracte looking, he looks like he's in an american western now
> -randomness of champ selected should reset when you delete a player/fighter
> -first added bot shows up as "Keys 2" instead of "AI Bot"
> -rename AI Bot -> Bot
> -remove relics on/off button
> -end-round zoom in should last a bit longer and screen fade out to between-round screen
> -the pause menu art with the helmet, vines, flag looks artificially stretched short
> -relics should never spawn on the same spot in a game
> -hitboxes should be a bit more generous to hitters
> -increase the collision box around a fighter
> -halve leap rechardge time
> -make towers breakable too
> -make sure relics dont spawn clipping in water
> -make portals look less diablo-y and more conforming to the game style

- **Fighters:** the Warlord is now the Dwarf. He and the Ranger have lighter skin. The Bandit wears a hood.
- **Lobby:** fighter summaries, smooth turning, "Bot" labels, a "+ Keyboard 2" button, no relics button.
- **Fights:** attacks reach 0.2 m further, bodies are wider, leaps recharge twice as fast.
- **Arenas:** towers break in three hits, portals are stone arches, relics stay dry and never reuse a spot.
- **Round end:** a longer zoom, then a fade.
- **Pause:** unsquashed art.

**Questions:** none.

---

*Agent notes. Anthony can skip these.*

- **Lane:** both.
- **Details:**
  - **Turning:** the turn itself was smooth. The recorded `Idle` loop ends away from its start, every 4 seconds. `FighterMotion.CloseLoop` closes all loops when they load, so `Run`, `Swim`, `Float` and `Ambush` are smooth in fights too.
  - **Numbers:** `hitMargin` .2 (new), `BodyRadius` .52 to .62 before scale, `dashRecoveryDelay` 1 to .5 (also halved in both presets), `roundEndDelay` 2.2 to 3.4 and `roundFadeSeconds` .5 (new). Config version 10 moves old saves that still have the game's own numbers.
  - **Towers** are the pillars. They are `BreakableWall`s with a collider, and use the spare bits of the walls' number online.
  - **Relics** keep 3.5 m from earlier ones in the match, and at least 1.2 m in a long one. Only when an arena is full (about 50 relics, fewer in a small custom size) are the oldest five spots free again. Dropped relics move to the bank.
  - **Models:** `factory/fighters/edit_fighters.py` changes the packed rigs. `make_props.py` makes the arches. `ClassId.Warlord` and its file names stay, for saves and online messages.
  - The switch in **Settings > Tuning** for relics stays. Only the button in the match rules is gone.
- **Text:** eight summaries, "Dwarf", "More details" and "+ KEYBOARD 2" are new, and the credits name the Dwarf. "Warlord", "AI BOT", "RELICS" and "Details" are gone.
- **Tests:** unit tests for the loops, seats, labels, summaries, hit margin, distance, towers, relic spots, fade and old saves. The playtest also breaks a tower. The fuzz test checks relic spots, water, the fade, broken towers, the second keyboard and the new numbers.
- **After building:** compiled against Unity 6000.7 without errors, but not run in Unity. Anthony was shown mockups made outside Unity from the game's own models, pictures, texts and shaders.
  - Reviewed again on top of the fuzzing update (`0d07a95`). Found and fixed: relics could stop coming for the rest of a long match in a small custom arena.
  - Unit tests passed on 2027-01-01 (run `53192567676`, 95.8%), after the barrel test moved its rival out of the fireball's wider blast.
  - Staging (run `53194041435`): online matches passed, and fuzzing reached 90.0% and 477 of 478 situations without a bug. Balance passed, but the spread grew: Ranger 71%, Dwarf 68%, Witch 64%, Templar 50%, Necromancer 43%, Priest 43%, Bandit 36%, Pyromancer 25%. Before it was 32% to 61%. No numbers were changed for it.
  - The playtest's online fight failed in that run without a knockout. Emptied seats get random fighters now, so the test seats one of each itself.
  - Seen on the way: the main menu and settings squeeze the same margin art, less than the pause menu did.
