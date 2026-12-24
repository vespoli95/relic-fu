# Relic Fu software factory

**Version:** v0, workbench. **Status:** ready for its first feature.

A repeatable way to turn an idea into a tested, playable change. An AI coding agent does the writing and building. Anthony approves each spec, and playtests `dev` before anything goes to `main`.

## The loop

```mermaid
flowchart LR
  A[Brief] --> B[Spec]
  B --> C{Anthony approves?}
  C -- no --> B
  C -- yes --> D[Build on dev]
  D --> E{check.ps1 passes?}
  E -- no --> D
  E -- yes --> P[Push to dev]
  P --> F{Prod track playtest: ship it?}
  F -- fix --> D
  F -- not fun --> B
  F -- yes --> G[Anthony merges to main]
```

1. **Brief.** Copy `SPEC_TEMPLATE.md` to `specs/<short-name>.md` and write the Brief paragraph.
2. **Spec.** Tell the agent: *"Read AGENTS.md and factory/README.md. Fill in the Spec section of factory/specs/<short-name>.md. Don't write code."*
3. **Gate 1.** Read the spec, answer its questions and set the status to `approved`.
4. **Build.** In a fresh session: *"Build the approved spec in factory/specs/<short-name>.md on the latest dev. Run factory/check.ps1 and fix failures. Fill in Build notes, commit only this feature's files and push to dev."* Art and audio changes wait for a look at the screenshots before the commit, as AGENTS.md says.
5. **Gate 2, prod track.** Before promoting to `main`, play the current `dev` build and write a verdict in the spec of every feature it contains. One playtest can cover several features.
6. **Ship.** When every verdict is `ship`, Anthony merges `dev` into `main` and publishes. Agents never do this. A `fix`, `new spec` or `drop` verdict is resolved on `dev` first.

Work on one feature at a time. Unity can't open the same project folder twice.

## Two lanes

```mermaid
flowchart TD
  S[Approved spec] --> L{Lane}
  L -- Core systems --> C1[Edit C# in Assets/Scripts]
  L -- Art and audio --> A1[Edit the source in web/]
  A1 --> A2[npm run export:unity and test:coverage]
  A2 --> A3[Save screenshots]
  C1 --> K[check.ps1]
  A3 --> K
  K --> P[Push to dev]
  P --> T[Playtest before main]
```

Fighter models, arenas, scenery, HUD frames and audio are generated from `web/`. Hand edits to those files under `Assets/Resources` are lost at the next export, so the art lane changes the source instead.

## What the check covers

| Checked by `check.ps1` | Not checked |
| --- | --- |
| C# compiles | Combat behaviour and balance |
| All 8 fighters and 10 arenas have their resources | Bots, phones and gamepads |
| Audio bank and shaders load | Performance |
| Scoring and ties | Whether it's fun |
| The Windows build succeeds | |

For combat or arena changes, also run **Tools > RelicFu > Playtest all arenas** in the Editor. It sends eight bots through every arena and saves a screenshot of each.

## Next steps

Move up only when the trigger is true.

| Version | Add | Trigger |
| --- | --- | --- |
| **v0** | This folder | Now |
| **v1: automatic checks** | Run validation in the dev track on GitHub. Add Unity tests, starting with scoring, damage and cooldowns. Make the arena playtest runnable from the command line. | 3 features shipped through v0 |
| **v2: assembly line** | A script that runs spec, build and check, and stops at both gates. A second agent that reviews the change against the spec. | v1 has caught real bugs |
| **v3: lights-out** | GitHub issues start agents that open pull requests. Separate worktrees allow parallel work. | Agent changes rarely need fixing at review |

Known issue for v1: the validation checks that shaders are supported, which may fail on a GitHub runner without a graphics card.

After each feature, add one line to the log below. If the same problem appears twice, change the template, the check or AGENTS.md.

## Log

| Date | Feature | Verdict | Rounds of fixes | What to change in the factory |
| --- | --- | --- | --- | --- |

## Decisions

| Date | Decision | Why |
| --- | --- | --- |
| 2026-12-24 | Start with the manual workbench | Run the process by hand before automating it |
| 2026-12-24 | First lanes: core systems, art and audio | Anthony's priorities |
| 2026-12-24 | Use `factory/`, not `docs/` | `.gitignore` excludes `docs/` |
| 2026-12-24 | Plain Markdown and PowerShell | Works with any coding agent |
| 2026-12-24 | Playtest on the prod track, not the dev track | Passing changes reach `dev` without waiting. The playtest decides what reaches `main` |
