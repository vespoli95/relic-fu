# Relic Fu software factory

**Version:** v0, workbench. **Status:** first feature on `dev`.

A repeatable way to turn an idea into a tested, playable change. An AI coding agent does the writing and building. Anthony approves each spec, and playtests `dev` before anything goes to `main`.

## The loop

```mermaid
flowchart LR
  A[Brief] --> B[Spec]
  B --> C{Anthony approves?}
  C -- no --> B
  C -- yes --> D[Build on dev]
  D --> P[Push to dev]
  P --> E{GitHub build passes?}
  E -- no --> D
  E -- yes --> F{Prod track playtest: ship it?}
  F -- fix --> D
  F -- not fun --> B
  F -- yes --> G[Anthony merges to main]
```

1. **Brief.** Anthony describes the feature to the agent in a paragraph, for example: *"New feature: ..."*. No file or template to fill in.
2. **Spec.** The agent reads the relevant code, creates `factory/specs/<short-name>.md`, fills it in and summarizes it in chat with its assumptions and up to three questions. A spec should take a minute to read. It writes no game code yet.
3. **Gate 1.** Anthony replies with changes or *"approved"*. The agent updates the spec and sets its status.
4. **Build.** The agent builds the approved spec on the latest `dev`, fills in the notes, commits only this feature's files with the spec, and pushes to `dev`. No local check is needed. GitHub builds every push, and the agent fixes it if that build fails. Art and audio changes wait for a look at the screenshots before the commit, as AGENTS.md says.
5. **Gate 2, prod track.** Before promoting to `main`, play the current `dev` build and write a verdict in the spec of every feature it contains. One playtest can cover several features.
6. **Ship.** When every verdict is `ship`, Anthony merges `dev` into `main` and publishes. Agents never do this. A `fix`, `new spec` or `drop` verdict is resolved on `dev` first.

Work on one feature at a time. Unity can't open the same project folder twice.

## Two lanes

```mermaid
flowchart TD
  S[Approved spec] --> L{Lane}
  L -- Core systems --> C1[Edit C# in Assets/Scripts]
  L -- Art and audio --> A1[Edit or replace files in Assets/]
  A1 --> A3[Save screenshots]
  C1 --> P[Push to dev]
  A3 --> P
  P --> K[GitHub build]
  K --> T[Playtest before main]
```

Images, fonts, shaders, C# and audio files can be edited or replaced directly. The fighter rigs, arena scenery and combat effects are compressed `.bytes` files, so they can't be opened in an art tool. To change one, replace it with a normal Unity asset and update the code that loads it.

## What gets checked

GitHub's build on `dev` proves that the C# compiles and the Windows game builds. Everything else is found in the playtest.

Two optional checks need Unity on Anthony's PC. `.\factory\check.ps1` also confirms that fighters, arenas, audio and shaders load and that scoring works. For combat or arena changes, run **Tools > RelicFu > Playtest all arenas** in the Editor. It sends eight bots through every arena and saves a screenshot of each.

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
| 2026-12-24 | A paragraph in chat is the whole brief | The agent writes the spec file, so starting a feature takes one message |
| 2026-12-24 | Playtest on the prod track, not the dev track | Passing changes reach `dev` without waiting. The playtest decides what reaches `main` |
| 2026-12-24 | No local check before pushing to `dev` | GitHub already builds every push |
| 2026-12-24 | Shorter specs | Quick to read and approve |
