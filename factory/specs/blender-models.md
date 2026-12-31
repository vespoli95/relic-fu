# Blender models

**Status:** on hold, on branch `blender-models`

> Remodel the characters and relics in blender, remove the old code

- All eight fighters, the six relics and their altar are remade in Blender.
- Same characters and relics, but smoother and more detailed.
- Fighters get longer legs, arms that bend and real hands.
- Moves, hits, sizes and sounds don't change.
- You can edit them all in Blender.
- The old fighter and relic files go, with the code that made and loaded them. Arenas and attack effects keep theirs.

**Questions:** none. Ant approved the smoother look.

---

*Agent notes. Ant can skip these.*

- **Lane:** art and audio, plus the C# that loads fighters. Gate 2 applies again, with the game's own shaders.
- **Before:** fighters were `Scenery/Rigs/0-7.bytes`, stiff parts with a baked track each. Relics were `.obj` files and pictures from `factory/props/make_relics.py`. All deleted, with `Motion`, `motions` and `stride` in `ArenaScenery.cs`. Its reader stays for arenas and effects.
- **Source:** one `.blend` per model in `factory/blender/fighters/` and `relics/`. No script makes them. `export_model.py` turns them into an `.fbx` and an image of their colours. How to edit them is in `factory/blender/README.md`.
- **In the game:** `FighterMotion.cs` loads a fighter from `Resources/Fighters/`, gives its meshes the paints Cloth, Metal, Glow and Outline by their names, and samples its moves as before. `PropImport.cs` has the import settings. Each relic has its own image of colours instead of `inks.png`.
- **Same as before:** the moves come from the old tracks. Read back from the `.fbx` with another program, the point where shots and blows start is where it was in every frame of every move, to within a tenth of a millimetre.
- **Balance:** no number changed. `FighterMotion.cs` isn't in `characters.py`, so the gate doesn't run by itself.
- **Watch:** a fighter has about 20,000 triangles instead of 2,500, plus 7,000 for its dark line. The frame rate with eight is not measured. Knockout effects still throw the old blocky helmet, hat, skull and daggers.
- **Text:** none. The credits don't mention the models.
- **Tests:** `ModelTests.cs`.
  - Every fighter has its moves, strikes from the same place as before, and blends from one move to the next.
  - Every part of a fighter has its paint, in a match and in portraits, and only a fighter in a match has a dark line.
  - Every relic stands on the ground, is 1.1 to 1.8 m tall and has its colours.
- **After building:** built on `f509a8d`, on branch `blender-models`. Not on `main`. Ant first said to revert it, then to keep it in a feature branch for now (2026-12-30).
  - Not in the spec: `export_prop.py` turned arena props to face away from the camera. Fixed. No prop has been made with it yet.
  - The game and its tests compile against Unity 6000.7's own libraries. Unity hasn't imported the models or run the tests yet: GitHub only does that for `main` and pull requests to it, or when the dev track is started by hand on the branch.
  - Shown to Ant on 2026-12-30, first as Blender pictures with the draft, which he approved ("Approve"). Then the exported files: lobby portraits, the match camera, the relics' pictures and a clip of the moves. Mockups, not captures, drawn outside Unity with the game's shader formulas, cameras, light and floor. He hasn't given the go-ahead for `main`.
