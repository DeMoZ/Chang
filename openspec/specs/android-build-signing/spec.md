# android-build-signing Specification

## Purpose
Defines how Android player builds are signed with the project keystore and how the keystore password is retrieved from the macOS Keychain without writing it to disk or logs.

## Requirements

### Requirement: Android builds are signed with the project key
Every Android player build made with the project's Android build commands (APK for dev, staging, or production, and Google Play AAB for production; Development or release) SHALL be signed with the single key `dev` of the project keystore kept in the private external repository, a PKCS12 keystore whose store and key share one password, serving as the upload key for Google Play App Signing. The keystore location and the alias in the project settings SHALL stay the same when the key is replaced.

#### Scenario: A dev APK is signed with the project key
- **WHEN** the dev APK is built with the project's Android build command
- **THEN** the APK has exactly one signer
- **AND** that signer's certificate is the one of key `dev` in the project keystore (distinguished name `CN=Roman Kolychev`)

#### Scenario: A production AAB is signed with the project upload key
- **WHEN** the production AAB is built with the project's Android AAB build command
- **THEN** the AAB passes JAR signature verification (`jarsigner -verify`)
- **AND** its signer certificate is the one of key `dev` in the project keystore (distinguished name `CN=Roman Kolychev`, matching the SHA-1 of the dev APK signer)

### Requirement: Keystore password from the macOS Keychain
When an Android player build (APK or AAB) is started with the project's Android build commands (from the Editor menu or from a terminal command that runs them) and the keystore and key passwords are empty in the Editor, the build SHALL read the password from the macOS login Keychain item with service `chang-android-keystore` and use it for both.

#### Scenario: Password read from the Keychain
- **WHEN** the Keychain item `chang-android-keystore` exists, the passwords are empty in the Editor, and the dev APK build is started from the menu or from a terminal
- **THEN** the build reads the password from the Keychain without asking anyone to type it, the APK is built and signed with the project key
- **AND** the log says the password was read from the Keychain, without the value

#### Scenario: Password read from the Keychain for an AAB build
- **WHEN** the Keychain item `chang-android-keystore` exists, the passwords are empty in the Editor, and the production AAB build is started from the menu or from a terminal
- **THEN** the build reads the password from the Keychain without asking anyone to type it, the AAB is built and signed with the project upload key
- **AND** the log says the password was read from the Keychain, without the value

#### Scenario: Keychain item missing
- **WHEN** the passwords are empty in the Editor and the Keychain item `chang-android-keystore` does not exist (or the Editor does not run on macOS, or the Keychain cannot be read)
- **THEN** the build does not start and no APK or AAB is written
- **AND** an error names the Keychain item `chang-android-keystore` and the documentation section that explains how to set it up, and says that typing the passwords in the Editor is the alternative

#### Scenario: Password already typed
- **WHEN** both the keystore and key passwords were already typed in the Editor's player settings in this session
- **THEN** the build uses them as they are and does not read the Keychain

### Requirement: Keystore password stays in memory
The keystore password SHALL exist only in the Editor's memory: it SHALL NOT be written to any project, settings or other file, and SHALL NOT appear, fully, partly or as its length, in any log or error message.

#### Scenario: Password never written to disk or log
- **WHEN** an Android build has read the password from the Keychain and finished
- **THEN** the project settings and every other tracked file are unchanged by it
- **AND** no log line or error message contains the password or its length
