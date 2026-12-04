# Spec Delta

## Purpose

Defines Myth Army (working title): a lane-defense minigame in which the player's Thai troops grow only from correct answers to learning questions, asked through the host while the battle keeps running, with run progress, permanent progress and a one-time unlock of the free level cap. Planned in Chang's change `army-quiz-minigame`; it moves to the `DeMoZ/MythArmy` repo at bootstrap.

## ADDED Requirements

### Requirement: Runs in Chang and standalone
Myth Army SHALL be a UPM package that implements the minigame SDK and uses only the SDK to talk to its host. It SHALL run inside Chang and, in its own project, with the SDK's fake host.

#### Scenario: Standalone
- **WHEN** the development scene of the MythArmy project is played
- **THEN** the game runs with the fake host, and questions, saves and the unlock work

### Requirement: First entry
On the first entry the game SHALL start wave 1 of a new run with the first unit (the sword-and-shield Guard) at level 1 and already spawning, every other unit locked at level 0, no permanent points and no ranks.

#### Scenario: First time
- **WHEN** a player opens Myth Army for the first time
- **THEN** wave 1 starts, the Guard is level 1 and spawning, and the other seven units are locked

#### Scenario: Wave 1 needs no answer
- **WHEN** a new player opens the game and answers nothing
- **THEN** wave 1 is cleared by the Guard alone within two minutes of play

### Requirement: Screen layout
The run screen SHALL be a portrait layout: a header (Back, wave number, enemies left, Start over, Camp), the battle field in the top half, the base HP bar, and the Army area with eight unit rows in the bottom half, plus the total units per second. It SHALL fit a 375 px wide phone and a desktop browser window without overlapping parts.

#### Scenario: Phone
- **WHEN** the game is open on a 375×667 viewport
- **THEN** the battle field, the base HP bar and at least three unit rows are visible, and the other rows are reachable by scrolling the Army list

#### Scenario: Desktop browser
- **WHEN** the game is open in a wide desktop browser window
- **THEN** the screen is a centered column and the battle field keeps its proportions

### Requirement: No blood
The battle SHALL show no guts, no blood, no blood decals or splatter and no corpses: a defeated body SHALL disappear in a short puff or a fading wisp.

#### Scenario: Death effect
- **WHEN** a unit or an enemy is defeated
- **THEN** it disappears with a short puff or fade, and nothing red or bloody stays on the field

### Requirement: Original top-down cartoon look
Units, enemies, the base, the gate, the maps, icons and texts SHALL be original content drawn top-down in a cartoony style. The army SHALL be Thai-styled troops; the enemies SHALL be original drawings of characters from Thai folk tales. No name, art, icon, level layout or UI look of the reference game SHALL be used. Every unit row SHALL show the unit's icon, its localized name and its Thai name.

#### Scenario: Unit row
- **WHEN** the Army list is shown
- **THEN** every row shows the unit's own icon, its localized name and its Thai name

### Requirement: Army of eight units
The army SHALL have eight units in a fixed order, from the easiest question to the hardest: 1 Guard (sword and shield), 2 Archer, 3 Twin Blades (a berserker with two swords), 4 Spear Thrower, 5 Net Caster (a round fishing net), 6 Blowgun Hunter, 7 War Drummer, 8 Rocketeer (a bamboo rocket). The Guard and the Twin Blades SHALL be melee units; the other six SHALL be ranged.

#### Scenario: Army list order
- **WHEN** the Army list is shown
- **THEN** its rows are the eight units in this order

### Requirement: Melee and ranged
Melee units SHALL fight at contact. Ranged units SHALL stop at their range behind the front and attack from there. Every unit SHALL block the enemies that reach it.

#### Scenario: Ranged unit keeps its distance
- **WHEN** an Archer walks towards an enemy with no other unit around
- **THEN** it stops at its range from the enemy and shoots from there

### Requirement: Unit mechanics
The Spear Thrower SHALL hit its target and the next enemy behind it. The Net Caster's net SHALL hit a small area, dealing small damage and slowing the enemies under it for a while. The Blowgun Hunter SHALL poison its target, which then loses HP over time. The War Drummer SHALL not attack and SHALL raise the damage of the units near it, without stacking. The Rocketeer SHALL hit a small area with a strong hit.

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
- **WHEN** two War Drummers are alive and a Guard fights within their drum range
- **THEN** the Guard's hits deal the drum bonus more damage than without a drummer, and not twice the bonus

### Requirement: Enemies from Thai folk tales
The horde SHALL be made of five enemy kinds, each with one trait: Will-o'-wisp (Phi Khamot, comes in groups of three, weak), Krasue (fast), Phi Pop (regenerates HP while not poisoned), Pret (slow and tough, hits the school hard), Yak (a boss with armor that reduces every hit and an area hit; comes at the end of every fifth wave). Kinds SHALL join the horde from set waves, so early waves have only the weakest kinds.

#### Scenario: Early waves
- **WHEN** wave 1 or 2 is played
- **THEN** only will-o'-wisps appear

#### Scenario: Boss wave
- **WHEN** wave 5 is played
- **THEN** a Yak appears as the last enemy of the wave

#### Scenario: Armor
- **WHEN** a unit whose hit is smaller than the Yak's armor hits the Yak
- **THEN** the Yak loses the minimum hit for that hit, while poison damage on the Yak is not reduced

### Requirement: Crowds spawn
Every unlocked unit SHALL appear at the school continuously at its units-per-second rate and walk towards the enemies; enemies SHALL appear at the far end of the road at the wave's rate and walk to the school.

#### Scenario: Spawn rate
- **WHEN** a battle runs for 10 seconds with only the Guard unlocked at 4 units/s and no cap reached
- **THEN** 40 Guards have appeared at the school

### Requirement: Crowds fight
Bodies that meet SHALL stop and hit at a fixed interval, and the hits of a crowd SHALL be spread over the bodies within reach rather than all landing on one body. A body whose HP reaches zero SHALL disappear.

#### Scenario: Spread hits
- **WHEN** twenty Guards are engaged with twenty wisps within their reach
- **THEN** the Guards' hits in one attack round land on more than one wisp

### Requirement: Enemies reach the base
An enemy that reaches the school SHALL disappear and reduce the base HP by its base damage.

#### Scenario: Undefended base
- **WHEN** no unit is alive and an enemy reaches the end of the road
- **THEN** the enemy disappears and the base HP drops by that enemy's base damage

### Requirement: Thousands on screen, smooth on the web
The battle SHALL handle at least 1,500 living units and 1,500 living enemies at once, with the total, the per-kind and the enemy counts each capped by the config; when a cap is reached, new bodies SHALL wait for room. Projectiles and death puffs SHALL be cosmetic, pooled and capped. A long frame or a return from a hidden browser tab SHALL NOT fast-forward the battle by more than a short, fixed time. The battle SHALL not allocate memory per frame once running.

#### Scenario: Full caps on a phone browser
- **WHEN** the stress scene runs a battle with every cap reached in a WebGL build on a mid-range phone
- **THEN** the battle stays playable and the simulation and drawing stay within the frame budget of the design

#### Scenario: Cap per kind
- **WHEN** the living Rocketeers reach the per-kind cap
- **THEN** no new Rocketeer appears while other kinds still spawn

#### Scenario: Hidden tab
- **WHEN** the browser tab is hidden for a minute and shown again
- **THEN** the battle goes on from about where it was, without a minute of simulation at once

### Requirement: Deterministic battle
The same battle inputs stepped the same way SHALL give the same bodies, positions and HP. The battle core SHALL use no randomness.

#### Scenario: Same inputs
- **WHEN** two battles with the same settings, wave and unit levels run for 60 simulated seconds
- **THEN** their bodies, positions and HP are equal

### Requirement: Unit level, progress bar and stars
Each unit SHALL have a run level from 0 (locked) upwards. Every correct answer on a unit's question SHALL raise its level by one, which raises only its units-per-second rate, up to the unit's rate cap. Each row SHALL show a progress bar of ten correct answers; when it fills, the unit SHALL gain a star, its damage and HP SHALL grow by one step, and the bar SHALL start again. Units already on the road keep the stats they were spawned with.

#### Scenario: Level up
- **WHEN** a unit below its rate cap goes from level 4 to level 5
- **THEN** its shown units/s increases and its damage and HP stay the same

#### Scenario: Star
- **WHEN** a unit at level 9 gets one more correct answer
- **THEN** it reaches level 10, gets its first star, its shown damage and HP grow by one step, and its progress bar is empty again

### Requirement: Question tier per unit
Each unit row SHALL ask questions of its own tier through the host, getting harder down the list, and the row SHALL say what kind of question it asks. Tiers 1–3 SHALL be Select Word questions and tiers 4–8 Build Sentence questions.

#### Scenario: Row label
- **WHEN** the Army list is shown
- **THEN** every row shows the kind of question its Answer button asks

### Requirement: Word tiers
Tier 1 (Guard) SHALL show a Thai word with transliteration and sound and offer 4 translations. Tier 2 (Archer) SHALL show a translation and offer 6 Thai words. Tier 3 (Twin Blades) SHALL only play the word's sound and offer 6 translations.

#### Scenario: Tier 1
- **WHEN** the player taps the Guard's Answer button
- **THEN** a Select Word question opens with a Thai word, its transliteration, a sound button and 4 translations

### Requirement: Sentence tiers
Tiers 4–8 SHALL place words into a sentence: tier 4 places 2 words with no extra; tier 5 places 3 with 2 extra; tier 6 places 3 with 3 extra; tier 7 places 4 with 3 extra; tier 8 places 4 with 4 extra, plays only the sound and hides the translation. Tiers 6–8 SHALL show no transliteration.

#### Scenario: Tier 7
- **WHEN** the player taps the War Drummer's Answer button
- **THEN** a question opens with exactly 4 empty places, 7 word choices and no transliteration

#### Scenario: Tier 8 audio only
- **WHEN** the player taps the Rocketeer's Answer button
- **THEN** the sentence's sound plays, the translation is not shown, and 4 places and 8 word choices are offered

### Requirement: Tier availability
The Guard row SHALL be available whenever the host can ask its preset. A row of tier N > 1 SHALL be available only when the unit of tier N−1 has at least the unlock level and the host can ask the tier's preset. An unavailable row SHALL show why, and its button SHALL do nothing.

#### Scenario: Previous unit too weak
- **WHEN** the Guard is level 2 and the unlock level is 3
- **THEN** the Archer row is unavailable and says to reach level 3 with the Guard

#### Scenario: No long sentence
- **WHEN** the War Drummer row would be unlocked by level but the host reports that played sentences of at least 4 words are needed
- **THEN** the War Drummer row is unavailable and says to learn sentences of 4 or more words

### Requirement: Answering while the battle runs
Tapping an available Answer button SHALL open the host's question panel over the Army area. The battle SHALL keep running while it is open. The panel's close button SHALL let the player go back to the rows and pick another row at any time. There SHALL be no cooldown.

#### Scenario: Thinking costs time
- **WHEN** the player keeps a question open for 20 seconds before Check
- **THEN** the battle has run those 20 seconds at the old unit levels, and the upgrade applies only from Check on

#### Scenario: Switch rows
- **WHEN** the player closes the panel after any number of answers
- **THEN** the Army list is shown again and every available Answer button can be tapped at once

### Requirement: Correct answer
A correct answer SHALL at Check raise the level of that row's unit by one (a locked unit becomes level 1 and starts spawning) and restore base HP by the config amount up to the maximum; the next question of the same row SHALL follow without a tap.

#### Scenario: Upgrade and next question
- **WHEN** the Archer is level 3 and the player answers its question correctly
- **THEN** the Archer becomes level 4, the base HP grows by the heal amount up to the maximum, and the next Archer question appears

### Requirement: Wrong answer
A wrong answer SHALL at Check change no level and reduce the base HP by the config amount; the school SHALL fall if the base HP reaches zero.

#### Scenario: Wrong answer hurts
- **WHEN** the base HP is 100 and the player answers wrongly
- **THEN** the unit levels are unchanged and the base HP is 80

### Requirement: Waves
A wave SHALL be cleared when all its enemies have appeared and none is alive while the base HP is above zero. A banner SHALL say the wave is cleared, and the next wave SHALL start by itself with full base HP and the next road map; an open question panel SHALL stay open. Each next wave SHALL have more and stronger enemies, without an end. The road SHALL come from at least three maps taken in turn.

#### Scenario: Next wave
- **WHEN** the last enemy of wave 3 is killed and the base still has HP
- **THEN** a "wave 3 cleared" banner shows, wave 4 starts with full base HP on a different road, and its enemies-left counter is higher than wave 3's was at its start

### Requirement: School fell
When the base HP reaches zero, the battle SHALL stop, an open question panel SHALL be closed by the game, and a panel SHALL say the school fell, with Try again (the same wave from its beginning with full base HP, unit levels kept) and Start over; when the run is at the free cap and the full version is not unlocked, it SHALL also offer the unlock.

#### Scenario: Retry
- **WHEN** the base HP reaches zero on wave 12 and the player taps Try again
- **THEN** wave 12 starts again with full base HP and every unit at the level it had

### Requirement: Run progress
Unit levels and the wave reached SHALL be run progress, saved until the run ends. The player SHALL be able to start over at any time, after a confirmation that shows the points the run gives. Start over SHALL start a new run at wave 1 with the Guard at level 1 and every other unit locked, keeping permanent progress.

#### Scenario: New run
- **WHEN** the player confirms Start over
- **THEN** wave 1 starts, the Guard is level 1, the other units are locked, and the ranks are unchanged

### Requirement: Points for a run
Start over SHALL grant permanent points equal to `floor(PointsWaveFactor × W^PointsWaveExponent + PointsPerLevel × L)` (defaults 1, 1.5, 0.5), where W is the highest wave cleared in the run and L the unit levels gained by answers in the run.

#### Scenario: Points for a run
- **WHEN** the player starts over after clearing wave 25 with 99 levels gained by answers
- **THEN** the player gets 174 permanent points

#### Scenario: Early restart pays little
- **WHEN** the player starts over after clearing wave 4 with 6 levels gained
- **THEN** the player gets 11 permanent points

### Requirement: Permanent progress
Each unit type SHALL have a permanent rank from 0 to the config maximum (20), bought with permanent points in the Camp screen at any time, during a run too. The next rank SHALL cost `RankBaseCost + RankCostStep × rank` points (defaults 10 and 5), and each rank SHALL multiply that unit's damage and HP by the config rank multiplier (1.25), from the next spawn on, in this and every later run. Ranks and points SHALL never be lost by starting over.

#### Scenario: Buy a rank
- **WHEN** the player has 30 points and the Archer is rank 1
- **THEN** buying the Archer's next rank costs 15 points, leaves 15, and new Archers have 1.25 times the damage and HP of rank 1

#### Scenario: Not enough points
- **WHEN** the player has fewer points than the next rank costs
- **THEN** that unit's Upgrade button is disabled

### Requirement: Achievement list
The game SHALL have these achievements with these permanent points: clear wave 1 (5), clear wave 10 (20), clear wave 25 (50), clear wave 50 (100), defeat a Yak (20), a unit's first star (10), all 8 units unlocked in one run (30), 20 correct answers in a row (20), 100 correct answers (20), 500 correct answers (60), 50 correct sentence answers (40), the first Start over (10).

#### Scenario: Camp list
- **WHEN** the player opens the Camp screen
- **THEN** it lists the twelve achievements, each marked done or not done

### Requirement: Achievements
Each achievement SHALL be granted once, add its points to the permanent points, and be shown in a toast when granted.

#### Scenario: First boss
- **WHEN** the player defeats a Yak for the first time
- **THEN** the "defeat a Yak" achievement is granted with a toast and 20 permanent points are added

#### Scenario: Only once
- **WHEN** the player defeats a Yak again in a later run
- **THEN** no points are added for that achievement

### Requirement: Free level cap
In the free version the sum of all unit levels in a run SHALL not exceed 100 (the Guard's starting level counts; ranks do not). The correct answer that reaches 100 SHALL still raise its unit. While the run is at the cap and the full version is not unlocked, every Answer button SHALL show a lock and open the paywall instead of a question, and the battle SHALL keep running. There SHALL be no in-game currency.

#### Scenario: Capped rows
- **WHEN** a capped free player taps a row's Answer button
- **THEN** the paywall opens and no question is asked

### Requirement: Paywall
When a run reaches the free cap, the game SHALL close the question panel and show a paywall once, with the one-time unlock of the full version at the price text the host gives, Start over with the points it gives, and Keep fighting. When the host reports that the product cannot be bought yet, the unlock button SHALL be disabled with a "coming soon" text.

#### Scenario: Reaching the cap
- **WHEN** a free player's unit levels add up to 99 and the player answers a question correctly
- **THEN** that unit gains its level, the question panel closes and the paywall is shown with the unlock, Start over and Keep fighting

#### Scenario: Coming soon
- **WHEN** the host reports that the full version cannot be bought yet
- **THEN** the paywall's unlock button is disabled and says "coming soon", while Start over and Keep fighting work

### Requirement: Sign in before unlocking
When the player is a guest and the product can be bought, the paywall's unlock button SHALL say that sign-in comes first and SHALL lead to the host's sign-in instead of a purchase, after the game data is saved.

#### Scenario: Guest unlock
- **WHEN** a guest taps the unlock button on the paywall
- **THEN** the game saves, asks the host for sign-in and starts no purchase; after signing in and opening the game again the run and permanent progress are there and the unlock can be bought

### Requirement: Full version unlock
When the full version is unlocked, by a purchase or by the host reporting the unlock, the cap SHALL be removed at once and for good.

#### Scenario: Unlock
- **WHEN** a capped player buys the full version and the purchase succeeds
- **THEN** the paywall closes, the rows are available again, and later answers raise levels past 100

### Requirement: Saved game data
The run (wave, unit levels, run counters) and the permanent progress (points, ranks, achievements, totals) SHALL be stored in the game's host save slot after every answer and every cleared wave, and written at once after Start over, a rank upgrade and a purchase. A battle in progress SHALL NOT be saved: opening the game starts the saved wave from its beginning. The slot's merge rank SHALL grow with the permanent points earned.

#### Scenario: Next session
- **WHEN** a player with the Guard at level 17 (one star), wave 4 and Archer rank 2 closes the app and opens the game again
- **THEN** the Guard is level 17 with one star, the Archer is rank 2, and wave 4 starts from the beginning

### Requirement: Leaving the game
The Back button SHALL ask the host to exit. The battle in progress SHALL be dropped without any penalty; the saved run and permanent progress stay.

#### Scenario: Back
- **WHEN** the player presses Back during a battle
- **THEN** the host returns to its lobby, and opening the game again starts the saved wave from its beginning

### Requirement: Localized texts
Every text of the game, its Games-tab card included, SHALL come from Myth Army's own localization sheet, shipped with the game as a CSV and read through the host's localization, with an English fallback in the game's code. No Myth Army text SHALL be in the host's sheets.

#### Scenario: Missing key
- **WHEN** a Myth Army key is not in the game's localization sheet yet
- **THEN** its English text is shown

#### Scenario: Standalone texts
- **WHEN** the game runs standalone with the fake host and its downloaded localization CSV
- **THEN** it shows the texts of the CSV in the chosen language
