# Spike traps

**Status:** on dev

> Add a trap that hurts you on some maps

- Step on a floor grate: it clicks, then spikes shoot up for a second.
- Spikes take 2 of your 10 hearts. Run straight across, jump or dash to escape.
- Anyone sets it off, so you can lure or knock rivals onto it. Bots try to avoid it.
- Sunstone, Bramble and Brass get three each, two when small, and a new tip.

**Questions:** none. Ant said yes to the three maps.

---

*Agent notes. Ant can skip these.*

- **Lane:** core systems, with new art and sound. Gate 2 applies: the three arenas at both sizes before and after, a short clip of one trap going off, the click and spike sounds, and the new tip in English, French and the tightest language.
- **Before** (`dev` at `28e2466`): the only floor hazards are the timed seals in `ArenaRune.cs`. Forge and Tempest take 1 heart, Fjord and Jackal only slow or pull. Sunstone, Moat, Portal, Bramble, Grove and Brass have none. Nothing in `Assets/Scripts/AI` looks at seals, so bots don't avoid them.
- **Details:**
  - **Trap:** new `SpikeTrap.cs`, not another `ArenaRune`, because it is set off by a step and not by a timer. Grate about 2.4 m square. States: ready, clicked 0.5 s, up 1 s, resting 3 s. At 6.8 m/s a fighter who keeps running just gets across; one who stops, is slowed or follows behind is hit. In real time all of it takes about 1.4 times as long, because the game's pace is 0.72.
  - **Hit:** `ReceiveHit(null, away from the middle, 2, "Spikes")`, once per fighter each time it goes off, with the same exceptions as `ArenaRune` (in the air, swimming, dashing, invulnerable, on a platform). A standing fighter sets it off again after the rest. Every trap is ready again at the start of a round.
  - **Places:** new `Traps` list in `Layouts.json`; small arenas take the first two. `trapCount` (3) in the config can only lower that, and the tutorial and most tests set it to 0. Clear of spawns, stairs, portals, pools, barrels, walls and the emblem, and not across the only way through a gap. Relics keep away, as with seals in `TryFindRelicSpot`.
  - **Bots:** leave the grates out of `ArenaRoutes`, unless that cuts off part of the floor. `BotInputSource` also steps around them, but looks only part of the time (82% at the usual difficulty), so a bot can still walk into one.
  - **Online and look:** the host sends each trap's state in `OnlineFrame`, and guests only show it. Players already need the same build, so the frame can change. Grate and spikes from `factory/props/make_props.py` in each arena's inks: bronze, thorny iron, brass. No red blinking, so reduced flashing needs nothing.
- **Text:** one new tip for the three arenas, "Grates click before the spikes shoot up. Keep moving.", in ten languages. The three old tips go. Also new: "Spikes", in the line that says what felled someone.
- **Tests:**
  - Only the three arenas have traps, three at full size and two when small, clear of everything listed under Places, and everything can still be reached.
  - Standing on one costs 2 hearts, once. Running across, jumping and dashing cost none.
  - A guest's traps follow the host's.
- **Playtest:**
  - You notice the grate before you step on it, and it doesn't look like a relic.
  - Getting hit feels like your own fault, and knocking someone in feels good.
  - Three traps don't crowd the floor with eight fighters.
- **After building:** built on `28e2466`. Shown to Ant on 2026-12-28, and he gave the go-ahead ("Yep go") the same day.
  - Shown: mockups, not captures, of the three arenas at both sizes, close-ups, a clip with sound, and the arena cards in English and Russian. The game's own arena and trap code ran against stand-ins for Unity, and was drawn with its models, floors and lighting formulas. The two sounds come from the game's own code.
  - In that stand-in, every spawn can be reached around the traps, and running straight across is safe for all eight classes. The slowest can still be hit when they run from corner to corner.
  - The pictures on the arena cards don't show the traps. They are older than the castles too.
  - On `dev` as `c4397e5`, then `850ecdf`. The first push failed two of the new tests. Bots could clip a trap's corner, so they now keep 1.87 m from its middle. The dash test started while the fighter was still sliding from the jump before, so it now waits.
  - GitHub then passed everything: build, unit tests (95.8% coverage), combat playtest and online matches (one computer and the internet). Not tested: how it looks, sounds and feels in the running game.
  - The balance gate doesn't run for this push, because no character changed. Its duels will include the traps the next time it runs.
- **Playtest verdict** (Ant, before merging to main):
