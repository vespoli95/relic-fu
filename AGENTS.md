## Project Focus: Unity Only

- **Relic Rumble is developed only as the Unity desktop game** (`Assets/`, `Packages/`, `ProjectSettings/`). Build every feature, fix and balance change there.
- The old Three.js prototype (`web/`) has been removed from `main` and archived on branch `archive/web-threejs`. Do not restore or run it.

## Branching & CI/CD Tracks

Only one long-lived branch (`main`) is maintained going forward.

- **Dev track (`dev-track.yml`, automatic on `main`)**: Default branch for all agent work. Start from the latest `main` (`git fetch origin && git checkout main && git pull --ff-only origin main`). Pushes and pull requests to `main` build the Unity Windows executable (`RelicRumble-Windows-x64-Dev`) and run the sharded unit tests with the 90% coverage gate.
- **Staging track (`staging-track.yml`, manual + weekly on `main`)**: Runs on manual `workflow_dispatch` and weekly (Sundays 06:00 UTC) against `main`. Builds `RelicRumble-Windows-x64-Staging` and runs the headless combat playtest (`Assets/Scripts/Editor/Playtest.cs`), character balance duels (`PlaytestBalance.cs`), local + internet online match tests, and fuzzing of the whole game on three computers (`PlaytestFuzz.cs`), with a report of what it covered. When every check passes, it publishes a GitHub pre-release, and **every player's game updates itself to it**. To only run the checks, start it with `release` off. Leave `release` on only when the user asked for a release.
- **Prod track (`prod-track.yml`, manual-only on `main`)**: Manual-only release (`workflow_dispatch` on `main`). **NEVER** trigger `prod-track.yml`. It runs the full verification suite (unit tests, playtest, balance, online matches, and fuzzing) and publishes a GitHub Release when triggered manually by the user.

## Agent Workflow Rules

- When the user describes a new feature, even in one rough paragraph, treat it as the brief and follow `factory/README.md`. Read the relevant code, create `factory/specs/<short-name>.md` from `factory/SPEC_TEMPLATE.md`, paste their words in at the top and fill in the rest yourself. The part above the line is for the user: 80 words at most, not counting their own words. Count them, and cut before showing it. Choose sensible defaults, and put any the user might disagree with above the line, never only in the agent notes. Ask only about choices that would change what gets built, two at most, each with a suggested answer. Then paste the part above the line in chat, add nothing, and go through gate 1:
  - **The brief is clear** when two people would build the same thing from it: it says what changes, the spec has no questions, and you chose no default the user might disagree with. Then add one line, "Clear brief, building it now", set the status to `approved (clear brief)`, and build it without waiting.
  - **Otherwise, or in doubt,** stop, and write no game code until the user approves the spec in chat.
  - This skips only the spec approval, never the look and listen gate.
- **Translate text changes.** If a change adds, rewords or removes text players can see, update every language in `Words.Languages` in the same push, before the look and listen gate. This applies to bug fixes too.
  - Game texts are in `Assets/Resources/Languages/<code>.txt`, and phone texts in `Languages/Phones/<code>.txt`: an English line, its translation, then a blank line. The English is the key, so rewording it needs a new entry in every file. Delete entries nothing uses any more.
  - Write only English in the code. Use `Words.Pack` for texts with values, and keep the same `{0}` in every translation. Use `Words.Name` for player names and `Words.Raw` for codes.
  - Credits and privacy are in `Assets/Resources/Legal/<code>/`. The tests only count their sections, so check yourself that each language says the same as the English. The licences and the game's name stay as they are.
  - Then run `python factory/fonts/add_letters.py` (needs `pip install fonttools`) and commit the fonts it changes. The game's fonts hold only the letters its texts use, so a new Chinese, Japanese or Korean text often needs more. `TheFontsHaveEveryLetter` fails without them.
  - Read the existing file first. Reuse its words for classes, abilities and buttons, and keep the informal "you".
  - The tests only catch missing text on screens they draw. Add any new screen or message to `Assets/Tests/Editor/WordsTests.cs`.
  - At the gate, list each new English text next to its French, and show the screen in English and in the language with the tightest fit.
- **Look and listen gate.** If a change alters anything a player sees or hears (art, UI, models, animation, effects, music, sound), don't commit or push it until the user has seen or heard it and given the go-ahead in chat. This applies in either lane, and also when only code or config causes the change.
  - Show before and after for each thing that changed: screenshots of the same view, a short clip if it moves, and playable audio files for sound, including sound generated in code. If it's new, say so and show only the new version.
  - Save them in `screenshots/<short-name>/` and put them in the chat or IDE too, with one line on what changed in each. Say whether each is a real capture from the game or a mockup.
  - Then stop and wait. An approved spec is not the go-ahead. If the user asks for changes, or the look or sound changes after the go-ahead, show it again.
- Write the tests listed in the spec in the same push as the feature, in `Assets/Scripts/Editor/Playtest.cs`. Never remove or loosen a failing test to make the build pass. Fix the game, or tell the user why the test is wrong.
- **Unit tests.** Code in `Assets/Scripts/` needs unit tests in `Assets/Tests/Editor/`, in the same push. GitHub fails a push to `main` when a test fails or when the tests run less than 90% of the game's code, and the run's page lists each file. Check what the code should do, not only that it runs. Never lower the percentage, leave more files out or loosen a test to get past it.
- **Balance gate.** On Staging/Prod runs (and whenever characters change), GitHub's "Character balance" job has bots fight 112 duels. It fails if a character wins more than 75% or less than 25% of them. Then adjust the characters outside the limits and push again until it passes.
  - Take small steps, and prefer numbers in the `classes` section of `game_config.json` that no text mentions. Change the defaults in `GameConfigData.cs` with them. If a text has to change, translate it and show it first.
  - Never change the limits, the duels or the bots to get a pass. After three tries without one, stop and ask the user.
  - Tell the user each number you changed, and the win rates before and after.
  - If you add a file that decides how strong a character is, list it in `.github/scripts/characters.py`.
- **Fuzzing (`PlaytestFuzz.cs`).** When a feature adds something that reads input (a file, a message, a menu, a button) or a new rule, screen or relic, add it to a target in `PlaytestFuzzData.cs` or `PlaytestFuzzPlay.cs`, in the same push. Check what always has to hold, not only that nothing throws.
  - To see one bug again, start the staging track with the report's replay number as `fuzz_seed`. It runs that one case ten times on each computer. Fights also follow the real clock, so a rare bug in one may not come back. The first run's log lists what everyone was doing when it happened, after `[Fuzz]`.
  - Fix the bug in the game and add a unit test for it. Never make a check looser to get past it, unless the check is wrong.
- **Steam release checklist (`factory/STEAM_RELEASE.md`).** Whenever a change satisfies an item on `factory/STEAM_RELEASE.md`, check it off (`- [x]`) with the date in the same commit, and update any notes there if the change affects what remains.
- **Updates.** `GameUpdater.cs` updates the game from GitHub, and online games need the newest version. The old version starts the new one to install it, so `-finishUpdate <process>` and the layout of `.update/` in `UpdateFiles.cs`, and the fields of `latest.json`, have to keep working for every version players may still have. Don't delete the `staging` release on GitHub.
- For any other feature or bug fix that is implemented: automatically commit & push to `origin main`. Commit only the files your change touched. No local check is needed, and don't wait for a playtest. GitHub builds and unit-tests every push to `main` (Dev Track): look at the result, and if it fails, fix it and push again. If a character's attack or ability changes on purpose, update the playtest in the same commit. Never loosen it just to make it pass. Say what you couldn't test.
