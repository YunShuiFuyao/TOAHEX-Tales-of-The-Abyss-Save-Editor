# TOAHEX

English / [简体中文](README-zh-Hans.md)

![License](https://img.shields.io/badge/License-GPLv3-blue.svg) ![.NET](https://img.shields.io/badge/.NET-Framework%204.8-512bd4.svg) ![Platform](https://img.shields.io/badge/Platform-Windows-informational.svg) ![Version](https://img.shields.io/badge/Version-v1.2.1-brightgreen.svg)

![Software](TOAHEX/Icon/File.ico) 

**TOAHEX** — Tales of the Abyss Save Editor, programmed in [C#](https://en.wikipedia.org/wiki/C_Sharp_%28programming_language%29).
Parts of this program were written with AI assistance, primarily as a save editor for 3DS *Tales of the Abyss* (Tales of the Abyss). It supports the Japanese, European, English, and Yi Shan He manually refined Chinese localizations（翌山河汉化组）; Others'translations used AI are not supported.Our game translation is done entirely by humans, not AI.Although AI was used to analyze the game executable's save read/write functions, the editor's formulas were cross-checked against hundreds of saves and verified in-game, so most edits are validated as safe. Remaster support is planned.

PS2 save support is still experimental — a few areas have not been re-verified, though in theory it is nearly as compatible as 3DS. PS2 ↔ 3DS migration is largely complete (~99.98%); the remaining 0.02% consists of 3DS-only flags, and custom key bindings / settings are reset to 3DS template values.

TOAHEX expects save files that are not encrypted with console-specific keys. Use a savedata manager such as [Checkpoint](https://github.com/FlagBrew/Checkpoint) or [JKSM](https://github.com/J-D-K/JKSM) to import and export saves from your console.

The interface is available in **中文 / English / 日本語** and can be switched at runtime.

## Supported Save Types

| File | Size | Description |
| --- | --- | --- |
| `TOA_XXX` | 49,120 bytes | Main save data |
| `TOASYS` | 1,860 bytes | System save data |

## Features

* **Global** — Gald, play time, encounters, Grade, difficulty, party & leader, unlocks, casino chips, and one-click presets.
* **Characters** — level / EXP, stats, equipment & Capacity Core, artes, AD skills, titles, cooking, and FS Chamber.
* **Items & Shops** — all items with category filters, Grade Shop, Dean's Shop, and quick "max all" actions.
* **Progress** — main story and side-quest jumps, custom jumps, and Mieu ability toggles.
* **System & Conversion** — TOASYS editing, bidirectional 3DS ↔ PS2 conversion, checksum validation, automatic `.bak` backups, drag & drop, and `Ctrl+O` / `Ctrl+S` shortcuts.

## Screenshots

| Main Window | Character |
| :---: | :---: |
| ![Main Window](images/en-main.png) | ![Character](images/en-character.png) |

| Bag | Progress |
| :---: | :---: |
| ![Bag](images/en-bag.png) | ![Progress](images/en-progress.png) |

## Usage

1. Launch TOAHEX.
2. Open a save via `File → Open`, drag & drop, or `Ctrl+O`.
3. Select a `TOA_XXX` or `TOASYS` save and edit as needed.
4. Save via `File → Save` or `Ctrl+S`.

> ⚠️ **Note:** Always back up your original save before editing. Although a `.bak` backup is created automatically on save, keeping a manual copy is strongly recommended. This program is currently in **Release Preview** — please back up your saves to avoid data corruption.

## Building

TOAHEX is a Windows Forms application targeting **.NET Framework 4.8**. Open `TOAHEX/TOAHEX.csproj` in Visual Studio, or build from the command line:

```sh
dotnet build TOAHEX/TOAHEX.csproj -c Release
```

The build copies `Dictory/*.txt` language dictionaries next to the executable.

## Game Mechanic Limitations

* Luck is re-rolled by a random factor before battle, so the stored value can differ from the in-game value.
* Duplicate characters in the party cannot start battles; EP039 cannot use Asch as leader due to its story-specific script.
* Some obsolete story jumps may corrupt the save or cause camera issues.
* Character stats are recalculated before/after battle and when changing equipment.
* Rare items are hard-capped at 1; other items have their own caps. Cheat devices that exceed those caps merely wrap around.
* Certain pre-boss locks may prevent edits from taking effect (e.g. Luke's hair may be controlled by more than one variable — unconfirmed).

## License

This project is distributed under the **GNU General Public License v3.0** (GPL-3.0). See [LICENSE](LICENSE) in the repository root for the full terms.

### Usage and Distribution Requirements

* You may freely use, modify, and distribute this program, but **any derivative work (including modified versions) must be released under the same GPL-3.0 license** if published or distributed, and may not be closed-sourced or released under an incompatible license.
* When distributing this program or derivative works, you must retain the full copyright notice, license text, and disclaimer.
* Distribution is **without any warranty**; to the maximum extent permitted by law, the author is not liable for any direct or indirect damages arising from the use of this software.

### Third-Party Data and Disclaimer

This tool is **intended solely for save structure research and personal study; commercial use or any illegal use that infringes the original game's copyright is prohibited**. Users assume any legal risk arising from its use.

### Warranty Disclaimer

This software is provided "as is", without any express or implied warranty, including but not limited to merchantability, fitness for a particular purpose, and non-infringement. In no event shall the author or copyright holders be liable for any claim, damages, or other liability, whether in an action of contract, tort, or otherwise, arising from, out of, or in connection with the software or the use or other dealings in the software.

If you like this project, you can [buy me a coffee](https://ifdian.net/a/YunShuifuyao) — 如果你喜欢这个项目，欢迎请我喝杯咖啡：https://ifdian.net/a/YunShuifuyao
