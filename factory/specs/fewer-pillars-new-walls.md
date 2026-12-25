# Fewer pillars, new walls

**Status:** on dev

> Some maps especially the last one feel a bit cluttered, maybe remove some pillars, but also introduce a new object, maybe a wall structure
>
> Some random placement is okay, but I also want them to come out from the arena border.
>
> Make them more extensive, like some T shaped ones, vary by map, remove clutter if it's too much. Also increase surface area of all maps a bit
>
> Remove any object or trap that crosses the center emblem, don't replace it or move it
>
> Add more walls
>
> Bit more surface area

- Every map gets about 30% more floor.
- Each arena has its own walls: T, L, cross, zigzag or straight. Four at full size, two when small, some leaving the border.
- Walls stop walking and shots, but not jumps. Three hits break a section until next round.
- Nothing crosses the center emblem except the three fountains.
- Arenas keep 1-3 pillars, up to 4 crates and 2 barrels.
- Tempest loses a portal pair.

**Questions:** none.

---

*Agent notes. Anthony can skip these.*

**Measured on 2026-12-25** (props on the floor, full size / small):

| Arena | Pillars now | Everything on the floor now | Gaps under 1.6 m |
| --- | --- | --- | --- |
| Sunstone | 7 / 7 | 25 / 25 | 0 / 12 |
| Moat | 6 / 6 | 22 / 22 | 2 / 6 |
| Portal | 8 / 8 | 21 / 20 | 3 / 9 |
| Bramble | 7 / 6 | 22 / 20 | 1 / 11 |
| Forge | 6 / 5 | 19 / 17 | 3 / 4 |
| Fjord | 6 / 5 | 20 / 19 | 0 / 2 |
| Jackal | 7 / 5 | 22 / 20 | 3 / 9 |
| Grove | 5 / 4 | 17 / 15 | 2 / 2 |
| Brass | 6 / 6 | 20 / 19 | 3 / 7 |
| Tempest | 6 / 5 | 21 / 20 | 1 / 2 |

Tempest is not the densest by count, but it has the most seals (5) and portals (4), and they glow.

- **Lane:** core systems, with new art. Gate 2 applies: show all ten arenas at both sizes before pushing.
- **Details:**
  - **Pillars:** `KeepPillars` in `Layouts.json` lists the two or three that stay, best first; a small arena takes the first two. It replaces `PillarDelta`. `pillarCount` (now 3) can only lower that.
  - **Size:** 47 x 30 m (was 41 x 26, 32% more floor) and 34 x 22 small (was 30 x 19, 31% more). Whole numbers, because the settings sliders use them. The camera moves back to fit, so fighters look about 11% smaller. Props keep their size, and seals grow with the floor's picture. A player's own saved settings file keeps its old size.
  - **Clutter:** `LeftOut` names the crates and barrels each arena goes without. `LeaveOutProps` also drops any pillar, crate or barrel that would leave a gap under 1.1 m (was 0.3), which nobody fits through.
  - **Emblem:** `ArenaBuilder.OnEmblem` leaves out any pillar, crate, barrel or wall section that crosses it, at the size being built. Seals and pools that crossed it are gone from `Layouts.json`: two seals in Forge, one each in Jackal, Brass and Tempest, two pools in Moat and one in Grove. Nothing moved or came back in their place, so small Fjord and small Brass have one pillar. The fountains stay because they are the emblem's middle. A Jackal platform only comes up to the edge when small.
  - **Floors:** the rings, and the seals that went with their lines, were painted out of `Arenas/(id).jpg`. `Arenas/Bare/` only covers the third pillar's ring in small arenas. A lower Pillar Count still uncovers rings.
  - **Walls:** built from sections of `BreakableWall.cs`, 4.5 or 2.7 m long, 0.9 m deep and 1.3 m high. `Walls` in `Layouts.json` gives each wall a point and its sections in metres from there, so a wall keeps its shape at both sizes. The first wall's point is on the border. `wallCount` (4) counts whole walls; a small arena takes the first two. Each section is a platform without stairs in `ArenaBuilder`, which already blocks walking, shots, dashes and bot routes and lets fighters stand on top. A jump reaches 1.95 m.
  - **Walls in order** (small arenas have the first two; "free" ones don't touch the border): Sunstone T, L, free straight, free cross. Moat long pier, T, free L, free Z. Portal F, pier, free T, free L. Bramble zigzag, L, free short section, free T. Forge T, L, free cross, free L. Fjord L, L, free L, free T. Jackal T, L, T, free T. Grove zigzag, pier, free T, T. Brass cross, L, free Z, free straight. Tempest L, T, free straight, free Z.
  - **Breaking:** any swing, arrow, bolt or fireball takes one hit from each section it touches, at most one every 0.25 s. A powder barrel breaks sections at once, and now bounces off walls and platforms instead of sliding through. Phantom shots pass through. Bots walk around walls and don't aim at them, and keep using routes planned around a broken one.
  - **Online:** two bits per section in `OnlineFrame`, for up to 16 (Brass has the most, 10). **Models:** `wall0` to `wall2` and `short0` to `short2` from `factory/props/make_props.py`. Tempest's gone portals are in its `LeftOut` list.
- **Tests:** in `Playtest.cs` and `Assets/Tests/Editor/ArenaTests.cs`.
  - Every arena has the pillars and wall sections its layout lists, and no two arenas share a layout. The first wall touches the border. A wall's sections meet. Each is drawn where it blocks, clear of spawns, seals, portals, stairs and props, and everything can still be reached.
  - No prop, wall, seal, portal or pool crosses the emblem.
  - A wall stops a walking fighter, shots and barrels. A jump clears it, three hits or one barrel break it, and the way is then open.
  - A guest's walls follow the host's.
- **Playtest:**
  - Arenas feel open, but bow and spell fighters aren't too strong with less cover.
  - You can tell how close a wall is to breaking, and three hits feels right.
  - Fighters don't get lost behind a wall.
- **After building:** Ant saw mockups of all ten arenas at both sizes, drawn outside Unity, and gave the go-ahead ("Yes") on 2026-12-25. GitHub's build, playtest, unit tests (93.5% coverage) and online match on one computer passed that day. Not yet seen in the running game.
- **Playtest verdict** (Anthony, before merging to main):
