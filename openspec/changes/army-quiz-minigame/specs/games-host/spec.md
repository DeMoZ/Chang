# Spec Delta

## Purpose

Defines how Chang hosts minigames: the Games tab, loading and leaving a game, and the services a game gets from Chang through the minigame SDK — a save slot, lesson-style questions from the player's played content, entitlements, localization, audio and theme.

## ADDED Requirements

### Requirement: Games tab
The lobby SHALL have a Games tab in the tab bar, between Repeat and Profile. The tab SHALL show a scrollable list of game cards, one per game in the games catalog, Myth Army first. A card SHALL show the game's icon, title and short description. A card SHALL be locked with a short reason while the game needs played words and the player has none. The host SHALL NOT check an SDK version at runtime: every game in the catalog is compiled against the host's one SDK version.

#### Scenario: Tab bar
- **WHEN** the lobby is shown
- **THEN** the tab bar has five tabs (Words, Sentences, Repeat, Games, Profile) and the selected one is highlighted

#### Scenario: Nothing learned yet
- **WHEN** a player with no played words opens the Games tab
- **THEN** the Myth Army card is locked and says that a lesson has to be played first

### Requirement: Opening a game
Tapping an available card SHALL show a loading state with progress, download the game's content if it is not cached, and then show the game full screen. If the content cannot be loaded, an error message SHALL be shown and the player SHALL stay on the Games tab.

#### Scenario: First open
- **WHEN** a player who has played a lesson taps the Myth Army card for the first time
- **THEN** a loading state with progress is shown while the game's content downloads, and then the game starts full screen

#### Scenario: Load failure
- **WHEN** the game's content cannot be downloaded
- **THEN** an error message is shown and the Games tab stays open

### Requirement: Leaving a game
When the game asks to exit, the host SHALL end the game, save its pending data, close any open question, release the game's content and return to the lobby on the Games tab. When the app is paused or the browser tab is hidden, the host SHALL tell the game and save its pending data.

#### Scenario: Back to the Games tab
- **WHEN** the player presses Back in a game
- **THEN** the lobby opens on the Games tab and the game's last stored data is saved

#### Scenario: App paused
- **WHEN** the app goes to the background while a game is running
- **THEN** the game is told it is paused and its pending data is saved

### Requirement: Save slot per game
Each game SHALL have one save slot per player, shared by all learn languages, saved locally and in the cloud with the profile and restored on any device of the same account. The host SHALL save a changed slot at most once per save interval while the game runs, and at once when the game flushes, exits or is paused. When a guest's data is merged into an account, for each game the slot with the higher merge rank SHALL be kept, the account's slot on a tie.

#### Scenario: Next session
- **WHEN** a game stores its slot, the player closes the app and opens the game again later
- **THEN** the game loads the same slot

#### Scenario: Other learn language
- **WHEN** the player switches the learn language and opens the game
- **THEN** the game loads the same slot

#### Scenario: Guest merge
- **WHEN** a guest whose Myth Army slot has merge rank 900 signs in to an account whose slot has merge rank 300
- **THEN** the account's Myth Army slot becomes the guest's

### Requirement: Question presets
The question service SHALL accept a question preset: Select Word with a prompt (the Thai word, the translation, or the sound only) and 2 to 6 options, or Build Sentence with 1 to 4 words to place, 0 to 6 extra wrong words, transliteration on or off and the translation shown or hidden. For a preset it SHALL report whether it can be asked: available, needs played words, needs played sentences of at least N words, or unsupported.

#### Scenario: Unsupported preset
- **WHEN** a game asks for a Select Word preset with 8 options
- **THEN** the service reports the preset as unsupported

#### Scenario: Not enough long sentences
- **WHEN** a game asks for a preset with 4 words to place and the player has no played sentence of 4 or more words
- **THEN** the service reports that played sentences of at least 4 words are needed

### Requirement: Unavailable preset opens nothing
Opening a preset that the question service reports as not available SHALL return no session (null) and SHALL show no panel.

#### Scenario: Opening an unavailable preset
- **WHEN** a game opens a preset that the service reports as not available
- **THEN** no session is returned and no panel is shown

### Requirement: Questions from played content
A question SHALL use only words (Select Word) or sentences (Build Sentence) the player has already played, with the same priority as repetition: due keys first, weighted by how overdue they are. The preset SHALL decide the direction and the transliteration, not the word's mark. No demonstration page SHALL be shown.

#### Scenario: Due word first
- **WHEN** the player has a due word and several words that are not due, and a game opens a Select Word question
- **THEN** the question is picked from the due words

#### Scenario: No demonstration
- **WHEN** a question is about a word with a low mark
- **THEN** the question is shown at once, without a demonstration page

### Requirement: Words to place and extra words
A Build Sentence question with N words to place SHALL have exactly N empty places in a sentence of at least N words. Its extra wrong words SHALL come from played words, words of the sentence words' sections first, and SHALL never have the spelling of a word of the sentence.

#### Scenario: Longer sentence
- **WHEN** a preset with 2 words to place picks a played sentence of 4 words
- **THEN** 2 words are empty places and the other 2 are shown in the sentence

#### Scenario: Words and chips
- **WHEN** a game opens a preset with 4 words to place and 3 extra words
- **THEN** the question shows exactly 4 empty places and 7 word choices

### Requirement: Compact question panel
A question SHALL open in a compact panel over the screen area the game gives, with what is behind it shown blurred (or dimmed where blur is not available). The host SHALL not pause the game while the panel is open. The panel SHALL fit the bottom half of a 375×667 viewport without scrolling, show the question kind, a sound button and a close button, and have no picture and no Hint button.

#### Scenario: Game keeps running
- **WHEN** a question panel is open over a game
- **THEN** the game keeps updating behind it

#### Scenario: No hint
- **WHEN** any question panel is open
- **THEN** there is no Hint button in it

### Requirement: Exercise flow and answer events
The panel SHALL follow the lesson exercise flow: pick an option or place the words, then Check; at Check the host SHALL tell the game whether the answer was right. After a correct answer the panel SHALL show the right state briefly and then, without a tap, the next question of the same preset. After a wrong answer it SHALL show the right answer and a Continue button that leads to the next question of the same preset.

#### Scenario: Not the same question again
- **WHEN** a preset has at least two candidates and the player answers one question
- **THEN** the next question is about a different key

#### Scenario: Correct answer goes on
- **WHEN** the player answers a question correctly
- **THEN** the game is told at Check, and the next question of the same preset appears without pressing Continue

#### Scenario: Wrong answer
- **WHEN** the player answers wrongly and presses Continue
- **THEN** the game was told at Check, the right answer was shown, and a different question of the same preset is shown

### Requirement: Closing a question
The close button SHALL close the panel at any time and tell the game; before Check nothing SHALL be counted. The game SHALL be able to close the panel too, with the same effect.

#### Scenario: Close without answering
- **WHEN** the player closes the panel before Check
- **THEN** the panel closes, the game is told it closed, and no log, mark or answer event happens

#### Scenario: Game closes the panel
- **WHEN** the game closes an open question session
- **THEN** the panel disappears and nothing is counted for the unchecked question

### Requirement: Answers count for learning
An answer given in a game question SHALL update the word and sentence logs, marks and the repetition schedule exactly as the same answer in a lesson does without a hint, and SHALL be saved the same way.

#### Scenario: Mark goes down
- **WHEN** the player gets a Select Word question in a game wrong
- **THEN** that word's mark drops by the same amount as for a wrong answer in a lesson

#### Scenario: Sentence words
- **WHEN** the player places two words in the wrong order in a game Build Sentence question
- **THEN** the sentence log and the logs of those words get the same entries a lesson would add

### Requirement: Lessons unchanged
Lessons and repetition SHALL hide sentence words, add mix words, check sentence answers and write logs exactly as before the shared sentence code was moved.

#### Scenario: Sentence lesson
- **WHEN** a player plays a Learn sentence lesson and a Repetition lesson after this change
- **THEN** the hidden words, mix words, results and logs are the same as before

### Requirement: Entitlements
The host SHALL keep the player's unlocked products in the profile, saved locally and in the cloud with the account. A game SHALL be able to ask whether a product is unlocked, get its price text and whether it can be bought, start a purchase and be told when an unlock changes. The price text SHALL come from the purchase provider. When a guest's data is merged into an account, the unlocks of both SHALL be kept.

#### Scenario: Unlock is reported
- **WHEN** the player has Myth Army's full version unlocked and the game asks for it
- **THEN** the host reports the product as unlocked

#### Scenario: Guest merge keeps unlocks
- **WHEN** a guest who has a product unlocked (for example by the Editor grant) signs in to an account without it
- **THEN** the account has the product unlocked

### Requirement: Unlock on every platform
An unlock SHALL be kept on every device of the account and SHALL count on every platform (web, Android, iOS, Telegram), whichever platform it was bought on.

#### Scenario: Unlock follows the account
- **WHEN** the player unlocks Myth Army's full version on one platform and signs in to the same account on another device and platform
- **THEN** Myth Army reports the full version as unlocked there

### Requirement: Sign-in before buying
Only a signed-in player (not a guest) SHALL be able to buy a product. For a guest, a product SHALL report that sign-in is needed, and a purchase attempt SHALL report that sign-in is needed without unlocking anything or taking a payment. A game SHALL be able to ask the host for sign-in: the host SHALL save the game's pending data, end the game and open the guest sign-in (the guest upgrade card of the Profile tab), so the guest's progress is kept or merged into the account by the usual rules.

#### Scenario: Guest purchase attempt
- **WHEN** a game starts a purchase while the player is a guest
- **THEN** the purchase reports that sign-in is needed and the product stays locked

#### Scenario: Game asks for sign-in
- **WHEN** a guest's game asks the host for sign-in
- **THEN** the game's data is saved, the game is left, and the lobby shows the guest sign-in on the Profile tab

#### Scenario: Buying after sign-in
- **WHEN** the player has signed in from the guest sign-in and opens the game again
- **THEN** the game loads its progress (the guest's slot kept or merged), the product no longer reports that sign-in is needed, and a purchase can be started

### Requirement: Dev unlock only
In the Editor and in development builds, a purchase by a signed-in player SHALL unlock the product at once (a test unlock), with the configured price text (175 THB, the intended web price), and the Editor SHALL have menu items to grant and revoke it for any player. In release builds, products SHALL report that they cannot be bought yet, and no real payment SHALL be taken.

#### Scenario: Test unlock
- **WHEN** a signed-in player buys the Myth Army full version in a development build
- **THEN** the product is unlocked at once, saved to the profile, and the game is told

#### Scenario: Release build
- **WHEN** a game asks for a product in a release build
- **THEN** the product reports that it cannot be bought, and a purchase attempt reports that it is not available

### Requirement: Localization for games
The host SHALL give a game its texts from the game's own localization table, shipped with the game and named in its definition (not from the host's sheets), in the current interface language, else English, else the game's fallback text; the game's card texts in the Games tab SHALL come from the same table. The host's own texts for games SHALL stay in the host's UI sheet. The host SHALL tell a game when the language changes.

#### Scenario: Missing key
- **WHEN** a game text key is not in the game's localization table yet
- **THEN** the game's English fallback text is shown

#### Scenario: Game's own table
- **WHEN** the interface language is Russian and the game's table has a Russian text for a key that no host sheet has
- **THEN** the game shows the Russian text

#### Scenario: Card texts
- **WHEN** the Games tab shows the Myth Army card
- **THEN** its title and description come from Myth Army's localization table in the interface language

#### Scenario: Language switch
- **WHEN** the player changes the interface language while a game is running
- **THEN** the game is told and shows its texts in the new language

### Requirement: Audio and theme for games
The host SHALL give games the app's mute setting and a way to play a sound, and the design-system fonts (with Thai) and colors.

#### Scenario: Muted app
- **WHEN** the app's sound is muted and a game plays a sound through the host
- **THEN** no sound is heard
