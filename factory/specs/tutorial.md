# Tutorial

**Status:** on dev

> Create a basic tutorial for the game, should be a tab on the bottom of main screen and should light up animation first time user opens the game, make it an interactive practice round
>
> Add something with a relic
>
> Yes

- "Tutorial" joins the main menu's bottom row, in place of "How to play", which stays on the pause screen. It glows gold on first launch until opened.
- You play the Templar, on keyboard or gamepad, against a training bot.
- Each step waits for you: move, attack, jump, dash, ability.
- Then a relic appears: grab the Silver Arm and send the bot flying.
- Last, win a gentle fight. You can't lose. Leave anytime.

**Questions:** none.

---

*Agent notes. Anthony can skip these.*

- **Lane:** core systems, with new UI. Gate 2 applies: a clip of the glow and of the whole round, and stills of every step.
- **Details:**
  - **Menu:** `MainMenu.cs`. Four links at x 299, 473, 647 and 821, Tutorial first. The language link stays at 1096. `NextLink`, its Quit skip and the pick numbers change. The glow is a slow gold pulse with a light that sweeps across the button. With reduced flashing on, it is a steady gold outline. New `tutorialShown` in `PersonalSettings`, saved as soon as the menu first opens, so only that launch glows. People who already have a settings file see the glow once too.
  - **Round:** new `Core/Tutorial.cs`, run by `MatchManager` in the `Playing` state. No entrance, countdown, round timer, sudden death or random relics. Small arena 1, without crates or breakable walls. It borrows the standard rules the way an online guest borrows the host's (`ConfigManager.Borrow`), so nothing is saved and team mode or tuned health don't matter. `ReturnToLobby` gives back the seats and rules on every way out.
  - **Steps:** the game checks the fighter itself, not the key: distance walked, a hit on the bot, `IsAirborne`, `IsDashing`, the ability used. The bot stands still and heals until the last step, then uses `BotInputSource` at the lowest difficulty. A hit that would knock the player out heals them to full instead.
  - **Relic:** two steps. `RelicShrine.Spawn` puts the Silver Arm between the player and the bot, with its aura and usual text ("Your hits throw rivals far"). `Spawn` doesn't play the bell, so play it too. First walk into it, then hit the bot while holding it. The bot has to have open floor behind it, so the throw shows (`relics.armDistance`, 3 times as far). Always the Silver Arm: its effect is the easiest to see. The player keeps it for the last fight. No other relic appears.
  - **Prompts:** a scroll at the bottom middle with one line, the button and a tick when done. Buttons come from one place, so remapping (`release-basics.md`) can feed it later. The device that opened the tutorial decides which buttons show, and the last one used takes over.
  - **Ending:** "You're ready!" with "Play a local game", "Again" and "Main menu". Pause gets "Leave tutorial" in place of "Return to party". No scores, awards or phones.
- **Text:** the link, all step lines, the ending and its buttons, "Leave tutorial", in ten languages. Tightest fit: the link, at 160 px.
- **Tests:** unit tests, with the new screens added to `WordsTests.cs`.
  - The link glows on a first launch, stops after opening, and stays off after a restart.
  - Scripted keyboard and gamepad players each finish every step, including taking the relic and throwing the bot with it. A step doesn't pass until its move is made, and the player can't be knocked out.
  - Finishing, or leaving at any step, gives back the same seats, rules and arena, and the next match plays as usual.
- **Playtest:**
  - Someone new finishes it without help and can then play a match.
  - The glow is noticed, but doesn't annoy.
  - After it, they can say what a relic does.
- **After building:**
  - The bot is a Warlord. It walks back to its place after each hit. The Tuning page stays closed during the tutorial.
  - A finished step plays the sword clash the game already has. No new sounds.
  - Checked outside Unity: the code compiles against the engine's own libraries, and the game's real code ran on a stand-in for the engine. A scripted keyboard player and a gamepad player each finished in about 35 seconds. The new tests, the title tests and the language tests passed there.
  - On `dev` as `119f2f8`. GitHub's build, combat playtest, balance and online checks passed. Two of the new tests failed at first, because of the tests themselves: the scripted player never pointed the mouse at the bot, and a wait ran on game time. Fixed in the next push, and then everything passed (97.1% coverage). In Unity, both scripted players finish the tutorial.
  - Not tested: how it looks in the running game, real hands, a real gamepad.
  - Shown to Ant on 2026-12-28: a clip of the glow and the whole round, the menu before and after, every step, French and Russian. All mockups, drawn from the game's own code, models and shader formulas, not captures. He gave the go-ahead ("Yes push") the same day.
- **Playtest verdict** (Anthony, before merging to main):
