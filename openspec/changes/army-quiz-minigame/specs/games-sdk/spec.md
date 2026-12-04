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
A `MinigameDefinition` asset SHALL describe a game for the host: id, title and description keys with English fallbacks, icon, the Addressables address of the entry prefab, the SDK major version it was built for, and whether it needs played words.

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

### Requirement: Fake host
The SDK SHALL include a separate testing assembly with a fake host whose services work in memory: a save slot, a question service with a simple panel offering "Right" and "Wrong" buttons that can also be answered from test code, entitlements that can be granted, revoked and made purchasable or not, localization that returns the fallback, audio and a default theme.

#### Scenario: Standalone game
- **WHEN** a game's development scene launches the game with the fake host
- **THEN** the game runs, questions can be answered with the fake panel, and purchases and saves work in memory

#### Scenario: Scripted answers in a test
- **WHEN** an EditMode test opens a session on the fake question service and answers it right from code
- **THEN** the session raises one correct answer event
