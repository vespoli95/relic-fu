# PC pointer

**Status:** on main

> for PC add a custom pointer, maybe a sword, give me a few options

- Use one static 32 × 32 pointer across PC menus and combat.
- Click and aim at the tip. Phone controls stay unchanged.

**Mockups** The local comparison in `screenshots/pc-pointer/options.png` shows the knight’s sword, frost dagger and relic arrow.

**Selected** A, the knight’s sword.

---

*Agent notes. Anthony can skip these.*

- **Lane** Art and audio. Visual change only.
- **Details**
  - Export the selected vector design to a transparent 32 × 32 Unity cursor texture with no compression or mipmaps.
  - Assign the default cursor and its upper-left tip hotspot in `ProjectSettings/ProjectSettings.asset`. Keep the existing native cursor behavior outside the player window.
  - Preserve IMGUI hover and click targets, `FighterInput.ApplyMouseCursorAim`, tutorial input, controller navigation and phone UI. No in-game picker or config changes.
- **Text** None. The option names are for review only.
- **Tests**
  1. In `Assets/Tests/Editor/`, verify the assigned cursor asset, dimensions, import type and hotspot on the blade or arrow tip. Keep the existing mouse aim and menu tests intact.
  2. In `Assets/Scripts/Editor/Playtest.cs`, verify the configured cursor is available with a valid hotspot in the desktop project. Check actual native cursor display separately during visual review.
- **After building** Anthony selected A. The game uses `Assets/KnightCursor.png` with a hotspot of (1, 1) from the upper left. No runtime scripts, input behavior, audio or text changed.
- **Verification** Six focused EditMode tests passed, including mouse aiming, settings, title navigation and the cursor import and tip checks. The Windows preview build succeeded. Its native cursor was identical in the title menu and four-fighter match, with the expected hotspot in both. The full playtest was not run locally.
- **Review** Anthony approved the visuals on 2026-12-30. `screenshots/pc-pointer/comparison.png` and `comparison.mp4` compare the menu and arena at 1280 × 720 using matching crops. These are composites of Unity offscreen captures with the Windows arrow and the native sword captured from the Windows build, placed at scripted coordinates using their actual hotspots.
