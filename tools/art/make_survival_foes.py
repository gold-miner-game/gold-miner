"""Survival's new enemies (PaperSurvivalFoes): cut the three Meshy 2x2 sheets into sprites.

Sources (docs/images/roam-enemies/, Meshy image-to-image in the brawler's felt style):
    launcher_sheet_lanky.png  walk, aim (top row)        -> Art/Enemies/Launcher_{Walk,Aim}
    launcher_fire_hit_lanky.png  fire, hit (left, right) -> Art/Enemies/Launcher_{Fire,Hit}
        (the sheet's own bottom row drew the cat chubbier; repainted from the top row, then every pose is
        scaled to the same figure height, as the two paintings were drawn at different sizes)
    wizard/wizard_sheet_fixed.png  walk, cast, plant, hit -> Art/Enemies/Builder_{Walk,Windup,Slam,Hit}
        (wizard_sheet.png as painted, with the cast pose's staff turned into a flaming torch: she is an earth
        wizard, not a fire one, so the fixed copy clears the flame and sets the walk pose's felt orb in the staff)
        (the Builder as an earth-magic wizard, the user's idea: the same round calico body in a pointed hat and
        mossy cape with an amber-orb staff. Designed with Midjourney v7 on TapNow (wizard/mj_1..4, mj_3
        chosen), the pose sheet drawn from it with Nano Banana 2. TapNow paints on an opaque white page with
        grid lines, so those are keyed out here: flood-filled from the edges and the grid, so the cream
        cut-paper outline, which is darker than the page, stays.)
    wizard/magic_stone.png    whole, cracked, broken, crumbling -> Art/Objects/MagicStone{0,1,2,3}
        (the wall's own stone, so it reads as conjured and temporary, stepping toward rubble as it nears
        its end; same keying)
    Objects/MagicStone0.png   its glowing runes alone  -> Art/Fx/StoneRunes  (the wall-to-be)
        (the amber rune carving and seams lifted off the whole stone, with a soft glow, no stone body:
        the planned stones read as a spell on the floor, not as more stones, in the stone's own felt art and
        at its own size, so the stone that rises carries exactly these runes in exactly this place.
        wizard/rune_circle.png, a painted neon rune circle, was tried first: it didn't match the felt style)
    builder_sheet_calico.png  the calico hard-hat Builder, replaced by the wizard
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
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "docs/images/roam-enemies"
ART = ROOT / "Assets/Resources/Art"
QUAD = ["TL", "TR", "BL", "BR"]


def load(name):
    im = Image.open(SRC / name).convert("RGBA")
    im.putalpha(im.split()[3].point(lambda v: 0 if v < 32 else v))
    return im


def key_page(name, grid=True):
    """An opaque painting on a white page (TapNow) as a cut-out: the page, and the black grid lines between
    quadrants, are flood-filled away from the edges; anything enclosed by a figure (eye whites, the cream
    outline, darker than the page) stays."""
    rgb = np.array(Image.open(SRC / name).convert("RGB")).astype(np.int16)
    h, w = rgb.shape[:2]
    page = (rgb.min(axis=2) > 226) & (rgb.max(axis=2) - rgb.min(axis=2) < 22)
    if grid:   # the dividing lines: dark, thin, at the middle row and column
        for c in (w // 2,):
            page[:, c - 7:c + 8] = True
        for r in (h // 2,):
            page[r - 7:r + 8, :] = True
        page[:, :6] = page[:, -6:] = True
        page[:6, :] = page[-6:, :] = True
    count, labels = cv2.connectedComponents(page.astype(np.uint8), connectivity=4)
    edge = set(np.unique(np.concatenate([labels[0], labels[-1], labels[:, 0], labels[:, -1],
                                         labels[h // 2], labels[:, w // 2]])))
    edge.discard(0)
    bg = np.isin(labels, list(edge))
    alpha = np.where(bg, 0, 255).astype(np.uint8)
    alpha = cv2.GaussianBlur(alpha, (3, 3), 0)   # a soft cut, not a stair-step
    alpha[alpha < 40] = 0
    return Image.fromarray(np.dstack([rgb.astype(np.uint8), alpha]), "RGBA")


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


def enemy(sheet, names, size=480, owner=by_quadrant, pieces=None, image=None):
    pieces = pieces if pieces is not None else pieces_by_part(image if image is not None else load(sheet), owner)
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
    enemy(None, ["Builder_Walk", "Builder_Windup", "Builder_Slam", "Builder_Hit"], image=key_page("wizard/wizard_sheet_fixed.png"))
    stone0 = ART / "Objects" / "MagicStone0.png"
    if stone0.exists():
        st = np.array(Image.open(stone0).convert("RGBA")).astype(np.float32)
        r, g, b, a = st[..., 0], st[..., 1], st[..., 2], st[..., 3]
        glow = ((r > 150) & (g > 80) & (b < 130) & (r - b > 70) & (a > 0)).astype(np.uint8)
        count, labels, stats, _ = cv2.connectedComponentsWithStats(glow, connectivity=8)
        for i in range(1, count):   # loose specks from the stone's rim: not runes
            if stats[i, cv2.CC_STAT_AREA] < 25:
                glow[labels == i] = 0
        core = Image.fromarray(glow * 255)
        halo = core.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(4))
        alpha = np.maximum(np.array(core, np.float32), np.array(halo, np.float32) * 0.55)
        col = np.where(glow[..., None] > 0, st[..., :3], np.array([255, 170, 60], np.float32))
        runes = Image.fromarray(np.dstack([col, alpha]).astype(np.uint8), "RGBA")
        runes.save(ART / "Fx" / "StoneRunes.png")
        # the cast as progress: six held frames, the runes lit from the sigil out to the edge (each frame a
        # wider circle with a soft rim), shown one after another over the Builder's wind-up
        n = runes.width
        yy, xx = np.mgrid[0:n, 0:n]
        dist = np.hypot(xx - n / 2, yy - n / 2) / (n / 2)
        ra = np.array(runes).astype(np.float32)
        for i in range(6):
            reach = 0.25 + 0.75 * (i + 1) / 6          # 0.375 .. 1.0 of the radius
            lit = np.clip((reach - dist) / 0.08, 0, 1)
            frame = ra.copy()
            frame[..., 3] *= lit
            Image.fromarray(frame.astype(np.uint8), "RGBA").save(ART / "Fx" / f"StoneRunes_{i}.png")
    if False and (SRC / "wizard/rune_circle.png").exists():   # the rejected neon circle
        rgb = np.array(Image.open(SRC / "wizard/rune_circle.png").convert("RGB")).astype(np.float32)
        a = rgb.max(axis=2)
        a = np.clip((a - 18) / (255 - 18), 0, 1)               # black page: clear; the glow fades in softly
        col = np.clip(rgb / np.maximum(a[..., None], 1e-3) / 255.0, 0, 1) * 255   # unpremultiply: pure amber
        im = Image.fromarray(np.dstack([col, a * 255]).astype(np.uint8), "RGBA")
        im = im.crop(im.getbbox())
        side = max(im.size) + 8
        box = Image.new("RGBA", (side, side))
        box.alpha_composite(im, ((side - im.width) // 2, (side - im.height) // 2))
        box.resize((256, 256), Image.LANCZOS).save(ART / "Fx" / "RuneCircle.png")
    if (SRC / "wizard/magic_stone.png").exists():
        stones = pieces_by_part(key_page("wizard/magic_stone.png"), by_quadrant)
        side = max(max(p.width, p.height) for p in stones) + 8
        for i, p in enumerate(stones):   # one scale for all four stages, so the stone never resizes as it breaks
            box = Image.new("RGBA", (side, side))
            box.alpha_composite(p, ((side - p.width) // 2, (side - p.height) // 2))
            box.resize((256, 256), Image.LANCZOS).save(ART / "Objects" / f"MagicStone{i}.png")
    fx("missile_fx_sheet.png", ["Rocket", "Blast", "Smoke", "Target"])
    print("done")


if __name__ == "__main__":
    main()
