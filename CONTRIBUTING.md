# Contribuire / Contributing

*[English below](#english).*

Chiunque può contribuire a Slitta di Luca. Le regole sono poche.

## Come

1. **Solo pull request.** Nessuna modifica va direttamente sul ramo principale (`main`): fai un fork (o un ramo), lavora
   lì e apri una pull request verso `main`. Ogni pull request viene letta prima di essere unita.
2. **Una cosa per pull request.** Una correzione o una funzione per volta: è più facile da leggere e da provare.
3. **Per le idee grandi apri prima una issue**, così se ne parla prima di scrivere il codice.
4. **Descrivi cosa cambia e come l'hai provato in gioco**: versione del gioco, partita nuova o salvataggio esistente,
   cosa hai visto. Se l'hai solo compilato senza provarlo, scrivilo.

## Le regole della mod

- **Niente facilitazioni.** Niente menu, tasti funzione, comandi esterni o oggetti regalati: tutto si guadagna in partita.
- **Niente dipendenze da DLC** per le funzioni nuove (oggetti, suoni, scene). L'unica eccezione è il posto del taccuino.
- **Due lingue.** Ogni testo che il giocatore legge passa da `Lang.T("italiano", "English")`.
- **Nessuna modifica ai salvataggi del gioco.** Lo stato della mod sta in `UserData\SlittaDiLuca\salvataggi\<partita>\`
  (vedi `Slot.cs`).
- **Le pagine del taccuino sono disegni.** Le sorgenti sono in `pagine/sorgenti/*.dc.html`; le traduzioni inglesi in
  `pagine.py`. Dopo una modifica esegui `python pagine.py` (serve Chrome o Edge) e includi i PNG rigenerati.
- Niente file personali, percorsi del tuo computer o file presi dal gioco oltre a quelli già in `dist/`.

## Compilare e provare

- .NET SDK 6 o più recente, The Long Dark con MelonLoader 0.7.x già avviato una volta (crea
  `MelonLoader\Il2CppAssemblies\`).
- `dotnet build -c Release -o out -p:GameDir="<cartella del gioco>"` dà `out\SlittaDiLuca.dll`.
- Copiala in `<cartella del gioco>\Mods\` a gioco chiuso e guarda `MelonLoader\Latest.log`: le righe `[SlittaDiLuca]`
  dicono cosa ha fatto la mod, e non devono comparire `[ERROR]`.
- Se cambi la DLL o le pagine, aggiorna anche `dist/SlittaDiLuca/` (`pacchetto.py` lo fa sul computer dell'autore;
  altrimenti copia a mano la DLL e i PNG nei loro posti dentro `dist/`).

---

## English

Anyone can contribute to Luca's Sled. There are few rules.

### How

1. **Pull requests only.** Nothing goes straight to the main branch (`main`): fork the repository (or make a branch),
   work there and open a pull request against `main`. Every pull request is read before it is merged.
2. **One thing per pull request**: one fix or one feature at a time.
3. **For big ideas, open an issue first**, so it is discussed before the code is written.
4. **Say what changes and how you tested it in the game**: game version, new game or existing save, what you saw. If
   you only built it without trying it, say so.

### The mod's rules

- **No shortcuts.** No menus, function keys, external commands or free items: everything is earned in play.
- **No DLC dependencies** for new features (items, sounds, scenes). The only exception is where the notebook lies.
- **Two languages.** Every text the player reads goes through `Lang.T("italiano", "English")`.
- **Never edit the game's save files.** The mod's state lives in `UserData\SlittaDiLuca\salvataggi\<save>\` (see `Slot.cs`).
- **The notebook pages are drawings.** Sources in `pagine/sorgenti/*.dc.html`, English translations in `pagine.py`.
  After a change run `python pagine.py` (needs Chrome or Edge) and include the regenerated PNGs.
- No personal files, paths of your computer, or game files beyond those already in `dist/`.

### Build and test

- .NET SDK 6 or newer, The Long Dark with MelonLoader 0.7.x started once (it creates `MelonLoader\Il2CppAssemblies\`).
- `dotnet build -c Release -o out -p:GameDir="<game folder>"` gives `out\SlittaDiLuca.dll`.
- Copy it into `<game folder>\Mods\` with the game closed and read `MelonLoader\Latest.log`: the `[SlittaDiLuca]` lines
  say what the mod did, and there must be no `[ERROR]`.
- If you change the DLL or the pages, update `dist/SlittaDiLuca/` too (`pacchetto.py` does it on the author's computer;
  otherwise copy the DLL and the PNGs into their places in `dist/` by hand).
