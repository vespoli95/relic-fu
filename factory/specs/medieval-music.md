# Medieval music and menu sounds

**Status:** on main

> I don't like the in game music, give me a few different options. Also I want this and the other music in menus to use real medieval instruments (you can keep the melody for the other ones)

> I'll choose one after listening. Also any sort of navigation in the menu should have a couple of mediaeval-sounding sounds as well.

- Keep both menu melodies and use recorded medieval instruments throughout.
- Play **Tavern Brawl** during every battle.
- In every menu, play a soft lute pluck when hovering, moving between options, or adjusting settings.
- Play a short harp flourish rising on confirm and falling on back.
- Limit rapid repeats and follow effects volume.

**Questions** None.

---

*Agent notes. Anthony can skip these.*

- **Lane** — Art and audio
- **Details**
  - First make comparable playable excerpts of three original battle tunes outside Unity. Use documented, licensed recordings of individual period instruments. Check instrument provenance and game distribution rights before use. Neither synthetic timbres nor AI approximations meet this brief.
  - Keep the melody of The Gate Opens from Media/title and the 6/8 lobby tune Harp of the Golden Keep from MusicPlayer.cs. The older title B preview is a sound reference only. Verify its sources before considering reuse. The existing previews are in screenshots/title-screen. Anthony chose Tavern Brawl after hearing Tournament (shawm and marching drums), Tavern Brawl (fiddle and lute) and Night Raid (hurdy-gurdy and low drums).
  - Replace the procedural music with loopable mixes in Assets/Resources/Media. Preserve title release, countdown start, round-over, lobby return, fades, volume sliders and pause behavior. Leave the separate battle horns and combat effects alone.
  - Trigger local sounds for actual navigation changes across title, main, lobby, online, tutorial, settings, legal, pause and results menus. Cover mouse, keyboard and gamepad. Use SoundFX with master and effects volume, bypassing OnlineFx. Avoid duplicate IMGUI events, stationary hover, blocked actions and overlap with the existing effects slider sample. Include an isolated demo and a menu sequence with music for review.
  - Compare levels against the game with combat effects playing. Save playable before and after clips for each theme, including loop boundaries, in screenshots/medieval-music. Label previews and Unity captures separately. Wait for listening approval before committing.
- **Text** — No new menu text. Check credits and licences for the selected sources and update every language if required.
- **Tests**
  - In SoundTests verify each shipped loop loads and plays the intended audio, checking duration, finite samples, peak and loudness against the approved renders. Preserve existing playback and effects checks when replacing the procedural composition checks.
  - Exercise title to lobby, match start, round over and lobby return, confirming loop selection, volume, pause attenuation and fades. Add theme availability and routing checks to the existing Playtest.cs match sequence.
  - In MenuTests and SoundTests check navigation, hover, confirm and back cues across input paths, including muted effects, held keys, disabled controls, local-only playback and pause. Check menu cue availability in Playtest.cs.
- **After building** — On 2026-12-30 Anthony chose Tavern Brawl and approved the title and lobby arrangements and navigation cues. Only Tavern Brawl ships as battle music. All three themes are recorded loops. The in-game mix keeps the existing transitions and volume controls. The previews in `screenshots/medieval-music/` include the original title asset, offline renders from the previous Unity composers, and mockups of both mixes and their loop transitions.

### Recording sources

The tunes were arranged note by note from instrument recordings. The shipped tracks use CC0 recordings of acoustic instruments, including a modern violin and a Baroque recorder.

- [Versilian Community Sample Library](https://github.com/sgossner/VCSL) (CC0) supplies the folk harp, alto recorder, frame drums, rope-tension snare and tambourine. The recorder is a Baroque model.
- [29.Lute.wav by miguelab1998](https://freesound.org/people/miguelab1998/sounds/408576/) (CC0) supplies the lute. Isolate one course of the strum, tune and shape the pluck. The harp plays the two menu flourishes.
- Tournament uses [zurna_0001_[turkish]_4_shots_mono.flac by cdrk](https://freesound.org/people/cdrk/sounds/18661/) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). A single reed tone was trimmed, filtered, transposed and mixed. This preview stays outside the game.
- Tavern Brawl uses a modern solo violin for the fiddle part, from [VSCO 2 Community Edition](https://github.com/sgossner/VSCO-2-CE) (CC0).
- Night Raid uses a trimmed, retuned drone from [Hurdy Gurdy Textures 01 by missionariojose](https://freesound.org/people/missionariojose/sounds/205624/) (CC0).

### Listening review

- `Menu-comparison.mp3` plays the old and new title, the old and new lobby, then the new cues at the default relative levels. `Navigation.mp3` isolates the pluck and both harp directions. These cues are new.
- `Battle-comparison.mp3` uses the same blade, steel, cloth and impact clips over each preview in order of Tournament, Tavern Brawl and Night Raid. `Loop-points.mp3` crosses the title, lobby and three battle seams in that order. These are offline mixes, not live game captures.
- Local Unity verification used an isolated project copy. The first run passed 28 of 29 sound, menu, title and tutorial tests. A keyboard adjustment after a gamepad move could be silenced by the repeat guard. After allowing deliberate setting presses, all seven focused tests passed, including that scenario. The full staging playtest and an online listening session have not run.
- With Tavern Brawl installed, all seven focused tests passed. A subsequent cold run exposed an assumption that the first repaint always finishes within 105 ms. The test now verifies the cooldown, models a 30 Hz pointer sweep and checks recovery. Both the navigation test and the extended sound test through round end passed on rerun.
