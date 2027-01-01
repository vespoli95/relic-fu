# Extensive fuzzing

**Status:** approved (clear brief)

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
