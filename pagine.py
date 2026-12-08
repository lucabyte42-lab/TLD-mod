"""Draws the pages of Luca's notebook as pictures for the game: pagine/png/<it|en>/pagina-<n>.png.

The pages are designed in the canvas "Taccuino di Luca - pagine disegnate" (Italian); their sources are copied in
pagine/sorgenti/. This script turns each one into a plain HTML page, writes the English one with the table below, and
photographs both with Chrome without a window. The handwriting font (Caveat, SIL Open Font License) is in pagine/, so
the pictures come out the same on any computer and offline.

    ..\\..\\.venv\\Scripts\\python -I pagine.py
"""
import os
import re
import shutil
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "pagine", "sorgenti")
OUT = os.path.join(HERE, "pagine", "png")
FONT = os.path.join(HERE, "pagine", "Caveat-latin.woff2")
W, H, SCALE = 860, 1080, 1.5
PAGES = ["Main", "Freccia", "Rampino", "Fischi"]          # page 1..4
CHROME = [r"C:\Program Files\Google\Chrome\Application\chrome.exe",
          r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"]

COMMON = [
    (">Taccuino di Luca</h1>", ">Luca's Notebook</h1>"),
    (">Serve</span>", ">You need</span>"),
    (">Spazio</b> pagina successiva", ">Space</b> next page"),
    (">Spazio</b> chiudi il taccuino", ">Space</b> close the notebook"),
    (">Esc</b> chiudi", ">Esc</b> close"),
]

EN = {
    "Main": [
        ('Se stai leggendo, sono passato di qui prima di te. Ho passato qualche inverno in questa officina, a lavorare e ad aspettare. Poi ho trovato il modo di andarmene: con una slitta. Ti lascio il progetto, magari serve anche a te. Il freddo non si batte, ma si può smettere di camminarci dentro a piedi.',
         'If you are reading this, I came through here before you. I spent a few winters in this workshop, working and waiting. Then I found a way out: a sled. I am leaving you the plans, they may be of use to you too. You cannot beat the cold, but you can stop walking through it.'),
        (">LA SLITTA.</b>", ">THE SLED.</b>"),
        ("Si guida in piedi. Un motore Stirling: una fiamma scalda il cilindro, il volano gira, la cinghia trascina i pattini. "
         "Dieci ore di lavoro, e all'aperto: da nessuna porta passerebbe, e nessun banco è abbastanza grande. Me ne sono accorto tardi. "
         "Si accende con un fiammifero, beve olio per lanterne, e scalda chi le sta vicino.",
         "You ride it standing. A Stirling engine: a flame heats the cylinder, the flywheel turns, the belt drives the runners. "
         "Ten hours of work, and outdoors: it would fit through no door, and no workbench is big enough. I learned that too late. "
         "Light it with a match, feed it lantern fuel, and it keeps whoever stands by it warm."),
        (">manubrio</text>", ">handlebar</text>"),
        (">tanica = serbatoio</text>", ">jerry can = tank</text>"),
        (">cilindro</text>", ">cylinder</text>"),
        (">volano</text>", ">flywheel</text>"),
        (">avanti</text>", ">forward</text>"),
        (">corda =</text>", ">rope =</text>"),
        (">cinghia</text>", ">belt</text>"),
        (">lanterna antivento = bruciatore</text>", ">storm lantern = burner</text>"),
        (">pianale: assi</text>", ">deck: boards</text>"),
        ('<text x="494" y="352">pattini e telaio: ferraglia</text>', '<text x="476" y="352">runners, frame: scrap metal</text>'),
        (">cuoio</text>", ">leather</text>"),
        ("☐ 10 × Legna di recupero", "☐ 10 × Reclaimed Wood"),
        ("☐ 1 × Lanterna antivento", "☐ 1 × Storm Lantern"),
        ("☐ 12 × Ferraglia", "☐ 12 × Scrap Metal"),
        ("☐ 1 × Tanica", "☐ 1 × Jerry Can"),
        ("☐ 1 × Corda da alpinismo", "☐ 1 × Mountaineering Rope"),
        ("☐ 2 × Cuoio seccato", "☐ 2 × Cured Leather"),
        ("Attrezzi semplici o di qualità · 10 ore · solo all'aperto, mai al banco",
         "Simple or Quality Tools · 10 hours · outdoors only, never at a workbench"),
    ],
    "Freccia": [
        (">LA FRECCIA ESPLOSIVA.</b>", ">THE EXPLOSIVE ARROW.</b>"),
        ("Una freccia semplice e un bengala. Svuota il bengala, mettici venticinque grammi di polvere da sparo e rimetti la testa del bengala, "
         "poi legalo sotto la punta con una striscia di panno. Quando la freccia cade, la testa del bengala fa da innesco. "
         "Scoppia dove tocca. Non avvicinarti a ciò che hai colpito per vedere se è morto: lo è.",
         "A simple arrow and a flare. Empty the flare, put twenty-five grams of gunpowder in it and put the head of the flare back on, "
         "then tie it under the point with a strip of cloth. When the arrow comes down, the head of the flare is the primer. "
         "It goes off where it hits. Do not walk up to what you hit to see if it is dead: it is."),
        (">punta</text>", ">point</text>"),
        (">bengala, sotto la punta</text>", ">flare, under the point</text>"),
        (">panno: due giri stretti</text>", ">cloth: two tight turns</text>"),
        (">impennaggio</text>", ">fletching</text>"),
        (">la legatura, da vicino</text>", ">the lashing, up close</text>"),
        (">scoppia dove tocca</text>", ">goes off where it hits</text>"),
        (">dentro: 25 g di polvere</text>", ">inside: 25 g of powder</text>"),
        (">testa = innesco</text>", ">head = primer</text>"),
        ("Si tira con l'arco come una freccia qualunque. Nello zaino, accanto alle frecce semplici, vedi quante sono pronte a scoppiare.",
         "Shoot it with the bow like any other arrow. In the backpack, next to the simple arrows, you can see how many are ready to go off."),
        ("☐ 1 × Freccia semplice", "☐ 1 × Simple Arrow"),
        ("☐ 1 × Bengala", "☐ 1 × Flare"),
        ("☐ 1 × Panno", "☐ 1 × Cloth"),
        ("☐ 25 g di Polvere da sparo", "☐ 25 g of Gunpowder"),
        ("Ovunque · 20 minuti", "Anywhere · 20 minutes"),
    ],
    "Rampino": [
        (">IL RAMPINO.</b>", ">THE GRAPPLE.</b>"),
        ("Non si costruisce: basta avere nello zaino un piede di porco e una corda da alpinismo. "
         "Usa il piede di porco: leghi la corda al centro e il rampino è già in mano. "
         "Si lancia in alto, sul bordo di una parete, e la corda resta lì finché non torni a riprenderla. "
         "Puntato in basso, oltre un ciglio, cala la corda per scendere.",
         "Nothing to build: all you need in your backpack is a prybar and a mountaineering rope. "
         "Use the prybar: you tie the rope to its middle and the grapple is already in your hand. "
         "Throw it high, at the edge of a wall, and the rope stays there until you come back for it. "
         "Aimed low, past a ledge, it lets the rope down so you can climb down."),
        (">piede di porco</text>", ">prybar</text>"),
        (">corda legata</text>", ">rope tied</text>"),
        (">al centro</text>", ">at the middle</text>"),
        (">corda da alpinismo</text>", ">mountaineering rope</text>"),
        (">in alto, sul bordo: si sale</text>", ">high, on the edge: climb up</text>"),
        (">oltre un ciglio: si scende</text>", ">past a ledge: climb down</text>"),
        ("☐ 1 × Piede di porco", "☐ 1 × Prybar"),
        ("☐ 1 × Corda da alpinismo", "☐ 1 × Mountaineering Rope"),
        ("Non si costruisce · dallo zaino: Usa sul piede di porco", "Nothing to build · from the backpack: Use on the prybar"),
    ],
    "Fischi": [
        ("IL CANE E IL GUFO.</b> In questa valle non ero solo. C'è un cane robot, e c'è un gufo cibernetico. Da dove vengano, o da quale tempo, non lo so spiegare. So solo che da quando li ho trovati ho imparato a stare con loro: riconoscono il fischio di un bossolo vuoto, e gli ho insegnato a venire quando soffio in questi due. Si soffia di traverso sulla bocca del bossolo.",
         'THE DOG AND THE OWL.</b> I was not alone in this valley. There is a robot dog, and there is a cybernetic owl. Where they come from, or from what time, I cannot explain. All I know is that since I found them I have learned to get along with them: they know the whistle of a spent casing, and I taught them to come when I blow into these two. You blow across the mouth of the casing.'),
        (">bossolo di fucile</text>", ">rifle casing</text>"),
        (">il cane arriva</text>", ">the dog comes</text>"),
        (">il cane se ne va</text>", ">the dog leaves</text>"),
        (">bossolo di revolver</text>", ">revolver casing</text>"),
        (">il gufo</text>", ">the owl</text>"),
        ('Il cane ha un fucile sulla schiena e spara agli animali che si avvicinano, ma solo se ha le cartucce: puntalo e tieni premuto, e le cartucce da fucile passano dal tuo zaino a lui.',
         'The dog carries a rifle on its back and shoots the animals that come close, but only if it has cartridges: point at it and hold, and the rifle cartridges go from your backpack into it.'),
        ("Il gufo si posa davanti a te. Punta la sua testa e tieni premuto, e vedrai con i suoi occhi; punta il corpo e tieni premuto, e se ne va.",
         "The owl lands in front of you. Point at its head and hold, and you will see through its eyes; point at its body and hold, and it flies away."),
        ("☐ 1 × Bossolo di fucile", "☐ 1 × Rifle Shell Casing"),
        ("☐ 1 × Bossolo di revolver", "☐ 1 × Revolver Shell Casing"),
        ("Nient'altro · il bossolo non si consuma", "Nothing else · the casing is not used up"),
        ("Lo avresti potuto fare dal primo giorno. Nessuno te l'aveva detto, tutto qui.",
         "You could have done it from day one. Nobody told you, that's all."),
    ],
}


def plain(dc, lang):
    """The artboard as a plain page: its root element, the handwriting font from disk, nothing of the canvas runtime."""
    body = dc.split("</helmet>", 1)[1].split("</x-dc>", 1)[0].strip()
    font = "file:///" + FONT.replace("\\", "/")
    return ('<!doctype html><html lang="%s"><head><meta charset="utf-8"><style>'
            "@font-face{font-family:'Caveat';src:url('%s') format('woff2');font-weight:400 700}"
            "body{margin:0}</style></head><body>%s</body></html>" % (lang, font, body))


def translate(html, name):
    for a, b in COMMON + EN[name]:
        if a in html:
            html = html.replace(a, b)
        elif (a, b) not in COMMON:
            sys.exit("pagina %s: testo non trovato, aggiorna la tabella inglese: %r" % (name, a[:80]))
    return html


def shoot(chrome, html_path, png_path):
    if os.path.exists(png_path):
        os.remove(png_path)
    subprocess.run([chrome, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--allow-file-access-from-files",
                    "--force-device-scale-factor=%s" % SCALE, "--window-size=%d,%d" % (W, H),
                    "--virtual-time-budget=4000", "--screenshot=" + png_path, "file:///" + html_path.replace("\\", "/")],
                   check=True, capture_output=True, timeout=120)
    if not os.path.exists(png_path):
        sys.exit("Chrome non ha scritto " + png_path)


def main():
    chrome = next((c for c in CHROME if os.path.exists(c)), None)
    if not chrome:
        sys.exit("serve Chrome o Edge")
    tmp = tempfile.mkdtemp(prefix="taccuino-")
    try:
        for lang in ("it", "en"):
            os.makedirs(os.path.join(OUT, lang), exist_ok=True)
            for n, name in enumerate(PAGES, 1):
                dc = open(os.path.join(SRC, name + ".dc.html"), encoding="utf-8").read().replace("\r\n", "\n")
                html = plain(dc, lang)
                if lang == "en":
                    html = translate(html, name)
                left = re.findall(r">[^<>]*\b(il|la|di|che|non|una)\b[^<>]*<", html) if lang == "en" else []
                if left:
                    print("attenzione, forse ancora in italiano (%s):" % name, left[:3])
                hp = os.path.join(tmp, "%s-%d.html" % (lang, n))
                open(hp, "w", encoding="utf-8").write(html)
                png = os.path.join(OUT, lang, "pagina-%d.png" % n)
                shoot(chrome, hp, png)
                print("scritta", os.path.relpath(png, HERE))
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


if __name__ == "__main__":
    main()
