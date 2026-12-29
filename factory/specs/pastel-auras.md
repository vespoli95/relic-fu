# Pastel auras

**Status:** on dev

> Make the relic aura more detailed, look nicer, pastel colours

- Each aura becomes a patterned ring with a crown of flames and sparkles, in three pastel shades.
- Each ring has its own shapes: gems, drops, thorny leaves, sun rays, chevrons or feathers.
- Clean-cut shapes replace the square pixels, only here.
- New colours: blue, pink (was orange), mint, butter yellow, lavender and pearl.
- Relic names, effects and the holder's outline match. What relics do doesn't change.

**Questions:** none.

---

*Agent notes. Ant can skip these.*

- **Lane:** art and audio. Follows `real-relics.md`. Gate 2 applies.
- **Details:**
  - `RelicAura` in `Relics.cs` only. Same sizes, `InkTiles` material, 12 steps a second, two meshes. `TileMesh` needs a method for any four corners, flat or facing the camera. Leave out the `InkRing`.
  - Light / main / deep. Arm `EDF8FF B5DDF8 86BBE6`, phial `FFEBED FBBBC6 EC92A6`, thorn `EBFBE6 B7E8BC 86CD9E`, skull `FFF3BE FBDC80 EDB865`, foot `F5EDFF D5BEF8 AF95E4`, angel `FFFFFF FFF0E6 F3CCBC`. Main is `Relics.Ink`. The line is the deep shade times .36, not black.
  - `Inks.Snap` would turn these back into the old inks. Let it keep the six main colours, for pickup texts, bursts and rings, on guests too. Older calls that pass nearly the same colour must still get their old ink. Relic effects in `FighterRelic.cs` that name an ink use `Relics.Ink` instead.
  - Exception to rules 1, 2 and 4 of `general-theme.md`: its own colours, faceted shapes, no tiles except the sparkles.
  - Shapes and formulas are in the mockup's code, `screenshots/pastel-auras/aura.py` on Ant's PC (function `new`).
- **Text:** none.
- **Tests:** in `RelicTests.cs`, change the check that a relic's colour is one of the inks to one that all six differ and stay as they are through `Snap`. Every old ink still snaps to itself. The rest of the aura's checks stay.
- **Playtest:**
  - You can tell the six apart in a full match, above all butter yellow from pearl.
  - A pastel aura doesn't hide the class and team rings.
  - It stands out on light floors.
- **After building:** Ant gave the go-ahead ("yes") on 2026-12-28, after seeing the mockups, for building and pushing. Not yet seen in the running game.
  - What he saw were mockups, not captures, drawn outside Unity with the game's models, floors, camera and light. The finished C# was then run on a stand-in for Unity and drawn the same way: 48 pictures match the mockups, apart from where the random sparkles are.
  - `Inks.Pastels` holds the colours. The bursts, rings and texts of relic effects use them too ("+1 HEART", "SAVED!"). The theme check in `Playtest.cs` now accepts them besides the inks.
  - One aura is about 700 four-cornered pieces in two meshes, redrawn 12 times a second. Frame cost not measured.
  - `FighterRelic.cs` changed only in colours, but it is on the list of character files, so the balance gate runs.
- **Playtest verdict** (Ant, before merging to main):
