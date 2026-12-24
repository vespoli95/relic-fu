## Project Focus: Unity Only

- **Relic Fu is now developed only as the Unity desktop game** (`Assets/`, `Packages/`, `ProjectSettings/`). Build every feature, fix and balance change there.
- **The browser version in `web/` is no longer developed.** Do not add features to it, fix its bugs, port Unity changes back to it or deploy it.
- **Do not delete `web/`.** Unity still uses resources generated from it: fighter models, arenas, scenery, HUD frames, audio and the bundled phone controller. Edit `web/` only when a Unity change needs one of those regenerated. Then run `npm run export:unity` and `npm run test:coverage` from `web/`, and commit the regenerated files in `Assets/` with the source change.

## Branching & CI/CD Tracks

- **Dev track (`dev` branch)**: Default branch for all agent work. Start from the latest `dev` (`git fetch origin && git checkout dev && git pull --ff-only origin dev`). Pushes and pull requests to `dev` build the Unity Windows executable and upload it as the `RelicFu-Windows-x64-Dev` artifact. They do not test, build or deploy the browser version.
- **Prod track (`main` branch)**: Manual-only promotion and release. **NEVER** push directly to `main`, **NEVER** merge `dev` into `main`, and **NEVER** trigger `prod-track.yml`. The user playtests the current `dev` build, records a verdict in each feature's spec, then merges and publishes prod manually.

## Agent Workflow Rules

- For any new feature, follow `factory/README.md`: write a spec from `factory/SPEC_TEMPLATE.md` and wait for the user to approve it before writing code.
- For any work that touches design, UI, models, music/sound etc., don't commit & push right away - show screenshots in the `screenshots/` dir accordingly (+ in the IDE if it's being used).
- For any other feature or bug fix that is implemented: run `.\factory\check.ps1` from Windows PowerShell with the project closed in the Unity Editor. It validates the project and rebuilds the game. Once it passes, automatically commit & push to `origin dev`. Commit only the files your change touched. Don't wait for a playtest. If you cannot run Unity in your environment, say so and don't push.
