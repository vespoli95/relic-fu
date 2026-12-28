# Moats

**Status:** on dev

> add a moat to each map if its not already fully surrounded by water

- Eight maps get a moat outside the walls. Sunken Moat Keep and Frostglass Fjord are already in the sea.
- Only for looks: fighters can't reach it.
- It follows each map's outline, and the drawbridge crosses it. The water goes around outside buildings.
- Arcane Portal and Tempest Crown float among stars, so their moats hang in stone channels.
- Scenery in its way moves or goes.

**Questions:** none. Ant chose lava for Cinder Forge's moat, between dark stone banks.

---

*Agent notes. Ant can skip these.*

- **Lane:** art and audio. Gate 2 applies: before and after of the eight arenas at both sizes from the game camera, each with its bridge down, and a short clip of the water moving.
- **Around the arenas now** (scenery files on `dev` at `63e0524`): sea in Moat and Fjord. Grass, sand or forest floor in Sunstone, Bramble, Jackal and Grove, with a 9 m ditch at the bridge only. Lava 4 m below Forge, starry void below Portal and Tempest. Brass's ground is called `OuterOcean`, but its picture is near-black with brass specks and doesn't read as water, so it gets a moat.
- **Details:**
  - **Shape:** `ArenaMoat.cs` builds it from `Polygon` and the castle's buildings at the size being built. The water starts 1.6 m from the floor and is 2.4 m wide, because the lowered bridge reaches 4.05 m. Behind the arena it widens to 4 m, or the wall would hide it from the camera.
  - **Ground:** replaces the old terrace or plinth around the walls, in the same paint. Portal, Forge and Tempest get a deep outer side, and their glowing strip now runs around the moat. `road()` in `make_props.py` lost its small ditch.
  - **Scenery:** trees, clocks and rocks move out over the far bank, or go if they can't move within 6 m or the place is taken.
  - **Water:** colours per arena in `Moat` in `Layouts.json`. `Water.shader` got a deep colour, a speed and a band width. The pools look the same as before. No collider, and not a `MoatWaterHazard`, so swimming, bots and the walk in don't change.
  - **On screen:** the sides and notches show best. The score cards cover part of the top, and the action dock most of the bottom, except during the entrance.
- **Text:** none.
- **Tests:** unit tests, all ten arenas at both sizes.
  - The eight arenas have one closed moat with no gap, and Moat and Fjord have none.
  - It stays off the floor, has no collider, and the lowered bridge reaches from bank to bank.
  - No outside scenery is left standing in it, except the castle's own buildings.
- **Playtest:**
  - Each one reads as a moat at a glance, also in a small arena.
  - The moving water doesn't draw the eye away from the fighters.
  - The moat isn't mistaken for a pool you can swim in.
- **After building:** Ant gave the go-ahead ("Yes") on 2026-12-28, from mockups, not captures: the game's own arena code ran against stand-ins for Unity, and was drawn with its models, textures and shader formulas, without fighters. The score cards come from an older capture.
  - GitHub's build, playtest, unit tests (97.1% coverage) and online matches (one computer and the internet) passed that day, with every arena at both sizes. Not yet seen in the running game.
  - 11,000 to 18,000 triangles per moat. The frame rate has not been measured.
  - Small Brass loses the big clock in its bottom notch to below the action dock.
- **Playtest verdict** (Ant, before merging to main):
