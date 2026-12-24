# Title screen

- **Lane:** art and audio
- **Status:** on dev

> I want you to add uh, simple title screen with simple animation,
>
> the existing characters, um, like and also create like a quick little medieval theme
> using authentic instruments,
> and yeah, basically just say click any button to start, and then it brings you into the lobby.
>
> Keep the synth one, I think I'll keep the overall theme of the game to be a kind of digitized medieval one
>
> Make the characters fight eachother on the title screen

**What it does:**

- The game opens on the painted citadel. The view moves down from the castle to the courtyard in 2.5 seconds.
- All eight fighters charge in and brawl until someone presses a button: Templar against Bandit and Warlord against Priest in front, with the Ranger, Pyromancer, Necromancer and Witch trading shots behind. Nobody wins or falls. A few embers drift up.
- "Relic Fu" is at the top and "Press any button to start" pulses below.
- Any key, mouse button or gamepad button opens the main menu (see `online-private-games.md`), even during the opening. A choice there fades to the lobby. That press does not join a player.
- An original 20-second loop plays, on synthesized medieval instruments, then crossfades into the lobby theme.
- It shows at launch, and again behind the main menu. Matches still return to the lobby.

**Not included:** settings or quit button on the title, new character animations, fight sounds on the title, a logo image.

**Tuning:** `title.introSeconds` 2.5, `title.promptPulseSeconds` 1.6, `title.fadeSeconds` 0.8 (screen and music).

**Assumptions:** "press" instead of "click", because people also use gamepads and keyboards. F11, Alt and Windows-key shortcuts don't leave the title. The fight is a set routine, not live bots, and has no sound so the theme stays clear.

**Questions:** none.

**Done when:**

- [ ] Launching shows the title with eight fighters brawling and its theme
- [ ] A key, a click and a gamepad button each open the lobby, and the gamepad has not joined yet
- [ ] The theme loops without a gap and blends into the lobby theme
- [ ] Leaving a match returns to the lobby

## After building

- **Notes:** The theme is a finished file, `Assets/Resources/Media/title.ogg`. Composing it at launch took about 1.5 seconds on a Mono test, over the 1-second limit in the first draft of this spec. The scripts compile against the game's own engine libraries, except the Editor-only checks. Not yet run in Unity, or with a gamepad. The title draws eight animated fighters every frame, which has not been measured on a slow PC. They are removed when the lobby opens.
- **Look and listen** (before the push to `dev`): new, so no before. Sound: Anthony chose the synthesized theme over a recorded version. Look: he was shown a mockup of the fighters standing in line and asked for a fight. The second mockup was an 18-second clip of the brawl, and he approved it. Both were rendered outside Unity from the game's models and art, and the second runs the game's own fight code.
- **Playtest verdict** (Anthony, before merging to main):
