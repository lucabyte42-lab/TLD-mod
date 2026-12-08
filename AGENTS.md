# Installing "Slitta di Luca" for the user (instructions for an AI agent)

You are helping someone install **Slitta di Luca** (Luca's Sled), a MelonLoader mod for **The Long Dark** (Steam, Windows).
Talk to the user in their language. Everything below is about their computer: say what you are about to change and wait
for their OK before you download anything, write into the game folder or move a file out of it.

## What the mod is (so you can explain it)

- Adds nothing to menus and no keys: everything is earned in play. The player finds **Luca's notebook** in the game;
  reading it teaches two recipes (a sled you ride, an explosive arrow) and explains what works from day one: a grapple
  ("Use" on a prybar with a mountaineering rope in the backpack, nothing to build) and two whistles (a rifle casing
  calls a dog, a revolver casing calls an owl).
- The notebook lies in a place of the **Tales from the Far Territory** DLC. Without that DLC the mod loads and the
  whistles work, but the notebook cannot be reached. Everything else needs no DLC.
- Texts follow the game language: Italian if the game is in Italian, English otherwise.
- **Do not spoil**: do not tell the user where the notebook is or what it says unless they ask (README.md says it,
  for those who want to know). Finding it is part of the game.
- The mod never edits save files. It keeps its own state per save in `<game>\UserData\SlittaDiLuca\salvataggi\`.

## Requirements

- Windows, The Long Dark from **Steam** (app id `305620`), up to date.
- **MelonLoader 0.7.x** (built and tested with 0.7.3) installed in the game folder.

## Install

1. **Find the game folder** (`<game>` below): the folder that holds `tld.exe`.
   - Steam's own folder is in the registry, `HKCU\Software\Valve\Steam` value `SteamPath`.
   - `<SteamPath>\steamapps\libraryfolders.vdf` lists the libraries; the one whose `apps` contains `305620` holds the
     game in `<library>\steamapps\common\TheLongDark`.
   - Not found: ask the user (Steam: right click on The Long Dark > Manage > Browse local files).
2. **The game must be closed**: no `tld.exe` process. If it is running, ask the user to quit it and wait.
3. **MelonLoader**: installed if `<game>\version.dll` and `<game>\MelonLoader\net6\MelonLoader.dll` exist.
   - Missing: with the user's OK, download `MelonLoader.x64.zip` of the latest **0.7.x** release from the official page
     https://github.com/LavaGang/MelonLoader/releases and extract it into `<game>` (it adds `version.dll` and the
     `MelonLoader\` folder). Use no other source.
   - Tell the user that the first start with MelonLoader takes several minutes (it prepares the game's assemblies) and
     that a console window opens next to the game: both are normal.
   - Already there but 0.6 or older: tell the user; this mod needs 0.7.x.
4. **Conflicting mod**: if `<game>\Mods\TldExplorerLive.dll` exists, the two mods cannot run together. With the user's
   OK move it (do not delete it) to `<game>\Mods-disattivate\`.
5. **Copy the files** of this repository's `dist\SlittaDiLuca\` into `<game>`, merging folders and overwriting only
   these files:
   - `Mods\SlittaDiLuca.dll` → `<game>\Mods\`
   - `UserData\SlittaDiLuca\` (the sled's model `slitta.bin` and its pictures, `icone\`, `taccuino\it\`, `taccuino\en\`)
     → `<game>\UserData\SlittaDiLuca\`
   - `UserData\*.wav` (5 sounds) → `<game>\UserData\`
   Never delete or replace anything else in `<game>\UserData\`, above all `UserData\SlittaDiLuca\salvataggi\`.
   `LEGGIMI.txt` / `README.txt` are the same instructions for people: they need not be copied.
6. **Check the copy**: `<game>\Mods\SlittaDiLuca.dll` exists and has the same size as the repository's;
   `<game>\UserData\SlittaDiLuca\slitta.bin` and the 8 pictures `taccuino\it|en\pagina-1..4.png` exist.
7. **First start**: ask the user to start the game, load a save (or start a Survival game) and then quit. Read
   `<game>\MelonLoader\Latest.log`:
   - `[SlittaDiLuca] Slitta di Luca 1.0.0` near the start: the mod loaded.
   - after loading a save, two lines `ricetta registrata: ...`: the recipes are in the game.
   - lines with `[ERROR]` or `[WARNING]` under `[SlittaDiLuca]`: report them to the user as they are.

## Update

Game closed, then step 5 again (it overwrites the mod's files and keeps `salvataggi\`).

## Uninstall

Game closed, delete `<game>\Mods\SlittaDiLuca.dll`. The saves stay valid: the sled, the dog and the owl are simply
gone, explosive arrows are plain arrows, and a grapple left hanging on a wall is lost with its rope. Removing `<game>\UserData\SlittaDiLuca\`
and the 5 `.wav` files is optional: ask first, it also drops what the mod remembered of each save (other mods by the
same author may use the same sounds).

## Building from source (optional: `dist\SlittaDiLuca\Mods\SlittaDiLuca.dll` is already built)

- .NET SDK 6 or newer, and a game where MelonLoader has run once (it writes `<game>\MelonLoader\Il2CppAssemblies\`).
- `dotnet build -c Release -o out -p:GameDir="<game>"` in this folder gives `out\SlittaDiLuca.dll`.
- `pagine.py` redraws the notebook pages from `pagine\sorgenti\` (needs Chrome or Edge); `pacchetto.py` rebuilds
  `dist\` on the author's computer (it reads files that are not in this repository).
