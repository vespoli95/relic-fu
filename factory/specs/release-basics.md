# Release basics

**Status:** approved

> I need you to add all the boring stuff a released game needs. For example a settings page on the main menu with all the sliders, accessibility stuff - any compliance and legal stuff, etc.
>
> Publisher name is Anthony Vespoli - email is antvespoli@gmail.com - no seizure warning, AI made art yet - accessibility stuff is optional and disabled by default, add to settings

- Main menu and pause get Settings: sound, screen, remappable controls, accessibility, and the tuning sliders.
- Accessibility is off until switched on: less shake, less flashing, bigger match text, team symbols.
- No seizure warning. The first online game shows a short privacy notice.
- Credits and legal pages, in English, show your name, your Gmail and that the art is AI-made.
- Store forms, age ratings and legal review stay yours.

**Questions:** none.

---

*Agent notes. Anthony can skip these.*

- **Lane:** core systems, with new screens. Gate 2 applies to each push.
- **Details:**
  - **Three pushes:** settings, privacy notice and legal pages; then accessibility; then remapping.
  - **Own file:** personal settings save by themselves to `settings.json` in `persistentDataPath`, not `game_config.json`. Today an online host's screen shake replaces the guest's, and tuning presets and "Reset defaults" also reset volume. Volume and shake leave the tuning tab. F1 still opens it. Online guests don't get it.
  - **Settings:** master, music and effects volume (no effects slider exists today); fullscreen, resolution, V-Sync, frame limit, FPS counter; vibration; keys for both keyboard players and gamepad buttons, with clashes refused and a reset. HUD hints like `[LMB]` follow the new keys. All of it works by mouse, keyboard and gamepad.
  - **Accessibility tab:** shake 100% down to 0; reduced flashing (white hit flash, title sparks, arena lightning, blinking trap and powder barrel warnings); match text 100 to 130%; sun and moon marks over fighters in team games. Out of the box the game looks and plays exactly as it does now.
  - **Legal pages:** credits, privacy and licences, readable offline. Publisher and contact: Anthony Vespoli, antvespolidev@gmail.com. The credits say the art was made with AI ("yet" in Anthony's reply was read as "yes"). The font licences (OFL) are already in `Resources/Scenery`. Add the horns (VSCO 2 CE, CC0), the CC0 sound packs, PeerJS and its parts inside the phone controller, and the Unity packages. Check every source before listing it. No separate licence agreement for players, no accounts, no analytics.
  - **Privacy text has to match the code:** Relay and its anonymous sign-in give Unity the IP address and a player ID. The player's name goes to the others in the game. The name and a random ID stay on the PC. The phone bridge contacts PeerJS. Check what `submitAnalytics: 1` in `ProjectSettings.asset` sends, and turn it off if the Unity licence allows.
- **Tests:** unit tests only, because the factory no longer runs the same check twice.
  - Every setting survives a restart, a damaged `settings.json` falls back to defaults, and an online host or a tuning preset never changes a player's own settings.
  - With shake at 0 the camera stays still, and with reduced flashing no fighter turns white when hit.
  - A new player starts with every accessibility option off. The privacy notice comes before the first sign-in to Unity, and a remapped key attacks while the old one doesn't.
- **Playtest:**
  - Every setting can be reached and changed with only a gamepad.
  - The largest match text is easy to read from the couch and doesn't cover the fight.
  - With reduced flashing, a full match with eight fighters has no harsh flicker.
- **For Anthony before release** (an agent can draft these but not submit them):
  - A privacy policy on a public web page. Unity says its own policy can't stand in for the game's: https://docs.unity.com/en-us/mps-sdk/privacy/privacy-overview-relay
  - Relay has no built-in way for players to see or delete their data. The developer has to pass each request to Unity, so the contact email has to be read.
  - Steam's content survey, including AI-made content, if the game goes on Steam: https://partner.steamgames.com/doc/gettingstarted/contentsurvey
  - Age ratings, and whether children's privacy laws apply. A lawyer should read the privacy text.
  - Quebec lets a game be English only while no French version exists. Once there is one, it has to be offered there on equal terms (Charter of the French Language, s. 52.1).
- **After building:** the first push (settings, privacy notice, credits and legal) is on `dev`. Remapping is still to come.
  - Anthony saw mockups of every new and changed screen, drawn by the real menu code outside Unity, and gave the go-ahead ("Yes") on 2026-12-25. GitHub's build, playtest, unit tests (91.4% coverage) and online match on one computer passed that day. Not yet seen in the running game.
  - The second push (accessibility) is on `dev`. He saw mockups and a diagram clip of the flashing, and gave the go-ahead ("Yes") on 2026-12-25. With every option off, the match HUD draws exactly what it drew before, checked with 4 and 8 fighters.
  - Also added: the privacy page shows the player's Unity ID with a copy button, because Unity needs it to find someone's data. `submitAnalytics` is now 0. Select on a gamepad opens Settings. The phone room's WebRTC bridge shows the privacy notice first too.
  - Volumes saved in an old `game_config.json` are not carried over. The cards at the top of a match can't grow, so larger text leaves out the class name there.
  - Unity's diagnostics are on since 2026-12-25, because Ant wants the crash reports. The privacy page now says so in every language, and shows the installation ID with a copy button, because Unity needs it to find or delete someone's reports. Ant approved the wording in English and French ("Yes") without a picture of the page. Players can't switch the reports off, and they can go out before any notice, so a lawyer has to check consent and children. The notice before a first online game mentions the reports too, and shows once more to anyone who read the old text (`PrivacyVersion` 2).
  - Button & key remapping (`ControlBindings.cs`, `FighterInput.cs`, `SettingsMenu.cs`, live hints in `MatchHud.cs`, `PartyMenus.cs`, `TutorialHud.cs`) implemented for Gamepad, Keyboard 1 (keys + mouse buttons), and Keyboard 2, with same-device and cross-keyboard clash refusal, reserved-key refusal, reset via RESET THIS PAGE, and full mouse/keyboard/gamepad navigation across all 11 languages. Anthony saw mockups and English/French texts and gave the go-ahead ("Yes") on 2026-12-29.
- **Playtest verdict** (Anthony, before merging to main):
