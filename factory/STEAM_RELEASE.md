# Relic Rumble — First Steam Release Checklist & Playbook

Living document for shipping **Relic Rumble** on Steam (Windows x64).

**How to maintain this file:** Whenever a commit or manual action satisfies an item below, mark it `- [x]` (with the date, e.g. `*(done 2026-12-30)*`) in the same commit. Update notes here whenever a design or scope choice changes what remains.

---

## 1. Already Done (Baseline on `main`)

- [x] Automated Windows x64 Unity `6000.7.0f1` build (`RelicRumble.exe`) stripping `*_BurstDebugInformation_DoNotShip` and `*_BackUpThisFolder_ButDontShipItWithYourGame` (`.github/actions/build-windows/action.yml`, `Assets/Scripts/Editor/WindowsBuildTools.cs`)
- [x] CI verification across Dev/Staging/Prod tracks on `main`: Dev runs Windows build + 90%+ unit test coverage gate (`dev-track.yml`); Staging runs manually & weekly with combat playtest (`Playtest.cs`), character balance duels (`PlaytestBalance.cs`), online/internet match tests, and fuzzing of the whole game with a coverage report (`PlaytestFuzz.cs`) (`staging-track.yml`)
- [x] Manual-only prod release workflow on `main` (`.github/workflows/prod-track.yml`)
- [x] Full 11-language localization (`en`, `de`, `es`, `fr`, `it`, `pl`, `pt-BR`, `ru`, `zh-Hans`, `ja`, `ko`) with font glyph verification (`Assets/Scripts/Core/Words.cs`, `Assets/Tests/Editor/WordsTests.cs`)
- [x] Personal settings persisted separately in `settings.json` (`Application.persistentDataPath`) covering audio, resolution, fullscreen, V-Sync, frame limit, FPS, vibration, and accessibility (`Assets/Scripts/Config/PersonalSettings.cs`)
- [x] Optional accessibility suite (disabled by default): screen shake slider, reduced flashing, match text scale (up to 130%), sun/moon team marks (`factory/specs/release-basics.md`)
- [x] Interactive first-launch tutorial (`factory/specs/tutorial.md`)
- [x] Custom taskbar & `.exe` icon applied in every Windows build (`Assets/Icon/`, `Assets/Scripts/Editor/AppIcon.cs`)
- [x] Offline Credits, Privacy, and Licences pages in all 11 languages, plus privacy notice before first online / WebRTC phone session (`Assets/Resources/Legal/`)

---

## 2. In-Game & Repo Work Before Launch

### Required before Steam Build Review
- [x] **Button & key remapping** for both keyboard players and gamepads, with conflict refusal, reset, and live HUD prompt updates (`factory/specs/release-basics.md`) *(done 2026-12-29)*
- [ ] **Pause → "How to play" screen** showing winning rules, live remapped controls, and arena hazards/relics, navigable by mouse, keyboard, and gamepad (`factory/specs/launch-gaps.md`)
- [x] **Settings → "Report a bug"** opening a prefilled `mailto:antvespolidev@gmail.com` (version, OS, GPU, language) and log folder, with copyable fallback address and privacy page note (`factory/specs/launch-gaps.md`) *(done 2026-12-29)*
- [ ] **Controller support decision on the Online panel** (`Assets/Scripts/UI/PartyOnline.cs`): either add gamepad navigation + text input (`SteamUtils.ShowGamepadTextInput` or on-screen picker / Steam Friend Invites) for **Full Controller Support**, or list **Partial Controller Support** on Steam
- [ ] **Unity Engine Diagnostics privacy check**: `WindowsBuildTools.cs` enables `EngineDiagnosticsSettings.enabled = true` on launch with no opt-out; either add a toggle/consent gate or confirm with a lawyer that crash-only reporting is compliant for EU/UK/Quebec (Law 25) and your age rating
- [ ] **Lock `companyName` and release `bundleVersion`**: confirm whether `WindowsBuildTools.cs` keeps `companyName = "RelicRumble"` (controls `%USERPROFILE%\AppData\LocalLow\<companyName>\Relic Rumble\` and Steam Cloud path) and set the real `1.0.0` version in `ProjectSettings/ProjectSettings.asset` before publishing
- [ ] **Host a public HTTPS Privacy Policy page** matching `Assets/Resources/Legal/Privacy.txt` (required by Unity Relay and Steamworks Store Page). Its "Updates" part is about GitHub, so a Steam build needs other words there
- [ ] **Trigger a verified release** via `prod-track.yml`

### Recommended Steamworks SDK Integrations (`Steamworks.NET` or `Facepunch.Steamworks`)
- [ ] **Steam Overlay pause hook**: listen to `GameOverlayActivated_t` and pause local matches (`MatchManager.Pause(true)`) when `Shift+Tab` opens
- [ ] **Steam Language fallback**: read `SteamApps.GetCurrentGameLanguage()` when `PersonalSettings.Current.language` is empty so Steam's per-game language setting works
- [ ] **Steam Achievements**: wire core milestones (finish tutorial, win with all 8 classes, win a match, deflect a shot, trigger every relic, 8-player match, team win)
- [ ] *(Optional / v1.1)* **Steam Friend Invites & Rich Presence**: pass the 6-character Unity Relay room code via `SteamFriends.InviteUserToGame` / `+join <code>` so Steam friends can join straight from the Friends list

### CI/CD — SteamPipe Deployment
- [ ] Create a **dedicated Steamworks Build Account** (separate Steam user with **only** `Edit App Metadata` + `Publish App Changes To Steam` permissions)
- [ ] Generate Steam Guard cached login (`config.vdf`) via `steamcmd`, base64-encode it, and add `STEAM_USERNAME`, `STEAM_CONFIG_VDF`, `STEAM_APP_ID`, and `STEAM_DEPOT_ID` to GitHub's `production` environment secrets
- [ ] **Build for Steam without the GitHub updater**: give the Steam build no `channel` (or delete `RelicRumble_Data/StreamingAssets/channel.txt` before uploading), because Steam replaces the files itself. The prod track's own build has the channel `prod` and would update itself from GitHub
- [ ] **Keep online games on one version on Steam**: add a Steam version of `IUpdates` (`Assets/Scripts/Net/Updates.cs`) that asks for the newest build and sends players to Steam to get it, and choose it in `GameUpdater.Choose` for the channel `steam`. Until then, the host still refuses any other build (`factory/specs/auto-updater.md`)
- [ ] Add SteamPipe VDF templates (`app_build.vdf`, `depot_build.vdf` — leaving `setlive` blank or targeting a `staging` beta branch, **never** auto-setting `default` live) and wire the upload step into `.github/workflows/prod-track.yml`

---

## 3. Steamworks Onboarding, Paperwork & Timeline (Canada)

Plan **at least 6 weeks** mechanically from paying the fee to launch (and **3–6 months** strategically for wishlists and Steam Next Fest).

- [ ] Sign up at `partner.steamgames.com/steamdirect` (as an individual **Sole Proprietorship** under legal name *Anthony Vespoli*, or a corporation — bank account must match the exact legal name)
- [ ] Pay the **\$100 USD** Steam Direct app fee (card/PayPal, not Steam Wallet; recouped at \$1,000 Adjusted Gross Revenue) — starts the mandatory **21-day wait** before first release
- [ ] Complete banking, identity verification, and **W-8BEN tax interview**: enter Canadian **SIN** (or BN) to claim Canada–US treaty benefits and verify **0% US royalty withholding** (instead of 30%). *(Consider a USD bank account to avoid FX spreads on monthly payouts once balance ≥ \$100 USD.)*
- [ ] Create the **Relic Rumble** AppID (and Windows DepotID)

---

## 4. Store Page, Assets & Policies ("Coming Soon")

Submit Store Presence for review **at least 7 business days** before you want Coming Soon public (review takes 3–5 business days). Coming Soon must stay public for **at least 14 days** before release.

### Required Graphical Assets (Current Steamworks Dimensions)
*Rule: Base capsules may contain **only** game artwork and the game logo/title — no review quotes, awards, discount badges, or "Play Now" text.*

- [ ] **Header Capsule** — `920 × 430` px
- [ ] **Small Capsule** — `462 × 174` px *(auto-shrunk to `120 × 45`; logo must nearly fill the frame and remain legible tiny)*
- [ ] **Main Capsule** — `1232 × 706` px
- [ ] **Vertical Capsule** — `748 × 896` px
- [ ] **Library Capsule** — `600 × 900` px (art + logo)
- [ ] **Library Hero** — `3840 × 1240` px `.png` (art only, **no logo**)
- [ ] **Library Logo** — transparent `.png`, `1280` wide and/or `720` tall
- [ ] **Library Header Capsule** — `920 × 430` px
- [ ] **Screenshots** — minimum **5** at `1920 × 1080` (16:9) or higher, **pure gameplay only** (show 8-fighter chaos, distinct castle arenas/moats/traps, relic auras, dramatic KO zoom, couch/phone/online lobby)
- [ ] **Client Icon** — `.ico` / `.png` generated from `Assets/Icon/`
- [ ] **Trailer** — at least **1** required before release (45–75s, raw gameplay in the **first 3–5 seconds** with no studio logo intro; highlight 8 fighters, relics, breakable walls/barrels, and couch + QR phone + online play)

### Store Copy, Features & Surveys
- [ ] Write Store Page short description & "About This Game", and localize at least into French (`fr`, important for Quebec) and ideally all 10 translated languages
- [ ] Set **Top 5 Tags**: `Local Multiplayer`, `Party Game`, `Arena Fighter` / `Action`, `Online PvP`, `Medieval` (+ secondary: `4 Player Local`, `Local PvP`, `Fast-Paced`, `Casual`, `Controller`)
- [ ] Check **Interface** (not Full Audio) for all **11 languages** shipped in `Words.cs`
- [ ] Enable **Steam Remote Play Together** in Steamworks (lets 1 buyer host couch multiplayer with Steam friends over the internet for free)
- [ ] Configure **Steam Cloud (Auto-Cloud)** for `WinAppDataLocalLow/RelicRumble/Relic Rumble/settings.json` *(verify whether `onlineId` should stay synced or be split into a local-only file so two PCs don't share one Unity Relay player ID)*
- [ ] Fill out **Accessibility checkboxes** on the store page (shake reduction, reduced flashing, scalable match text, team symbols, separate volume controls, controller support)
- [ ] Link your **public Privacy Policy URL** on the Store Page
- [ ] Complete **Content Survey — Mature Content** (stylized fantasy combat, no gore/blood/gambling; generates Germany's required age rating)
- [ ] Complete **Content Survey — Generative AI Disclosure** honestly under **Pre-Generated AI Content** (shown publicly on the store page; matches `Assets/Resources/Legal/Credits.txt`):
  > *"Pre-generated AI tools were used during development to help create 2D artwork (character portraits, arena/menu illustrations) and to assist with non-English text translations. No AI content is generated live during gameplay."*
- [ ] Submit **Store Presence** for review → once approved, click **Post as Coming Soon**

---

## 5. Production Tech & Steam Build Review

Submit your near-final build **2–3 weeks before launch** (review normally takes 3–5 business days, up to 10–12 business days during busy periods).

- [ ] **Unity Gaming Services (UGS) Relay**: confirm Production environment is active for `cloudProjectId: 590a417a-9ee6-4116-8008-dadf3ef7126c`, check free-tier CCU/bandwidth limits, and configure billing alerts / spending caps
- [ ] **Phone controller checks**: test LAN `PhoneRoom` Windows Defender Firewall prompt on a fresh Windows PC (confirm it shows "Relic Rumble"); decide if public PeerJS (`0.peerjs.com`) needs a self-hosted fallback for the WebRTC bridge
- [ ] **Redistributables**: enable **Microsoft VC++ Redistributable (2015–2022 x64)** under Steamworks → Installation → Redistributables
- [ ] **Steam Input & controllers**: test Xbox, DualSense, and Switch Pro controllers **launched through Steam** with Steam Input both ON and OFF (no double inputs or swapped confirm/back)
- [ ] **Display ratios & Steam Deck**: test `1280×800` (16:10 / Steam Deck via Proton), `1920×1080`, `2560×1440`, `3840×2160`, and ultrawide (`2560×1080`) for menu/HUD clipping and clickable hitboxes
- [ ] **End-to-end Steam client test**: upload build to `staging` branch via SteamPipe, download and launch through the **real Steam client** on a clean Windows PC, verify launch option (`RelicRumble.exe`), Overlay (`Shift+Tab`), Cloud sync, alt-tab, fullscreen/windowed, online play, phone QR, and clean Quit
- [ ] Promote verified build to `default` branch and click **Mark as Ready for Review** on the Game Build checklist

---

## 6. Pricing, Demo / Next Fest & Launch

- [ ] **Set & submit pricing** (at least 1 week before launch for Valve approval): target indie party-brawler sweet spot (**\$7.99–\$12.99 USD** with **15–20% launch discount** for 7–14 days) and accept Valve's regional pricing suggestions (especially strong in `pt-BR`, `pl`, `ru`, `zh-Hans`, `es`)
- [ ] *(Recommended)* **Free Demo + Steam Next Fest**: create a free Demo AppID (e.g. 4 fighters, 3 arenas, local + Remote Play Together, wishlist callout) and enter one **Steam Next Fest** (Feb / June / Oct — once per game, pick the one right before launch)
- [ ] *(Recommended)* **Steam Playtest**: run a free weekend online playtest through Steamworks to stress-test Unity Relay and real-player latency
- [ ] **Wishlist & creator push**: post short 10–20s chaotic KO / relic / QR-phone clips (`r/localmultiplayer`, `r/indiegaming`, TikTok, Shorts) linking to Steam; send Steam keys to couch/party-game YouTubers & streamers 2–3 weeks before launch
- [ ] **Pick launch date**: avoid Steam Seasonal Sales and major AAA days; aim for Tuesday–Thursday ~10:00 AM PT *(release date locks 2 weeks out)*
- [ ] **Launch day**: once both checklists are approved and Coming Soon has been public ≥14 days, manually click **Release App → Publish Now** (Steam never auto-releases)
- [ ] **First 72 hours**: monitor Unity Engine Diagnostics crashes, `antvespolidev@gmail.com`, and Steam Discussions; ship fast hotfixes via `staging` → `default` (post-approval updates need no Valve review); aim for **10+ paid Steam store reviews** to unlock the public rating badge
