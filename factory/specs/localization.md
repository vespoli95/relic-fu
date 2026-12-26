# Localization

**Status:** approved

> Add localization for the main European languages and a few of the most popular other languages

- Everything on screen and on phones gets 10 more languages: French, German, Spanish, Italian, Brazilian Portuguese, Polish, Russian, Simplified Chinese, Japanese and Korean.
- It starts in the player's Windows language. Settings and the main menu can change it.
- Online, everyone sees their own language.
- AI writes the translations. Before release, native speakers should check them, and a lawyer the privacy page.
- Left out: Arabic and Hindi, which need a different text system, and the licence texts.

**Questions:** none.

---

*Agent notes. Ant can skip these.*

- **Lane:** core systems. Every screen changes, so gate 2 applies to each push. The button remapping from `release-basics.md` changes the same screens and wasn't on `dev` yet when this was built. Whichever lands second has to merge the other, and new button texts need translations.
- **Why these languages:** nine of them, with English, are the ten most used on Steam (July 2026 survey: English, Simplified Chinese, Russian, Spanish, Brazilian Portuguese, German, Japanese, French, Polish, Korean). Italian is the tenth, as a main European language. Next would be Traditional Chinese and Turkish.
- **Details:**
  - **Two pushes:** the text system, phones and the six languages in Latin letters; then Russian, Chinese, Japanese and Korean with their fonts.
  - **Text:** the English text in the code is the key, with `{0}` for names and numbers, and one file per language in `Resources/Languages`. Anything missing shows in English. Class and ability names come from `game_config.json`: translate them only while they still have their default value. Credits and privacy are translated, which replaces "in English" in `release-basics.md`. The game's name and the licence texts stay as they are.
  - **Choice:** saved in `settings.json`, applied without a restart, each language listed under its own name. European Portuguese gets the Brazilian text. Any language not on the list, Traditional Chinese included, gets English.
  - **Online:** the host now sends finished English sentences (`StatusBanner`, `KillFeedText`, floating text cut at 40 characters, "Open Slot", "Player 3"). Send the key and its values instead, and let each PC translate. Phones get the host PC's language: `ControllerServer` adds the translations to the page as it serves it, because `Controller.bytes` is built from `web/`, which is off limits.
  - **Fonts and fit:** the four bundled fonts are cut down to Western European letters, so even Polish is missing some. Use fuller Alegreya and Grenze Gotisch files. As far as known, Grenze Gotisch has no Cyrillic, so Russian headings need another face. Use one Noto Serif each for Chinese, Japanese and Korean, cut down to the characters used, with Windows fonts as the fallback for players' names. Add all of them to the licences page. `Text()` shrinks long labels down to size 9, so widen the tight ones: tabs, top buttons, player cards.
- **Tests:** unit tests.
  - Every text has a translation in all ten languages with the same `{0}` values, and the fonts contain every character used.
  - Every screen is drawn in every language, and no text ends up below 75% of its English size or cut off.
  - With a French host and a Japanese guest, each sees banners, knockouts and callouts in their own language. The choice survives a restart, and a damaged language file falls back to English.
- **Playtest:**
  - The lobby, a match and Settings look tidy in German (long words), Russian and Japanese.
  - Match text in Chinese, Japanese and Korean is readable from the couch.
  - Ant reads the French himself, if he's comfortable doing so.
- **For Ant before release:**
  - Native speakers check the other languages. Arcade shouts like "1-SHOT KO!" and class names are the likeliest to sound wrong.
  - Once there is a French version, Quebec requires it to be offered there on equal terms (see `release-basics.md`), so French can't lag behind English in a release.
- **Left out, why:** Arabic needs right-to-left text and Hindi needs joined letters. Unity documents both for UI Toolkit, and this game draws its screens with the older IMGUI. No voices or sounds change.
- **After building:** the first push (text system, phones, French, German, Spanish, Italian, Brazilian Portuguese, Polish) is on `dev`. Ant saw mockups of the screens and the phone controller, asked for the informal "you", and gave the go-ahead ("Yes") on 2026-12-25.
  - `Core/Words.cs` holds it all. Everything the menus draw goes through `Words.Show`, so new code only writes English. Use `Words.Pack` for texts with values, `Words.Name` for player names and `Words.Raw` for codes. Online messages keep their format: banners and callouts travel packed.
  - `Languages/*.txt` has 499 texts and `Languages/Phones/*.txt` has 101, as an English line followed by its translation, so a native speaker can check them. A new text without a translation fails the unit tests if a tested screen shows it.
  - The four fonts were rebuilt from the same versions of Alegreya and Grenze Gotisch with Central European letters added. The old letters keep their outlines.
  - Names typed on phones can have accents now, except while the game is in English, when the page is served unchanged. Phones that are already connected change language when they reload the page. The WebRTC bridge page stays in English.
  - Ant wants the informal "you" in French and the other Latin languages: tu, tú and tu, and "você" in Brazilian Portuguese. That includes phones, notices and the privacy page.
  - Credits also say, in every language, that the translations were made with AI.
  - Checked outside Unity: 85 screens per language drawn by the real menu code, with nothing cut off or below 75% of its English size, and the English screens unchanged apart from the new language button, the Language row and the credits line. The phone page ran in a browser with a pretend host. On GitHub, the build, playtest, unit tests (96.7% coverage) and online match on one computer passed on 2026-12-25. The unit tests now take about 10 minutes instead of 6.5. Not yet seen in the running game.
  - Second push: Russian, Simplified Chinese, Japanese and Korean, with their fonts. Ant saw mockups of the screens and phones and gave the go-ahead ("Yes") on 2026-12-25. He also changed the contact address in every language. All ten languages are on `dev`.
    - **Fonts:** Russian letters are in the four shared fonts: Alegreya has them, and headings use Ruslan Display. Chinese, Japanese and Korean have their own four fonts in `Languages/Fonts/<code>`, picked by `Words.LoadFont`: Noto Serif for text, and Ma Shan Zheng, Reggae One and Yeon Sung for headings. They hold only the characters the texts and legal pages use (plus all Japanese kana), so a new text can need more. `python factory/fonts/add_letters.py` adds what is missing and leaves the rest alone. `TheFontsHaveEveryLetter` fails without them.
    - Chinese, Japanese and Korean text starts at size 12 where English is smaller. On phones, these three use the phone's own fonts.
    - The unit tests now play each scene once and compare all ten languages in it, instead of playing it once per language. The job takes about 7.5 minutes instead of 10.
    - The first run on GitHub failed: the Russian sun tag in the team lobby was cut off. The tag now grows with its word. Everything passed on the next run (2026-12-25). Not yet seen in the running game or on a real phone.
- **Playtest verdict** (Ant, before merging to main):
