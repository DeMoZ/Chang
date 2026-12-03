# Spec Delta

## Purpose

Defines the Word Army minigame: a lane-defense battle in which the player's units are upgraded only by correct answers to learning questions, so practising words and sentences turns into visible progress.

## ADDED Requirements

### Requirement: Entry from the Repeat tab
The Repeat tab SHALL show a Word Army card. Tapping it SHALL open the minigame screen at the player's current level. The card SHALL be disabled, with a short reason, while the player has no played word.

#### Scenario: Open the minigame
- **WHEN** a player who has played at least one word taps the Word Army card
- **THEN** the minigame screen opens and a battle of the player's current level starts

#### Scenario: First time
- **WHEN** a player opens the minigame for the first time
- **THEN** level 1 starts, the chick is level 1 and already spawning, and the other five units are locked (level 0)

#### Scenario: Nothing learned yet
- **WHEN** a player with no played words opens the Repeat tab
- **THEN** the Word Army card is disabled and says that a lesson has to be played first

### Requirement: Minigame screen layout
The minigame screen SHALL be a portrait layout: the battle field in the top half and the Army list of six unit rows in the bottom half. It SHALL show the level number, the enemies left in the level, the base HP as a bar with numbers, and a Back button. It SHALL fit a 375 px wide phone and a desktop browser window without overlapping parts.

#### Scenario: Phone
- **WHEN** the minigame is open on a 375×667 viewport
- **THEN** the battle field, the base HP bar and at least three unit rows are visible, and the rest of the rows are reachable by scrolling the list

#### Scenario: Desktop browser
- **WHEN** the minigame is open in a wide desktop browser window
- **THEN** the screen is shown as a centered column like the other screens and the battle field keeps its proportions

### Requirement: Original look and names
Units, enemies, the base, the maps, icons and texts SHALL be original KruChaang content in the project's design system. The six units SHALL be a chick, a cat, a dog, a buffalo, a tiger and an elephant, each showing its English and Thai name. No name, art, icon, level layout or UI look of the reference game SHALL be used.

#### Scenario: Unit row
- **WHEN** the Army list is shown
- **THEN** every row shows the unit's own icon, its English name and Thai name in the KruChaang style

### Requirement: Enemies walk to the base
During a battle, enemies of the level SHALL appear at the far end of the road at the level's rate and walk along the road to the base. An enemy that reaches the base SHALL disappear and reduce the base HP by its base damage.

#### Scenario: Undefended base
- **WHEN** no unit is alive and an enemy reaches the end of the road
- **THEN** the enemy disappears and the base HP drops by that enemy's base damage

### Requirement: Units spawn and fight
Every unlocked unit SHALL appear at the base continuously at its units-per-second rate and walk along the road towards the enemies. Units and enemies that meet SHALL stop and hit the nearest opponent at a fixed interval; a body whose HP reaches zero SHALL disappear. A unit that reaches the far end of the road SHALL disappear.

#### Scenario: Spawn rate
- **WHEN** a battle runs for 10 seconds with only the chick unlocked at 1 unit/s and no unit cap reached
- **THEN** 10 chicks have appeared at the base

#### Scenario: Fight
- **WHEN** a unit meets an enemy on the road
- **THEN** both stop, hit each other at their attack intervals, and the one whose HP reaches zero disappears

### Requirement: Unit stats grow with level
Each unit SHALL have a level from 0 (locked) upwards. Its units-per-second rate, damage and HP SHALL come from its base values and its level by the formulas in the minigame config, so that every level gives more damage, more HP and a higher rate up to the unit's rate cap. Higher tiers SHALL give more damage per second of spawning than lower tiers at the same level.

#### Scenario: Level up
- **WHEN** a unit goes from level 4 to level 5
- **THEN** its shown damage and HP increase, and its units/s increases unless it is already at its cap

#### Scenario: Harder tier, stronger unit
- **WHEN** two units have the same level
- **THEN** the unit of the higher tier has a higher damage × units/s value

### Requirement: Question tier per unit
Each unit row SHALL launch questions of its own tier. Tier 1 (chick) SHALL be a Select Word question. Tiers 2–6 (cat, dog, buffalo, tiger, elephant) SHALL be a Build Sentence question in which exactly 2, 3, 4, 5 or 6 words of the sentence are hidden and must be placed. The row's button SHALL say which question it launches.

#### Scenario: Tier 1
- **WHEN** the player taps the chick's Answer button
- **THEN** a Select Word question opens

#### Scenario: Tier 4
- **WHEN** the player taps the buffalo's Answer button
- **THEN** a Build Sentence question opens with exactly 4 empty places in the sentence

### Requirement: Questions from played content
A minigame question SHALL use only words (tier 1) or sentences (tiers 2–6) the player has already played, with the same priority as repetition: due keys first, weighted by how overdue they are. A tier N sentence SHALL have at least N words. Other content in the question (answer options, distractors) follows the lesson rules.

#### Scenario: Due word first
- **WHEN** the player has a due word and several words that are not due, and taps the chick's Answer button
- **THEN** the question is picked from the due words

#### Scenario: Sentence long enough
- **WHEN** the player taps the dog's Answer button (tier 3)
- **THEN** the question's sentence is a played sentence of at least 3 words

### Requirement: Tier availability
The chick row SHALL be available whenever the player has a played word. A row of tier N > 1 SHALL be available only when the unit of tier N−1 has at least the unlock level from the config and the player has a played sentence of at least N words. An unavailable row SHALL show why, and its button SHALL do nothing.

#### Scenario: Previous unit too weak
- **WHEN** the chick is level 2 and the unlock level is 3
- **THEN** the cat row is unavailable and says to reach level 3 with the chick

#### Scenario: No long sentence
- **WHEN** the tiger row (tier 5) would be unlocked by level but the player has no played sentence of 5 or more words
- **THEN** the tiger row is unavailable and says to learn longer sentences

### Requirement: Answering pauses the battle
Tapping an available Answer button SHALL open one question on the usual lesson page and pause the battle. After the question is answered and Continue is pressed, or the question is left with the lesson Return button, the minigame screen SHALL come back and the battle SHALL go on from exactly where it was paused.

#### Scenario: Battle frozen
- **WHEN** a question is open
- **THEN** no unit or enemy moves, spawns or hits, and the base HP does not change

#### Scenario: Back to the battle
- **WHEN** the player answers and presses Continue
- **THEN** the minigame screen is shown with the same units, enemies, base HP and enemies left as before the question

### Requirement: Correct answer upgrades the unit
A correct answer given without the hint SHALL raise the level of the unit whose button launched the question by one. If the unit was locked (level 0), it SHALL become level 1 and start spawning. The new level SHALL be saved.

#### Scenario: Upgrade
- **WHEN** the cat is level 3 and the player answers its question correctly without the hint
- **THEN** back on the minigame screen the cat is level 4 with its new stats

#### Scenario: Unlock
- **WHEN** the dog is available but locked, and the player answers its question correctly
- **THEN** the dog becomes level 1 and dogs start to appear at the base

### Requirement: No upgrade without a clean correct answer
A wrong answer, a correct answer after using the hint, or leaving the question with Return SHALL NOT change any unit. The hint SHALL be offered only on Select Word questions in the minigame. A wrong answer SHALL NOT be asked again in the same go.

#### Scenario: Wrong answer
- **WHEN** the player answers a minigame question wrongly and presses Continue
- **THEN** the minigame screen comes back with unchanged unit levels, and the question is not repeated

#### Scenario: Hint used
- **WHEN** the player uses the hint on a Select Word question and then answers correctly
- **THEN** the chick's level does not change

#### Scenario: Sentence question
- **WHEN** a Build Sentence question is open from the minigame
- **THEN** the Hint button is not shown

### Requirement: Answers count for learning
An answer given in the minigame SHALL update the word and sentence logs, marks and the repetition schedule exactly as the same answer in a lesson does, and SHALL be saved the same way. A word the player meets for the first time in the question SHALL be introduced by the usual demonstration page first.

#### Scenario: Mark goes down
- **WHEN** the player gets a minigame Select Word question wrong
- **THEN** that word's mark drops by the same amount as for a wrong answer in a lesson

### Requirement: Level cleared
A level SHALL be cleared when all its enemies have appeared and none is alive while the base HP is above zero. The battle SHALL stop and a panel SHALL say the level is cleared; its button SHALL start the next level with full base HP. The current and best level SHALL be saved.

#### Scenario: Clear level 3
- **WHEN** the last enemy of level 3 is killed and the base still has HP
- **THEN** the cleared panel is shown, and its button starts level 4 with full base HP

### Requirement: Base fell
When the base HP reaches zero, the battle SHALL stop and a panel SHALL say the base fell; its button SHALL restart the same level with full base HP and no enemies or units on the road. Unit levels SHALL stay.

#### Scenario: Retry
- **WHEN** the base HP reaches zero on level 5
- **THEN** the panel is shown, and its button starts level 5 again with every unit at the level it had

### Requirement: Levels get harder and change the road
Each next level SHALL have more enemies and stronger enemies (more HP and damage) than the previous one, without an end. The road SHALL come from a set of at least three maps, taken in turn by level number.

#### Scenario: Next map
- **WHEN** the player goes from level 1 to level 2
- **THEN** the road on the battle field has a different shape, and the enemies left counter is higher than at the start of level 1

### Requirement: Saved progress
The current level, the best level and the level of every unit SHALL be saved for the player locally and in the cloud with the profile, and restored on the next start on any device of the same account. A battle in progress SHALL NOT be saved: opening the minigame always starts the current level from its beginning. When a guest's data is merged into an account, the progress with the higher best level SHALL be kept.

#### Scenario: Next session
- **WHEN** a player with the chick at level 7 and current level 4 closes the app and opens the minigame again later
- **THEN** the chick is level 7 and level 4 starts from the beginning

#### Scenario: Guest merge
- **WHEN** a guest with best level 6 signs in to an account whose best level is 2
- **THEN** the account's minigame progress becomes the guest's

### Requirement: Leaving the minigame
The Back button SHALL return to the lobby on the Repeat tab. The battle in progress SHALL be dropped without any penalty; saved progress stays.

#### Scenario: Back
- **WHEN** the player presses Back during a battle
- **THEN** the lobby opens on the Repeat tab, and opening the minigame again starts the current level from its beginning

### Requirement: Battle stays smooth on the web
The number of living units and of living enemies SHALL each be capped by the config. When a cap is reached, new ones SHALL wait until there is room. A long frame or a return from a hidden browser tab SHALL NOT fast-forward the battle by more than a short, fixed time.

#### Scenario: Cap
- **WHEN** the living units reach the cap
- **THEN** no new unit appears until one of them disappears

#### Scenario: Hidden tab
- **WHEN** the browser tab is hidden for a minute and shown again
- **THEN** the battle goes on from about where it was, without a minute of simulation at once

### Requirement: Localized texts
Every text of the minigame (title, card, row labels, button labels, reasons, panels) SHALL be localized through the UI localization sheet, with an English fallback shown when a key is missing.

#### Scenario: Missing key
- **WHEN** a minigame key is not in the localization sheet yet
- **THEN** its English text is shown
