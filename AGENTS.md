## Branching & CI/CD Tracks

- **Dev track (`dev` branch)**: Default branch for all agent work. Start from the latest `dev` (`git fetch origin && git checkout dev && git pull --ff-only origin dev`). Pushes to `dev` run typecheck, Vitest unit tests (enforcing >=50% coverage), build, and auto-deploy to GitHub Pages.
- **Prod track (`main` branch)**: Manual-only promotion and release. **NEVER** push directly to `main`, **NEVER** merge `dev` into `main`, and **NEVER** trigger `prod-track.yml`. The user merges and publishes prod manually.

## Agent Workflow Rules

- For any work that touches design, UI, models, music/sound etc., don't commit & push right away - show screenshots in the `screenshots/` dir accordingly (+ in the IDE if it's being used).
- For any other feature or bug fix that is implemented: run `cd web && npm run typecheck && npm run test:coverage` (ensuring >=50% unit test coverage passes), then automatically commit & push to `origin dev`.
