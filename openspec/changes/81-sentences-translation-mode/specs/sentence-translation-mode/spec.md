## ADDED Requirements

### Requirement: Mark-Based Sentence Direction Selection
The system SHALL select a sentence exercise's direction from the sentence's current mark using the same progression thresholds as vocabulary exercises: marks 0 through 2 MUST play in Thai-to-native translation mode, marks 3 through 4 MUST play in native-to-Thai sentence-building mode, and marks 5 through 10 MUST randomly select between the two modes on each showing.

#### Scenario: Low-mark sentence opens in Thai-to-native translation mode
- **WHEN** a sentence exercise starts and the sentence's current mark is 0, 1, or 2
- **THEN** the system presents the sentence in Thai-to-native translation mode

#### Scenario: Mid-mark sentence opens in native-to-Thai word-building mode
- **WHEN** a sentence exercise starts and the sentence's current mark is 3 or 4
- **THEN** the system presents the sentence in native-to-Thai word-building mode

#### Scenario: High-mark sentence selects direction randomly
- **WHEN** a sentence exercise starts and the sentence's current mark is between 5 and 10 inclusive
- **THEN** the system selects either Thai-to-native translation mode or native-to-Thai word-building mode at random

#### Scenario: Re-enqueued sentence re-evaluates direction using its updated mark
- **WHEN** a player answers a sentence incorrectly, the sentence mark decreases, and the re-enqueued sentence is presented again later in the lesson
- **THEN** the system determines the exercise mode from the sentence's updated mark

### Requirement: Full-Sentence Multiple-Choice Translation Mode
In Thai-to-native translation mode, the system SHALL present the complete Thai sentence as the prompt and a shuffled list of up to 4 full localized native-language sentence options containing exactly one correct translation. The Check action MUST remain disabled until an option is selected and MUST enable once an option is chosen.

#### Scenario: Player selects an option in Thai-to-native mode
- **WHEN** a sentence exercise enters Thai-to-native translation mode
- **THEN** the word-building slot area and word-chip pool are hidden, full-width native-language sentence options are displayed, and the Check button is disabled until the player selects an option

#### Scenario: Option selection enables checking and supports switching choice
- **WHEN** the player selects a translation option and then selects a different translation option before checking
- **THEN** only the newly selected option remains selected and the Check button stays enabled for the newly selected answer

#### Scenario: Deselecting the active option disables checking
- **WHEN** the player taps the currently selected translation option to deselect it
- **THEN** no option is selected and the Check button is disabled

#### Scenario: Works across all enabled UI languages without tokenization
- **WHEN** the player's native language is any enabled UI language including non-space-delimited scripts
- **THEN** every option displays its complete localized sentence translation without splitting the translation into words

### Requirement: Plausible Deduplicated Translation Distractors
The system SHALL build up to 3 distinct distractor translations for each Thai-to-native sentence question so total options reach up to 4. Every option text MUST be unique and MUST contain no unresolved format placeholders.

#### Scenario: Replaceable-word sentence prioritizes same-template variants
- **WHEN** the target sentence contains at least one replaceable word and its vocabulary section contains other words with different translations
- **THEN** the system prioritizes up to 2 distractors formed from the same sentence template with different words from that vocabulary section before filling remaining distractor slots from other sentences

#### Scenario: Distractors fall back from lesson to section to full catalog
- **WHEN** a sentence has no replaceable words or still needs more distractors after replaceable variants
- **THEN** the system fills remaining distractor slots first from other sentences in the current lesson, then from other sentences in the same sentence section, and finally from the remaining sentence catalog

#### Scenario: Distractor sentences with replaceable words resolve their placeholders
- **WHEN** another sentence containing a replaceable word is chosen as a distractor
- **THEN** its placeholder is formatted with a resolved word translation so no literal `{0}` placeholder appears in any option

#### Scenario: Duplicate translation strings are excluded
- **WHEN** two candidate distractor sentences resolve to the same localized string as the correct answer or an already selected distractor
- **THEN** the duplicate text is skipped and never shown twice in the option list

#### Scenario: Small sentence catalog degrades gracefully
- **WHEN** fewer than 3 distinct distractor translations exist in the entire catalog
- **THEN** the system displays the correct translation together with all available distinct distractors without error or duplication

### Requirement: Thai Sentence Prompt, Audio, Phonetics, and Hint
In Thai-to-native translation mode, the system SHALL display the resolved Thai sentence text, play its Thai word-by-word audio automatically on entry and on replay, show Thai phonetics only when the sentence mark is below 7, and allow the Hint button to reveal hidden phonetics.

#### Scenario: Thai prompt and audio on entry below phonetics threshold
- **WHEN** a sentence with mark below 7 enters Thai-to-native translation mode
- **THEN** the prompt displays the Thai sentence text and its space-separated Thai phonetics, plays the Thai sentence audio word by word, and allows replaying or stopping the audio via the audio button

#### Scenario: Phonetics hidden at mark 7 or above and revealed by Hint
- **WHEN** a sentence with mark 7 or higher enters Thai-to-native translation mode
- **THEN** the prompt initially hides the Thai phonetics, and activating the Hint button reveals the Thai phonetics for the remainder of the question

#### Scenario: Native-to-Thai mode preserves existing audio and avoids hint crashes
- **WHEN** a sentence enters native-to-Thai word-building mode
- **THEN** the prompt shows the native-language sentence translation, Thai sentence audio continues to play as before, and the Hint button is disabled without throwing an error

### Requirement: Scoring, Feedback, and Lesson Integration
In Thai-to-native translation mode, the system SHALL update the sentence mark using standard sentence scoring without penalizing individual vocabulary word marks, show feedback with the Thai sentence and correct translation, record the attempt in the lesson log, and preserve end-of-lesson match-words generation.

#### Scenario: Correct answer without hint increments sentence mark
- **WHEN** the player selects the correct translation option without using Hint and taps Check
- **THEN** the sentence mark increments by 1, the feedback sheet displays positive feedback with the Thai sentence and its translation, and the attempt is added to the lesson log

#### Scenario: Correct answer after using Hint does not increment sentence mark
- **WHEN** the player activates Hint during a Thai-to-native sentence question, selects the correct option, and taps Check
- **THEN** the answer is marked correct in the feedback sheet and lesson log, but the sentence mark does not increment

#### Scenario: Wrong answer decrements sentence mark and re-enqueues without word penalties
- **WHEN** the player selects an incorrect translation option and taps Check
- **THEN** the sentence mark decrements by 3, individual vocabulary word marks are not decremented, the feedback sheet displays negative feedback with the Thai sentence and correct translation, and the question is re-enqueued at the end of the lesson queue

#### Scenario: Lesson with only low-mark sentences still supports end-of-lesson matching
- **WHEN** a sentence lesson completes after all sentences played in Thai-to-native translation mode
- **THEN** the sentence words remain available for generating the end-of-lesson match-words page when at least 2 words are eligible
