# Real relics

**Status:** on dev

> make the relics a more prominent feature of the game, make their effects clearer, give them different ones, and make them much more detailed reflecting actual relics you would see in the middle ages
>
> Replace the bell with an angel
>
> Just give the character an aura around them (different color for each relic) when they have one instead of seeing the miniature relic next to them, and make the size of it smaller when it first appears on map and show that same aura around it and the color of the text should match too

- Six relics replace today's four effects.
- Silver arm: hits throw rivals far. Blood phial: hits heal you. Thorn: attackers get hurt.
- Golden skull: survive one knockout. Golden foot: dashes hurt. Angel: strikes nearby rivals.
- One waits at a time, in a coloured aura. Its holder gets the aura, and drops it when knocked out.
- Its effect is written above it, at pickup and on score cards, in that colour.
- They copy real reliquaries, but name no saints. Bots chase them.

**Questions:** none.

---

*Agent notes. Ant can skip these.*

- **Lane:** core systems, with new art and sound. Gate 2 applies.
- **Now** (`dev` at `92956f6`): `RelicShrine` in `ArenaInteractables.cs` floats a flat tile symbol over two grey blocks. The only explanation is a name such as "TITAN FORCE". Shrines pile up if nobody takes them, and bots ignore them. Multishot, through walls, longer reach and haste all go.
- **Models:** `make_relics.py`, into `Props/Relics/`, in the theme's inks and outline, about 1.5 m tall. It stands at that size over a small altar and leans back toward the camera. The aura is `RelicAura` in `Relics.cs`: light on the floor, flames and the fighter's outline. Colours: arm ice, phial ember, thorn leaf, skull gold, foot violet, angel ivory. The camera shows about 30 pixels per metre, so the outline has to tell them apart. The fine detail shows in a large picture when one appears and is picked up.

| Relic | Modelled on | Effect, first numbers (health is 10, a hit does 1 or 2) |
| --- | --- | --- |
| Silver arm | Arm reliquaries: sleeve with gem bands, hand raised in blessing | Knockback x3 |
| Blood phial | Rock crystal phial in a gold mount | +1 health per hit, at most once every 2 s |
| Thorn | Holy Thorn Reliquary, Paris, 1390s: one thorn upright in a jewelled gold frame | Attacker loses 1. Never sets off another thorn |
| Golden skull | Head and bust reliquaries | A knockout leaves you at 3 and breaks the relic. Doesn't stop sudden death |
| Golden foot | Foot of St Andrew, Trier, 10th century: gold foot on a jewelled box | Dash does 2, once per rival |
| Angel | Angel reliquaries, France, about 1300 to 1480: gilded angel with raised wings, holding a rock crystal case | Every 5 s a small gold angel flies out and strikes the nearest rival within 6 m for 1. Walls block it |

- **Rules:** as now, one relic per fighter, until the round ends. A new one replaces the old. The next one is timed from when the last was taken, so a round with six bots has about two. A dropped one lies where its holder fell, or at the nearest safe floor, and can be there besides the waiting one. Numbers go in a new `relics` section of `game_config.json`.
- **Online and phones:** the relic number already fits in today's messages, so guests draw the aura from it. The angel's flight is a new effect message. Phones show the relic's name.
- **Balance:** the duels use relics, so the gate runs. Bots learning to chase relics is part of this feature, not a way to pass. Tell Ant the win rates before and after, and add the `relics` section to `characters.py`.
- **Sound:** a church bell when one appears, a pickup sound, and one for each effect that triggers.
- **Text:** six names, six one-line effects, and the message that one appeared, in ten languages. The four old names and "A Mystical Relic Shrine has manifested!" go. Tightest fit: the score card with eight players.
- **Tests:**
  - Each relic does what its line says for a melee and a ranged character. The skull works once and not in sudden death.
  - Only one waits at a time, a knocked-out holder drops theirs, and a bot picks one up.
  - A guest sees the waiting relic and the aura. The texts are translated and fit in every language.
- **Playtest:**
  - Someone new can say what a relic does without being told.
  - You can see who holds which relic with eight fighters.
  - Relics are worth fighting over, but don't decide every round.
- **After building:** Ant gave the go-ahead ("Yes") on 2026-12-28, after the second look. Not yet seen in the running game.
  - Shown to him twice on 2026-12-28: mockups, not captures, of the relics, the match before and after, a clip and three languages. After the first, he asked for auras instead of the miniature beside its holder. The aura also took the place of the beam of light. The game's own code ran against stand-ins for Unity, and was drawn with its models, textures and shader formulas. The sounds are the game's own.
  - The Blood Phial heals every 2 s, not every second. At one second, bots who picked it up first won 84% of their duels. Now it is 70%.
  - In 1,800 bot duels outside Unity, whoever picked up a relic first won: Thorn 73%, Phial 70%, Foot 68%, Angel 66%, Skull 65%, Silver Arm 47%. So the Silver Arm hardly helps a bot.
  - New relics keep away from fountains and seals, and prefer spots far from everyone. The lobby's "SHRINES" switch is now called "RELICS".
  - On `dev` as `81c9c45`. GitHub passed everything on the first try: build, unit tests (97% of the code), combat playtest, online matches and character balance.
  - Win rates in GitHub's 112 duels, last measured run before (`d96489f`) and after. No character's own numbers changed. Each fights only 28 duels, so several points are luck, but the Pyromancer is close to the 25% limit.

| | Templar | Priest | Bandit | Ranger | Warlord | Pyromancer | Witch | Necromancer |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Before | 71% | 57% | 54% | 46% | 46% | 44% | 41% | 39% |
| After | 61% | 64% | 46% | 46% | 54% | 29% | 39% | 61% |

- **Playtest verdict** (Ant, before merging to main):
