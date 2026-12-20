"""Needle Meowmeow's trap art (the hunter redesign, docs/art-requests-gameplay.md): sprites for the
flying needle, the planted trap, the wrist pincushion, the felt decoys and the thread bits.

Rule: the cat's own needle and thread are the source of truth (the user, 2026-12-19). So
  - the needle is the one in the cat's painting (docs/images/roam-enemies/needle_hit.png), cut out
    once into needle_src.png here: steel, long and thin, a big oval eye;
  - thread is never a painted texture: it is drawn at runtime exactly like the cat's thread
    (NeedleMeowmeowArt: threadColor 0.85,0.12,0.12, line width 0.07, the Fx/Stitch dashes). Painted
    thread bits below are recoloured to that red so they match the line next to them.
  - Meshy's felt decoys (meshy/m01-m06) were rejected: mustard felt gold and a pink heart read as fake
    at a glance, and a disguise has to pass a glance. The decoys are the game's own treasure sprites
    with three small tells added: a dark running stitch inset along the edge, a red thread tail, and
    a little felt grain / less gloss. (They never shimmer: PaperFx.CatchLight only sparkles treasure.)

Sources: docs/images/roam-enemies/needle_traps/ (Meshy Agent, gpt-image-2-5-flare, 2026-12-19):
    m07              the empty tomato pincushion          -> Fx/Pincushion_0
                     (m13 m08 m16, its 1..3-needle versions, were cut too: their thin painted needles vanish
                     at play size, so NeedleMeowmeowArt draws the count with the cat's own needle instead)
    m22              needle upright in a torn paper dent   -> Fx/NeedlePlanted
    m18              cream/grey felt poof                  -> Fx/FeltPoof
    m12              snapped thread                        -> Fx/ThreadSnap
    m11              figure-eight snare loop               -> Fx/ThreadSnare
    needle_src.png   the cat's needle                      -> Fx/NeedleFly (horizontal, tip right)
Usage: python tools/art/make_needle_traps.py   (from the repo root)
"""
from pathlib import Path
import uuid
import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "docs/images/roam-enemies/needle_traps"
ART = ROOT / "Assets/Resources/Art"
META = ART / "Fx/Sparkle.png.meta"
THREAD = np.array([217, 31, 31], np.float32)   # NeedleMeowmeowArt.threadColor
INK = (52, 34, 26)


def write(img, rel, size=256, scale=None, crop=True):
    if crop:
        img = img.crop(img.getbbox())
    s = scale if scale is not None else size / max(img.size)
    img = img.resize((max(1, round(img.width * s)), max(1, round(img.height * s))), Image.LANCZOS)
    out = ART / (rel + ".png")
    img.save(out)
    meta = out.with_suffix(".png.meta")
    if not meta.exists():   # keep the guid stable once Unity knows the sprite
        txt = META.read_text(encoding="utf-8")
        txt = txt.replace("331d4cb978410c64a938d66180b94358", uuid.uuid4().hex).replace("Sparkle_0", out.stem + "_0")
        meta.write_text(txt, encoding="utf-8")
    print(rel, img.size)


def key_white(name, floor=168, sat=22, holes=False):
    """Meshy paints on an opaque white page: flood the page away from the edges (enclosed light parts stay),
    and keep the soft contact shadow as a faint dark alpha so the piece still sits on the floor."""
    rgb = np.array(Image.open(SRC / name).convert("RGB")).astype(np.int16)
    h, w = rgb.shape[:2]
    light = (rgb.min(axis=2) > floor) & (rgb.max(axis=2) - rgb.min(axis=2) < sat)   # page + its warm grey shadow
    count, labels = cv2.connectedComponents(light.astype(np.uint8), connectivity=4)
    edge = set(np.unique(np.concatenate([labels[0], labels[-1], labels[:, 0], labels[:, -1]]))) - {0}
    if holes:   # pure-red thread pieces: anything that is not thread red is page or shadow (loops included)
        r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
        bg = ~((r > 70) & (r > g * 1.7) & (r > b * 1.7))
    else:
        bg = np.isin(labels, list(edge))
    lum = rgb.mean(axis=2)
    alpha = np.where(bg, 0, 255).astype(np.float32)
    # the shadow: page pixels a little darker than white become a soft brown shade
    shade = np.clip((246 - lum) / 70.0, 0, 1) * bg
    alpha = np.maximum(alpha, shade * 120)
    out = rgb.astype(np.float32)
    out[bg] = np.array(INK, np.float32)
    alpha = cv2.GaussianBlur(alpha, (3, 3), 0)
    alpha[alpha < 12] = 0
    return Image.fromarray(np.dstack([out.clip(0, 255).astype(np.uint8), alpha.astype(np.uint8)]), "RGBA")


def recolor_thread(img):
    """Pull every strongly red pixel onto the cat's thread red, keeping its light and shade."""
    a = np.array(img).astype(np.float32)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    red = (r > 90) & (r > g * 1.6) & (r > b * 1.6)
    lum = (0.3 * r + 0.59 * g + 0.11 * b) / (0.3 * THREAD[0] + 0.59 * THREAD[1] + 0.11 * THREAD[2])
    for c in range(3):
        a[..., c] = np.where(red, np.clip(THREAD[c] * np.clip(lum, 0.45, 1.35), 0, 255), a[..., c])
    return Image.fromarray(a.astype(np.uint8), "RGBA")


def needle_fly():
    im = Image.open(SRC / "needle_src.png").convert("RGBA")
    a = np.array(im)
    count, labels, stats, _ = cv2.connectedComponentsWithStats((a[..., 3] > 40).astype(np.uint8), connectivity=8)
    biggest = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    a[labels != biggest, 3] = 0
    im = Image.fromarray(a).crop(Image.fromarray(a).getbbox())
    # the painting holds it about 24 degrees up to the right; lay it flat, tip pointing +x
    im = im.rotate(-24.5, resample=Image.BICUBIC, expand=True)
    write(im, "Fx/NeedleFly", 320)


def decoy(src, rel, tail_at):
    """A treasure sprite turned into a sewn felt fake: slightly flatter colour with felt grain, a dark
    running stitch 9% inside the edge, and a short red thread tail at `tail_at` (fraction of w, h)."""
    im = Image.open(ART / "Objects" / (src + ".png")).convert("RGBA")
    a = np.array(im).astype(np.float32)
    h, w = a.shape[:2]
    mask = (a[..., 3] > 128).astype(np.uint8)
    rng = np.random.default_rng(7)
    # less gloss: compress the highlights a little, plus fine felt grain
    lum = a[..., :3].mean(axis=2, keepdims=True)
    a[..., :3] = a[..., :3] * 0.85 + lum * 0.05 + 18
    grain = cv2.GaussianBlur(rng.normal(0, 1, (h, w)).astype(np.float32), (0, 0), 1.1) * 9
    a[..., :3] += grain[..., None] * mask[..., None]
    a[..., :3] = np.where(a[..., :3] > 235, 235, a[..., :3])
    img = np.ascontiguousarray(a.clip(0, 255).astype(np.uint8))
    # running stitch along an inset contour
    inset = max(4, int(min(w, h) * 0.09))
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (inset * 2 + 1, inset * 2 + 1))
    inner = cv2.erode(mask, k)
    cs, _ = cv2.findContours(inner, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    c = max(cs, key=cv2.contourArea)[:, 0, :]
    dash, gap = max(6, w // 22), max(5, w // 30)
    step, d, on = 0.0, 0.0, True
    seg = []
    for i in range(len(c)):
        p, q = c[i], c[(i + 1) % len(c)]
        d += float(np.hypot(*(q - p)))
        if on:
            seg.append(tuple(int(v) for v in p))
        if d >= (dash if on else gap):
            if on and len(seg) > 1:
                cv2.polylines(img, [np.array(seg)], False, (*INK, 200), max(2, w // 100), cv2.LINE_AA)
            seg, d, on = [], 0.0, not on
    # thread tail: starts just inside the edge, curls out past it
    x0, y0 = int(w * tail_at[0]), int(h * tail_at[1])
    pts = [(x0, y0), (x0 + w * 0.05, y0 + h * 0.06), (x0 + w * 0.03, y0 + h * 0.12), (x0 + w * 0.08, y0 + h * 0.17)]
    pts = [(min(w - 3, px), min(h - 3, py)) for px, py in pts]
    canvas = img   # same canvas and pivot as the real sprite, so the fake sits exactly where one would
    cv2.polylines(canvas, [np.array(pts, np.int32)], False, (*THREAD.astype(int).tolist(), 255),
                  max(2, w // 70), cv2.LINE_AA)
    write(Image.fromarray(canvas, "RGBA"), rel, scale=1.0, crop=False)


def main():
    needle_fly()
    write(key_white("m07.png", 118, 48), "Fx/Pincushion_0", 256)
    write(key_white("m22.png", 150, 30), "Fx/NeedlePlanted", 256)
    write(key_white("m18.png"), "Fx/FeltPoof", 256)
    write(recolor_thread(key_white("m12.png", 118, 48, True)), "Fx/ThreadSnap", 256)
    write(recolor_thread(key_white("m11.png", 118, 48, True)), "Fx/ThreadSnare", 256)
    decoy("GoldSmall", "Objects/Decoy_GoldSmall", (0.72, 0.70))
    decoy("GoldMedium", "Objects/Decoy_GoldMedium", (0.74, 0.72))
    decoy("GoldLarge", "Objects/Decoy_GoldLarge", (0.76, 0.70))
    decoy("Diamond", "Objects/Decoy_Diamond", (0.62, 0.72))
    decoy("Heart", "Objects/Decoy_Heart", (0.70, 0.70))


if __name__ == "__main__":
    main()
