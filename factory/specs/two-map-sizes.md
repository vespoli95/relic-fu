# Two map sizes

**Status:** on dev

> Have 2 map sizes - ≤ 4 & > 4

- With 4 fighters or fewer, every arena is smaller. With 5 to 8, it's today's size.
- Bots count as fighters. The size stays the same all match.
- Small arenas have about half the floor space, so 4 fighters get about as much room as 8 do now.
- The camera moves closer.
- Small arenas lose up to two pillars, crates or barrels each, where they'd be jammed together.

**Questions:** none.

---

*Agent notes. Ant can skip these.*

- **Lane:** core systems. It changes what players see, so gate 2 applies: show each small arena before pushing.
- **Details:**
  - New `arena` values: `smallMaxFighters` 4 (0 turns it off), `smallArenaWidth` 30, `smallArenaDepth` 19. Average floor per fighter: 111 m² with 8 on full size, 119 m² with 4 on small. Add them to `ArenaConfig`, and clamps and sliders to `ConfigManager`. The current width and depth sliders keep working, for 5 to 8 fighters.
  - `ArenaBuilder.BuildArena` picks the size from the joined seats in `MatchManager.Slots`, bots included, and exposes the built `Width` and `Depth`. No seats or no `MatchManager` yet means full size. Dropped players keep their seat, and guests get seats and config before each round, so no new online message is needed.
  - Read the built size instead of config in `CameraRig.LateUpdate`, `MatchManager.RunRoundRoutine` (sudden death), `BotInputSource` (two engage distances), `AlchemistBarrel.Update`, `SoundFX` (voice pan) and `ArenaBuilder.GetRandomSafeInteriorPoint`.
  - Props and platforms keep their size. `ArenaBuilder.LeaveOutProps` skips a pillar, barrel or crate that overlaps a fountain, or is under 0.3 m from a platform, stairs or a kept prop. It replaces the old limit of one per 90 m². By calculation it skips 12 props across the ten arenas at 30x19, at most two in each, and none at 41x26.
  - Move the drawn platforms and stairs. Their root nodes sit at (0,0,0) with parts at full-size positions, so `ArenaScenery.Load` never moves them, while the walkable tops do move. Offset each root by `(Nx * (w - data.width), 0, -Nz * (d - data.depth))`. This also corrects the existing size sliders.
  - A parent object now stretches the floor and walls. Scaling them one by one stretched turned pieces along the wrong axis, so at other sizes the floor stuck out past the walls.
  - Also fixed: a portal in Brass Meridian stood in the wall. Portals now stand where `Layouts.json` says, and that one moved to clear floor.
- **Tests:** in `Playtest.cs`. The class duels have 2 fighters and use positions measured on the full-size arena 1, so set `smallMaxFighters` to 0 for them.
  - All ten arenas build at both sizes. Fighters can walk between all spawns and stairs, and no pillar, crate or barrel touches a platform.
  - Four bots finish a round at 30x19 with a knockout. The eight-bot round checks for 41x26.
  - In "Joining online", a scripted host starts a round with 3 fighters, then 5. The guest builds small, then full size.
- **Playtest:**
  - Four fighters feel close but not cramped, and a 1v1 isn't too empty.
  - Small arenas look tidy, especially Arcane Portal Sanctum, Sunken Moat Keep and Brass Meridian, which have the most narrow gaps.
  - Bow and spell fighters aren't too strong on small arenas.
- **After building:** on `dev`. The scripts were checked against a stand-in for Unity's libraries, not compiled in Unity. The layout test's checks were repeated outside Unity and pass for all ten arenas at both sizes.
  - A left-out pillar leaves its painted round mark on the floor, in six arenas.
  - Shown to Ant: before and after of all ten arenas and the portal, drawn outside Unity from the game's files (mockups). He gave the go-ahead ("Yea").
- **Playtest verdict** (Ant, before merging to main):
