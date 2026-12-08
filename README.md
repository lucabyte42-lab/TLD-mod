# Luca's Sled (Slitta di Luca)

![A survivor warming his hands by a campfire under the northern lights, with the robot dog, the sled and the cybernetic owl perched on its handlebar](docs/img/copertina.jpg)

A mod for **The Long Dark** (Steam, Windows, MelonLoader 0.7.x) with no menus or shortcuts: everything is found and
built in the game, starting from the notebook Luca left in a workshop before he rode away on his sled.

---

## What you can make

### Luca's Sled

<img src="docs/img/slitta.png" alt="The sled: a deck of boards on runners, a handlebar, a Stirling engine with flywheel and belt, a lantern as the burner" width="520">

You ride it standing. A small Stirling engine burns lantern fuel: a flame heats the cylinder, the flywheel turns, the
belt drives the runners. Parked and lit, it keeps whoever stands by it warm. The tank holds 5 litres; the fuel left in
the jerry can and the lantern you build it from goes straight into the tank.

| You need | |
|---|---|
| 10 × Reclaimed Wood | 1 × Storm Lantern |
| 12 × Scrap Metal | 1 × Jerry Can |
| 1 × Mountaineering Rope | 2 × Cured Leather |

Simple or Quality Tools · 10 hours of work · **outdoors only, never at a workbench** · one sled per game.

### Explosive Arrow

<img src="docs/img/freccia-disegno-en.png" alt="Hand drawing of the explosive arrow: a flare tied with cloth under the point of a simple arrow" width="520">

Empty a flare, fill it with 25 g of gunpowder, put the head of the flare back on and tie it with cloth under the point
of a simple arrow. Shoot it with the bow: when it comes down, the head of the flare is the primer and it goes off where
it hits.

You need: 1 × Simple Arrow, 1 × Flare, 1 × Cloth, 25 g of Gunpowder · anywhere · 20 minutes.

### Grapple

<img src="docs/img/rampino-disegno-en.png" alt="Hand drawing of the grapple: a prybar with a mountaineering rope tied at its middle" width="520">

Nothing to build. With a prybar and a mountaineering rope in your backpack, press **Use** on the prybar: the rope is
tied at its middle and the grapple is in your hand. Throw it high onto the edge of a wall and the rope stays there until
you come back for it; aim it low past a ledge and it lets the rope down so you can climb down. Unhooking it puts the
prybar and the rope back in your backpack.

### The robot dog and the cybernetic owl

<img src="docs/img/cane.png" alt="The robot dog: a wedge-shaped body of riveted plates on four folded legs" width="300">
<img src="docs/img/gufo.jpg" alt="In-game screenshot of the cybernetic owl standing on the snow: brown feathers, a riveted steel plate on its chest and a red camera eye" width="300">
<img src="docs/img/fischi-disegno-en.png" alt="Hand drawing of the whistles: a rifle casing for the dog, a revolver casing for the owl" width="520">

A robot dog and a cybernetic owl live in the valley, and they know the whistle of a spent casing. It works from day
one, even before you find the notebook:

- **rifle casing**, one long note: the dog comes; three short notes: it leaves. It carries a rifle on its back and
  shoots the animals that come close, but only if it has cartridges: point at it and hold to move the rifle cartridges
  from your backpack into it (it holds 40);
- **revolver casing**, two short notes: the owl lands in front of you. Point at its head and hold to see through its
  eyes; point at its body and hold, and it flies away.

## Luca's notebook

The sled and arrow recipes are learned by reading Luca's notebook. It lies in the **helicopter workshop of the Forsaken
Airfield** (the open hangar with the helicopter, *Tales from the Far Territory* DLC), **on the middle shelf of a
small metal rack, under a radio**. Point at it and hold to read it: Space turns the page, Esc closes it. It stays where it is
and can be read again.

<img src="docs/img/taccuino-en-1.jpg" alt="Notebook page 1: the sled" width="200"> <img src="docs/img/taccuino-en-2.jpg" alt="Notebook page 2: the explosive arrow" width="200"> <img src="docs/img/taccuino-en-3.jpg" alt="Notebook page 3: the grapple" width="200"> <img src="docs/img/taccuino-en-4.jpg" alt="Notebook page 4: the dog and the owl" width="200">

Without that DLC the mod loads and the dog, the owl and the grapple work, but the notebook cannot be reached; nothing
else needs a DLC. In-game texts follow the game language: Italian if the game is in Italian, English otherwise.

## Install

- **With an AI agent** (Claude Code or similar): open this folder with the agent and ask it to install the mod. Its
  instructions are in [AGENTS.md](AGENTS.md).
- **By hand**: [dist/SlittaDiLuca/README.txt](dist/SlittaDiLuca/README.txt) (an Italian version is in
  [LEGGIMI.txt](dist/SlittaDiLuca/LEGGIMI.txt)).

Your saves are safe: the mod never changes the game's save files. What it needs to remember (your sled, the dog's
cartridges, whether you have read the notebook) it keeps in its own folder, `UserData\SlittaDiLuca\salvataggi\`,
with one subfolder per save. Uninstalling the mod leaves your saves working.

## Contributing

Anyone can contribute, **through pull requests only**: nothing goes directly onto the main branch. Before you start,
read [CONTRIBUTING.md](CONTRIBUTING.md): it explains how to build and test the mod and the rules it follows (no menus
or shortcuts, no DLC dependencies, in-game texts in Italian and English).

---

*The Long Dark is a game by Hinterland Studio. This is an unofficial mod, not affiliated with Hinterland.*
