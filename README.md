# Relic Fu

A fast-paced couch party brawler set in mystical medieval lore, available both as a **Browser Version** (for fast playtesting and QR-code phone controllers) and as a **Unity Desktop / Nintendo Switch** project. Pure pick-up-and-play party combat — **no XP, no leveling, no progression**.

## Running the Browser Version (Recommended for Quick Testing)

The standalone browser port lives in [`web/`](web/) (TypeScript + Vite + Three.js + Web Audio API).

### Prerequisites
- **Node.js 20+** and **npm**

### Dev Server (Instant Hot-Reload)
```bash
cd web
npm install
npm run dev
```
Open the printed local URL (default `http://localhost:5173`) in your browser.

### Production Build & Preview
```bash
cd web
npm run typecheck
npm run build
npm run preview
```

### Browser arenas and fighters

Open **Arena** in Match Rules to preview the ten layouts, lock one for the match or rotate through all ten. The countdown shows the special rule for the current arena. Floating crystals mark available powers. Jump or dash clear of flashing traps.

| Arena | Special rule |
| --- | --- |
| Sunstone Courtyard | Sun seals grant a brief ward and haste. |
| Sunken Moat Keep | Tide seals launch fighters and accelerate shots. |
| Arcane Portal Sanctum | Violet seals recharge a spent special. |
| Bramble Ruin | Leaf seals slow nearby opponents in sight. |
| Cinder Forge | Vents erupt in sequence and deal one damage. |
| Frostglass Fjord | Ice seals freeze the ground and slow fighters. |
| Jackal Vault | Sand traps pull fighters inward. |
| Lantern Grove | Blossoms restore one missing heart. |
| Brass Meridian | Clock seals halve remaining cooldown and slow shots. |
| Tempest Crown | Lightning strikes marked positions between two portal pairs. |

The eight fighters are Templar, Ranger, Necromancer, Pyromancer, Bandit, Warlord, Witch and Priest. Bandit uses **Smoke Bomb** to set up a lethal dagger ambush. Warlord breaks cover with **Fault Line**, Witch pulls targets into **Winter Hex**, and Priest fires seven bolts of light with **Holy Volley** and gains a burst of speed.

With the dev server running, open `/tests/expansion.html` to check rotation, spawns, arena powers, saved config compatibility and Bandit, Warlord, Witch and Priest attacks.

### Phone controller playtests

Run these from `web/` after `npm ci`. The cross-browser test runs a local match host and eight isolated touch browser contexts. It uses the game's Vite relay and a manual simulation clock. It checks class selection, room capacity, simultaneous stick and attack touches, hit direction, pause and resume, cooldowns, rejoining and rematches.

```bash
npx playwright install --with-deps chromium webkit firefox
npm run test:phone
SCREENSHOTS=../screenshots/phone-playtest npm run test:phone
P2P=1 npm run test:phone
npm run test:balance
CHARGED=1 REPEATS=5 npm run test:balance
```

- `P2P=1` uses the public PeerJS signaling service. At least one controller must connect over WebRTC. The last controller simulates a browser without WebRTC and must join the same room over WebSocket. Use `CHROMIUM_ONLY=1` for a quick single-engine run.
- The balance test runs all class matchups in four arenas, reversing spawn order each time. Bots send decisions through the phone input buffer at 25 Hz. `CHARGED=1` holds Ranger shots until at least 80% draw. These results depend on bot strategy. Check changes in human matches too.
- Device profiles exercise browser behavior and viewport sizes. Verify OS-specific behavior such as Safari zoom and Android network permissions on devices as well.

### Phone connections

For local games, run `npm run dev` or `npm run preview` on the host and connect the phones to the same Wi-Fi. Scan the host QR code. When WebRTC is selected and the local WebSocket relay is available, a phone can fall back to the relay without changing rooms.

GitHub Pages has no local relay. If the host answers but WebRTC cannot connect, try another network or host locally. For a dedicated TURN service, set the GitHub Actions repository variable `VITE_ICE_SERVERS_URL` before building. It should point to an HTTPS endpoint that permits requests from the game origin and returns a JSON array of RTCIceServer objects with short-lived credentials. The endpoint URL is public. Keep API keys and shared secrets on the server. Without the variable the game uses the PeerJS defaults.

### Scoring and round breaks

Each round win earns 100 points, each enemy knockout earns 10, and each opponent you outlast earns 1. Simultaneous knockouts share survival placement. In team games everyone on the winning team gets the win bonus. The leaderboard ranks players by total points, while the first player or team to reach the lobby’s round-win target takes the crown.

After each round, the main screen and phones show the standings. Every connected phone must tap Ready for the next round or a rematch. With no phones connected, press Enter, Space, or the bottom gamepad face button, or use the on-screen button.

### Browser Controls & Tuning
- **Player 1**: `WASD` Move | `Mouse Cursor` Aim | `LMB / Space / J` Attack | `RMB / E / Q` Class Ability | `Left Shift / L` Dash | `Esc` Pause / Resume | `F1 / Tab` Config Sliders | `F11` Fullscreen
- **Player 2 (Local Keyboard)**: `Arrow Keys` Move | `R-Shift / Numpad 1` Attack | `Enter / Numpad 0` Class Ability | `R-Ctrl / Numpad 3` Dash
- **Bluetooth and USB gamepads** — Pair a gaming controller in the host device’s Bluetooth settings or plug it in. Open the game over HTTPS or localhost, focus the game tab, and press the bottom face button on each pad to join an empty slot. No phone is required. The browser must expose the controller through the Gamepad API. Button positions below follow the standard browser layout.
  - **Lobby** — D-pad left/right or bumpers change class. Top face button changes team in team mode. Right face button leaves. Menu / Start starts a match with at least two fighters.
  - **Match** — Left stick or D-pad moves, right stick aims. Bottom attacks, left jumps, right or left trigger dashes, top or right trigger uses the ability. Menu pauses and resumes. On results, press bottom to continue once all phones are ready.
  - **Reconnect** — In the lobby, press bottom to join again. During a match, reconnect the same pad and press bottom to reclaim the fighter if its browser index changed.
  - **Paired to a phone instead** — Join by QR, then use one gamepad for that phone’s slot. Bottom toggles Ready, Select toggles QR, and Menu starts or pauses. Use HTTPS for mobile browsers that disable gamepads on plain HTTP.
- **Phone Controllers (Up to 8 Players via QR Code)**:
  - Click **`PHONE QR (UP TO 8)`** (or **`+ SCAN QR`**) in the Lobby to open a live room and display a scannable QR code + 4-character Room Code.
  - Up to **8 friends** scan the QR code with their phone camera to turn their phone into a lightweight horizontal landscape controller (`controller.html`, zero Three.js download) with a floating virtual analog stick, drag-to-aim Attack button, live cooldown rings for Ability/Dash/Jump, class selector, Ready button, and haptic feedback.
  - Tap **Ⅱ** on any controller to pause the match for everyone. Adjust the sliders on the main screen. Tap **Resume** on any controller or press **Esc** on the host to continue.
  - Works automatically on both **GitHub Pages** (direct P2P WebRTC via PeerJS) and **local Wi-Fi `npm run dev` / `npm run preview`** (built-in ultra-low-latency LAN WebSocket relay with automatic LAN IP detection).
  - All eight slots start open. Join with two phones or add a keyboard player or bots manually. Unnamed players receive random names. Tap **QR** on a connected phone to show or hide the code on the host.
  - On iPhone, swipe up on the header or tap **Hide Bar** for Safari instructions. On Android, open the scanned link in Chrome. For LAN games use the same Wi-Fi as the host and allow local network access if prompted.
  - Click **`ALL-PHONES TV MODE`** in the QR modal to clear bots and free all 8 slots (`P1`–`P8`) for couch/TV play.
- **Config Sliders (`F1`)**: Edit values live, save to browser `localStorage`, or click **EXPORT `game_config.json`** to download your tuned config for syncing back to Unity later.

See [`docs/BROWSER_AND_PHONE_CONTROLLER_PLAN.md`](docs/BROWSER_AND_PHONE_CONTROLLER_PLAN.md) for the architecture details.

---

## Running Locally on Windows (Unity Desktop / Switch)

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

### Unit Tests & Coverage (50% Enforced)
Run the Vitest unit test suite from `web/`:
```bash
npm test
npm run test:coverage
```
`npm run test:coverage` enforces at least **50% coverage** across statements, branches, functions, and lines in `web/src/**/*.ts` (configured in [`web/vitest.config.ts`](web/vitest.config.ts)).

### Automated CI/CD Pipelines (Dev & Prod Tracks + Windows)
This repository separates the Browser Dev/Prod tracks and Unity Windows pipelines cleanly:
- **Dev Track — Test, Coverage & GitHub Pages ([`.github/workflows/dev-track.yml`](.github/workflows/dev-track.yml))**: Triggers on `push` / `pull_request` to `dev` (plus `workflow_dispatch`). Runs `npm ci`, `npm run typecheck`, `npm run test:coverage` (enforcing **≥50% unit test coverage**), and `npm run build`, uploads **`RelicFu-Web-Coverage`** and **`RelicFu-Web-Dev`**, and automatically deploys `web/dist` to **GitHub Pages** on pushes to `dev`.
- **Prod Track — Verify & Manual Release ([`.github/workflows/prod-track.yml`](.github/workflows/prod-track.yml))**: Triggers verification (`npm ci`, `npm run typecheck`, `npm run test:coverage`, `npm run build`, and **`RelicFu-Web-Prod`** artifact upload) on `pull_request` / `push` to `main`. It **never** publishes automatically — triggering **`publish-prod`** requires a manual `workflow_dispatch` on `main` (uses the `production` GitHub environment, with a placeholder deploy step ready for your chosen prod host).
- **Windows Desktop CI ([`.github/workflows/build-windows.yml`](.github/workflows/build-windows.yml))**: Manual `workflow_dispatch` until Unity license secrets are configured. Powered by `game-ci/unity-builder@v4`, it builds a runnable Windows x64 bundle (`RelicFu.exe`, `RelicFu_Data/`, and runtime DLLs) and uploads **`RelicFu-Windows-x64`** (plus a GitHub Release ZIP on `v*` tags).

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

## Unity fighters

Unity supports seven classes in a six-player match. The original Unity fighters retain their existing combat rules.

| Class | Weapon | Signature ability | Playstyle |
| --- | --- | --- | --- |
| Templar | Radiant Greatsword | Aegis Ward | Cleave in one hit, block a hit and reflect projectiles. |
| Ranger | Recurve Longbow | Hunter's Volley | Charge an arrow for more damage or loose three at once. |
| Necromancer | Bone Reaper Scythe | Soul Blink | Fire homing soul bolts and teleport away behind a decoy. |
| Pyromancer | Phoenix Flame Staff | Cinder Nova | Hurl fireballs and scatter burning pools. |
| Bandit | Twin Steel Daggers | Smoke Bomb | Vanish, slow nearby rivals and gain 48% speed. A 2-damage slash becomes lethal during stealth. |
| Witch | Crescent Staff | Winter Hex | Pierce crates with Ice Lance. Pull rivals together for 1 damage and slow them. |
| Priest | Sunburst Mace | Holy Volley | Sweep a wide arc for 2 damage or fire seven bolts for 1 damage each and gain haste. |

Bandit, Witch and Priest use meshes exported from the browser models. Unity loads the committed files in `Assets/Resources/Fighters/`. To refresh them after a model change, run `node scripts/exportUnityFighters.mjs` from `web/` with the project dependencies and Playwright Chromium installed. The exporter keeps the body, arms and boots separate for Unity animation.

## 4 Mystical Medieval Arenas + Interactive Hazards

- **Sunstone Courtyard**: Classic symmetrical stone pillars, rune circle, and destructible wooden crates.
- **Sunken Moat Keep**: Swim through the moat at half speed, dash across it, or stick to the narrow stone paths.
- **Arcane Portal Sanctum**: Paired Cyan & Violet Runic Portals that warp **both fighters and airborne boomerangs** for trick shots!
- **Bramble Ruin**: Dense overgrown columns and extra destructible cover.
- **Mid-Round Relic Shrines** *(toggleable in Lobby & `game_config.json`)*: Temporary round-only arena blessings (**Split Relic**, **Phantom Blade**, **Giant Relic**, **Haste Rune**) with zero persistent leveling.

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
