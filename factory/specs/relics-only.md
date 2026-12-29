# Relics only

**Status:** on dev

> Remove all other effects that you pick up besides relics

- Only relics give you an effect. The glowing seals go from six arenas: shield and speed, leap, ability recharge, snare, heart, half-time.
- They're painted out of the floors too, and those arena cards get new tips.
- Seals that hurt or slow you stay: lava, ice, sand, lightning. So do portals and barrels.
- Fountains lose their shield, blast and floating crystal, and stay as scenery.

**Questions:** none. Ant said yes to the fountains.

---

*Agent notes. Ant can skip these.*

- **Lane:** core systems, with floor art. Gate 2 applies: the six floors and cards before and after, and a fountain.
- **Before** (`dev` at `a4c1918`): a search of everything that grants a shield, speed, health, recharge or leap found only `ArenaRune.cs`, `SunstoneFountain` in `ArenaInteractables.cs`, relics and the characters' own abilities. Crates drop nothing.
- **Details:**
  - Seals go from arenas 1 sun, 2 tide, 3 arcane, 4 thorn, 8 bloom, 9 time, two in each. Empty their `Pads` in `Layouts.json` and cut those cases from `ArenaRune`, with the tide and time seals' effect on shots. Hazards stay in 5, 6, 7 and 10. `PortChecks.cs` wants two pads in every arena: ask that of hazard arenas only.
  - Floors: paint the seals and the lines to them out of `Arenas/(id).jpg`, as `fewer-pillars-new-walls.md` did. Check `Arenas/Bare/` for 3, 8 and 9.
  - Fountains are in arenas 1, 3 and 4. If yes: drop charge, ward, blast, crystal and `CenterWellStyle`, keep the water and the collision, and take the two fountain values out of `OnlineFrame`. Relics still keep away from them.
  - Then unused: `LaunchFromRune`, `BoostSpeed`. `Heal`, `Recharge`, `GrantHaste`, `GrantAegisWard` and the pickup sound are still used.
  - Balance: removing those two edits `FighterController.cs` and `CombatProjectile.cs`, so the gate runs. The Pyromancer was at 29%, close to the limit.
- **Text:** six new arena tips, in ten languages. Six old tips, SUN GUARD, HIGH TIDE, HALF TIME, ABILITY READY, +1 HEART and BRAMBLE SNARE go if nothing else uses them. If yes on fountains, SOLAR, ASTRAL and SYLVAN WARD! too.
- **Tests:**
  - No arena has a seal that helps you, and the four hazards still do their job (`EveryRuneDoesItsJob`, hazard arenas only).
  - Standing in a fountain gives nothing (replaces `TheFountainWardsWhoeverHoldsIt`).
  - A guest's hazard timers still follow the host's.
- **Playtest:**
  - Nothing left on the floor looks like something to pick up, except relics.
  - The six arenas still feel different from each other.
- **After building:** built on `a4c1918`. Shown to Ant on 2026-12-28, and he gave the go-ahead ("Yes") the same day.
  - Shown: mockups, not captures, of the six arenas and three fountains before and after, and the arena cards in English and German. Drawn outside Unity with the game's models, floors, lighting formulas and camera.
  - Not in the spec: the old seals were also in the pictures on the arena cards (`Menus/Arenas.jpg`, `ArenasSelected.jpg`), so they are painted out there. Those pictures are older than the castles and still show the old scenery.
  - `Bare/9_1.png` had a piece of a seal's line in it, so it changed too. "+1 HEART" stays, for the Blood Phial. The three `centerpiece` models are deleted.
  - On `dev` as `e93eff6`. GitHub passed everything on the first try: build, unit tests, combat playtest, online matches and character balance. Not tested: how it looks in the running game.
  - Win rates in GitHub's 112 duels, last measured run before (`0378b75`) and after. No character's numbers changed. Each fights only 28 duels, so several points are luck.

| | Templar | Warlord | Priest | Bandit | Ranger | Witch | Necromancer | Pyromancer |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Before | 71% | 64% | 57% | 54% | 46% | 43% | 36% | 29% |
| After | 57% | 54% | 50% | 57% | 50% | 39% | 61% | 32% |

- **Playtest verdict** (Ant, before merging to main):
