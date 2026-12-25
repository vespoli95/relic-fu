## Project Focus: Unity Only

- **Relic Fu is now developed only as the Unity desktop game** (`Assets/`, `Packages/`, `ProjectSettings/`). Build every feature, fix and balance change there.
- **Ignore `web/`.** Never read, edit or run anything in it, including its export scripts, which would overwrite files in `Assets/`.

## Branching & CI/CD Tracks

- **Dev track (`dev` branch)**: Default branch for all agent work. Start from the latest `dev` (`git fetch origin && git checkout dev && git pull --ff-only origin dev`). Pushes and pull requests to `dev` build the Unity Windows executable, upload it as the `RelicFu-Windows-x64-Dev` artifact, then run a headless combat playtest (`Assets/Scripts/Editor/Playtest.cs`). The unit tests run at the same time.
- **Prod track (`main` branch)**: Manual-only promotion and release. **NEVER** push directly to `main`, **NEVER** merge `dev` into `main`, and **NEVER** trigger `prod-track.yml`. The user playtests the current `dev` build, records a verdict in each feature's spec, then merges and publishes prod manually.

## Agent Workflow Rules

- When the user describes a new feature, even in one rough paragraph, treat it as the brief and follow `factory/README.md`. Read the relevant code, create `factory/specs/<short-name>.md` from `factory/SPEC_TEMPLATE.md`, paste their words in at the top and fill in the rest yourself. The part above the line is for the user: 80 words at most, not counting their own words. Count them, and cut before showing it. Choose sensible defaults, and put any the user might disagree with above the line, never only in the agent notes. Ask only about choices that would change what gets built, two at most, each with a suggested answer. Then paste the part above the line in chat, add nothing, and stop. Write no game code until the user approves it in chat.
- **Look and listen gate.** If a change alters anything a player sees or hears (art, UI, models, animation, effects, music, sound), don't commit or push it until the user has seen or heard it and given the go-ahead in chat. This applies in either lane, and also when only code or config causes the change.
  - Show before and after for each thing that changed: screenshots of the same view, a short clip if it moves, and playable audio files for sound, including sound generated in code. If it's new, say so and show only the new version.
  - Save them in `screenshots/<short-name>/` and put them in the chat or IDE too, with one line on what changed in each. Say whether each is a real capture from the game or a mockup.
  - Then stop and wait. An approved spec is not the go-ahead. If the user asks for changes, or the look or sound changes after the go-ahead, show it again.
- Write the tests listed in the spec in the same push as the feature, in `Assets/Scripts/Editor/Playtest.cs`. Never remove or loosen a failing test to make the build pass. Fix the game, or tell the user why the test is wrong.
- **Unit tests.** Code in `Assets/Scripts/` needs unit tests in `Assets/Tests/Editor/`, in the same push. GitHub fails a push to `dev` when a test fails or when the tests run less than 90% of the game's code, and the run's page lists each file. Check what the code should do, not only that it runs. Never lower the percentage, leave more files out or loosen a test to get past it.
- For any other feature or bug fix that is implemented: automatically commit & push to `origin dev`. Commit only the files your change touched. No local check is needed, and don't wait for a playtest. GitHub builds and playtests every push to `dev`: look at the result, and if it fails, fix it and push again. If a character's attack or ability changes on purpose, update the playtest in the same commit. Never loosen it just to make it pass. Say what you couldn't test.
