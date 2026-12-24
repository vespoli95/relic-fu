## Project Focus: Unity Only

- **Relic Fu is now developed only as the Unity desktop game** (`Assets/`, `Packages/`, `ProjectSettings/`). Build every feature, fix and balance change there.
- **Ignore `web/`.** Never read, edit or run anything in it, including its export scripts, which would overwrite files in `Assets/`.

## Branching & CI/CD Tracks

- **Dev track (`dev` branch)**: Default branch for all agent work. Start from the latest `dev` (`git fetch origin && git checkout dev && git pull --ff-only origin dev`). Pushes and pull requests to `dev` build the Unity Windows executable and upload it as the `RelicFu-Windows-x64-Dev` artifact.
- **Prod track (`main` branch)**: Manual-only promotion and release. **NEVER** push directly to `main`, **NEVER** merge `dev` into `main`, and **NEVER** trigger `prod-track.yml`. The user playtests the current `dev` build, records a verdict in each feature's spec, then merges and publishes prod manually.

## Agent Workflow Rules

- When the user describes a new feature, even in one rough paragraph, treat it as the brief and follow `factory/README.md`. Read the relevant code, create `factory/specs/<short-name>.md` from `factory/SPEC_TEMPLATE.md`, paste their words into Brief and fill in the whole Spec section yourself. Choose sensible defaults and mark each one as an assumption. Ask only about choices that would change what gets built, three at most. Then summarize the spec in chat and stop. Write no game code until the user approves it in chat.
- For any work that touches design, UI, models, music/sound etc., don't commit & push right away - show screenshots in the `screenshots/` dir accordingly (+ in the IDE if it's being used).
- For any other feature or bug fix that is implemented: run `.\factory\check.ps1` from Windows PowerShell with the project closed in the Unity Editor. It validates the project and rebuilds the game. Once it passes, automatically commit & push to `origin dev`. Commit only the files your change touched. Don't wait for a playtest. If you cannot run Unity in your environment, say so and don't push.
