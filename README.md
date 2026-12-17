# Unity RSCode Support

A Unity Package Manager (UPM) plugin that adds **RSCode** external script editor detection, C# project/solution generation (`.sln` / `.csproj`), and `.vscode` workspace configuration for full Unity, C#, and .NET extension support inside [RSCode](https://github.com/rokartur/rscode).

## Features

- **Automatic RSCode Detection** across Windows, macOS, and Linux:
  - **Windows**: User Setup (`%LOCALAPPDATA%\Programs\RSCode\rscode.exe`), System installs (`Program Files\RSCode\rscode.exe`), Scoop, `PATH`, and Insiders builds.
  - **macOS**: `/Applications/RSCode.app`, `~/Applications/RSCode.app`, `PATH`, and Insiders builds.
  - **Linux**: `/usr/bin/rscode`, `/usr/local/bin/rscode`, `/usr/share/rscode/rscode`, `/opt/rscode/rscode`, `/snap/bin/rscode`, `~/.local/bin/rscode`, `PATH`, and Insiders builds.
  - Also supports manually browsing to any custom `rscode` / `rscode.exe` / `RSCode.app` installation.
- **Full `.sln` & `.csproj` Project Generation**:
  - Generates Unity-compatible `.sln` and `.csproj` files with `{E097FAD1-6243-4DAD-9C02-E9B9EFC3FFC1}` project type GUIDs for the official **Unity** (`visualstudiotoolsforunity.vstuc`), **C#** (`ms-dotnettools.csharp`), and **C# Dev Kit** (`ms-dotnettools.csdevkit`) extensions.
  - Supports Roslyn analyzers / source generators, `.rsp` response files, unsafe blocks, language version, defines, shaders/UXML/USS assets, and configurable package `.csproj` generation flags in **Preferences → External Tools**.
- **Automatic `.vscode` Workspace Setup** (non-destructive — never overwrites existing files):
  - `.vscode/settings.json`: Configures clean Unity `files.exclude` rules and sets `dotnet.defaultSolution` to your Unity `.sln`.
  - `.vscode/extensions.json`: Recommends the Unity, C# Dev Kit, C#, and .NET Install Tool extensions.
  - `.vscode/launch.json`: Adds an **Attach to Unity** (`vstuc`) debug configuration.
- **Direct File & Line Navigation**: Double-clicking a script or console error in Unity opens RSCode at the exact file, line, and column (`-g`).

## Installation

### Via Unity Package Manager (Git URL)

1. Open your Unity project.
2. Go to **Window → Package Manager**.
3. Click the **+** button in the top-left corner and choose **Add package from git URL...**
4. Enter:
   ```
   https://github.com/monsef64/Unity-RSCode-Support.git
   ```
5. Click **Add**.

## Setup

1. In Unity, open **Edit → Preferences → External Tools** (macOS: **Unity → Settings → External Tools**).
2. Set **External Script Editor** to **RSCode** (or browse to your RSCode executable if installed in a custom location).
3. Click **Regenerate project files**.
4. In RSCode, install the **.NET Install Tool**, **C#**, **C# Dev Kit**, and **Unity** extensions.

## Requirements

- Unity `2020.3` or newer
- [RSCode](https://github.com/rokartur/rscode)
