# Better map objects

**Status:** on dev

> Make map objects look more interesting

- Each arena gets its own wall tops, banners, plants and fountain, where it has them.
- Sunstone: sunflowers, shields, lion fountain. Moat: cattails, scallop shells. Portal: moonflowers, spell books, owl fountain.
- Bramble: thistles, stumps, ivy, frog fountain. Grove: irises, paper lanterns.
- Forge: anvils. Fjord: round shields. Jackal: scarabs. Brass: cogs. Tempest: crowns.
- Crates, powder barrels, pillars, portals, pools and platforms stay. Nothing plays differently.

**Questions:** none. Ant kept the old crates and barrels.

---

*Agent notes. Anthony can skip these.*

**What's there now** (see `current-props.png`). Screen share is per arena, from the game camera at 1080p.

| Rank | Prop | Why it's dull | Now | New limit |
| --- | --- | --- | --- | --- |
| 1 | Crates | The same 3 brown models in all ten arenas, 55 in total. 0.47% of the screen. | 72 to 340 triangles | 400 |
| 2 | Bushes, reeds | Smooth blobs, the least medieval prop. 21 in 5 arenas. | 128 to 4,896 | 400 |
| 3 | Powder barrels | A plain red tin. 15 in 6 arenas. | 708 to 864 | 600 |
| 4 | Fountain | A flat disc and a floating cube, in the middle of 3 arenas. | 540 | 1,200 |
| 5 | Wall-top blocks | 468 copies of one box. 3% of the screen. | 60 | 100 |
| 6 | Wall banners | 137 stiff boards. The flags on the towers already move. | 36 (vines 400) | 80 (vines 400) |

Pillars, towers, portals and pools already vary or move. Platforms are plain but readable, so they come later.

- **Lane:** art and audio
- **Details:**
  - **Designs, Sunstone:** sunflowers are angular heads on stems that still bend when touched. Four low spouts arc water into the fountain, and a sun disc replaces the cube. Banners have forked ends. Put the detail on top: the camera looks down at 58 degrees and a crate is about 40 pixels wide.
  - **Designs, Moat and Portal:** a harbour and a wizards' library. The Portal fountain has violet and ice jets, because teal is lost in its bright water, and a moon in the middle.
  - **Designs, the last seven:** each arena has one idea that reads from the game camera, on its wall tops and banners. Ivy (Bramble) and hanging lanterns (Grove) replace the vines, by the `VineBlossom` node. Bramble's fountain has teal and ice jets and a clover in the middle.
  - **Build:** ordinary `.obj` models that share one small colour image, in `Assets/Resources/Props/(arena id)/`. A new `ArenaProps.cs`, called at the end of `ArenaScenery.Load`, swaps them in by node name. Arenas without new models keep the old ones, so the `.bytes` files don't change.
  - **Keep working:** keep the nodes the code looks up (`Sway`, `Crystal`, `Water`, `Charge`). The sun keeps the crystal's material, which shows whether the fountain is ready.
  - **Colliders:** none on any of these, so the fountain stays low enough to stand in.
- **Depends on:** "General theme" for its colours, straight-cut shapes, dark outlines and 12 steps a second. "Two map sizes" for smaller arenas: platforms are drawn at fixed positions while their walkable tops move with arena size, so that build has to move the drawn platforms too.
- **Tests:**
  - All ten arenas build, and every bush and fountain has a visible model and the nodes above.
- **Playtest:**
  - You can tell at a glance what breaks, what explodes and what is only decoration.
  - The new props look right beside the old pillars and walls, which keep their stone texture.
  - Moving banners and water don't distract from the fighters.
- **Later:** platforms and towers. Crates and powder barrels keep their shared look.
- **After building:** Sunstone Courtyard, then Moat and Portal together, then the other seven. Small arenas no longer show a dark ring where a pillar doesn't fit: `ArenaScenery.CoverRing` lays a piece of bare floor from `Assets/Resources/Arenas/Bare/` over it. There are pieces only for the seven pillars that don't fit, so a lower pillar count in the settings still uncovers rings. New trunks, bales, casks and powder kegs were made and shown, and Ant kept the old ones. Models come from `factory/props/make_props.py`, so edit props there. The look was approved from mockups drawn outside Unity. Banners already swayed, but into the wall, which hid their ends. New ones lean 11.5 degrees out. GitHub's build, playtest and online match passed; the internet match was skipped, because Unity Cloud isn't linked. On 2026-12-25 the unit tests showed that no arena had loaded its new models: Unity read every `inks.png` as a cubemap, so the shared props stayed. `PropImport.cs` now sets the image type, and a test checks all ten arenas. Ant saw before and after captures of all ten arenas from the real game and gave the go-ahead ("Yea").
- **Playtest verdict** (Anthony, before merging to main):
