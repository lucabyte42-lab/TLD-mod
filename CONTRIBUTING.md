# Contributing

Anyone can contribute to Luca's Sled. There are few rules.

## How

1. **Pull requests only.** Nothing goes straight onto the main branch (`main`): fork the repository (or make a branch),
   work there and open a pull request against `main`. Every pull request is read before it is merged.
2. **One thing per pull request**: one fix or one feature at a time. It is easier to read and to test.
3. **For big ideas, open an issue first**, so they are discussed before the code is written.
4. **Say what changes and how you tested it in the game**: game version, new game or existing save, what you saw. If
   you only built it without trying it in the game, say so.

## The mod's rules

- **No shortcuts.** No menus, function keys, external commands or free items: everything is earned in play.
- **No DLC dependencies** for new features (items, sounds, scenes). The only exception is where the notebook lies.
- **Two languages in the game.** Every text the player reads goes through `Lang.T("italiano", "English")`, so the mod
  follows the game language.
- **Never edit the game's save files.** The mod's state lives in `UserData\SlittaDiLuca\salvataggi\<save>\` (see
  `Slot.cs`).
- **The notebook pages are drawings.** Their sources are in `pagine/sorgenti/*.dc.html`, the English translations in
  `pagine.py`. After a change, run `python pagine.py` (it needs Chrome or Edge) and include the regenerated PNGs.
- No personal files, no paths of your computer, and no game files beyond those already in `dist/`.

## Build and test

- .NET SDK 6 or newer, and The Long Dark with MelonLoader 0.7.x started at least once (it creates
  `MelonLoader\Il2CppAssemblies\`).
- `dotnet build -c Release -o out -p:GameDir="<game folder>"` gives `out\SlittaDiLuca.dll`.
- Copy it into `<game folder>\Mods\` with the game closed, play, and read `MelonLoader\Latest.log`: the
  `[SlittaDiLuca]` lines say what the mod did, and there must be no `[ERROR]`.
- If you change the DLL or the pages, update `dist/SlittaDiLuca/` too (`pacchetto.py` does it on the author's computer;
  otherwise copy the DLL and the PNGs into their places in `dist/` by hand).
