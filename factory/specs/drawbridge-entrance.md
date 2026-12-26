# Drawbridge entrance and countdown

**Status:** on dev

> When a game starts, before the first map, where and before the horn sounds, I want the characters that are playing to walk in from the bottom of the map. There's going to be a drawbridge at the bottom of the wall of each arena, and the characters are going to walk in, and you're going to give it like a cute sort of stepping sound for multiple people or characters as they walk into the arena and take their positions, and then the horn sounds and the game starts. For the very first map, well, I guess for the start of each map, put a 3, 2, 1 countdown with just like the basic effects. Maybe make it medieval style as well.
>
> yea only the first map, also show the BATTLE after the 3,2,1 - no fight

- First map only: the drawbridge drops and everyone walks in to pattering footsteps.
- Every map: 3, 2, 1 in big gold medieval numbers with drum hits, then "BATTLE!" instead of "FIGHT!". The fight starts as it appears.
- The horns play with the first map's "BATTLE!". Later maps get a drum hit.
- Each arena's drawbridge matches its style and sits near the bottom middle, where its walls allow.
- The scoreboard stops counting down, so there's only one countdown.

**Questions:** none.

---

*Agent notes. Ant can skip these.*

- **Lane:** core systems, with new art and sound. Gate 2 applies: a clip of the entrance with sound, each arena's drawbridge up and down at both sizes, the countdown, and the step, bridge and drum sounds as audio files.
- **Details:**
  - **Flow:** `RunRoundRoutine` in `MatchManager.cs` stays in `Countdown` for the entrance and the numbers, then goes to `Playing` as "BATTLE!" appears. About 10 seconds on the first map, 3 on later ones. New `match.entranceSeconds` 7 (0 turns it off, otherwise 4 to 10). `roundStartCountdown` goes from 2 to 3 (both also in `game_config.json`), and also runs after standings, where it is skipped today. A saved settings file that still has the old standard numbers gets the new ones (`configVersion` 7). Pausing freezes the entrance. Nobody can act until "BATTLE!". The title now shows over the start of every fight, so `battleTitleSeconds` goes from 3.2 to 1.2, and it counts down during `Playing`. The horns (4.2 s) play on over the fight.
  - **Walking in:** `Core/Entrance.cs`. Fighters start outside the gate, two by two, longest way first, and follow a grid of their own (`ArenaBuilder.WayIn`) that avoids water, crates and barrels to their usual spawns in the "Run" pose, all there before the 3. Seven seconds, because the farthest spawns are 35 m away. They still run up to 1.7 times their normal speed. The bridge closes behind them, and the border collider never opens. Steps reuse the `step` recordings, pitched up, and a hollow knock on the bridge's planks.
  - **Gate:** a new `Gate` point per arena in `Layouts.json`, on a bottom wall. The exact middle doesn't work everywhere: Brass is notched there, Forge's wall is set back, and breakable walls leave the border near the middle in Sunstone, Portal and Fjord. `Arena/Drawbridge.cs` opens the drawn wall there. Only its bricks and ornaments and a tree on the road (Sunstone, Bramble, Grove) go. The border itself stays closed. Models come from `factory/props/make_props.py`. The four arenas on dry land get a small moat.
  - **Camera and HUD:** the action dock covers the bottom wall today, so hide it during the entrance, and move the camera down and back until the bridge shows. Both return during the 3, 2, 1. Name tags stay off until a fighter is clear of the gate, or they would cover everyone. Numbers are drawn like `DrawBattleTitle`. The scroll keeps the arena's name and tip, using the existing "ROUND {0} • {1}", so there is no new text. Remove "FIGHT!", "Next round in {0}" and the old countdown line from every language. Phones still show their own "Next round in", because they use `nextRoundIn` to tell standings from the final results.
  - **Online:** the host's frames already carry positions and poses, and its sounds are replayed. Add the entrance clock to `OnlineFrame` so guests' bridges, camera and HUD follow.
- **Tests:** existing match tests and the playtest set `entranceSeconds` to 0, like the title.
  - Round 1: everyone starts outside the gate, stands on their spawn before the 3 and can't act before "BATTLE!". Round 2 has no entrance or horns. Both count 3, 2, 1, then show "BATTLE!". Pausing holds each part.
  - All ten arenas at both sizes: the gate is on a bottom wall, clear of walls and props, with a route to every spawn.
  - A guest sees the same entrance and countdown as the host.
- **Playtest:**
  - The footsteps sound cute, not noisy, with eight fighters.
  - 10 seconds doesn't feel long by the third match.
  - "BATTLE!" doesn't hide the first moves.
- **After building:** Ant was shown mockups on 2026-12-25, drawn outside Unity from the game's own models, lighting and sound code: a clip of the entrance, all ten drawbridges at both sizes, and the countdown. The code and tests compile against the game's engine libraries. He gave the go-ahead ("Push it"). GitHub built the game, and the unit tests (96.9% coverage) and the entrance's own playtest passed that day. Not yet seen in the running game.
- **Playtest verdict** (Ant, before merging to main):
