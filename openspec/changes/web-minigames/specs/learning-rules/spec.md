# Spec Delta

## Purpose

Keeps the learning rules the same in every implementation (Chang in C#, the C# games SDK, the later TypeScript package, the backend merge) by expressing them as shared JSON test vectors that each implementation must pass.

## ADDED Requirements

### Requirement: Versioned test vectors
The platform repo SHALL hold the learning rules as JSON test vector files with a schema, each case giving inputs and the expected output, released with a version tag. A change of a rule SHALL change the vectors in the same release.

#### Scenario: Rule change
- **WHEN** the mark decrement for a wrong answer changes
- **THEN** the vectors change in the same tagged release, and every implementation pinned to the new tag fails its tests until it follows

### Requirement: Rules covered
The vectors SHALL cover: the mark change for a correct, hinted and wrong answer per question kind (Chang's `learning-logic.md` table), the log update with the log limit, the writer merge used by the backend, the guest-to-account merge, the hidden words of a sentence by mark, and the sentence answer check.

#### Scenario: Wrong sentence answer
- **WHEN** an implementation applies a wrong sentence answer case from the vectors
- **THEN** its sentence mark and the marks of the misplaced words equal the expected output

### Requirement: Implementations pass the vectors
Chang's EditMode tests, the games SDK tests and the backend tests SHALL run every vector case of the version they pin and SHALL fail on any mismatch.

#### Scenario: Chang tests
- **WHEN** Chang's EditMode tests run with the pinned vectors
- **THEN** every case passes against Chang's own learning code
