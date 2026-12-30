# Medieval menus

**Status:** approved

> Great now make the other menus match the style, but I still want the more rustic look for the buttons

- Carry the lobby’s parchment, ink and medieval engravings through the other desktop menus.
- Replace the main menu’s matching cards with a left-aligned list beside the animated battle.
- Give buttons worn oak grain, iron studs and cream lettering, with oxblood paint for primary actions.
- Include settings, online play, phone pairing, arenas, legal pages, pause, tutorial menus and results.
- Keep the lobby and combat HUD unchanged.

**Questions:** none

---

*Agent notes. Anthony can skip these.*

- **Lane:** art and audio, with Unity UI changes. No audio changes.
- **Details**
  - Preserve the title battle, intro, language selector, tutorial prompt, navigation, focus order and transitions in TitleScreen.cs and MainMenu.cs. Give Local game and Play online distinct full-sized targets with their existing descriptions.
  - Share the lobby’s type, dark ink, parchment and red accents. Use restrained engraving in open areas, keeping labels, QR codes, arena previews and standings clear.
  - Use rustic wood and iron on clickable buttons, with clear hover, keyboard and gamepad focus, selection and disabled states. Scope changes to menu calls of ActionButton and MenuButton so gameplay and the reviewed lobby retain their existing look.
  - Cover secondary views and dialogs in SettingsMenu, PartyOnline, PartyMenus, LegalPages, MatchHud and TutorialHud, including privacy, bug reports, confirmations, standings and rematches. Preserve settings, gameplay rules, access restrictions, controller behavior and phone screens.
- **Text** No player-facing copy changes planned. Keep all localized descriptions and legal text. Follow the translation and font workflow if any copy changes.
- **Tests**
  1. In MenuTests.cs exercise the revised hit areas and verify mouse, keyboard and gamepad choices, back actions, focus and disabled controls. Preserve existing assertions.
  2. In WordsTests.cs draw all revised menu states in every language, including the longest descriptions, and verify fit.
  3. In Playtest.cs check navigation from the title through the main menu and back from a secondary screen, then enter the local lobby with the same seats.
- **Refinement** “Continue, remove the letter from the guys hand” — the rider holds the reins with both hands on the privacy notice, online entry and room screens.
- **After building** The main menu slides in from the left. Up and down traverse the list, and left and right remain shortcuts. The pause, guest and tutorial menus leave the battle visible. The small remapping controls use plain oak. No player text or audio changed in this pass.
- **Review** Visuals approved on 2026-12-30 after removing the letter. See `screenshots/medieval-menus/Review.html` for real before and after Unity captures at 1600 × 900. The title menu, guest confirmation and tutorial finish have paired clips. A scripted local session supplies the combat and example room states.
- **Verification** On 2026-12-29, the Russian pairing title failed the font-size check. Widening the header let all 38 focused Unity tests pass. All four relevant checks passed again after removing studs from the small key bindings. The title playtest visited settings and reached the lobby with the same seats. The Windows build, full CI, staging, live internet play and physical devices remain untested.
