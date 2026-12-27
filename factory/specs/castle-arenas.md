# Castle arenas

**Status:** on dev

> Make each arena looks like an actual castle, add some features from attached image - have variation between the maps
>
> Move anything that directly blocks view of the new gates

*(The image is a labelled drawing of a medieval castle: keep, great hall, chapel, gatehouse, portcullis, barbican and so on.)*

- Every arena gets notched walls with arrow slits and a gatehouse with a portcullis.
- Each has its own main buildings. Sunstone: keep, great hall. Moat: watchtowers. Portal: chapel. Bramble: ruined keep. Forge: barbican.
- Fjord: covered battlements. Jackal: round citadel. Grove: royal apartments. Brass: clock keep. Tempest: hanging turrets.
- They replace some scenery outside the walls. Nothing plays differently, except that a few things moved away from the gates.

**Questions:** none. Ant kept the camera where it is.

---

*Agent notes. Ant can skip these.*

- **Lane:** art and audio. Gate 2 applies: before and after of all ten arenas at both sizes, from the game camera with the score cards drawn on top.
- **Details:**
  - **Room on screen:** by calculation at full size, the score cards hide anything over about 3 m tall just behind the top wall. So tall buildings go beside the arena or in the empty notches at the top of its outline (Moat, Portal, Forge, Grove, Brass, Tempest). Below the arena, stay low, so nothing hides more floor than the wall does.
  - **Per arena:** Sunstone: square keep on the left, great hall with an oriel window on the right. Moat: tall watchtower in the top right notch, a low one in the bottom left, with the sea as its moat. Portal: chapel with a rose window, thin turrets. Bramble: keep with a fallen corner, gaps in the walls. Forge: low barbican around the drawbridge in the bottom notch, machicolations. Fjord: timber roofs over the wall-walks, longhouse as its hall. Jackal: round keep and flanking towers. Grove: gabled apartments, a well outside the walls. Brass: clock on a keep in the top notch. Tempest: tallest keep, with a bartizan at each corner of its own and on three corners of the upper wall.
  - **Build:** models from `factory/props/make_props.py` into `Props/(arena id)/`. A new `Castle` list in `Layouts.json` gives each building's model, point, offset in metres and turn. A new `ArenaCastle.cs` places them in `ArenaScenery.Load`, before `Drawbridge.Build`. The battlements leave gaps for the drawbridge and the gatehouse. Buildings keep their size in small arenas.
  - **Walls:** a run of merlons and gaps along each `Wall_Edge_`, with today's ornaments (shields, shells, books) kept on some of them. New corner towers, one design per arena, stand where the old ones did, under the same flags. The top gatehouse gets the portcullis, because it faces the camera; at the bottom, the raised bridge would hide it. Hide any `Horizon_`, `OuterTree_` or similar node a building overlaps.
  - **Clear view of the gatehouses:** Moat's pier moved right and its second section is short now, and the spawn that was there took its old place. Fjord's upper portal moved left. In Jackal, one wall moved right and a portal a little left. The old wall and its coping are cut out behind every gatehouse (`Drawbridge.CutWall`), because the coping crossed the portcullis.
  - **Look:** each arena keeps its colours. Stone, coping and roof are six shades of the arena's own in its `inks.png`, taken from its wall paint; other trim uses the inks and dark outline from "General theme". No colliders. One mesh per building. The battlements repeat two meshes, drawn with instancing.
- **Text:** none.
- **Tests:** unit tests, all ten arenas at both sizes.
  - Every arena has notched walls, a portcullis and the buildings its layout lists, and no two arenas share the same set.
  - No building stands on the floor, overlaps another or blocks the drawbridge's road, and none adds a collider.
  - From the game camera, no building hides more of the floor than the border wall already does, and nothing hides a portcullis.
- **Playtest:**
  - Each arena reads as a castle at a glance, and you can tell them apart.
  - The new walls and buildings don't draw the eye away from the fighters.
  - The frame rate holds with eight fighters.
- **After building:** Ant gave the go-ahead ("Push") on 2026-12-26, from the mockups. Not yet seen in the running game.
  - Shown to Ant on 2026-12-26: mockups of all ten arenas, before and after, at both sizes, and Forge with its bridge down. They were drawn outside Unity from the game's models, textures, lighting formulas and layout, without fighters. Water and portals are simplified.
  - After his first look, Ant asked to clear the view of the gates. The new pictures are mockups too: `gates-moved.jpg` and `gates-all.jpg`.
  - 22,000 to 39,000 new triangles per arena, not the 12,000 first aimed for. Most are battlements. The frame rate has not been measured.
  - In the mockups, the castles hide less than 1% more of the floor's picture, all of it at the edges.
  - `ArenaCastle.cs` was compiled and run outside Unity against stand-ins for the engine, and puts every part where the mockups show it. GitHub's build, playtest, unit tests and online matches (one computer and the internet) passed that day, with every arena at both sizes.
  - Small arenas: the score cards cover the tops of the tallest buildings.
- **Playtest verdict** (Ant, before merging to main):
