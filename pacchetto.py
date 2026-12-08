"""Build the files to install: dist/SlittaDiLuca/ (copied as they are into the game's folder; see AGENTS.md).

    ..\\..\\.venv\\Scripts\\python -I pacchetto.py          (after: dotnet build -c Release -o out)

Takes the mod's DLL, the sled's model (from the game's UserData\\SlittaDiLuca, made by mod\\kitbash\\esporta_slitta.py),
the sounds of sparks and blast (made by mod\\fischio\\*.py) the notebook's pages (made by pagine.py) and makes the three recipe icons.
"""
import os
import shutil
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(os.path.dirname(HERE))
GAME_USERDATA = r"G:\SteamLibrary\steamapps\common\TheLongDark\UserData"
DIST = os.path.join(HERE, "dist")
PKG = os.path.join(DIST, "SlittaDiLuca")
SOUNDS = ["scintille-1.wav", "scintille-2.wav", "scintille-3.wav", "fulmine.wav", "esplosione.wav"]


def icon_from(src, dst, box=None, size=256):
    im = Image.open(src).convert("RGBA")
    im = im.crop(box or im.getbbox())
    side = max(im.size)
    sq = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    sq.paste(im, ((side - im.width) // 2, (side - im.height) // 2), im)
    sq.resize((size, size), Image.LANCZOS).save(dst)


def main():
    dll = os.path.join(HERE, "out", "SlittaDiLuca.dll")
    if not os.path.isfile(dll):
        sys.exit("manca out\\SlittaDiLuca.dll: compila prima (dotnet build -c Release -o out)")
    if os.path.isdir(PKG):
        shutil.rmtree(PKG)
    mods = os.path.join(PKG, "Mods")
    ud = os.path.join(PKG, "UserData")
    kit = os.path.join(ud, "SlittaDiLuca")
    icons = os.path.join(kit, "icone")
    for d in (mods, icons):
        os.makedirs(d)
    shutil.copy2(dll, mods)

    # the sled's model and its textures
    src_kit = os.path.join(GAME_USERDATA, "SlittaDiLuca")
    n = 0
    for fn in os.listdir(src_kit):
        if fn == "slitta.bin" or fn.lower().endswith(".png") or fn == "materiale.txt":
            shutil.copy2(os.path.join(src_kit, fn), kit)
            n += 1
    if not os.path.isfile(os.path.join(kit, "slitta.bin")):
        sys.exit("manca slitta.bin in " + src_kit)

    # the notebook's pages, drawn by pagine.py
    for lang in ("it", "en"):
        src = os.path.join(HERE, "pagine", "png", lang)
        pages = sorted(f for f in os.listdir(src) if f.startswith("pagina-") and f.endswith(".png")) if os.path.isdir(src) else []
        if len(pages) != 4:
            sys.exit("mancano le pagine del taccuino (%s): lancia prima pagine.py" % lang)
        dst = os.path.join(kit, "taccuino", lang)
        os.makedirs(dst)
        for f in pages:
            shutil.copy2(os.path.join(src, f), dst)

    for fn in SOUNDS:
        p = os.path.join(GAME_USERDATA, fn)
        if os.path.isfile(p):
            shutil.copy2(p, ud)
        else:
            print("attenzione: manca il suono", fn)

    icon_from(os.path.join(PROJECT, "mod", "foto", "copertina", "slitta.png"), os.path.join(icons, "slitta.png"))
    icon_from(os.path.join(PROJECT, "icons", "ico_GearItem__Arrow.png"), os.path.join(icons, "freccia.png"))

    for doc in ("LEGGIMI.txt", "README.txt"):
        shutil.copy2(os.path.join(HERE, doc), PKG)
    print(f"pronto: {PKG} ({n} file del modello)")


if __name__ == "__main__":
    main()
