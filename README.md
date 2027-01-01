# Relic Rumble

A fast-paced couch party brawler set in mystical medieval lore, built as a **Unity desktop** game for Windows. Pure pick-up-and-play party combat — **no XP, no leveling, no progression**.

> **Development is Unity only.** Start with [Running Unity on Windows](#running-unity-on-windows). The browser version is no longer developed or deployed. Its source stays in `web/` because Unity's models, arenas, HUD frames, audio and phone controller are generated from it.

## Updates

Games from the [releases](https://github.com/vespoli95/relic-rumble/releases) update themselves when they start, and online games need the newest version. Unpack the `.zip` into a folder of its own that you can write to. A staging run that passes every check becomes the next release. Builds from the dev track or your own PC never update.

## Browser Version (No Longer Developed)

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

Open **Arena** in Match Rules to preview the ten layouts, lock one for the match or rotate through all ten. The countdown shows the special rule for the current arena. Floating crystals mark available powers. Leap clear of flashing traps.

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

After each round, the main screen and phones show the standings and count down to the next round. At the end of a match, connected phones can tap Ready to start a rematch.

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

## Running Unity on Windows

### Prerequisites
- **Unity Hub** + **Unity `6000.7.0f1`** as pinned in [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) with the **Windows Build Support** module installed.
- If you cloned the repo inside WSL2, copy or clone it to a native Windows drive (e.g. `C:\dev\relic-rumble`) rather than running from `\\wsl$\...`, which makes Unity imports and builds significantly slower.

### Option 1: One-Click Build & Play (`RelicRumble.exe`)
Double-click **`run-windows.bat`** (or run in PowerShell):
```powershell
.\setup-windows.ps1 -Run
```
This auto-detects Unity, configures Windows player/shader settings, builds `Builds\Windows\RelicRumble.exe` if needed, and launches the game.

Useful flags for `setup-windows.ps1`:
- `.\setup-windows.ps1 -CheckOnly` — verify Unity Hub, Unity Editor, and Windows Build Support are detected.
- `.\setup-windows.ps1 -InstallHub -CheckOnly` — install Unity Hub via `winget` if missing.
- `.\setup-windows.ps1 -Rebuild -Run` — force a fresh Windows x64 build and launch it.
- `.\setup-windows.ps1 -UnityPath "C:\Path\To\Unity.exe" -Run` — point to a custom Unity install.

### Option 2: Play in the Unity Editor
Double-click **`open-unity.bat`** (or `.\setup-windows.ps1 -OpenEditor`), or:
1. Open **Unity Hub** → **Add project from disk** → select the `relic-rumble` folder.
2. Open `Assets/Scenes/Arena.unity` (or even a blank scene — `GameBootstrap` auto-initializes on Play).
3. Press **Play**.
4. Press **Enter** for a quick match or [set up a party](#playing-in-unity) for up to eight players.

### Option 3: Build `.exe` from Inside Unity Editor
- **`Tools → RelicRumble → Build and Run Windows x64`** (or **`Build Windows x64 (.exe)`**).
- **`Tools → RelicRumble → Configure Windows Settings`** applies windowed `1280×720`, background-run (for live `game_config.json` hot-reloading), dual Input System + Legacy Input, and `AlwaysIncludedShaders`.

### Windows Shortcuts
- Use **F11** or the lobby button to switch between fullscreen and a 1280×720 window.
- Open **Settings** from the main menu, the lobby or the pause menu for sound, screen and controls. They save by themselves to `settings.json` in `Application.persistentDataPath`.
- Use **F1** or **Tab** to go straight to the live tuning sliders.
- Select **Quit** in the standalone lobby to exit.

### Web Export Tests (50% Coverage Enforced)
Run the Vitest suite from `web/` after changing anything Unity resources are generated from. The dev pipeline does not run it:
```bash
npm test
npm run test:coverage
```
`npm run test:coverage` enforces at least **50% coverage** across statements, branches, functions, and lines in `web/src/**/*.ts` (configured in [`web/vitest.config.ts`](web/vitest.config.ts)).

### Automated CI/CD Pipelines (Dev & Prod Tracks + Windows)
- **Dev Track — Unity Windows Build ([`.github/workflows/dev-track.yml`](.github/workflows/dev-track.yml))**: Triggers on `push` / `pull_request` to `dev` (plus `workflow_dispatch`). Builds the Unity Windows x64 `.exe` bundle via `game-ci/unity-builder@v6` and uploads it as **`RelicRumble-Windows-x64-Dev`**. It does not test, build or deploy the browser version.
- **Prod Track — Unity Windows Build & Manual Release ([`.github/workflows/prod-track.yml`](.github/workflows/prod-track.yml))**: Builds the same Windows bundle on `pull_request` / `push` to `main` and uploads it as **`RelicRumble-Windows-x64-Prod`**. It **never** publishes automatically — triggering **`publish-prod`** requires a manual `workflow_dispatch` on `main` (uses the `production` GitHub environment, with a placeholder deploy step ready for your chosen store or host).
- **Windows Desktop CI ([`.github/workflows/build-windows.yml`](.github/workflows/build-windows.yml))**: Manual `workflow_dispatch`. Powered by `game-ci/unity-builder@v6`, it builds a runnable Windows x64 bundle (`RelicRumble.exe`, `RelicRumble_Data/`, and runtime DLLs) and uploads **`RelicRumble-Windows-x64`** (plus a GitHub Release ZIP on `v*` tags).

#### One-Time GitHub Secrets Setup (Unity Personal License)
All three workflows need two repository secrets under **Settings → Secrets and variables → Actions**. A free Unity Personal account is enough:
- **`UNITY_EMAIL`**: Your Unity account email.
- **`UNITY_PASSWORD`**: Your Unity account password.

#### Downloading & Running the CI Build on Windows
1. Open the GitHub Actions run (or the GitHub Release page for a `v*` tag) and download **`RelicRumble-Windows-x64-Dev`** (dev track), **`RelicRumble-Windows-x64-Prod`** (prod track) or **`RelicRumble-Windows-x64`** (manual build or release).
2. Extract the **entire** zip archive to a folder on Windows (keep `RelicRumble.exe`, `RelicRumble_Data/`, `UnityPlayer.dll`, and all accompanying DLLs/folders together).
3. Double-click **`RelicRumble.exe`** to play.

## Playing in Unity

All eight seats start open with the bundled rules. Press **Enter** for a quick keyboard match against a bot. For a party, select **Slot 1 — Add Host KB**, add bots, connect controllers or open a phone room. To share a keyboard, select **+ Keyboard 2**. Select a player row and choose a fighter from the class buttons, or use the arrows on the row.

Choose **Free for all** or **Sun vs Moon**. Team matches need at least one fighter on each side. Choose a single map or **Rotate all arenas** to cycle through the ten [arena rules](#browser-arenas-and-fighters). You can also set the number of round wins needed to win the match. The leaderboard counts 100 points per win, 10 per enemy knockout and 1 per opponent outlasted.

### Fighters

| Fighter | Attack | Ability |
| --- | --- | --- |
| Templar | Radiant Cleave swings a greatsword in a wide arc. | Aegis Slam damages nearby foes, reflects projectiles and grants a ward and haste. |
| Ranger | Hold and release Longbow Arrow for a stronger shot. | Hunter's Volley fires five piercing arrows and hops back. |
| Necromancer | Soul Bolt homes in on a rival. | Soul Blink teleports through walls, leaves a bomb and slows foes on arrival. |
| Pyromancer | Fireball explodes on impact. | Cinder Nova burns nearby fighters and leaves pools of fire. |
| Bandit | Twin Dagger Slash can knock out a rival in one hit from stealth. | Smoke Bomb hides the Bandit, increases speed and slows rivals. |
| Dwarf | Maul Sweep has a long reach and a slow swing. | Fault Line breaks crates and knocks enemies back. |
| Witch | Ice Lance pierces crates. | Winter Hex pulls enemies together and slows them. |
| Priest | Mace Sweep covers a wide, short arc. | Holy Volley fires seven bolts of light and grants haste. |

### Unity controls

Press the bottom face button on a gamepad to join. D-pad left and right change class, the left face button switches teams and the right face button leaves. Press Start to begin.

| Action | Gamepad | Keyboard 1 | Keyboard 2 |
| --- | --- | --- | --- |
| Move | Left stick or D-pad | WASD | Arrows |
| Aim | Right stick | Mouse | Movement direction |
| Attack | Bottom face button | Left click or J | Right Shift or Numpad 1 |
| Leap (hold a direction, or stand still to go straight up) | Left face button | Space | Period or Numpad 2 |
| Class ability | Top face button or right trigger | Right click or E | Enter or Numpad 0 |
| Pause or resume | Start | Esc | Esc |

Open the pause menu to return to the party. Between rounds the standings count down automatically. On the final leaderboard, select **Rematch** or **Return to party**.

### Phone controllers in Unity

1. Connect the desktop and phones to the same trusted Wi-Fi. Choose **Phone QR**. This starts an unencrypted HTTP and WebSocket server on TCP port 8787. The desktop serves the bundled controller directly, so local play works offline.
2. Scan the QR code or enter the displayed URL. If the desktop has multiple network adapters, use **Switch network** to show the address on your Wi-Fi network. Allow inbound connections on the private network if prompted.
3. Use **All-phones TV mode** to free all local keyboard, bot and gamepad seats. **Close (Esc)** hides the QR code and keeps the room open. **Close room** disconnects phones and stops the server.
4. Choose classes and tap **Ready**. When every phone is ready and the teams are valid, a three-second countdown starts. A bot covers a disconnected phone during play. Reopen the controller in the same browser to reclaim the seat.

For remote phones, **Online play (WebRTC bridge)** opens a tab in the host's browser and connects to the PeerJS signaling service. Keep the tab open. Remote players enter the four-character code in the [web controller](web/controller.html) hosted over HTTPS. Internet connectivity and a network that permits WebRTC are required for this option.

### Tuning and port checks

Use **F1** or **Tab** for live sliders and presets (the **Tuning** page of Settings), or **Tools → RelicRumble → Config Sliders Editor** in Edit Mode. The Editor reads and saves [game_config.json](Assets/StreamingAssets/game_config.json) in StreamingAssets. The standalone player saves overrides under `Application.persistentDataPath`. Keep the bundled rules in sync with [the web defaults](web/public/game_config.json).

- Run **Tools → RelicRumble → Validate port** to check imported fighter packs, arena data, audio and shaders.
- Enter Play Mode with an empty lobby, choose **Tools → RelicRumble → Playtest all arenas** and keep the Game view visible. This runs eight bots, triggers each class ability and writes captures to `screenshots/unity/arena-1.png` through `arena-10.png`.
- **Tools → RelicRumble → Capture every screen** works the same way. It steps through the lobby, menus, arenas, sudden death and results and saves each one to `screenshots/unity/`.
- The Unity resources are checked in. After changing the [art](web/src/art/README.md), models, arena layouts, [sound bank](web/src/audio/AUDIO.md) or phone controller, regenerate the affected resources and run the consistency tests.

```bash
cd web
npm ci
npx playwright install chromium
npm run export:unity
npm run test:coverage
```

The lobby and matches share the animated rigs in `Resources/Scenery/Rigs`. The lobby lights them with `Fighters/Portrait.shader`, which matches the browser's portrait studio. The Unity scene exporter reads the web game's geometry, lights, texture coordinates and animated parts. It samples the class animator and combat effects as 3D transform tracks. Unity interpolates the tracks during play and controls movement, collisions, damage and targeting. The HUD exporter renders empty frames from the web stylesheets so Unity can draw live text, meters and buttons over them. The menu exporter does the same for the lobby, arena picker, phone room and settings, using the running web game.

For graphics-only changes, run `node scripts/exportUnityArenas.mjs`, `node scripts/exportUnityScene.mjs`, `node scripts/exportUnityHud.mjs` and `node scripts/exportUnityMenus.mjs` from `web/`. Rebuild the Unity player after importing the resources. Compare captures at the same resolution and arena settings. Custom map dimensions scale the exported scenery and floor art.

The phone host targets the Unity Editor and standalone desktop builds. Console-specific frame pacing remains in `SwitchPlatformConfig.cs`. Switch builds and hardware controls need separate verification.
