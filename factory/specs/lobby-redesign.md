# Lobby redesign

**Status:** approved

> Completely redesign the lobby menu, it looks too much like AI slop, too symmetrical, too busy. Make it much simpler with a unique design, keeping the medieval theme

> Very nice but a bit more medieval and less Japanese

- Set the fighter beside a medieval French castle with a heraldic banner, in the style of a printed chronicle.
- List joined players on the left, with one set of join controls.
- Pick a class beneath the fighter.
- Tuck stats, lore, abilities and match settings behind Details and Match Rules.
- Make Start a crimson pennant. Keep all controls and multiplayer features.

**Questions:** none

---

*Agent notes. Anthony can skip these.*

- **Lane:** art and audio, with Unity UI code. Audio unchanged.
- **Details**
  - In PartyMenus.cs, replace the framed lobby backdrop with a dedicated illustration. Leave the shared Lobby asset intact for other screens. Use open sky, muted ink and minimal ornament.
  - Keep the game title, compact utility links, party count, join options and start state visible. Collapse repeated empty rows while retaining host keyboard, second keyboard, bot, pad, phone and online access.
  - Reuse ClassPortraitStudio for the unframed preview. Keep direct class selection and cycling, seat ownership, team controls, connection states and guest permissions.
  - Open Details or Match Rules in place. Handle focus, dismissal and shortcut conflicts in PartyHudUI.cs. Preserve arena picker, phone room, online and settings screens.
  - Preserve match logic, countdown and config. No balance changes.
- **Text** Add “Details” and reuse existing labels where possible. Audit removed prompts and translate changes in every language, update fonts and check English against French and the tightest fit.
- **Tests**
  1. Update MenuTests.cs interactions for empty, partial and full parties, class selection, joining, removal, team edits and starting. Retain existing input, phone and online assertions.
  2. Test opening and closing both panels without changing seats or starting play, rule edits and guest restrictions. Cover new views and messages in WordsTests.cs across languages.
  3. In Playtest.cs verify a party with gaps keeps the correct seat identities through class selection and match start.
- **After building** Visuals approved on 2026-12-30. The keyboard join action now reads “+ KEYBOARD” (“+ CLAVIER”). “Details” is “Détails” in French. Updated all ten translations and added the new characters to the Chinese and Japanese fonts.
- **Art revision** The first review prompted a change to the landscape. Replace the sun disk, mountain range and windswept grass with an engraved keep, a red fleur-de-lis standard, a village and a stone bridge. Keep the layout, interactions, text, sound and character animations unchanged.
- **Review** Real Unity captures at 1600 × 900 in `screenshots/lobby-redesign/` cover empty, two-player, eight-player and locally hosted online rooms. The new Details and Match Rules views have their own captures. The three-second clips show the same party before and after. No audio changes. Brazilian Portuguese had the tightest fit in the captured views.
- **Verification** All 30 focused Unity tests passed on 2026-12-29, including menu, language and guest checks. The new LobbySeats playtest passed in isolation with players in seats 1 and 6. Full staging, Windows build, internet matchmaking and physical controllers were not tested.
