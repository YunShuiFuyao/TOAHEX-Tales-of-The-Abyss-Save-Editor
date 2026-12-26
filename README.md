# TOAHEX

English / [简体中文](.github/README-zh-Hans.md)

![License](https://img.shields.io/badge/License-GPLv3-blue.svg) ![.NET](https://img.shields.io/badge/.NET-Framework%204.8-512bd4.svg) ![Platform](https://img.shields.io/badge/Platform-Windows-informational.svg) ![Version](https://img.shields.io/badge/Version-v1.2.1-brightgreen.svg)

**TOAHEX** — Tales of the Abyss Save Editor, programmed in [C#](https://en.wikipedia.org/wiki/C_Sharp_%28programming_language%29).

Supports 3DS saves (Japanese / English / European / Yi Shan He Chinese localization), with experimental PS2 save support and bidirectional 3DS ↔ PS2 conversion.

Supported files:

* `TOA_XXX` (49,120 bytes) — main save
* `TOASYS` (1,860 bytes) — system save

TOAHEX expects save files that are not encrypted with console-specific keys. Use a savedata manager such as [Checkpoint](https://github.com/FlagBrew/Checkpoint) or [JKSM](https://github.com/J-D-K/JKSM) to import and export saves from your console.

The interface is available in **中文 / English / 日本語** and can be switched at runtime.

## Features

* **Global** — Gald, play time, encounters, Grade, difficulty, party & leader, unlocks, casino chips, and one-click presets.
* **Characters** — level / EXP, stats, equipment & Capacity Core (響律符), artes, AD skills, titles, cooking, and FS Chamber.
* **Items & Shops** — all items with category filters, Grade Shop, Dean's Shop, and quick "max all" actions.
* **Progress** — main story and side-quest jumps, custom jumps, and Mieu ability toggles.
* **System & Conversion** — TOASYS editing, bidirectional 3DS ↔ PS2 conversion, checksum validation, automatic `.bak` backups, drag & drop, and `Ctrl+O` / `Ctrl+S` shortcuts.

## Screenshots

![Main Window](images/main.png)

| Character | Equipment | Bag |
| :---: | :---: | :---: |
| ![Character](images/character.png) | ![Equipment](images/equipment.png) | ![Bag](images/bag.png) |

| Progress | Grade Shop | FS Chamber |
| :---: | :---: | :---: |
| ![Progress](images/progress.png) | ![Grade Shop](images/shop.png) | ![FS Chamber](images/fs.png) |

### 3DS ↔ PS2 Conversion

![Save Conversion](images/convert.png)

## Usage

1. Launch TOAHEX and open a save via `File → Open`, drag & drop, or `Ctrl+O`.
2. Edit on the Global / Character / Bag / Progress / Shop tabs.
3. Save via `File → Save` or `Ctrl+S`; a `.bak` backup is created automatically.

> **Note:** Always keep an additional backup of your original save. PS2 support and some story jumps are still experimental.

## Building

TOAHEX is a Windows Forms application targeting **.NET Framework 4.8**. Open `TOAHEX/TOAHEX.csproj` in Visual Studio, or build from the command line:

```sh
dotnet build TOAHEX/TOAHEX.csproj -c Release
```

The build copies `Dictory/*.txt` language dictionaries next to the executable.

## Known Limitations

* Luck is re-rolled by a random factor at battle start, so the stored value can differ from the in-game value.
* Duplicate characters in the party cannot start battles; some obsolete story jumps may corrupt the save or camera.
* Certain pre-boss locks (e.g. Luke's hair) may ignore edits; rare items are capped at 1 by the game.

## License

Distributed under the [GNU General Public License v3.0](LICENSE). Derivative works must be released under the same license. Provided "as is", without warranty; intended for personal save research and study only, not for commercial use.

If you like this project, you can [buy me a coffee](https://ifdian.net/a/YunShuifuyao).
