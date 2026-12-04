# Spec Delta

## Purpose

Defines the minigame SDK: the small package that is the only contract between Chang (the host) and a minigame, and the fake host that lets a minigame run and be tested without Chang. Planned in Chang's change `army-quiz-minigame`; it moves to the `DeMoZ/ChangGamesSdk` repo at bootstrap.

## ADDED Requirements

### Requirement: Contract package
The SDK SHALL be a UPM package (`com.kruchaang.games.sdk`) with no dependency other than Unity's uGUI package, consumable by git URL with a version tag. It SHALL define the game entry point (`IMinigame`), the game description asset (`MinigameDefinition`), the host (`IGameHost`) and its services: player context, save slot, question service and session, entitlements, localization, audio and theme, together with their data types. It SHALL expose its major and minor version as constants.

#### Scenario: Consumed by a game
- **WHEN** a Unity project lists the SDK git URL with a tag in its package manifest
- **THEN** the project compiles code that implements `IMinigame` and uses `IGameHost` without any reference to Chang

### Requirement: Game entry point
A game SHALL be started by the host calling `Launch` with the host and the screen root to draw in, told about pause and resume with `SetPaused`, and stopped with `End`. A game SHALL leave by calling the host's `RequestExit`.

#### Scenario: Lifecycle
- **WHEN** a host launches a game, pauses it, resumes it and the game requests exit
- **THEN** the game receives `Launch`, `SetPaused(true)`, `SetPaused(false)` and then `End`, in this order

### Requirement: Game description
A `MinigameDefinition` asset SHALL describe a game for the host: id, title and description keys with English fallbacks, icon, the game's localization table (a CSV text asset), the Addressables address of the entry prefab, the SDK major version it was built for, and whether it needs played words.

#### Scenario: Catalog entry
- **WHEN** a host reads a game's definition
- **THEN** it can show the game's card and load its entry prefab without loading any other game asset

### Requirement: Save slot contract
A game SHALL load and store one save slot made of a format version, a merge rank and an opaque text, and SHALL be able to ask the host to write it at once. The host SHALL never need to read the text.

#### Scenario: Round trip
- **WHEN** a game stores a slot and later loads it
- **THEN** it gets the same version, merge rank and text

### Requirement: Question contract
A game SHALL ask questions by a preset and a screen area and get a session that reports each checked answer (right or wrong, and the question kind) and its closing, and that the game can close. A game SHALL be able to ask whether a preset can be asked now and why not.

#### Scenario: Session events
- **WHEN** a game opens a session and the player answers twice and closes the panel
- **THEN** the game receives two answer events and then one closed event

### Requirement: Purchase and sign-in contract
A game SHALL be able to ask the host whether a product is unlocked, get the product's price text, whether it can be bought and whether the player must sign in first, start a purchase and get its result (success, cancelled, failed, not available, sign-in needed), and be told when an unlock changes. `IGameHost` SHALL offer a sign-in request that a game calls for a guest who wants to buy.

#### Scenario: Guest is asked to sign in
- **WHEN** a game reads a product while the player is a guest
- **THEN** the product says that sign-in is needed, and a purchase returns the sign-in-needed result

### Requirement: Localization table
The SDK SHALL include a reader for a game's localization CSV with the columns of the host's sheets (`Key`, then one column per language named like the host's language names, English first), so the host and the fake host read a game's texts the same way. It SHALL return the text in a given language, else English, else nothing, and SHALL handle quoted fields with commas, quotes and line breaks.

#### Scenario: Quoted text
- **WHEN** the table has a Russian text with a comma and quotes inside a quoted field
- **THEN** the reader returns the text without the CSV quoting

#### Scenario: Language column missing
- **WHEN** a text is asked in a language that has no column or an empty cell
- **THEN** the English text is returned

### Requirement: Fake host
The SDK SHALL include a separate testing assembly with a fake host whose services work in memory: a save slot, a question service with a simple panel offering "Right" and "Wrong" buttons that can also be answered from test code, entitlements that can be granted, revoked and made purchasable or not, localization that returns the text of a given localization table or else the fallback, audio and a default theme.

#### Scenario: Standalone game
- **WHEN** a game's development scene launches the game with the fake host
- **THEN** the game runs, questions can be answered with the fake panel, and purchases and saves work in memory

#### Scenario: Scripted answers in a test
- **WHEN** an EditMode test opens a session on the fake question service and answers it right from code
- **THEN** the session raises one correct answer event

### Requirement: Fake guest and sign-in
The fake host SHALL have a player context that can be set to a guest or a signed-in player; its entitlements SHALL report that sign-in is needed while the player is a guest, and its sign-in request SHALL be observable by tests and turn the guest into a signed-in player.

#### Scenario: Fake sign-in
- **WHEN** a test sets the fake player to a guest and the game requests sign-in
- **THEN** the fake host raises its sign-in event and the product no longer reports that sign-in is needed
