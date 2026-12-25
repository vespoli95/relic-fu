# Online checks

**Status:** approved

> Anyway to set up end to end tests over the Internet?

- Nothing changes for players.
- Every push to `dev` plays online with fake lag and lost messages.
- Every push also starts the real `.exe` twice, as host and guest, and compares their results.
- Once the game is linked to Unity Cloud, those two run on separate computers and connect over the internet.
- A failed online check never blocks the `.exe`.

**Questions:** none.

---

*Agent notes. Anthony can skip these.*

- **Lane:** core systems
- **Details:**
  - Bad connection: `OnlineLink.TestLine` turns on Unity Transport's own network simulator. The playtest uses 150 ms there and back, 25 ms of jitter each way and 5% loss each way.
  - Real game: `RelicFu.exe -batchmode -nographics -onlineTest host|guest -onlineFolder <folder>` runs `Net/OnlineProbe.cs`. Without those arguments it does nothing. `-onlineLocal` stays on one computer and doesn't need Relay.
  - The host writes its code to `code.txt`. Both write `host.txt` or `guest.txt` with everyone's health, wins, knockouts and points, which have to be identical.
  - `dev-track.yml` runs the two-computer check only when `cloudProjectId` is set in `ProjectSettings.asset`.
- **Tests:**
  - On the bad connection, ten button presses all arrive, and a full match ends the same for host and guest.
  - Two copies of the `.exe` finish a match with the same result. The guest leaves and rejoins on the way.
  - The same over Unity Relay between two GitHub computers.
- **Playtest:** nothing new. Feel and home routers still need a real game with a friend.
- **After building:**
- **Playtest verdict** (Anthony, before merging to main): nothing for players to judge
