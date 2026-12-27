# Spec Delta

## Purpose

Deterministically selects one sentence per local calendar date from the loaded sentences catalog and displays it in the Sentences lobby preview card with Thai text, phonetics, and localized translation.

## ADDED Requirements

### Requirement: Deterministic daily sentence selection
The system SHALL select one sentence for the current local calendar date deterministically from all loaded sentences for the current learn language so the same phrase stays shown throughout the day and consecutive days select different phrases while more than one sentence exists.

#### Scenario: Same local calendar date yields the same phrase
- **WHEN** the player reopens the Sentences tab or restarts the app on the same local calendar date
- **THEN** the preview card displays the same sentence

#### Scenario: Next local calendar date rotates to a different phrase
- **WHEN** the local calendar date advances to the next day and the catalog contains at least two sentences
- **THEN** the preview card selects a different sentence from the previous day

#### Scenario: Empty sentence catalog hides the preview card
- **WHEN** no sentences are loaded for the current learn language
- **THEN** the Phrase of the day preview card is hidden without throwing an error

### Requirement: Gender resolution and stable base replaceable words
The system SHALL adapt gender-marked words in the selected phrase to the player's profile gender (defaulting to female polite/pronoun forms when gender is unset, matching lessons) and SHALL keep the base word from the sentence definition for replaceable words without randomizing them.

#### Scenario: Male player sees male polite and pronoun words
- **WHEN** the selected sentence contains a gender-modified word and the player's profile gender is Male
- **THEN** the Thai text and phonetics use the male word variant

#### Scenario: Female or unspecified player sees female polite and pronoun words
- **WHEN** the selected sentence contains a gender-modified word and the player's profile gender is Female or Not specified
- **THEN** the Thai text and phonetics use the female word variant

#### Scenario: Replaceable word uses its base config word deterministically
- **WHEN** the selected sentence contains a replaceable word
- **THEN** the Thai text, phonetics, and translation use the sentence's configured base word on every view during that day rather than picking a random word from the section

#### Scenario: Changing gender updates the phrase when returning to Sentences
- **WHEN** the player changes their speaking gender in Profile and switches back to the Sentences tab
- **THEN** the Phrase of the day card updates its Thai text and phonetics to match the new gender

### Requirement: Sentences lobby preview card display
The system SHALL display the Phrase of the day preview card on the Sentences tab with a localized caption (with English fallback), the Thai phrase text, space-separated word phonetics, and the localized translation in the player's interface language, wrapping long text within the card bounds.

#### Scenario: Preview card displays all fields in the current interface language
- **WHEN** the player opens the Sentences tab with a loaded sentences catalog
- **THEN** the preview card is visible and displays the localized "Phrase of the day" caption, the concatenated Thai words of the resolved sentence, the space-separated phonetics of its words, and the sentence's localized translation

#### Scenario: Changing interface language updates the phrase translation and caption
- **WHEN** the player switches the interface language in Profile and opens the Sentences tab
- **THEN** the preview card displays the caption and sentence translation in the newly selected language (falling back to English when a key is not yet in the sheet)
