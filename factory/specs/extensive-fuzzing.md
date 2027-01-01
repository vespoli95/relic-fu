# Extensive fuzzing

**Status:** on main

> add extensive fuzzing tests, give me some sort of metric after to evaluate how much and what is covered

- Nothing changes for players.
- Random input hits everything: fights, arenas, menus, settings, phones, online play and the tutorial.
- It replaces the small fuzz test in the staging and prod tracks. Pushes to `main` stay as fast.
- Each run ends with a report: how much of the game's code it reached, per area, and what it never tried.
- A bug fails the run, with a number that replays it.

**Questions:** none.

---

*Agent notes. Anthony can skip these.*

- **Lane:** core systems
- **Details:**
  - 16 targets. `PlaytestFuzzData.cs` has those that only read something, `PlaytestFuzzPlay.cs` those that play. `FuzzInput.cs` makes the input, `FuzzHands.cs` the keyboard, gamepads and phones.
  - `FuzzCoverage.cs` asks Unity which lines ran, per target. `.github/scripts/fuzz.py` adds up the three computers.
  - Lines that run only while the game starts are not counted. Neither is what runs on network threads, as in the unit tests.
- **Text:** none
- **Tests:** the targets themselves. Every bug they found has a unit test.
- **Found and fixed:**
  - A fighter knocked out by their own attack, by a rival's Thorn, left an invisible body in the way until the round ended.
  - A damaged settings file could hold a key that no keyboard has, or one button for two things.
  - Damaged rules, also an online host's, could hold NaN or huge numbers, which threw fighters and the camera out of the game.
  - A broken online host could stop a guest's game with an impossible seat, pose, title or callout.
  - Damaged texts showed the game's own marks.
  - The old fuzz test used seed 1337 in every run, because Unity never got the run's number.
- **After building:**
  - Checked with 24 bugs planted on purpose. It caught 22, and the other two turned out to change nothing.
  - A replay uses the same input, but a fight can still go another way. So it tries ten times, and the log lists everyone's state at the first failure.
  - Every staging job passed on 2027-01-01 (run `53179611289`), with the balance duels: everyone won 32% to 61%. Fuzzing reached 90.3% of the code and 476 of 477 situations, and found nothing more. Unit tests: 95.9%.
  - The staging track now takes about 11 minutes instead of 6.
  - Not covered: Unity Relay itself, real phones, two real computers, and how anything looks or feels.
