# Online private games

**Status:** approved

> Give the game an online multiplayer option - private games only, you can only create a game, up to 8 ppl, with an invite code or something
>
> add like a main menu to the game where you can clearly select the play online vs local game

- A main menu after the title: "Local game" or "Play online".
- Online, you create a private game or enter a friend's code.
- Up to 8 players, one per PC. Bots can fill empty seats.
- The host picks the rules and starts the match.
- If a player drops, a bot takes over until they rejoin. If the host leaves, the game ends.
- No chat or phone controllers online.

**Questions:** none. Unity's Relay service connects players.

---

*Agent notes. Anthony can skip these.*

- **Lane:** core systems
- **Details:**
  - The host's PC runs the fight, and its `game_config.json` applies to everyone. Only the host can pause or tune. New values: `online.updatesPerSecond` 30, `online.smoothingMs` 100.
  - Players pick their own name, class and team. The host can remove players.
  - Nobody new joins mid-match. Rejoining uses the same code.
  - A wrong code, full game or different build shows a clear message.
  - Two pushes to `dev`: lobby and joining first, then fights. Relay is free up to an average of 50 players online at once over a month.
  - The menu opens over the title brawl after "Press any button". Mouse, keyboard or gamepad picks. The local lobby gets "Main menu" in place of "Play online", and Escape does the same. Online games have to be closed or left first.
- **Tests:** a scripted player connects to a real host on the same machine, with a stand-in for Relay.
  - It joins with the right code. A wrong code, a ninth player and a different build are each refused with the right message.
  - After a full round with bots, the health, knockouts and scores it received match the host's.
  - When it drops, a bot takes its seat, and rejoining gives the seat back. When the host quits, it gets the "host left" message.
- **Playtest:**
  - Two PCs on different internet connections join through Relay and finish a match.
  - Movement and hits look the same on both screens and feel responsive.
  - The host leaving returns everyone to their own lobby with a message.
- **After building:** creating, joining, the shared lobby, the main menu and online fights are on `dev`. All the tests above run on every push, plus one that replays a recorded match to the game as a guest and compares its screen with the host's.
  - Online, name tags show players' names, and "YOU" over your own fighter. Guests get "Leave" in place of "Pause" and "Lobby", and wait for the host after a match.
  - Anthony approved the screens as mockups drawn by the real menu code outside Unity: the lobby ("it's good"), the main menu ("Yep perfect") and the fight screens ("Yes").
  - Not tested: Relay and real internet play, how it feels with lag, the new screens running in Unity, typing in them, and a gamepad in the menus.
  - Linked to Unity Cloud on 2026-12-25. Unity's diagnostics stay on, because Ant wants the crash reports: `WindowsBuildTools.cs` switches them on in every build. The privacy page has to say so before release.
- **Playtest verdict** (Anthony, before merging to main):
