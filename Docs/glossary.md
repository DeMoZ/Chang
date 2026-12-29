# Glossary

| Term | Meaning |
|---|---|
| **Book** | A set of sections with lessons. There is a word book (`VocabularyBook`) and a sentence book (`SentencesBook`). |
| **Section** | A themed group of lessons, e.g. Food or Beverages. |
| **Lesson** | A list of keys played in one go. At runtime, a queue of questions. |
| **Key** | Path-like id of a word or sentence: `Thai/Vocabulary/Food/Fried rice`. Also the localization key and the asset path. |
| **Mark** | How well a word or sentence is known, from 0 to 10. |
| **Log** (progress log) | Per-key record: mark, success streak, time, recent answers. |
| **Quest / Question** | A lesson question: `QuestSelectWord`, `QuestMatchWords`, `SentenceSelectWords`. |
| **Page** | A screen inside a lesson: Demonstration, SelectWord, MatchWords, SentenceSelectWord, PlayResult. |
| **Demonstration** | Introduces a new word before the first question about it. |
| **Phonetics** | Latin transliteration of a Thai word. |
| **Hint** | Shows phonetics. On SelectWord it cancels the mark increment. |
| **Repetition** | A lesson made of due keys, following a spaced-repetition schedule. |
| **Sort** ("S") | Redistributes a section's keys across its lessons by mark. Not repetition. |
| **Modifier** (M/R/G) | Flags of a word in a sentence: MixFiller, Replaceable, Gender. |
| **Bus** | A shared data object: `MainScreenBus`, `GameBus`, `PagesBus`. |
| **CCD** | Unity Cloud Content Delivery, where content bundles are downloaded from. |
| **Catalog** | The list of available minigames returned by `GET /v1/games` for the current environment (filtered by platform and protocol version). |
| **Host** | Chang when it opens a minigame, provides the auth token and environment over protocol 1, pauses itself, and handles exit, purchase, and sign-in requests. |
| **Surface** | The platform container that displays a hosted minigame (`IframeGameSurface`, `NavigateGameSurface`, or `AndroidWebViewGameSurface`). |
| **Content version** | A 12-character hex hash identifying an exported R2 games content snapshot (`<env>/<contentVersion>/base.json` and media), referenced by `<env>/manifest.json`. |
| **Launch mode** | How a web minigame opens from Chang: `iframe` (overlay over Chang, default for web) or `navigate` (full-page redirect with fragment return to `#games` / `#game=<id>`). Android uses `webview`. |
