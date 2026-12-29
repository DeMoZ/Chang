# Content Pipeline

```mermaid
flowchart LR
    GS[Google Sheets<br/>ThaiVocabularyAndSentences] -->|Chang/Utilities/Sheets To Configs| SO[ScriptableObject configs<br/>Resources_Bundled/BookConfigs/Thai]
    PY[Tools/WordImages<br/>Python → SVG → PNG] -->|install.py| IMG[Resources_Bundled/ImageWords]
    MP[Media Prompts config] -->|Claude Code CLI| PY
    TTS[Google Cloud TTS] -->|Chang/Utilities/Media Prompts| SND[Resources_Bundled/SoundWords]
    SO --> AA[Addressables groups]
    IMG --> AA
    SND --> AA
    AA -->|Build| CCD[CCDBuildData → Unity CCD]
    CCD -->|runtime download| APP[Game]
    LOC[Localization Google Sheet] -->|Download Sheets| CSV[Assets/Resources/Localization/*.csv]
```

## Source of truth: Google Sheets

All learning content (words, sentences, books and lessons) is edited **only in Google Sheets** and imported into Unity. Don't edit the imported assets by hand: the next import overwrites them.

### Sheet structure

- `BookInfo!B1` is the book language.
- In each sheet, `A1:B3` holds the language (B1), the type (B2: `Vocabulary`, `Sentences`, `VocabularyBook` or `SentencesBook`) and the section (B3).
- Sheet title suffixes: `.V` vocabulary, `.S` sentences, `.VB` / `.SB` books. A suffix that doesn't match the sheet type only produces a warning.

| Sheet type | Range | Format |
|---|---|---|
| Vocabulary | `B6:J` | One row per word: WordKey, ImageKey, SoundKey, Key, LearnWord, Phonetics, DefaultTranslation, DefaultDescription, Syllables |
| Sentences | `C5:O` | 9-row blocks per sentence. Rows 0–4: Key, SentenceKey, ImageKey, SoundKey, DefaultTranslation. Row 5: DisplayIndex per word. Row 6: M/R/G modifiers. Row 8: word keys (up to 9) |
| VocabularyBook / SentencesBook | `A4:C` | `Section` in column A starts a section, a non-empty column B starts a lesson, column C holds a key |

**Syllables** (column J, optional): the word written as it is pronounced, syllables separated by `-`, e.g. `ผน-ละ-ไม้` for ผลไม้ (hidden vowels written out). Only the Word Sounds tool reads it, to voice the [syllable sounds](#word-sounds); when it is empty, the tool takes the syllables from `Assets/Project/Configs/WordSyllables.tsv`.

A sentence translation uses `{0}`, `{1}`… placeholders where the Replaceable words go, e.g. "I want to buy {0}". See [learning-logic.md](learning-logic.md#sentences).

### Import

1. **Chang/Utilities/Sheets To Configs** selects `Assets/Project/Configs/RootSheetsToConfig.asset`.
2. The **CreateAllConfigs** button imports Vocabulary → VocabularyBook → Sentences → SentencesBook. Each step also has its own button.
3. The output goes to `Assets/Project/Resources_Bundled/BookConfigs/Thai/`: `Vocabulary.asset`, `Sentences.asset`, `VocabularyBook.asset`, `SentencesBook.asset`.

The sheets are read through a Google service account (read-only). The key and the spreadsheet id are in the `ChangExternal` submodule. Import code: `Scripts/Utilities/Editor/GoogleSheets/`.

## Keys

Keys are path-like: `{Language}/{Type}/{Section}/{Key}`.

- Word: `Thai/Vocabulary/Food/Fried rice`
- Sentence: `Thai/Sentences/Food Market/Do not add sugar`
- Section: `Thai/VocabularyBook/Food`

`WordKey` and `SentenceKey` are also the localization keys.

> **Rule.** The last part of a key may contain only Latin letters, digits and spaces. Brackets, commas, apostrophes, question marks, slashes, hyphens and any other punctuation become `_`.
> Otherwise those characters end up in file names and Addressables addresses.

## Word images and sounds: Media Prompts config

**Chang/Utilities/Media Prompts** selects `Assets/Project/Configs/MediaPrompts.asset`. It holds a picture prompt for every word and generates the missing pictures and sounds.

- **Sync With Vocabulary** adds the new words of the `Vocabulary` configs, removes the deleted ones and updates the learn words and translations. Prompts are kept.
- **Generate All Missing** draws every missing picture and voices every missing sound. **Log Missing** only lists them.
- Each word has its own **Image** and **Sound** buttons. **Sound** replaces the existing files.
- **Languages** (foldout) selects the sound languages and their Google TTS voices. The book language (Thai) is voiced with the learn word, the other languages with the word translation from the localization CSV. **Female voice** / **Male voice** select the voices.
- **Settings**: paths to the Claude Code CLI, Python and ffmpeg (empty = found automatically), the Claude model, extra picture instructions.

### Word images

- Path: `Assets/Project/Resources_Bundled/ImageWords/Thai/<Section>/<Key>.png`.
- Sources: `Tools/WordImages` (Python → SVG → PNG). The style is described in `Tools/WordImages/STYLE.md`. A prompt in the config describes what its picture shows.
- **Image** for a word without an SVG (or **Draw again**) runs the Claude Code CLI (`claude -p`) in `Tools/WordImages` with the prompt. Claude writes the generator `gen/auto/<Section>/<Key>.py` and renders it. Then `render.py <Section>/<Key>` and `install.py <Section>/<Key>` put the PNG into the project.
- A word that already has an SVG is only rendered and installed.
- Setup once: `Tools/WordImages/README.md` (Python venv with cairosvg, brew `cairo`), and the Claude Code CLI signed in.

### Word sounds

- Path: `Assets/Project/Resources_Bundled/SoundWords/<Language>/<Voice>/<Section>/<Key>.mp3`, `<Voice>` is `Female` or `Male` (`SoundVoices`).
- Learn-language sounds use the word's `SoundKey` (`Thai/...`). A translation sound uses `WordPathHelper.GetNativeSoundKey`, i.e. `SoundWords/English/Female/<Section>/<Key>.mp3`.
- A lesson preloads only the translation sounds that exist in the Addressables catalog. A question shown in the native language without its sound stays silent and logs an error (`Item of type UnityEngine.AudioClip not found…`) as a reminder to voice it. As of 2026-10 only Thai is voiced.
- `WordPathHelper.GetSoundPath(key, voice)` builds the path, the default voice is `Female`.
- Generation: Google Cloud TTS (the key is in `ChangExternal`), voices: Chirp3-HD Aoede (female) and Charon (male) by default. The Google Cloud project must have billing enabled.
- New sound folders are added to `Remote_<Language>_Sound_Words` Addressables groups (created from `Remote_Thai_Sound_Words`).
- **Word Sounds (Siri), Thai, macOS:** **Chang/Utilities/Word Sounds (Siri)** selects `Assets/Project/Configs/WordSounds.asset` (`WordSoundsConfig`); its inspector voices the word sounds with the macOS Siri voices (Thai: Voice 1 male, Voice 2 female; download them in System Settings → Accessibility → Spoken Content → System voice → Manage Voices). Needs Xcode and ffmpeg. **Source**:
  - **Vocabulary**: the learn words of the book language. Pick the Vocabulary config (`BookConfigs/<Language>/Vocabulary.asset`; download the configs from Google Sheets first to get new words).
  - **Localization**: the word translations of one native language, written to `SoundWords/<Language>/<Voice>/<Section>/<Key>.mp3` (the paths of `WordPathHelper.GetNativeSoundKey`). The words are read from the CSVs of **CSV folder**: `Assets/Resources/Localization` by default, any folder with downloaded CSVs, or **Download** fetches the sheets of `LocalizationSettings` (names and gids) from **Table Id** (empty = the table of `LocalizationSettings`) into `Library/WordSoundsLocalization`. **Language** lists the CSV columns, one language at a time. Only the vocabulary keys (`<Book>/Vocabulary/<Section>/<Key>`) are voiced: Lobby keys and sentences are skipped.

  Options: Male and/or Female (voice of each), Normal, Slow and/or Syllables (speech rate of each; Syllables also has the pause between syllables), Rewrite existing (off = only missing files). The list shows every word with its files (M, F, Ms, Fs, Msy, Fsy; green = exists, click to play; no syllable badges for a word without syllables). With Syllables on, each row also has the syllables of the word: they are kept in `Assets/Project/Configs/WordSyllables.tsv` (`SoundKey<TAB>syllables`, one word per line) and edited right in the row; a word whose sheet has column J shows it read only; a word is checked when one of its selected files is missing, and can be checked by hand. Siri voices are only available to Apple-signed programs, so the words are spoken by `Tools/ChangVoice/Resources/siri-tts.swift` run by the Swift interpreter from Xcode; ffmpeg then trims the silence and writes mp3. (`Tools/ChangVoice` also has an unused desktop app with the same features.)
- **Slow sounds:** `Assets/Project/Resources_Bundled/SoundWordsSlow/<Language>/<Voice>/<Section>/<Key>.mp3` (`WordPathHelper.GetSlowSoundPath`), groups `Remote_<Language>_Sound_Words_Slow`. Thai only: they are recorded for the learned words, never for the native-language words. The lesson preloads the slow sounds of its words that exist in the catalog; the Sound Slow (turtle) button on the New word page plays it and is hidden when the word has no slow file.
- **Syllable sounds:** `Assets/Project/Resources_Bundled/SoundWordsSyllables/<Language>/<Voice>/<Section>/<Key>.mp3` (`WordPathHelper.GetSyllablesSoundPath`), groups `Remote_<Language>_Sound_Words_Syllables`. The whole word in one file, said clearly syllable by syllable, so a learner hears every sound that is swallowed in normal speech. Thai only, from `WordSyllables.tsv` or the Syllables column: each syllable is spoken on its own, trimmed, and the syllables are joined with a pause (no silence at the start or end of the file). The lesson preloads the ones that exist in the catalog; the Syllables button plays it on the New word page (left of the turtle) and on the Select word page (under the sound button, only when the question is the Thai word: for a translation it would tell the answer); it is hidden when the word has no syllables file.
- New section folders (also the ones the app makes) are added to the Addressables groups automatically when Unity imports them (`SoundFoldersPostprocessor`).

> **Rule.** Word sounds must have no silence at the start or end: sentence audio is assembled from individual words.
> The generator trims it with ffmpeg: mp3, 24 kHz, mono, 32 kbps, filter
> `silenceremove=start_periods=1:start_threshold=-40dB:start_silence=0.02:detection=rms:window=0.02,areverse,` (repeat), then `areverse`.
> The old Google recordings have a noise floor around −50 dB, so a −50 dB threshold won't trim them.

## Addressables and Unity CCD

Content is downloaded from **Unity Cloud Content Delivery**; the environment, bucket and badge are picked at runtime by `AppEnvironment` (see [Environments](build-and-deploy.md#environments)). Settings: `Assets/AddressableAssetsData/`.

| Group | Contents | Packing | Label |
|---|---|---|---|
| `Remote_Thai_Book` | the 4 book configs | together | `Base` (downloaded at startup) |
| `Remote_Thai_Image_Words` | `ImageWords/Thai/*` folders | by label | — |
| `Remote_Thai_Sound_Words` | `SoundWords/Thai/<Voice>/*` folders | separately | — |
| `Remote_Thai_Sound_Words_Slow` | `SoundWordsSlow/Thai/<Voice>/*` folders | separately | — |
| `Remote_Thai_Sound_Words_Syllables` | `SoundWordsSyllables/Thai/<Voice>/*` folders | separately | — |

- An asset's address is its full path. `WordPathHelper` builds the image and sound paths from a word key by removing `Vocabulary/`, giving e.g. `SoundWords/Thai/Female/<Section>/<Key>.mp3`.
- The `Base` label is downloaded in the Reboot scene.
- `PagesContentProvider` downloads the lesson's images and sounds before the lesson starts and shows the progress in bytes.
- Remote bundles are named `<name>_<hash>.bundle` (Append Hash). They are built into the `CCDBuildData` folder (not in git) by **Build & Release** and stored only in CCD releases; see [Content builds](build-and-deploy.md#content-builds).
- In the Editor, **Chang/Content/Addressables/Addressables Resources** selects the config with buttons that clear the bundle and catalog cache.

## Games content export (Cloudflare R2)

Minigames (such as Myth Army) read shared learning content from Cloudflare R2 at `https://content.kruchaang.win/<env>/` instead of Unity CCD:

- `<env>/<contentVersion>/base.json` and copied media files at their Addressables paths (`Cache-Control: public, max-age=31536000, immutable`).
- `<env>/manifest.json` (`{"contentVersion":"<12-hex>","publishedAt":"<UTC ISO-8601>"}`, `Cache-Control: no-cache`).

Tools (`Assets/Project/Scripts/Editor/Content/`):

- **Chang/Content/Export for games** (`GamesContentExport.cs`): reads the four book configs and localization CSVs (read-only), copies referenced media, computes the 12-hex `contentVersion` hash, and writes `Builds/GamesContent/<contentVersion>/`.
- **Chang/Content/Publish games content to dev** (`GamesContentPublish.cs`): exports the current content, uploads `dev/<contentVersion>/` via `rclone` with `--ignore-existing` and `immutable` caching, then uploads `dev/manifest.json` with `no-cache`. Reads `accountId`, `bucket`, `accessKeyId` and `secretAccessKey` from `Assets/Project/Scripts/Utilities/ChangExternal/r2_content_token.json` and passes credentials to `rclone` only via process environment variables.
- **Chang/Content/Promote dev to production (live)** (`ContentRelease.cs`): validates `r2_content_token.json` and `rclone`, downloads `dev/manifest.json` and copies R2 `dev/<contentVersion>/` to `production/<contentVersion>/` (`--ignore-existing`, `immutable`, preserving older version folders), promotes the CCD release and moves the CCD production `live` badge with a fresh token, and then updates `production/manifest.json` (`no-cache`).

## Editor menus

| Menu | Purpose |
|---|---|
| Chang/Utilities/Sheets To Configs | Import content from Google Sheets |
| Chang/Utilities/Media Prompts | Word picture prompts, generate missing pictures and sounds |
| Chang/Utilities/Word Sounds (Siri) | Voice the word sounds (male/female, normal/slow/syllables) with the macOS Siri voices |
| Chang/Utilities/Localization/Create Sheet View | Create a localization CSV viewer asset |
| Chang/Content/Addressables/Addressables Resources | Cache, catalogs, empty label check |
| Chang/Content/Export for games | Export `base.json` and media to `Builds/GamesContent/<contentVersion>/` |
| Chang/Content/Publish games content to dev | Upload the exported games content and `dev/manifest.json` to R2 |
| Chang/Content/Build & Release to dev | Build Addressables and release to CCD `dev` (`live` badge) |
| Chang/Content/Promote dev to production (live) | Promote CCD `dev` release and R2 games content to `production` (`live` badge) |
