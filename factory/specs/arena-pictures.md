# Arena pictures

**Status:** on main

> Fix this too
>
> also noticed that the first page of the arena picker seems to show old versions of your arenas, without castles or drawbridges. I left it alone, but it's worth fixing next.

- The first ten arenas get new pictures in the arena picker. They show the castles, drawbridges, moats, traps, walls and pillars that the arenas have now.
- The four newer arenas keep theirs.
- The screen itself doesn't change.

**Questions:** none.

---

*Agent notes. Anthony can skip these.*

- **Lane:** art and audio, with one line of UI code. Gate 2 applies.
- **Details:**
  - `DrawArenaPicker` now draws `Menus/Realm1` to `Realm10`, like the second page. `Arenas.jpg` and `ArenasSelected.jpg` are gone. Nothing else used them.
  - `factory/arenas/make_previews.py` draws the pictures without Unity, in the full-size arena, from the game's models, layouts and shaders. `scene.py` follows `ArenaBuilder`, `ArenaScenery`, `ArenaProps`, `ArenaCastle`, `ArenaMoat` and `Drawbridge`. Run it again after an arena changes.
- **Text:** none.
- **Tests:** none new. `AllPortAssetsLoadCleanly` now checks all fourteen pictures.
- **After building:** Anthony gave the go-ahead ("Push") on 2026-12-31, together with `less-ai-look.md`.
  - Checked on arenas 11 to 14, which have captures from Unity: the median difference is 2 to 3 of 255 per colour. What differs is mostly soft shadow edges and moving water.
  - The fountains' water jets are missing from the pictures. Each drop would be about one pixel in the picker.
  - GitHub's build and unit tests passed on 2026-12-31 (run `53006565644`). The picker itself was only seen as a mockup.
