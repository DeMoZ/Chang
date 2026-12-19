# Spec Delta

## Purpose

Defines the word and sentence base that games read: one published copy of Chang's content, as versioned JSON plus plain sound and picture files, kept in step with Chang's own content in every environment.

## ADDED Requirements

### Requirement: Published content base
For each environment the content host SHALL serve a content manifest naming the current content version, and for that version a base file with every book, section, lesson, word and sentence of Chang's content: keys, learn word, phonetics, translations in every localized language, sentence words with their display index and modifiers, and the paths of each word's pictures and sounds.

#### Scenario: Game reads the base
- **WHEN** a game fetches the dev manifest and then the base file it names
- **THEN** it gets every Thai word and sentence Chang's dev content has, with English and Russian translations

### Requirement: Media as plain files
Every word picture and sound Chang ships (female and male, normal, slow and syllables) SHALL be served as a plain file at the same relative path as its Addressables address, under the content version.

#### Scenario: Word sound
- **WHEN** a game requests `SoundWords/Thai/Female/<Section>/<Key>.mp3` of the current version
- **THEN** it gets the same sound Chang plays for that word

### Requirement: Versions are immutable and promoted
A published content version SHALL never change. A new export SHALL publish a new version to dev; production (and staging if re-enabled in the release flow) SHALL get a version only by promotion of the checked version from the source environment, together with Chang's CCD content promotion.

#### Scenario: Promotion
- **WHEN** the owner promotes Chang's content from dev to production
- **THEN** the production manifest names the same content version dev had, and the files of older versions stay available

### Requirement: Content stays the source
The export SHALL be made from the content imported from Google Sheets and the localization sheets, without editing them; a key in the export SHALL be the same key Chang uses.

#### Scenario: Same keys
- **WHEN** a game records an answer for a word key taken from the base file
- **THEN** Chang finds that word's log under the same key
