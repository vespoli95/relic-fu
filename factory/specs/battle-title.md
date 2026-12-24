# Battle title

- **Lane:** art and audio
- **Status:** on dev

> on load into first map, add a quick "BATTLE!" title before it starts
>
> Yes, but I also want like horns to play at the very beginning, like dun, dun, dun. Or but like something a bit different, something more original. And then the game starts.
>
> It's good, but can you get more authentic sounding horns?
>
> I like that but expand on that melody at the end a bit , make it sound more final

**What it does:**

- When round 1 loads, a big gold "BATTLE!" pops in over the arena, holds and fades, 3.2 seconds in total.
- An original horn call plays with it: three uneven blasts, a lone horn climbing over a held chord, then a full close.
- The usual 2-second countdown follows. Nobody can move or attack until it ends.
- It plays once per match, including rematches. Later rounds are unchanged.
- Pausing freezes the title, but not horns that are already playing.

**Not included:** titles for later rounds, new music, a tuning slider.

**Tuning:** `match.battleTitleSeconds`, starting at 3.2. 0 turns off the title and the horns.

**Assumptions:** "first map" means round 1 of every match.

**Questions:** none.

**Done when:**

- [ ] Starting a match shows the title with the horns, then the countdown
- [ ] Round 2 has no title, and a rematch shows it again
- [ ] Pausing holds the title, and resuming finishes it

## After building

- **Notes:** Anthony approved the horns and timing from a preview, and the look from a mockup. Not yet run in Unity, or with phones and gamepads. The horns are recordings from VSCO 2 Community Edition (CC0, no credit needed): https://github.com/sgossner/VSCO-2-CE
- **Playtest verdict** (Anthony, before merging to main):
