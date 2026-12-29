# Four new arenas

**Status:** approved

> Implement Miller's Weir, the white stair, foxfire hollow and orerry of saints - adhering to the standards of the project
>
> No you could fall and you should be seen being whisked away
>
> I meant in the Miller's weir
>
> But you can fall in the other one too
>
> Not rescue like u just get carried away by the current
>
> Each map should have a moat and allow the entrance of the players thru the gate if it's the first map to play

- All four arenas have moats at both sizes.
- In round one, fighters cross the drawbridge, enter through the gate and walk to their starting positions. Later rounds skip the entrance.
- Miller’s Weir sweeps fallen fighters downstream. Orrery of Saints drops them into the stars. Both count as knockouts.
- The White Stair has snowy terraces. Foxfire Hollow has breakable hedges.

**Questions:** none

---

*Agent notes. Anthony can skip these.*

- **Entrance review** — Both knockout rules were approved in chat (“Yes and yes”). Keep the existing seven-second entrance and global off setting. Check the actual gate crossing, drawbridge and dry arrival at every spawn on each new opening map with four and eight fighters. Show the opening in Unity for each map. No new text or sound.

- **Lane** — Core systems and art. The reference is the supplied Eight Realms sheet, panels 03, 07, 04 and 08. Use its spelling of Orrery. Keep the other ten arenas and their IDs.
- **Details**
  - Append IDs 11–14 in spec order to `Assets/Resources/Arenas/Layouts.json`. Use the existing 34 × 22 m and 47 × 30 m settings, eight safe spawn positions per layout and a clear central emblem. Keep routes open with every breakable intact. Use decorative seals and existing audio.
  - Build new Unity scenery, floor and terrain art and themed props. Match the existing ink outlines, castle silhouettes, outer moats, portcullises and working drawbridges. Leave the gates and fighter silhouettes visible under the HUD. Use a mill wheel, snowflake, fox and gold star as the respective emblems.
  - Give the Weir three stone banks and four dry timber spans. Show both currents flowing toward the bottom of the screen. On water contact, splash, then show the fighter tumbling downstream with a foamy wake, passing under any remaining bridges and out of view. No rescue or swim control. Keep ordinary pools unchanged. Use inward-facing stairs at upper left and lower right on The White Stair. Alternate the Hollow’s autumn forest recesses, short hedge walls and cover around an open centre, with striped tents and green lights outside the lanes.
  - Give the Orrery a round hub, four round satellites, four diagonal bridges, brass instruments and a star field. Leave island and bridge edges open and show the fighter dropping away into the stars. On both maps allow knockback and missteps, let jumps clear gaps and keep bots and relics on dry ground. The host records one knockout on falling, guests see the same exit and the fighter remains visible through the animation even on the final knockout.
  - Page the illustrated five-column picker so previews, hints and selection remain legible. Reopen on the selected page. Use the catalogue count for config limits, rotation, validation and local and online selection. Preserve preset 0 and IDs 1–10.
- **Text** — Translate the four names and hints in every game language. Add “Fall in and the current sweeps you away.”, “Climb the stairs to fight from high ground.”, “Break through the hedges to open a shortcut.” and “Watch your step on the islands and bridges.” Use arrow buttons for pages. Check config and knockout text, run `python factory/fonts/add_letters.py` and include changed fonts.
- **Tests**
  1. Extend `Assets/Scripts/Editor/Playtest.cs` at both sizes. Check all fourteen layouts, dry routes to the emblem, all eight crossings, stair approaches and forest flanks. Force falls into each channel and off an island and bridge. Verify downstream travel or descent and the approved round outcome exactly once.
  2. Add Editor tests for safe crossings and jumps, knockback over edges, exit animation and round reset, unchanged swimming elsewhere, terrace height and hedge destruction. Check bot routes, relic placement, castle visibility and collider alignment at both sizes.
  3. Test choosing and retaining each new preset, rotation from 10 through 14 back to 1, and host and guest agreement. Exercise both picker pages, names and hints in every language in `WordsTests.cs`. Update `PortChecks` for fourteen complete sets of assets.
- **Playtest**
  1. Compare both sizes with the four illustrations from the match camera. Check that water, stairs, hedge openings and island edges are easy to read.
  2. Watch a fighter swept under a bridge and downstream, and another falling into space, including the last knockout. Check both exits stay readable with eight fighters.
  3. Check preview artwork, selection feedback and translated hints on both pages.
- **After building** — Anthony approved the visual review (“ok its fine just push”) and directed the push to the consolidated main branch.
  - Presets 11–14 use the second picker page with larger in-game thumbnails. Both falls knock out immediately. The last attacker gets credit for 1.25 seconds after a hit. The camera holds the wide view during the final exit. Existing knockout sounds are reused.
  - All eight Unity opening checks passed. Each arena has an outer moat. Four and eight fighters walked across the lowered bridge, reached their spawns and skipped the entrance in round two.
  - Rebuilt the language fonts. The newer main branch already has compact localized labels for the action bar, so keep its HUD. Reset stale gamepad references between tutorial tests.
  - Windows x64 build succeeded. 23/23 headless playtest checks passed, including visible motion at both sizes. The full Editor run passed 186/189 initially. All three failures passed after fixes in a 25/25 focused rerun. Full post-fix coverage and GitHub CI are pending. Guest fall playback was checked with a fighter snapshot, without a separate two-computer session.
  - Open `screenshots/four-realms/review.html` for offscreen Unity captures, four silent clips, before and after menu and HUD views, translations and the English/French checklist. The earlier UI uses the prior layout and values rendered in the same capture setup. No mockups.
- **Playtest verdict** (Anthony, before release) — Pending.
