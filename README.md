# Relic Fu (Unity MVP)

A Boomerang Fu-inspired couch party brawler set in mystical medieval lore, designed for **Nintendo Switch** (single sideways Joy-Con, paired Joy-Cons, or Pro Controller) and PC local multiplayer. Pure pick-up-and-play party combat — **no XP, no leveling, no progression**.

## Quick Start in Unity

1. Open **Unity Hub** → **Add project from disk** → select the `RelicFu` folder (Unity `2022.3 LTS` or Unity `6000.0 LTS`).
2. Open `Assets/Scenes/Arena.unity` (or even a blank scene — `GameBootstrap` auto-initializes on Play).
3. Press **Play**.
4. Pick classes for up to **6 fighters** (Human or AI Bot), toggle **Free-For-All / 2v2 Teams**, pick an **Arena** (or Rotate All 4), and hit **START BRAWL**.

## Mystical Medieval Classes

| Class | Relic Weapon | Signature Ability | Playstyle |
| :--- | :--- | :--- | :--- |
| **Templar** *(Oathbound Paladin)* | Sunforged Chakram | **Aegis Ward** | Summons a golden ward that blocks 1 lethal hit and reflects incoming boomerangs back at rivals. |
| **Druid** *(Thornweaver)* | Briar Sickle | **Bramble Snare** | Sprouts a mystical thorn ring (at your flying sickle or around you) that slows enemies trapped inside. |
| **Necromancer** *(Gravelord)* | Bone Scythe | **Soul Blink** | Leaves a spectral decoy and teleports through pillars — or blinks straight to your flying scythe! |
| **Pyromancer** *(Ember Witch)* | Phoenix Glaive | **Cinder Nova** | Ignites your glaive (leaving lethal ember trails) and detonates a fire nova around it remotely. |
| **Shadowblade** *(Fae Assassin)* | Moonsteel Crescent | **Veil of Mist** | Vanishes into fae mist with burst speed; your next throw breaks stealth at bonus velocity. |

## 4 Mystical Medieval Arenas + Interactive Hazards

- **Sunstone Courtyard**: Classic symmetrical stone pillars, rune circle, and destructible wooden crates.
- **Sunken Moat Keep**: Lethal water trenches with narrow stone paths — dash cleanly across the moat to surprise rivals!
- **Arcane Portal Sanctum**: Paired Cyan & Violet Runic Portals that warp **both fighters and airborne boomerangs** for trick shots!
- **Bramble Ruin**: Dense overgrown columns and extra destructible cover.
- **Mid-Round Relic Shrines** *(toggleable in Lobby & `game_config.json`)*: Temporary round-only Boomerang Fu-style blessings (**Split Relic**, **Phantom Blade**, **Giant Relic**, **Haste Rune**) with zero persistent leveling.

## Editable Config File, Sliders & Quick Presets

All match rules, movement, boomerang physics, arena layout, audio volume, and per-class tuning live in:
- **`Assets/StreamingAssets/game_config.json`**

Tune sliders in **3 ways**:
1. **Text Editor (Live Hot-Reload)**: Edit `Assets/StreamingAssets/game_config.json` in VS Code / Notepad — the game checks for edits every `0.75s` and hot-reloads immediately.
2. **In-Game Slider Drawer (`F1` / `Tab` / Switch `+`)**: Drag sliders live, switch between **Balanced**, **Hyper Chaos**, and **Tactical Duel** presets, rebuild the arena, and click **SAVE TO game_config.json**.
3. **Unity Editor Window**: **`Tools → RelicFu → Config Sliders Editor`** to drag sliders in Edit Mode and save straight to `game_config.json`.

> On console / standalone builds, saved slider edits write to `Application.persistentDataPath/game_config.json` (which cleanly overrides the bundled `StreamingAssets/game_config.json`).

## Controls (Single Sideways Joy-Con Ready)

Only **1 Stick + 4 Action Buttons** are needed:

| Action | Switch / Gamepad | Keyboard P1 | Keyboard P2 |
| :--- | :--- | :--- | :--- |
| Move & Aim | Left Stick / D-Pad | `W A S D` | `Arrow Keys` |
| Charge Throw / Recall | South (`B` / `A`) | `Space` / `J` / `LMB` | `Right Shift` / `Numpad 1` |
| Melee Slash & Deflect | West (`Y` / `X`) | `K` / `F` / `RMB` | `Numpad 2` / `.` |
| Dash (i-frames & jump moats) | East or `ZL` / `SL` | `Left Shift` / `L` | `Right Ctrl` / `Numpad 3` |
| Class Ability | North or `ZR` / `SR` | `E` / `Q` / `U` | `Enter` / `Numpad 0` |
| Config Sliders Menu | `+` / `-` (Start/Select) | `F1` / `Tab` | `F1` / `Tab` |

## Nintendo Switch Readiness Notes

- **60 FPS Frame Pacing**: `SwitchPlatformConfig.cs` locks `vSyncCount = 1`, `targetFrameRate = 60`, `fixedDeltaTime = 1/60`.
- **720p Handheld & 1080p Docked Scaling**: HUD & Slider UI scale from a 1280×720 reference matrix.
- **Zero External Asset Dependencies**: Procedural stylized medieval models, pipeline-safe materials (URP + Built-in RP), procedural VFX bursts, and runtime-synthesized `AudioClip` SFX (`SoundFX.cs`).
- **Dual Input Backend**: Works out-of-the-box with both Unity's New Input System (`ENABLE_INPUT_SYSTEM`) and Legacy Input Manager.
