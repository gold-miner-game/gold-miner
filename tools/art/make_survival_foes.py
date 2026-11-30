"""Survival's new enemies (PaperSurvivalFoes): cut the three Meshy 2x2 sheets into sprites.

Sources (docs/images/roam-enemies/, Meshy image-to-image in the brawler's felt style):
    launcher_sheet_lanky.png  walk, aim (top row)        -> Art/Enemies/Launcher_{Walk,Aim}
    launcher_fire_hit_lanky.png  fire, hit (left, right) -> Art/Enemies/Launcher_{Fire,Hit}
        (the sheet's own bottom row drew the cat chubbier; repainted from the top row, then every pose is
        scaled to the same figure height, as the two paintings were drawn at different sizes)
    builder_sheet_calico.png  walk, windup, slam, hit    -> Art/Enemies/Builder_{Walk,Windup,Slam,Hit}
    (Each enemy has its own body so they read apart from each other and from the stocky charcoal
    brawler: the Launcher a tall, lanky grey tabby; the Builder a short, round, ball-shaped calico.
    launcher_sheet.png / builder_sheet.png are the first, rejected pass: the same stocky body twice.)
    missile_fx_sheet.png rocket, blast, smoke, target -> Art/Fx/{Rocket,Blast,Smoke,Target}
Enemy poses share one scale per sheet (the largest pose fills the canvas), so a pose change never
resizes the cat; each sits on its own outline's centre, 480 px at 256 px per unit like the brawler.
FX pieces are trimmed and centred on their own, 256 px. The target ring's centre is cleared (the
painting left a dark blob in the hole).
Usage: python tools/art/make_survival_foes.py   (from the repo root)
"""
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "docs/images/roam-enemies"
ART = ROOT / "Assets/Resources/Art"
QUAD = ["TL", "TR", "BL", "BR"]


def load(name):
    im = Image.open(SRC / name).convert("RGBA")
    im.putalpha(im.split()[3].point(lambda v: 0 if v < 32 else v))
    return im


def quads(im):
    w, h = im.size
    boxes = [(0, 0, w // 2, h // 2), (w // 2, 0, w, h // 2), (0, h // 2, w // 2, h), (w // 2, h // 2, w, h)]
    out = []
    for b in boxes:
        q = im.crop(b)
        out.append(q.crop(q.getbbox()))
    return out


def pieces_by_part(im, owner, min_area=300):
    """Each painted piece (a connected shape) goes to the pose `owner(cx, cy)` names (0..3) by its centre,
    so effects that cross the sheet's centre lines stay whole; flecks under 300 px are dropped."""
    a = np.array(im)
    count, labels, stats, cents = cv2.connectedComponentsWithStats((a[..., 3] > 0).astype(np.uint8), connectivity=8)
    out = []
    for q in range(4):
        keep = np.zeros(labels.shape, bool)
        for i in range(1, count):
            if stats[i, cv2.CC_STAT_AREA] >= min_area and owner(*cents[i]) == q:
                keep |= labels == i
        b = a.copy()
        b[~keep, 3] = 0
        piece = Image.fromarray(b)
        out.append(piece.crop(piece.getbbox()))
    return out


def by_quadrant(cx, cy, w=1024, h=1024):
    return (1 if cx >= w / 2 else 0) + (2 if cy >= h / 2 else 0)


def launcher_owner(cx, cy):
    # bottom row: the fire pose's smoke and sparks reach past the middle; the dizzy pose owns only its own
    # body and the dropped tube lying low at the bottom
    if cy >= 470 and 300 <= cx < 690 and cy < 820:
        return 2
    return by_quadrant(cx, cy)


def enemy(sheet, names, size=480, owner=by_quadrant, pieces=None):
    pieces = pieces if pieces is not None else pieces_by_part(load(sheet), owner)
    side = max(max(p.width, p.height) for p in pieces) + 12
    for p, name in zip(pieces, names):
        box = Image.new("RGBA", (side, side))
        box.alpha_composite(p, ((side - p.width) // 2, (side - p.height) // 2))
        box.resize((size, size), Image.LANCZOS).save(ART / "Enemies" / f"{name}.png")


def launcher(names, size=480):
    """Walk and aim from the sheet's top row, fire and hit from the thin repaint, all at one figure height."""
    # no small loose bits in this row: anything under 2000 px is a stray smoke ball from the fire pose below
    top = pieces_by_part(load("launcher_sheet_lanky.png"), by_quadrant, min_area=2000)[:2]
    im = load("launcher_fire_hit_lanky.png")
    half = im.width // 2
    pair = pieces_by_part(im, lambda cx, cy: 0 if cx < half else 1)[:2]
    # one scale between the paintings, set by the two upright standing poses (walk, fire) by height; the
    # crouched aim and the staggering hit keep their natural size within their own painting
    k = top[0].height / pair[0].height
    pair = [p.resize((round(p.width * k), round(p.height * k)), Image.LANCZOS) for p in pair]
    pieces = top + pair
    enemy(None, names, size, pieces=pieces)


def fx(sheet, names, size=256):
    for p, name in zip(quads(load(sheet)), names):
        side = max(p.width, p.height) + 8
        box = Image.new("RGBA", (side, side))
        box.alpha_composite(p, ((side - p.width) // 2, (side - p.height) // 2))
        if name == "Target":   # clear the ring's hole: everything inside 55% of the radius
            a = np.array(box)
            yy, xx = np.mgrid[0:side, 0:side]
            r = np.hypot(xx - side / 2, yy - side / 2)
            a[r < side * 0.5 * 0.55, 3] = 0
            box = Image.fromarray(a)
        box.resize((size, size), Image.LANCZOS).save(ART / "Fx" / f"{name}.png")


def main():
    launcher(["Launcher_Walk", "Launcher_Aim", "Launcher_Fire", "Launcher_Hit"])
    enemy("builder_sheet_calico.png", ["Builder_Walk", "Builder_Windup", "Builder_Slam", "Builder_Hit"])
    fx("missile_fx_sheet.png", ["Rocket", "Blast", "Smoke", "Target"])
    print("done")


if __name__ == "__main__":
    main()
