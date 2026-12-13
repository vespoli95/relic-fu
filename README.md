# Relic Fu (Unity MVP)

A Boomerang Fu-inspired couch party brawler set in mystical medieval lore, designed for **Nintendo Switch** (single sideways Joy-Con, paired Joy-Cons, or Pro Controller) and PC local multiplayer. Pure pick-up-and-play party combat — **no XP, no leveling, no progression**.

## Running Locally on Windows

### Prerequisites
- **Unity Hub** + **Unity `2022.3 LTS`** (`2022.3.40f1` recommended, or Unity `6000.0 LTS`) with the **Windows Build Support** module installed.
- If you cloned the repo inside WSL2, copy or clone it to a native Windows drive (e.g. `C:\dev\relic-fu`) rather than running from `\\wsl$\...`, which makes Unity imports and builds significantly slower.

### Option 1: One-Click Build & Play (`RelicFu.exe`)
Double-click **`run-windows.bat`** (or run in PowerShell):
```powershell
.\setup-windows.ps1 -Run
```
This auto-detects Unity, configures Windows player/shader settings, builds `Builds\Windows\RelicFu.exe` if needed, and launches the game.

Useful flags for `setup-windows.ps1`:
- `.\setup-windows.ps1 -CheckOnly` — verify Unity Hub, Unity Editor, and Windows Build Support are detected.
- `.\setup-windows.ps1 -InstallHub -CheckOnly` — install Unity Hub via `winget` if missing.
- `.\setup-windows.ps1 -Rebuild -Run` — force a fresh Windows x64 build and launch it.
- `.\setup-windows.ps1 -UnityPath "C:\Path\To\Unity.exe" -Run` — point to a custom Unity install.

### Option 2: Play in the Unity Editor
Double-click **`open-unity.bat`** (or `.\setup-windows.ps1 -OpenEditor`), or:
1. Open **Unity Hub** → **Add project from disk** → select the `relic-fu` folder (Unity `2022.3 LTS` or Unity `6000.0 LTS`).
2. Open `Assets/Scenes/Arena.unity` (or even a blank scene — `GameBootstrap` auto-initializes on Play).
3. Press **Play**.
4. Pick classes for up to **6 fighters** (Human or AI Bot), toggle **Free-For-All / 2v2 Teams**, pick an **Arena** (or Rotate All 4), and hit **START BRAWL**.

### Option 3: Build `.exe` from Inside Unity Editor
- **`Tools → RelicFu → Build and Run Windows x64`** (or **`Build Windows x64 (.exe)`**).
- **`Tools → RelicFu → Configure Windows Settings`** applies windowed `1280×720`, background-run (for live `game_config.json` hot-reloading), dual Input System + Legacy Input, and `AlwaysIncludedShaders`.

### Windows Shortcuts
- **`F11`** (or **`Alt+Enter`** / lobby top-right button): Toggle Fullscreen / Windowed (`1280×720`).
- **`F1` / `Tab`**: Open live Config Sliders drawer.
- **`QUIT` button** (top-right in standalone Lobby): Exit the game.

### Automated Windows Builds (GitHub Actions)
This repository includes a CI/CD pipeline in [`.github/workflows/build-windows.yml`](.github/workflows/build-windows.yml) powered by `game-ci/unity-builder@v4` that builds a runnable Windows x64 bundle (`RelicFu.exe`, `RelicFu_Data/`, and runtime DLLs) on `push` to `main`, pull requests to `main`, `v*` tags, and manual `workflow_dispatch` runs.
- On every run, it uploads the **`RelicFu-Windows-x64`** build artifact.
- On version tags (e.g. `v1.0.0`), it also packages **`RelicFu-Windows-x64-<tag>.zip`** and attaches it to a GitHub Release.

#### One-Time GitHub Secrets Setup (Unity Personal License)
Add the following repository secrets under **Settings → Secrets and variables → Actions**:
- **`UNITY_LICENSE`**: Full XML contents of your Unity `.ulf` license file:
  - **From local Unity Hub**: Sign in locally, activate a free Personal license, and copy `Unity_lic.ulf` from `C:\ProgramData\Unity\Unity_lic.ulf` (Windows), `/Library/Application Support/Unity/Unity_lic.ulf` (macOS), or `~/.local/share/unity3d/Unity/Unity_lic.ulf` (Linux).
  - **Or via GitHub Actions**: Run the **Acquire Unity Activation File** workflow ([`.github/workflows/unity-activation.yml`](.github/workflows/unity-activation.yml)), download the `unity-activation-file` `.alf` artifact, upload it at [license.unity3d.com](https://license.unity3d.com/) to obtain your `.ulf` file, and paste its contents into `UNITY_LICENSE`.
- **`UNITY_EMAIL`**: Your Unity account email.
- **`UNITY_PASSWORD`**: Your Unity account password.

#### Downloading & Running the CI Build on Windows
1. Open the GitHub Actions run (or the GitHub Release page for a `v*` tag) and download **`RelicFu-Windows-x64`**.
2. Extract the **entire** zip archive to a folder on Windows (keep `RelicFu.exe`, `RelicFu_Data/`, `UnityPlayer.dll`, and all accompanying DLLs/folders together).
3. Double-click **`RelicFu.exe`** to play.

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
