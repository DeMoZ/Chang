# Spec Delta

## Purpose

Defines the Word Army minigame: a lane-defense battle in which the player's Thai troops grow only from correct answers to learning questions, asked in a compact panel while the battle keeps running, so practising words and sentences turns into visible progress.

## ADDED Requirements

### Requirement: Games tab
The lobby SHALL have a Games tab in the tab bar. The tab SHALL show a scrollable list of game cards; Word Army SHALL be the first card. A card SHALL show the game's icon, title and a short description, and a Demo label while the game's demo limit is on. The Word Army card SHALL be disabled, with a short reason, while the player has no played word. Tapping an enabled card SHALL open the minigame at the player's current level.

#### Scenario: Open the minigame
- **WHEN** a player who has played at least one word opens the Games tab and taps the Word Army card
- **THEN** the minigame screen opens and a battle of the player's current level starts

#### Scenario: Nothing learned yet
- **WHEN** a player with no played words opens the Games tab
- **THEN** the Word Army card is disabled and says that a lesson has to be played first

#### Scenario: Tab bar
- **WHEN** the lobby is shown
- **THEN** the tab bar has five tabs (Words, Sentences, Repeat, Games, Profile) and the selected one is highlighted

#### Scenario: Demo label
- **WHEN** the demo level limit in the minigame config is greater than zero
- **THEN** the Word Army card shows the Demo label, and with the limit at zero the label is hidden

### Requirement: First entry
On the first entry the minigame SHALL start level 1 with the first unit (the sword-and-shield Guard) at level 1 and already spawning, and every other unit locked at level 0.

#### Scenario: First time
- **WHEN** a player opens the minigame for the first time
- **THEN** level 1 starts, the Guard is level 1 and spawning, and the other seven units are locked

#### Scenario: Level 1 needs no answer
- **WHEN** a new player opens the minigame and answers nothing
- **THEN** level 1 is cleared by the Guard alone within two minutes of play

### Requirement: Minigame screen layout
The minigame screen SHALL be a portrait layout: the battle field in the top half and, below the base HP bar, the Army area with eight unit rows in the bottom half. It SHALL show the level number, the enemies left in the level, the base HP as a bar with numbers, the total units per second, and a Back button. It SHALL fit a 375 px wide phone and a desktop browser window without overlapping parts.

#### Scenario: Phone
- **WHEN** the minigame is open on a 375×667 viewport
- **THEN** the battle field, the base HP bar and at least three unit rows are visible, and the other rows are reachable by scrolling the Army list

#### Scenario: Desktop browser
- **WHEN** the minigame is open in a wide desktop browser window
- **THEN** the screen is a centered column like the other screens and the battle field keeps its proportions

### Requirement: Original look and names
Units, enemies, the base, the gate, the maps, icons and texts SHALL be original KruChaang content in the project's design system. The army SHALL be Thai-styled troops; the enemies SHALL be original drawings of characters from Thai folk tales, drawn friendly-spooky and without gore. No name, art, icon, level layout or UI look of the reference game SHALL be used. Every unit row SHALL show the unit's icon, its localized name and its Thai name.

#### Scenario: Unit row
- **WHEN** the Army list is shown
- **THEN** every row shows the unit's own icon, its localized name and its Thai name in the KruChaang style

### Requirement: Army of eight units
The army SHALL have eight units in a fixed order, from the easiest question to the hardest: 1 Guard (sword and shield), 2 Archer (bow), 3 Twin Blades (a berserker with two swords), 4 Spear Thrower, 5 Net Caster (a round fishing net), 6 Blowgun Hunter, 7 War Drummer, 8 Rocketeer (a bamboo rocket). The Guard and the Twin Blades SHALL be melee units; the other six SHALL be ranged units.

#### Scenario: Army list order
- **WHEN** the Army list is shown
- **THEN** its rows are the eight units in this order

### Requirement: Melee and ranged
Melee units SHALL fight at contact. Ranged units SHALL stop at their range behind the front and attack from there. Every unit SHALL block the enemies that reach it.

#### Scenario: Ranged unit keeps its distance
- **WHEN** an Archer walks towards an enemy with no other unit around
- **THEN** it stops at its range from the enemy and shoots from there instead of walking into contact

### Requirement: Unit mechanics
The Spear Thrower SHALL hit the front enemy and the next one behind it. The Net Caster's net SHALL hit a small area, dealing small damage and slowing the enemies under it for a while. The Blowgun Hunter SHALL poison its target, which then loses HP over time. The War Drummer SHALL not attack and SHALL raise the damage of the units near it. The Rocketeer SHALL hit a small area with a strong hit.

#### Scenario: Pierce
- **WHEN** a Spear Thrower attacks two enemies walking one behind the other within its range
- **THEN** both enemies take the spear damage

#### Scenario: Net slows
- **WHEN** a Net Caster's net hits a group of enemies
- **THEN** each enemy under the net takes the net damage and walks at reduced speed for the slow time

#### Scenario: Poison
- **WHEN** a Blowgun Hunter hits an enemy
- **THEN** the enemy keeps losing HP for the poison time, also while no unit is hitting it

#### Scenario: Drummer
- **WHEN** a War Drummer is alive and a Guard fights within the drum range
- **THEN** the Guard's hits deal the drum bonus more damage than without the drummer

### Requirement: Enemies from Thai folk tales
The horde SHALL be made of five enemy kinds, each with one trait: Will-o'-wisp (Phi Khamot, comes in groups of three, weak), Krasue (fast), Phi Pop (regenerates HP while not poisoned), Pret (slow and tough, hits the school hard), Yak (a boss with armor that reduces every hit; comes at the end of every fifth level). Kinds SHALL join the horde from set levels, so early levels have only the weakest kinds.

#### Scenario: Early levels
- **WHEN** level 1 or 2 is played
- **THEN** only will-o'-wisps appear

#### Scenario: Boss level
- **WHEN** level 5 is played
- **THEN** a Yak appears as the last enemy of the level

#### Scenario: Armor
- **WHEN** a unit whose hit is smaller than the Yak's armor hits the Yak
- **THEN** the Yak loses 1 HP for that hit, while poison damage on the Yak is not reduced

### Requirement: Enemies walk to the base
Enemies of the level SHALL appear at the far end of the road at the level's rate and walk along the road to the base, Kru Chaang's school. An enemy that reaches the school SHALL disappear and reduce the base HP by its base damage.

#### Scenario: Undefended base
- **WHEN** no unit is alive and an enemy reaches the end of the road
- **THEN** the enemy disappears and the base HP drops by that enemy's base damage

### Requirement: Units spawn and fight
Every unlocked unit SHALL appear at the school continuously at its units-per-second rate and walk along the road towards the enemies. Units and enemies that meet SHALL stop and hit their target at a fixed interval; a body whose HP reaches zero SHALL disappear. A unit that reaches the far end of the road SHALL disappear.

#### Scenario: Spawn rate
- **WHEN** a battle runs for 10 seconds with only the Guard unlocked at 1 unit/s and no cap reached
- **THEN** 10 Guards have appeared at the school

#### Scenario: Fight
- **WHEN** a Guard meets an enemy on the road
- **THEN** both stop, hit each other at their attack intervals, and the one whose HP reaches zero disappears

### Requirement: Unit level, progress bar and stars
Each unit SHALL have a level from 0 (locked) upwards. Every correct answer on a unit's question SHALL raise its level by one, and the level SHALL raise only the unit's units-per-second rate, up to the unit's rate cap. Each unit row SHALL show a progress bar of ten correct answers; when it fills, the unit SHALL gain a star, its damage and HP SHALL grow by one step, and the bar SHALL start again. Stars SHALL have no other effect. Units already on the road keep the stats they were spawned with.

#### Scenario: Level up
- **WHEN** a unit below its rate cap goes from level 4 to level 5
- **THEN** its shown units/s increases and its damage and HP stay the same

#### Scenario: Star
- **WHEN** a unit at level 9 gets one more correct answer
- **THEN** it reaches level 10, gets its first star, its shown damage and HP grow by one step, and its progress bar is empty again

#### Scenario: Rate cap
- **WHEN** a unit is at its rate cap and gets a correct answer
- **THEN** its units/s stays the same and its progress bar moves on by one

### Requirement: Question tier per unit
Each unit row SHALL launch questions of its own tier, getting harder down the list, and the row SHALL say what kind of question it asks. Tiers 1–3 SHALL be Select Word questions and tiers 4–8 Build Sentence questions.

#### Scenario: Row label
- **WHEN** the Army list is shown
- **THEN** every row shows the kind of question its Answer button asks

### Requirement: Word tiers
Tier 1 (Guard) SHALL show a Thai word with transliteration and sound and offer 4 translations. Tier 2 (Archer) SHALL show a translation and offer 6 Thai words with transliteration. Tier 3 (Twin Blades) SHALL only play the word's sound and offer 6 translations.

#### Scenario: Tier 1
- **WHEN** the player taps the Guard's Answer button
- **THEN** a Select Word question opens with a Thai word, its transliteration, a sound button and 4 translations to pick from

#### Scenario: Tier 3
- **WHEN** the player taps the Twin Blades' Answer button
- **THEN** the word's sound plays, no word text is shown, and 6 translations are offered

### Requirement: Sentence tiers
Tiers 4–8 SHALL ask the player to place words into a sentence, getting harder by more places, more extra wrong words among the choices, no transliteration and, in the last tier, no translation: tier 4 places 2 words with no extra; tier 5 places 3 with 2 extra; tier 6 places 3 with 3 extra; tier 7 places 4 with 3 extra; tier 8 places 4 with 4 extra and only plays the sound. Tiers 6–8 SHALL show no transliteration.

#### Scenario: Tier 7
- **WHEN** the player taps the War Drummer's Answer button
- **THEN** a Build Sentence question opens with exactly 4 empty places, 7 word choices (4 right and 3 wrong) and no transliteration

#### Scenario: Tier 8 audio only
- **WHEN** the player taps the Rocketeer's Answer button
- **THEN** the sentence's sound plays, the translation is not shown, and 4 places and 8 word choices are offered

### Requirement: Words to place
In a Build Sentence question with N words to place, exactly N words of the sentence SHALL be empty places. The sentence MAY be longer than N words but never shorter.

#### Scenario: Longer sentence
- **WHEN** tier 4 (2 words to place) picks a played sentence of 4 words
- **THEN** 2 words are empty places and the other 2 are shown in the sentence

### Requirement: Questions from played content
A minigame question SHALL use only words (tiers 1–3) or sentences (tiers 4–8) the player has already played, with the same priority as repetition: due keys first, weighted by how overdue they are. A tier's sentence SHALL have at least as many words as the tier places. Extra wrong words SHALL come from played words, words of the sentence words' sections first, and SHALL never have the spelling of a word of the sentence. No demonstration page SHALL be shown in the minigame.

#### Scenario: Due word first
- **WHEN** the player has a due word and several words that are not due, and taps the Guard's Answer button
- **THEN** the question is picked from the due words

#### Scenario: Sentence long enough
- **WHEN** the player taps the Net Caster's Answer button (3 words to place)
- **THEN** the question's sentence is a played sentence of at least 3 words

#### Scenario: No demonstration
- **WHEN** a minigame question is about a word with a low mark
- **THEN** the question is shown at once, without a demonstration page

### Requirement: Tier availability
The Guard row SHALL be available whenever the player has a played word. A row of tier N > 1 SHALL be available only when the unit of tier N−1 has at least the unlock level from the config and the player has the content of the tier (a played word for tiers 2–3, a played sentence long enough for tiers 4–8). An unavailable row SHALL show why, and its button SHALL do nothing.

#### Scenario: Previous unit too weak
- **WHEN** the Guard is level 2 and the unlock level is 3
- **THEN** the Archer row is unavailable and says to reach level 3 with the Guard

#### Scenario: No long sentence
- **WHEN** the War Drummer row (4 words) would be unlocked by level but the player has no played sentence of 4 or more words
- **THEN** the War Drummer row is unavailable and says to learn sentences of 4 or more words

### Requirement: Question panel over the Army area
Tapping an available Answer button SHALL open the question in a compact panel in place of the Army area; the Army list behind it SHALL be shown slightly blurred (or dimmed where blur is not available). The battle SHALL keep running while the panel is open. The panel SHALL fit the bottom half of a 375×667 viewport without scrolling.

#### Scenario: Battle keeps running
- **WHEN** a question is open
- **THEN** units and enemies keep moving, spawning and fighting, and the base HP keeps changing

#### Scenario: Thinking costs time
- **WHEN** the player keeps a question open for 20 seconds before Check
- **THEN** the battle has run those 20 seconds at the old unit levels, and the upgrade applies only from Check on

### Requirement: Exercise flow in the panel
The panel SHALL follow the lesson exercise flow: pick an option or place the words, Check, see whether the answer is right together with the right answer, Continue. A close button SHALL close the panel before Check without counting anything.

#### Scenario: Feedback
- **WHEN** the player presses Check
- **THEN** the panel shows whether the answer is right and shows the right answer, with a Continue button

#### Scenario: Close without answering
- **WHEN** the player closes the panel before Check
- **THEN** the Army list is shown again and no log, mark, unit level or base HP changes

### Requirement: Correct answer upgrades the unit and heals the school
A correct answer SHALL, at Check, raise the level of the unit whose button launched the question by one (a locked unit becomes level 1 and starts spawning) and restore base HP by the config amount, up to the maximum. Continue after a correct answer SHALL close the panel. The new level SHALL be saved.

#### Scenario: Upgrade
- **WHEN** the Archer is level 3 and the player answers its question correctly
- **THEN** the Archer becomes level 4 with its new rate and the base HP grows by the heal amount, up to the maximum

#### Scenario: Unlock
- **WHEN** the Twin Blades row is available but locked, and the player answers its question correctly
- **THEN** the Twin Blades become level 1 and start to appear at the school

### Requirement: Wrong answer damages the school and changes the question
A wrong answer SHALL, at Check, change no unit level and reduce the base HP by the config amount; if the base HP reaches zero, the base SHALL fall. Continue after a wrong answer SHALL show a new question of the same tier in the panel. There SHALL be no cooldown on the Answer buttons.

#### Scenario: Wrong answer
- **WHEN** the player answers a minigame question wrongly and presses Continue
- **THEN** the unit levels are unchanged, the base HP dropped by the wrong-answer damage at Check, and a different question of the same tier is shown

#### Scenario: No cooldown
- **WHEN** the player closes the panel after a wrong answer
- **THEN** every available Answer button can be tapped again at once

### Requirement: No hints in the minigame
The minigame SHALL offer no hint of any kind: the question panel has no Hint button, and every answer counts in full for the unit and for learning.

#### Scenario: No hint button
- **WHEN** any minigame question is open
- **THEN** there is no Hint button in the panel

### Requirement: Answers count for learning
An answer given in the minigame SHALL update the word and sentence logs, marks and the repetition schedule exactly as the same answer in a lesson does (without a hint), and SHALL be saved the same way.

#### Scenario: Mark goes down
- **WHEN** the player gets a minigame Select Word question wrong
- **THEN** that word's mark drops by the same amount as for a wrong answer in a lesson

#### Scenario: Sentence words
- **WHEN** the player places two words in the wrong order in a minigame Build Sentence question
- **THEN** the sentence log and the logs of those words get the same entries a lesson would add

### Requirement: Level cleared
A level SHALL be cleared when all its enemies have appeared and none is alive while the base HP is above zero. The battle SHALL stop and a panel SHALL say the level is cleared; its button SHALL start the next level with full base HP. The current and best level SHALL be saved. If the question panel is open when the level ends, the result panel SHALL wait until the question panel is closed, and the answer SHALL still count for the unit and for learning.

#### Scenario: Clear level 3
- **WHEN** the last enemy of level 3 is killed and the base still has HP
- **THEN** the cleared panel is shown, and its button starts level 4 with full base HP

#### Scenario: Level ends during a question
- **WHEN** the level is cleared while the player is placing words, and the player then answers correctly and presses Continue
- **THEN** the unit is upgraded, and then the cleared panel is shown

### Requirement: Base fell
When the base HP reaches zero, the battle SHALL stop and a panel SHALL say the school fell; its button SHALL restart the same level with full base HP and no enemies or units on the road. Unit levels and stars SHALL stay.

#### Scenario: Retry
- **WHEN** the base HP reaches zero on level 5
- **THEN** the panel is shown, and its button starts level 5 again with every unit at the level it had

### Requirement: Demo limit hook
The minigame config SHALL have a demo level limit (0 = off). While it is on, clearing the limit level SHALL show a demo-end panel instead of starting the next level, and the current level SHALL never go above the limit. Nothing in the minigame SHALL be bought: there is no in-game currency and no purchase.

#### Scenario: Demo end
- **WHEN** the demo limit is 10 and the player clears level 10
- **THEN** the demo-end panel is shown, its button starts level 10 again, and the saved current level stays 10

#### Scenario: Demo off
- **WHEN** the demo limit is 0 and the player clears level 10
- **THEN** the normal cleared panel is shown and its button starts level 11

### Requirement: Levels get harder and change the road
Each next level SHALL have more enemies and stronger enemies (more HP and damage) than the previous one, without an end. The road SHALL come from a set of at least three maps, taken in turn by level number.

#### Scenario: Next map
- **WHEN** the player goes from level 1 to level 2
- **THEN** the road on the battle field has a different shape, and the enemies left counter is higher than at the start of level 1

### Requirement: Saved progress
The current level, the best level and the level of every unit SHALL be saved for the player (one progress for all learn languages) locally and in the cloud with the profile, and restored on the next start on any device of the same account. A battle in progress SHALL NOT be saved: opening the minigame always starts the current level from its beginning. When a guest's data is merged into an account, the progress with the higher best level SHALL be kept.

#### Scenario: Next session
- **WHEN** a player with the Guard at level 17 (one star) and current level 4 closes the app and opens the minigame again later
- **THEN** the Guard is level 17 with one star and level 4 starts from the beginning

#### Scenario: Other learn language
- **WHEN** the player switches the learn language and opens the minigame
- **THEN** the same unit levels and current level are shown

#### Scenario: Guest merge
- **WHEN** a guest with best level 6 signs in to an account whose best level is 2
- **THEN** the account's minigame progress becomes the guest's

### Requirement: Leaving the minigame
The Back button SHALL return to the lobby on the Games tab. The battle in progress SHALL be dropped without any penalty; saved progress stays, and pending progress SHALL be saved on leaving.

#### Scenario: Back
- **WHEN** the player presses Back during a battle
- **THEN** the lobby opens on the Games tab, and opening the minigame again starts the current level from its beginning

### Requirement: Battle stays smooth on the web
The number of living units in total, of living units of one kind and of living enemies SHALL each be capped by the config. When a cap is reached, new ones SHALL wait until there is room. Projectiles SHALL be cosmetic, pooled and capped. A long frame or a return from a hidden browser tab SHALL NOT fast-forward the battle by more than a short, fixed time.

#### Scenario: Cap
- **WHEN** the living units reach the total cap
- **THEN** no new unit appears until one of them disappears

#### Scenario: Cap per kind
- **WHEN** the living Rocketeers reach the per-kind cap
- **THEN** no new Rocketeer appears while other kinds still spawn

#### Scenario: Hidden tab
- **WHEN** the browser tab is hidden for a minute and shown again
- **THEN** the battle goes on from about where it was, without a minute of simulation at once

### Requirement: Localized texts
Every text of the minigame and the Games tab (tab label, list title, card, row labels, question kinds, panel buttons, reasons, result panels) SHALL be localized through the UI localization sheet, with an English fallback shown when a key is missing.

#### Scenario: Missing key
- **WHEN** a minigame key is not in the localization sheet yet
- **THEN** its English text is shown
