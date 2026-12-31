# Less AI look

**Status:** on main

> Audit my game, what are 3 things that look/sounds/feel the most like AI Slop?
>
> Fix all of these issues and make things more realistic
>
> No to blender - rest is approved

- Engraved crests replace the paintings on score cards. The title screen gets an engraved castle.
- Abilities stop shouting their names. Hints become one short line.
- Four arenas are renamed: Chapel of Doors, Icebound Fjord, The Stopped Clock, Thunder Keep.
- Every ability, knockout and round win gets its own recorded sound, and every fighter their own voice.

**Questions:** none. Anthony said no to the Blender fighters.

---

*Agent notes. Anthony can skip these.*

- **Lane:** art and audio, plus UI code and text. Push in this order, each with its own gate 2: cards and title, text, sound.
- **Details:**
  - **Cards and title:** replace the 16 fighter frames in `Scenery/Hud/` (`MatchHud.DrawCard`) with one heraldic charge per class on parchment, readable at the small size. Leave `Media/citadel.jpg`'s camera move and brawl alone, but swap the painting for a tall engraving like `Menus/Hillside`. The eight `Media/<class>.jpg` backdrops are only loaded by `PortChecks.cs`: delete both.
  - **Text:** remove the ability-name callouts in `ClassAbilityRunner.cs`. Keep callouts that report something: damage, blocks, reflects, snares, relics, and the Bandit's "AMBUSH READY". Hints in `ClassCatalog.cs` say what the ability does in about six words. Exact numbers stay in the lobby's Details.
  - **Names:** Arcane Portal Sanctum, Frostglass Fjord, Brass Meridian and Tempest Crown, in that order. IDs stay, so saved settings still work. Update the Witch's lore line.
  - **Sound:** the Witch now shares the Necromancer's sounds and the Priest the Templar's ward. `Kill`, `RoundWin` and most abilities are made in `SoundFX.cs`. Use CC0 recordings only, check each source, and list them in the credits. Three voices are missing: Warlord, Priest, and one of Witch or Pyromancer.
- **Text:** shorter hints, four arena names, one lore line, and credits, in every language. Remove the unused callout entries.
- **Tests:**
  - Using an ability shows no callout with its name, and every hint fits on one line in every language.
  - No two classes share an ability sound or a voice, and every sound loads.
  - Every class has its crest at both card sizes.
- **Found while writing:** the first page of the arena picker showed older arenas. Fixed in `arena-pictures.md`.
- **After building:** built on `91f9b61`. Anthony gave the go-ahead ("Push") on 2026-12-31, after the review page.
  - Shown on 2026-12-31: mockups drawn outside Unity, and the new sounds beside the old ones. The generated old sounds were recreated from the code.
  - Not in the spec: the title's letters are red and dark blue on parchment instead of gold, its embers are gone, and the leap bar on the cards is blue.
  - The card and the crest are separate pictures, because cards change width with the number of players. `factory/engraving/` draws them and the title. The castle comes from the lobby's own art.
  - `factory/sound/make_abilities.py` mixes the sounds into `Media/abilities.ogg`. The Templar's ward was already a recording, so it stays. Jumps, relics, traps, drums and the drawbridge are still generated.
  - GitHub's Windows build and unit tests passed on 2026-12-31 (run `53006565644`, 95.8% coverage), with the new tests. The staging track (playtest, balance and online matches) has not run on it yet, and nobody has seen it in the running game.
  - The sounds were chosen by name, pitch and loudness, not by ear, before Anthony heard them.
