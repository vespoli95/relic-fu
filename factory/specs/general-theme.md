# General theme

**Status:** on dev

> Make all objects, effects fit a general theme
>
> I think I'll keep the overall theme of the game to be a kind of digitized medieval one

- Effects look like manuscript drawings in chunky pixels: flat colours, dark outlines, slightly choppy motion.
- Neon, smooth balls and see-through discs go. Soul bolts become skulls, relics get symbols. The Priest's bolts stay as they were.
- Red-and-ivory edges mean danger. Sudden death marks the deadly outside, not the safe inside.
- Fighters, menus, HUD, sounds and damage stay. Arena props get their own spec.

**Questions:** none. Ant chose chunky pixels.

---

*Agent notes. Anthony can skip these.*

**Style rule.** Arena props follow lines 1 to 4 too.

1. **Colour:** only these flat inks: gold `F2C23D`, ember `F07A1E`, ivory `FFF6CE`, leaf `7CC242`, teal `2FB5C4`, ice `BFEAF2`, violet `A66BE0`, oak `8A5A2E`, iron `4A505E`, plus outline `090B12`. Exceptions: class and team rings, each arena's rune colour, which is painted into its floor, and relics, which have pastels and clean-cut auras (`pastel-auras.md`).
2. **Shape:** straight-cut pieces only: square tile, dart, diamond, cross, shield, open ring, or a symbol built from tiles. No spheres, capsules or filled see-through discs. The Priest's bolt is the one exception: Ant asked for the old one back.
3. **Edge and glow:** a dark outline on everything. Only fire, runes, relics and the core of a spell are brighter than their ink, and nothing turns white except a hit flash.
4. **Digitized:** built on a 0.15 m tile (about 5 pixels at 1080p; 0.1 m for shots), and animated at 12 steps a second. Positions, hit areas and warning sizes still move smoothly.
5. **Danger:** a red `D8321C` and ivory chequered edge, at the true hit radius, on anything that is about to hurt or slow you, or still does. No other effect uses that red.

*Why this fits:* the floors already have dark seals with darts and a border of square studs, and fighters already have dark outlines. Woodcut hatching would shimmer at about 30 pixels per metre. Pixelating the whole screen would change the fighters and HUD.

- **Lane:** art and audio
- **Details:** full list in `general-theme-inventory.md`. In order of effect for the work:
  - `VisualFactory.cs` and one new shader: snap colours to the inks, draw each burst as one mesh, and draw ring pulses as open rings. This restyles all 31 burst and 21 ring calls in use without editing them.
  - `Elemental.shader`: snap fire to tiles, four flat colours and 12 steps. `CombatClip.cs`: the same inks and steps for knockouts, slam, slash and volley.
  - `CombatShapes.cs`: add a symbol built from a small text grid, and the danger edge. Use them in `CombatProjectile`, `AbilityVisuals`, `HazardZone`, `ArenaInteractables` (relics, barrel warning, fountain charge), `FighterController` (ground markers) and `ArenaBuilder` (sudden death). `FloatingTextOverlay` only takes the inks.
  - Guests: snap colours after the `OnlineFx` check, so host and guest get the same result and the message format stays the same. New `game_config.json` values: `visuals.effectStepsPerSecond` 12 (0 is smooth), `visuals.effectTileMeters` 0.15.
  - Frame cost should drop. All eight abilities at once make up to 143 burst cubes, each its own object that can cast a shadow. They become 15 meshes without shadows. Fire keeps its current cost. Not measured.
- **Tests:**
  - During each ability duel, no effect uses a sphere or capsule, and every burst and ring colour is one of the inks.
  - The sudden death edge matches the radius that kills, for the host and a guest.
  - In the recorded online fight, the guest shows bursts and rings, all in the inks.
- **Playtest:**
  - With eight fighters using abilities, you can still find your own fighter and see what will hurt you.
  - The steps look deliberate, not like lag.
  - Fire, ice, holy and soul attacks are easy to tell apart on a light floor (Sunstone Courtyard) and a dark one (Cinder Forge).
- **Left out:** the title screen fight, which Anthony approved; modern wording such as "CRIT" and "1-SHOT KO!"; and class colours that nearly match (Templar and Priest, Pyromancer and Warlord).
- **After building:** on `dev`. GitHub's build, playtest and online match passed on 2026-12-24. Its new test also found an old bug, now fixed: a guest briefly saw "SUDDEN DEATH!" when a round started. Not yet seen in the running game.
  - Two new shaders instead of one: `InkTiles` (sparks, symbols) and `InkGround` (rings, danger edges). Symbols are text grids next to the code that uses them.
  - Domes and pillars of light in slams and knockouts became a pattern of tiles. Only a lone fireball has a dark rim, because many flames side by side turned black.
  - Relic colours changed with their symbols: arrows leaf, dagger violet, crown gold (was close to danger red), wing teal.
  - Shown to Ant: a clip and before and after pictures, drawn outside Unity by a copy of the effect code (mockups). Not shown: callout text, which only takes the inks. He had the Priest's new crosses reverted and said "The rest is good".
- **Playtest verdict** (Anthony, before merging to main):
