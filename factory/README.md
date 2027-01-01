# Relic Rumble software factory

**Version:** v0, workbench. **Status:** features on `main`.

A repeatable way to turn an idea into a tested, playable change. An AI coding agent does the writing and building. Anthony approves each spec whose brief left something open, and looks at or listens to every change players can see or hear before it is pushed to `main`.

## The loop

```mermaid
flowchart LR
  A[Brief] --> B[Spec]
  B --> Q{Clear brief?}
  Q -- yes --> D
  Q -- no --> C{Anthony approves?}
  C -- no --> B
  C -- yes --> D[Build]
  D --> T{Changes any text?}
  T -- no --> V{Changes what players see or hear?}
  T -- yes --> X[Translate it into every language]
  X --> V
  V -- no --> P[Push to main]
  V -- yes --> R{Anthony looks and listens: go ahead?}
  R -- fix --> D
  R -- yes --> P
  P --> E{GitHub build and tests pass?}
  E -- no --> D
  E -- yes --> W{Characters changed?}
  W -- no --> G[Anthony releases when he wants]
  W -- yes --> Z{Everyone wins 25% to 75% of bot duels?}
  Z -- no, adjust them --> D
  Z -- yes --> G
```

1. **Brief.** Anthony describes the feature to the agent in a paragraph, for example: *"New feature: ..."*. No file or template to fill in.
2. **Spec.** The agent reads the relevant code, creates `factory/specs/<short-name>.md`, fills it in and pastes the part above the line in chat, with nothing added. That part is 80 words at most, not counting Anthony's own words, and takes 20 seconds to read. If it's longer, cut it before showing it. It writes no game code yet.
3. **Gate 1, is the brief clear?** The brief is clear when two people would build the same thing from it: it says what changes, the spec has no questions, and the agent chose no default Anthony might disagree with.
   - **Clear:** no approval needed. The agent adds one line under the pasted spec, *"Clear brief, building it now"*, sets the status to `approved (clear brief)` and builds.
   - **Not clear, or in doubt:** the agent stops. Anthony replies with changes or *"approved"*, and the agent updates the spec and sets its status.

   This skips only the spec approval. The other gates still apply.
4. **Build.** The agent builds the approved spec and its tests on the latest `main` and fills in the notes.
5. **Translate.** Only if the change adds, rewords or removes text players can see, in the game, on phones, or in the credits or privacy page. The agent updates every language the game has, in the same push. A fix that changes the text again repeats this step. The rules are in `AGENTS.md`.
6. **Gate 2, look and listen.** Only for changes a player can see or hear, in either lane. Before committing, the agent shows Anthony the before and after of each one: screenshots, a short clip if it moves, and playable audio. For text, it lists the new English next to the French and shows the screen in English and in the language with the tightest fit. It says which are real captures and which are mockups. Anthony replies with fixes or *"go ahead"*. After a fix, the agent shows it again.
7. **Push.** The agent commits only this feature's files with the spec and pushes to `main`. No local check is needed. GitHub builds and unit-tests every push, and the agent fixes it if either fails.
8. **Balance gate.** Only when the characters changed. It is part of the staging track, which runs every Sunday or when started by hand: bots fight 112 duels, every character against every other one four times, each in a random arena from random places. Anyone who wins more than 75% or less than 25% of their duels fails it.
   - The agent then adjusts the characters outside the limits, in small steps, and pushes again until it passes. It never changes the limits, the duels or the bots to get there.
   - It tells Anthony each number it changed, and the win rates before and after. If a text mentions the number, steps 5 and 6 apply.
   - After three tries without a pass, it stops and asks him.
9. **Release.** A staging run that passes every check, the weekly one included, goes to players as an update. Agents that only want the checks turn `release` off. Anthony starts the prod track when he wants to publish there. Agents never do this.

Work on one feature at a time. Unity can't open the same project folder twice.

## Two lanes

```mermaid
flowchart TD
  S[Approved spec] --> L{Lane}
  L -- Core systems --> C1[Edit C# in Assets/Scripts]
  L -- Art and audio --> A1[Edit or replace files in Assets/]
  A1 --> A3[Show before and after]
  C1 -- changes look or sound --> A3
  C1 -- nothing to see or hear --> P[Push to main]
  A3 --> G{Go ahead?}
  G -- fix --> L
  G -- yes --> P
  P --> K[GitHub build and tests]
```

Images, fonts, shaders, C# and audio files can be edited or replaced directly. The fighter rigs, arena scenery and combat effects are compressed `.bytes` files, so they can't be opened in an art tool. To change one, replace it with a normal Unity asset and update the code that loads it.

## What gets checked

Every push to `main` is built and unit-tested, which proves that the C# compiles and the Windows game builds. On the staging and prod tracks, Unity also plays the game with no screen (`Assets/Scripts/Editor/Playtest.cs`, about 2.5 minutes):

- **Each of the eight characters** has to move, land a basic attack, use its ability and win a duel.
- **Four and eight bots** each fight one full round, which has to end with at least one knockout.
- **All ten arenas** are built at both sizes. Every spawn, staircase and portal has to be reachable, with nothing stuck in a platform.
- **Online play** is tested with scripted players: joining, dropping out, and full matches on a good and a bad connection.

After the upload, two copies of the real `.exe` also play each other online on one computer. Once the game is linked to Unity Cloud, two computers do the same over the internet. The host and guest have to end with the same result.

On both tracks, a Windows computer also lets two real copies of the game update themselves. The first has to come back as the new version. The second can't replace one of its files, so it has to come back as the old one, unchanged. Nothing is released if either goes wrong. It reads the update from a folder, so the download from GitHub itself isn't tried.

It checks that combat works, not that it looks right or feels good. The result is a note on the run's page. The `.exe` is uploaded even if the playtest fails. When a character's attack or ability changes on purpose, update the playtest with it.

Each feature adds the tests in its spec to the same playtest, in the same push as the feature. Together they have to fit in the step's 4-minute limit.

**Balance playtest** (`Assets/Scripts/Editor/PlaytestBalance.cs`): the duels of the balance gate, in their own job on the staging and prod tracks. It runs unless the same characters already passed. `.github/scripts/characters.py` lists what counts as a character change: their code, and the class, combat and movement numbers in `game_config.json`. The run's page shows who beat whom. Each character has only 28 duels, so a result near a limit is partly luck, and bots don't play like people.

**Fuzzing** (`Assets/Scripts/Editor/PlaytestFuzz.cs`) is also on the staging and prod tracks. Three computers throw new random and damaged input at the whole game for about 6 minutes: fights, arenas, menus, settings, the tutorial, online games and phones. After each piece it checks that the rules still hold, for example that nobody has less than 0 health or is outside the arena. The "Fuzzing report" on the run's page shows:

- **How much of the game's code it ran,** per area and per file. It counts lines like the unit tests do, so the two can be compared. There is no minimum.
- **Which situations came up,** such as each character in each arena, and which never did.
- **Whether running it longer would help.**
- **Each bug,** with a number. Start the staging track with that number as `fuzz_seed` to try only that case again. Fights also follow the real clock, so a rare bug in one may not come back.

It can't tell whether something looks, sounds or feels right. It also doesn't try Unity's own online service, or what runs only while the game starts.

Gate 2 catches art and audio that look or sound wrong. How the game feels to play isn't checked by any step.

**Unit tests** (`Assets/Tests/Editor/`) run at the same time as the build. They play short scripted fights, click through the menus, and check the scoring, damage, arenas, sound, phones and online messages. They also draw the main screens in every language and fail if a text there has no translation, gets too small or is cut off. They can't tell whether a translation is right, or see a screen no test draws. The run fails if a test fails or if they run less than 90% of the game's code. The run's page lists each file. To run them on a PC, use **Window > General > Test Runner** in Unity.

Two optional checks need Unity on Anthony's PC. `.\factory\check.ps1` also confirms that fighters, arenas, audio and shaders load. For combat or arena changes, run **Tools > RelicRumble > Playtest all arenas** in the Editor. It sends eight bots through every arena and saves a screenshot of each.

## Next steps

Move up only when the trigger is true.

| Version | Add | Trigger |
| --- | --- | --- |
| **v0** | This folder | Now |
| **v1: automatic checks** | Combat playtest on GitHub (done early, 2026-12-24). Unit tests, also for scoring and exact damage (done early, 2026-12-25). Still to add: validation in the dev track, and a bot fight in all ten arenas. | 3 features shipped through v0 |
| **v2: assembly line** | A script that runs spec, build and check, and stops at every gate. A second agent that reviews the change against the spec. | v1 has caught real bugs |
| **v3: lights-out** | GitHub issues start agents that open pull requests. Separate worktrees allow parallel work. | Agent changes rarely need fixing at review |

Known issue for v1: the validation checks that shaders are supported, which may fail on a GitHub runner without a graphics card.

After each feature, add one line to the log below. If the same problem appears twice, change the template, the check or AGENTS.md.

## Log

| Date | Feature | Rounds of fixes | What to change in the factory |
| --- | --- | --- | --- |
| 2026-12-29 | Lobby redesign | 2 | For offscreen menu captures, scale the GUI to the target texture and verify the first frame before recording. |
| 2026-12-29 | Medieval menus | 2 | Check small details at the capture resolution both on the page and inside scrolling controls. |
| 2026-12-30 | PC pointer | 0 | Capture native Windows cursors and their hotspots separately because Unity frame captures omit the pointer. |
| 2026-12-30 | Medieval music and menu sounds | 1 | Preview the same fight effects over each candidate and check rapid changes between keyboard and gamepad. |
| 2027-01-01 | Round of fixes | 0 | When a change makes something random, look for tests that relied on the old fixed order. |

## Decisions

| Date | Decision | Why |
| --- | --- | --- |
| 2026-12-24 | Start with the manual workbench | Run the process by hand before automating it |
| 2026-12-24 | First lanes: core systems, art and audio | Anthony's priorities |
| 2026-12-24 | Use `factory/`, not `docs/` | `.gitignore` excludes `docs/` |
| 2026-12-24 | Plain Markdown and PowerShell | Works with any coding agent |
| 2026-12-24 | A paragraph in chat is the whole brief | The agent writes the spec file, so starting a feature takes one message |
| 2026-12-24 | Playtest on the prod track, not the dev track | Passing changes reach `dev` without waiting. The playtest decides what reaches `main` |
| 2026-12-24 | No local check before pushing to `dev` | GitHub already builds every push |
| 2026-12-24 | Shorter specs | Quick to read and approve |
| 2026-12-24 | Look and listen before pushing art or audio to `dev` | Anthony sees or hears what changed and gives the go-ahead |
| 2026-12-24 | The game's overall theme is a kind of digitized medieval | Anthony's direction, from choosing the synthesized title music over recorded instruments |
| 2026-12-24 | Specs are 80 words at most, with agent notes below a line | "Shorter specs" wasn't enough: Anthony still found them too long to read |
| 2026-12-24 | Every spec lists its automated tests, built with the feature | Anthony asked for tests. A feature that breaks later fails on GitHub before he plays it |
| 2026-12-24 | Playtest combat on GitHub after each `dev` build | Catches broken characters early. It reuses the build's Unity image to stay fast, and covers one arena for now |
| 2026-12-25 | Unit tests have to run at least 90% of the game's code | Anthony asked for it. All game code counts, except two test tools that only run inside the `.exe` |
| 2026-12-25 | Unit tests don't repeat what the playtest already runs | Both run on every push, so a second copy only makes the run longer |
| 2026-12-25 | Translate every text change in the same push, before look and listen | Untranslated text shows in English, and in Quebec the French version can't lag behind the English one |
| 2026-12-28 | A clear brief skips the spec approval | Anthony asked for it. The spec is still written and shown, so he can still step in |
| 2026-12-28 | Balance gate: bot duels when the characters change, and nobody wins more than 75% or less than 25% | Anthony asked for it. He chose about 100 duels from random places to keep it quick |
| 2026-12-29 | No playtest by Anthony, and no verdicts in specs | He asked for it. There is one branch now, so nothing waits on `dev`. GitHub's automatic playtest stays |
| 2027-01-01 | Fuzz the whole game on the staging and prod tracks, and report what it covered | Anthony asked for it. Pushes stay as fast, and the report has no minimum because the unit tests have one |
| 2027-01-01 | Staging runs that pass become releases, and the game updates itself to them | Anthony asked for it, so that everyone online has the same version |
