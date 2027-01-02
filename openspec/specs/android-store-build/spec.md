# android-store-build Specification

## Purpose

Defines how Google Play Android App Bundle (AAB) releases are built, packaged for 64-bit IL2CPP with native debug symbols, and versioned with increasing Android version codes.

## Requirements

### Requirement: Production Android App Bundle build
The project's Android build menu SHALL provide a production AAB command (callable from the Editor menu or terminal) that produces a non-development release App Bundle configured for the `production` environment at `Builds/Android/Chang-<version>-production.aab` and passes `bundletool validate`.

#### Scenario: Building the production AAB
- **WHEN** the production AAB build command is run after an Android content build with valid keystore signing credentials
- **THEN** the build succeeds and writes `Builds/Android/Chang-<version>-production.aab`
- **AND** the bundle embeds the `production` environment
- **AND** `bundletool validate` reports no errors for the generated AAB

### Requirement: 64-bit IL2CPP Android builds
All Android player builds (APK and AAB) SHALL use the IL2CPP scripting backend targeting both 64-bit (`arm64-v8a`) and 32-bit (`armeabi-v7a`) ARM architectures, while keeping Android Google Sign-In functional under managed code stripping.

#### Scenario: AAB contains 64-bit and 32-bit IL2CPP native libraries
- **WHEN** the production AAB is inspected after a build
- **THEN** it contains both `base/lib/arm64-v8a/libil2cpp.so` and `base/lib/armeabi-v7a/libil2cpp.so`

#### Scenario: Google Sign-In works on an IL2CPP Android build
- **WHEN** an IL2CPP dev APK is installed on an Android device and the player taps the Google sign-in button and selects a Google account
- **THEN** the Android Credential Manager callback reaches the game without managed code stripping errors and signs the player in

### Requirement: Native debug symbols for AAB builds
A production AAB build SHALL generate public native debug symbols (symbol table) packaged in ZIP format for Google Play crash symbolication, while APK builds SHALL keep debug symbol generation disabled.

#### Scenario: Production AAB outputs native debug symbols
- **WHEN** the production AAB build command completes
- **THEN** native debug symbols (symbol table) are generated in ZIP format alongside or embedded in the release output for Google Play upload

#### Scenario: APK build skips debug symbols
- **WHEN** any Android APK build command runs
- **THEN** native debug symbol generation is disabled for that APK build

### Requirement: Android version code increment command
The project's Android build menu SHALL provide a dedicated command to increment the Android bundle version code by 1 and save the updated value to project settings, and every Android build log SHALL report the version code embedded in the build.

#### Scenario: Incrementing the Android version code
- **WHEN** the increment Android version code command is run with current version code `N`
- **THEN** the Android bundle version code in project settings becomes `N + 1` and is saved to disk
- **AND** the Editor log reports the new version code

#### Scenario: Running an Android build does not mutate version code
- **WHEN** an APK or AAB build command runs
- **THEN** the Android bundle version code in project settings stays unchanged
- **AND** the build completion log includes both the app version and the Android version code
