# Automatic updates

**Status:** on main

> Add an automatic updater to the game, basically should be whenever a new release is created in staging - force users playing online to be on the same version -  make it scalable for a future steam release

- Staging runs that pass every check become public releases.
- The game checks at start and before online play, then updates and restarts (about 160 MB).
- Online play needs the newest version. Local play doesn't, and matches are never interrupted.
- Current copies need one last manual download.
- Steam can replace the downloader later.

**Questions:** none. Updates start without asking, with "Not now" for local play. If the check fails, online play still works when everyone's versions match.

---

*Agent notes. Anthony can skip these.*

- **Lane:** core systems. Gate 2 applies to the update screen, the blocked online panel and the privacy page.
- **Details:**
  - **Publishing:** staging only uploads a 14-day artifact today, and the repo has no releases. A new last job in `staging-track.yml`, after the whole pipeline passes, makes a GitHub pre-release with the zip, then replaces `latest.json` (version, address, size, SHA-256) on one fixed `staging` release. Zip first, so the game never sees a version it can't download. Skip it for a `fuzz_seed` replay, a custom `build_name`, any branch but `main`, a commit players already have, or when `release` is off. Weekly runs publish too. The prod track writes the same file for its own channel. The game reads a plain file address, not GitHub's API, which limits requests per IP address.
  - **Channels:** the build writes its channel (none, staging, prod, later steam) into the game. Dev builds and the Editor have none and never update. Staging and prod number their runs separately, so never compare across channels, and treat any version other than the channel's newest as old. That also makes a rollback work.
  - **Steam:** one interface answers "is there a newer version?" and "get it". GitHub is the first version of it. A Steam build leaves out the downloader, because Steam replaces the files itself, and keeps the online rule. Not built now: there is no app ID yet.
  - **Installing:** download into `.update/` in the game's own folder, check size and SHA-256, unpack, and refuse paths that leave it. Windows can't replace a running game, so the old version starts the new one from there. It waits for the old one to close, trades only the game's own files, starts the game, and puts the old files back if any can't move. Other files in the folder stay. Settings and rules are already saved elsewhere.
  - **Online:** the check sits in `OnlineRoom.Create` and `Join`. An open lobby or match carries on. `OnlineRoom.Build` still refuses a guest with another build, which covers question 2. Someone who drops out of a match can rejoin it with an old version. Games without a screen skip the updater, or GitHub's own online tests would try to update.
- **Text:** the update screen (found, downloading, failed, "Not now"), the blocked online message, and the "different version" message, which should now say to update. The privacy page has to say that the game contacts GitHub at start, which sees the IP address. That means a new date and `PrivacyVersion` 3. All in eleven languages.
- **Tests:**
  - Unit tests: an old version can't create or join but can play locally, a failed check follows question 2, and a damaged, cut-off or unsafe download is never installed.
  - On staging, before publishing: a Windows computer updates a real copy of the game, which restarts as the new version. A forced failure leaves the old one working.
  - Fuzzing: random and damaged `latest.json` and zip files.
- **After building:** on `main`. Anthony saw mockups of every new and changed screen, drawn by the game's own menu code outside Unity, and gave the go-ahead ("Yea push") on 2027-01-01.
  - Checked outside Unity with the game's own code: installing, undoing, damaged downloads, cancelling, the screens, and 6,000 random updates. The release script ran against a stand-in for GitHub.
  - GitHub's build and unit tests passed on 2027-01-01 (run `53206104717`, 95.7% coverage).
  - Not tried yet: a real update on Windows, the new fuzzing, and a download from GitHub. The first two run on the staging track, also with `release` off. The last needs two releases.
  - The repository has to stay public, or games can't find their updates. Windows may warn about the game, because it isn't signed.
