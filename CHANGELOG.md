# Changelog

All notable changes to this package will be documented in this file.

## [1.0.1] - 2026-12-17

### Fixed
- Fixed `.sln` project type GUID to use the standard C# project type GUID (`{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}`) and Visual Studio Solution Format Version `12.00` so Roslyn, C#, C# Dev Kit, and Unity extensions load `.csproj` files and provide IntelliSense/autocompletion.

## [1.0.0] - 2026-12-17

### Added
- Automatic RSCode editor detection on Windows, macOS, and Linux (Stable and Insiders).
- Full `.sln` and `.csproj` generation with Unity project type GUIDs, Roslyn analyzer support, response file parsing, and configurable package assembly flags.
- Automatic, non-destructive `.vscode/settings.json`, `.vscode/extensions.json`, and `.vscode/launch.json` workspace configuration.
- Direct file, line, and column opening via RSCode CLI (`-g`).
- External Tools Preferences UI for launch arguments, `.csproj` generation flags, and workspace configuration.
