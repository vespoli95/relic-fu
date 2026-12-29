# Rename to Relic Rumble

**Status:** on dev

> Ok change the name of the app and all mentions to Relic Rumble I'll change the repo name later

- Renames the app, executable (`RelicRumble.exe`), UI, phone controller, legal pages, all 10 translations, code, shaders, scripts, docs, and CI from Relic Fu to **Relic Rumble**.
- Widens the lobby title box to 320 px so "Relic Rumble" stays 48 px with no overlap.
- Leaves `web/`, historical specs, and Unity Cloud's `projectName` (`relic-fu`) untouched until renamed later.

**Questions:** none.

---

*Agent notes. Anthony can skip these.*

- **Lane:** core systems (Gate 2 applies because player-visible UI and translated text change).
- **Details:**
  - Preserves `.meta` GUIDs when renaming `RelicFuConfigWindow.cs` and `RelicFuControls.inputactions` via `git mv`.
  - Updates `Assets/Resources/Controller.bytes` and `Assets/Resources/Bridge.bytes` (preserving curly apostrophe U+2019 and shared `"relicrumble-room-"` prefix).
  - Scales `.ctrl-brand h1` (`clamp(24px,min(10vh,8.8vw),48px);white-space:nowrap`) and its shield icon (`clamp(24px,7.5vw,34px)`) in `Controller.bytes` so "Relic Rumble" stays on one line on 390px portrait phones.
  - Keeps `cloudProjectId`, `organizationId`, and Unity Cloud's `projectName: relic-fu` in `ProjectSettings/ProjectSettings.asset`, plus gameplay mechanics that use "Relic" (`RelicShrine`, `RelicBlessingType`, etc.).
  - Fixes Korean copula grammar in `Assets/Resources/Languages/ko.txt` (`Relic Fu예요` -> `Relic Rumble이에요`).
- **Text:**
  - App title on title screen, lobby header, credits/legal footer, `Credits.txt`, `Privacy.txt`, `Controller.bytes`, `Bridge.bytes`: `Relic Fu` -> `Relic Rumble`.
  - Online version mismatch message in `OnlineRoom.cs` and all 10 `Languages/*.txt`.
  - Phone portrait rotate prompt in `Controller.bytes` and all 10 `Languages/Phones/*.txt`.
- **Tests:**
  - `WordsTests.cs`: verify `Languages/*.txt`, `Languages/Phones/*.txt`, `Credits.txt`, `Privacy.txt`, `Controller.bytes`, and `Bridge.bytes` use `Relic Rumble` / `relicrumble-room-` and contain no `Relic Fu` / `relicfu-`.
  - `LanguageScreenTests`: verify title, lobby, and legal screens draw `Relic Rumble`, lobby title fits at full wanted size, and no label contains `Relic Fu`.
- **Playtest:**
  - Check the title screen, lobby top bar, credits/privacy pages, and phone controller in the running game and on a real phone.
  - Confirm `RelicRumble.exe` launches, connects to Unity Cloud Relay, and builds cleanly in CI.
- **After building:** Automated checks passed locally without Unity: stray-mention grep (only `ProjectSettings.asset:736` and negative `DoesNotContain` test assertions), `Controller.bytes`/`Bridge.bytes` round-trip gzip checks, translation/legal parity across all 10 translations + EN, all 16 TTF glyph checks, YAML/JSON parsing, and C# `RelicFu` checks. Unity Editor compilation/playtest/unit tests were not run locally (no Unity installed in this VM).
  - **Mockups** (PIL with real textures and fonts): `title-before-after.png`, `lobby-en-before-after.png`, `lobby-tightest-after.png` (RU), `legal-en-before-after.png`, `legal-tightest-after.png` (IT).
  - **Real headless Chrome captures** of `Assets/Resources/Controller.bytes`: `phone-join-before-after.png` (844x390 EN), `phone-join-portrait-before-after.png` (390x844 EN before/after + PT-BR after), `phone-rotate-before-after.png` (390x844 EN), `phone-rotate-tightest-after.png` (390x844 PT-BR).
  - Anthony gave the go-ahead ("Go ahead") on 2026-12-28.
  - Re-applied cleanly onto `33eb06c` (after `real-relics` landed on `dev`), also updating `Relics.cs`, `FighterRelic.cs`, `RelicTests.cs`, `UnitTestRun.cs`, and `.github/scripts/coverage.py`.
  - GitHub Actions run `52359895922` (`9533f43`) passed on 2026-12-28: Windows build (`RelicRumble-Windows-x64-Dev`), combat playtest, unit tests (3/3 shards, 97.0% of 11,354 lines), balance duels (Priest 71%, Warlord 61%, Templar 54%, Necromancer 52%, Ranger 46%, Bandit 44%, Pyromancer 36%, Witch 36%), online match on one computer (175 ms avg, 184 ms worst), and internet match via Unity Cloud Relay (283 ms avg, 317 ms worst).
- **Playtest verdict** (Anthony, before merging to main):
