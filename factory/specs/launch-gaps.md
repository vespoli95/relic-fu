# Launch gaps

**Status:** approved

> What else do I need for this game for an initial release
>
> Yes write the spec

- The pause screen gets "How to play": how to win, the controls, and what helps or hurts you in an arena. (Not the main menu: the tutorial took that place, see `tutorial.md`.)
- It never pops up by itself. Fighter abilities stay explained in the lobby.
- Settings gets "Report a bug". It opens an email to you and the folder with the game's log. Nothing is sent automatically.
- The game gets its own icon. I'll show you three to pick from.
- Quit and version numbers already exist.

**Questions:** none.

---

*Agent notes. Ant can skip these.*

- **Lane:** core systems, plus art for the icon. Gate 2 applies to both.
- **Details:**
  - **How to play:** one screen, three parts. Winning: the last one standing takes the round, and the first to the lobby's round target (`match.pointsToWin`, 5 by default) wins the match. Controls: both keyboard players, gamepad and phone, read from the live bindings so remapped buttons show correctly. Arena: red-and-ivory edges hurt, relics, seals, breakable walls, powder barrels, fountains, sudden death. Draw it with the game's own symbols. Read numbers from config, never typed into the text.
  - **Where:** a button in `DrawPause`. Online guests can open it while the host has paused. It has to work by mouse, keyboard and gamepad.
  - **Report a bug:** opens a `mailto:` to antvespolidev@gmail.com with the version, Windows version, graphics card and language filled in, then the folder of `Application.consoleLogPath`. If no mail app opens, the screen still shows the address with a copy button. Say that the log can contain the Windows user name, and add a line about bug emails to the privacy page. Unity also collects crash reports by itself (Ant kept its diagnostics on, 2026-12-25), so this is for everything else players notice.
  - **Icon:** `m_BuildTargetIcons` is empty, so the `.exe` has Unity's default. It has to read at 16 px and fit the digitized medieval look. The same art can later start the store images.
  - **Depends on:** button remapping (`release-basics.md`) and localization. Build after both are on `dev`. Every new text needs its ten translations, with the informal "you" in the Latin languages.
- **Tests:** unit tests.
  - How to play opens and closes from pause, with a gamepad alone, and shows a remapped key and a changed round target.
  - The bug email has the version and the right address, and is encoded so that special characters survive.
  - The Windows build has an icon set.
- **Playtest:**
  - Someone who has never played can start a match after reading How to play once.
  - The icon is easy to spot on the taskbar.
- **Found while writing:** the main menu and lobby already have Quit. The version shows under Credits & legal, and GitHub numbers each build. `ProjectSettings.asset` says 1.0, so pick the real release number when publishing.
- **After building:** the icon is on `dev`, ahead of the rest, because it needs no text. How to play and Report a bug still wait for button remapping.
  - Ant asked for no face and no hands, only a castle tower with the sword and staff crossed over its middle, and chose the sunset version from four mockups ("do sunset") on 2026-12-25.
  - `factory/icon/make_icon.py` draws it into `Assets/Icon/`, one image per size, with a simpler drawing for 16 px. `AppIcon.cs` sets it in every Windows build. Change the drawing there, not the PNG files.
  - Report a bug (`BugReport.cs`, `SettingsMenu.cs`, updated `Privacy.txt` in all 11 languages) implemented: opens a URL-encoded `mailto:antvespolidev@gmail.com` with version, OS, graphics card, and language plus the `Application.consoleLogPath` folder, shows a Windows user name warning and copyable email fallback, and works by mouse, keyboard, and gamepad. Ant saw mockups and English/French texts and gave the go-ahead ("Yes") on 2026-12-29. Pause → "How to play" still to come.
- **Playtest verdict** (Ant, before merging to main):
