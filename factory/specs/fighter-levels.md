# Fighter levels in champ select

**Status:** on main

> And on the champ select in main fit in the champs attack power and the other level bars under the short description
>
> Ok but put more details in-line after the description

- Three bars under the description: Attack, Speed and Ability CD. A fuller Ability CD bar means it recharges faster.
- Attack shows real power: the damage per second of the basic attack. The bar in "More details" showed attack speed, so it changes too.
- "More details" is a link at the end of the description.

**Questions:** none.

---

*Agent notes. Anthony can skip these.*

- **Lane:** core systems. Gate 2 applies.
- **Details:**
  - `FighterLevels` works out the three levels for the lobby and for "More details", so that they can't differ.
  - Attack is the damage of one basic hit, divided by the longer of the attack's wait and `hitInvulnDuration`, out of 3.5 per second. Abilities, splash, full bow draws and the Bandit's ambush don't count. A unit test compares the wait with real attacks, and no combat code changed.
  - Attack at today's numbers: Priest .94, Bandit .82, Dwarf .73, Templar .69, Ranger .68, Witch .68, Necromancer .57, Pyromancer .47.
  - `TextWithLink` draws the description and the link as one wrapped text. The link's words stay on one line, and it can be clicked where it is drawn.
  - Layout: the fighter and name stay. Bars at y 616, thumbnails 612 to 648.
- **Text:** none new. "More details", "ATTACK", "SPEED" and "ABILITY CD" are already translated.
- **Tests:** unit tests for the three bars, the real attack speeds, and the link's place and click for every fighter in every language. The fuzz test checks that the bars stay between empty and full.
- **After building:** compiled against Unity 6000.7, not run in Unity yet. Anthony was shown mockups and approved them on 2027-01-01.
