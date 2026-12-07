"""Prepare the prototype art for Unity: webp cut-outs to png, place images cropped and shrunk, cards and portraits copied.

Usage: python tools/art/prepare_art.py <roguelike-cartes dir>
Writes Assets/Resources/Art/{cards,champions,enemies,places,ui}. Unity cannot read webp; the ASTC settings are applied by Assets/Editor/ArtImport.cs.
"""
import shutil
import sys
from pathlib import Path

from PIL import Image

SRC = Path(sys.argv[1] if len(sys.argv) > 1 else "../roguelike-cartes")
OUT = Path(__file__).resolve().parents[2] / "Assets" / "Resources" / "Art"
CHAMPIONS = ["rasp", "keena", "lathe", "bodge", "mend", "rally"]
DISTRICTS = ["faubourg", "usines", "coeur"]
KINDS = ["combat", "elite", "feu", "boutique", "evenement", "fond"]
BORDER = 0.02          # white frame of the three backgrounds, as a share of each side
STAGE_HEIGHT = 900     # champion cut-outs
DOOR_SIZE = (848, 1264)
BACKGROUND_SIZE = (720, 1280)


def fresh(path):
    if path.exists():
        shutil.rmtree(path)
    path.mkdir(parents=True)


def cards():
    out = OUT / "cards"
    fresh(out)
    for f in sorted((SRC / "proto/public/art/cards").glob("*.jpg")):
        shutil.copy(f, out / f.name)


def portraits():
    out = OUT / "enemies"
    fresh(out)
    for f in sorted((SRC / "proto/public/art").glob("*_zine_*.jpg")):
        shutil.copy(f, out / f.name)


def champions():
    out = OUT / "champions"
    fresh(out)
    for name in CHAMPIONS:
        im = Image.open(SRC / f"proto/public/art/{name}_stage.webp").convert("RGBA")
        width = round(im.width * STAGE_HEIGHT / im.height)
        im.resize((width, STAGE_HEIGHT), Image.LANCZOS).save(out / f"{name}.png", optimize=True)


def interface():
    out = OUT / "ui"
    fresh(out)
    for name in ("case_closed", "case_open", "case_burnt"):
        im = Image.open(SRC / f"proto/public/art/{name}.webp").convert("RGBA")
        im.thumbnail((320, 320), Image.LANCZOS)
        im.save(out / f"{name}.png", optimize=True)


def places():
    out = OUT / "places"
    fresh(out)
    for district in DISTRICTS:
        for kind in KINDS:
            im = Image.open(SRC / f"art/lieux/{district}-{kind}.png").convert("RGB")
            if kind == "fond":
                dx, dy = round(im.width * BORDER), round(im.height * BORDER)
                im = im.crop((dx, dy, im.width - dx, im.height - dy))
            size = BACKGROUND_SIZE if kind == "fond" else DOOR_SIZE
            im.resize(size, Image.LANCZOS).save(out / f"{district}-{kind}.jpg", quality=88, optimize=True)


for step in (cards, portraits, champions, interface, places):
    step()
total = sum(f.stat().st_size for f in OUT.rglob("*") if f.is_file())
print(f"{total / 1e6:.1f} MB in {OUT}")
