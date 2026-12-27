# Winner zoom

**Status:** on dev

> Zoom in on player that won round - animation
>
> Yes and yes

- When a round ends, the camera glides in on the winner, about three times closer.
- It starts right after the slow-motion final blow and holds until the scores.
- The winner turns to the camera and does their ability's move, without its effect.
- In team games, it frames every winner still standing.
- A draw has no zoom. Rounds don't get longer.

**Questions:** none.

---

*Agent notes. Ant can skip these.*

- **Lane:** core systems. It changes what players see, so gate 2 applies: a clip of a solo win, a team win and a win against the bottom wall.
- **Details:**
  - **Camera:** `CameraRig.CloseUp` borrows the camera while `MatchManager.WinnerZoom` is above 0. The usual view carries on underneath, so it is back the moment the leaderboard covers the screen. It waits `finalKillSlowMoDuration` (0.55 s), then takes a new `match.winnerZoomSeconds` (0.6, 0 turns it off). That leaves about 1 second on the winner within `roundEndDelay` (2.2). Pausing holds it.
  - **Distance:** a new `arena.winnerZoomDistance`, 14 m, against 49 m for full-size arenas and 38 m for small ones. It stays further back when teammates stand far apart.
  - **Bottom wall:** at the usual tilt, the wall hid a winner standing right behind it. The camera now looks down as steeply as it already saw them, or more, and a winner within 2 m of that wall steps out first (`ArenaBuilder.FloorBelow`).
  - **Portals and pillars:** they hid a winner right behind them, on about 1.5% of the floor. The winner now steps sideways into view first (`ArenaBuilder.WayIntoView`, which also covers the bottom wall). In mockups of all ten arenas with their castles, at both sizes, 0.05% of the floor is left where less than half of the winner shows, and they are never fully hidden.
  - **Winner's body:** `Combat/FighterVictory.cs`. Before, a winner froze where they were: in mid-air, see-through from stealth or white from a hit. Now they land, show themselves, turn, and play "Cast" as the camera arrives.
  - **Online:** no new message. Frames already carry position, turn, pose and stealth, and each PC runs its own camera.
- **Text:** none.
- **Tests:** unit tests, in `MatchTests.cs` and `OnlineTests.cs`.
  - A winner who was hidden and jumping ends up on the ground, visible, facing the camera and in the middle of a closer view, having done the move without the ability. Pausing holds the camera, and the usual view is back behind the scores.
  - Every winner in a team is in view. A draw doesn't move the camera. A winner by the bottom wall, or behind a portal or pillar, steps into view.
  - A guest's camera closes in on the same winner.
- **Playtest:**
  - One second is long enough to see who won, and doesn't drag by the fifth round.
  - Walls, trees and towers don't hide a winner near the edge.
- **After building:** Ant was shown two mockup clips on 2026-12-26, drawn outside Unity from the game's models and lighting, with the camera path from the game's own code. He gave the go-ahead. Before the push, the camera and victory code had only run against small stand-ins for Unity. Not yet seen in the running game. GitHub's build, playtest, unit tests and online matches passed that day. The step out from portals and pillars came later that day. Ant asked to push it without seeing it first.
- **Playtest verdict** (Ant, before merging to main):
