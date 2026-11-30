"""The missile's landing square as a felt patch (PaperSurvivalFoes): generated, no painting needed.

The square is a gameplay warning (Missile): its size, red and fill-in / blink timing stay the game's own.
Only the material changes, from a flat see-through rectangle with four ruler bars to:
    Fx/DangerFill.png    a red felt patch, all four edges torn, with a soft felt grain (the fill: drawn
                         at the square's own fading-in, blinking alpha)
    Fx/DangerBorder.png  its sewn edge: a running stitch of red thread with a cream cut-paper margin, a
                         little inside the torn edge (drawn bold all the time, as the bars were)
Both 256 x 256, the patch filling the canvas edge to edge (so it covers exactly the blast square).
Usage: python tools/art/make_danger_patch.py   (from the repo root)
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Resources/Art/Fx"
N = 256
RED = np.array([196, 38, 30])
THREAD = (214, 42, 34, 255)
CREAM = (238, 228, 204, 255)
rng = np.random.default_rng(7)   # fixed: the same patch every run


def torn_mask():
    """A square whose four edges are torn paper: a jagged line a few pixels deep, random but repeatable."""
    m = np.zeros((N, N), np.float32)
    depth = 9
    def edge():
        steps = rng.integers(-3, 4, N).cumsum()
        steps = (steps - steps.min()) / max(1, np.ptp(steps)) * depth
        fine = rng.random(N) * 2.5
        return (steps + fine).astype(int)
    top, bottom, left, right = edge(), edge(), edge(), edge()
    for x in range(N):
        m[top[x]:N - bottom[x], x] = 1
    for y in range(N):
        m[y, :left[y]] = 0
        m[y, N - right[y]:] = 0
    return Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6))


def felt():
    """Red felt: fine fibre noise over the base red, a little darker toward the torn rim."""
    grain = rng.normal(0, 1, (N, N)).astype(np.float32)
    grain = np.array(Image.fromarray(((grain * 18) + 128).clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8)), np.float32) - 128
    fibres = rng.normal(0, 1, (N, N)).astype(np.float32)
    fibres = np.array(Image.fromarray(((fibres * 30) + 128).clip(0, 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(2)), np.float32) - 128
    shade = grain * 0.5 + fibres * 0.35
    rgb = (RED[None, None, :] + shade[..., None]).clip(0, 255)
    return rgb.astype(np.uint8)


def main():
    mask = torn_mask()
    fill = Image.fromarray(np.dstack([felt(), np.array(mask)]), "RGBA")
    fill.save(OUT / "DangerFill.png")

    # the sewn edge: dashes along a square path 18 px in, cream margin under red thread
    border = Image.new("RGBA", (N, N))
    d = ImageDraw.Draw(border)
    inset, dash, gap = 18, 16, 9
    lo, hi = inset, N - 1 - inset
    path = [((lo, lo), (hi, lo)), ((hi, lo), (hi, hi)), ((hi, hi), (lo, hi)), ((lo, hi), (lo, lo))]
    segs = []
    for (x0, y0), (x1, y1) in path:
        length = abs(x1 - x0) + abs(y1 - y0)
        t = 0
        while t < length:
            a, b = t, min(t + dash, length)
            fx = lambda s: (x0 + (x1 - x0) * s / length, y0 + (y1 - y0) * s / length)
            segs.append((fx(a), fx(b)))
            t += dash + gap
    for (p, q) in segs:
        d.line([p, q], fill=CREAM, width=9)
    for (p, q) in segs:
        d.line([p, q], fill=THREAD, width=5)
    border.save(OUT / "DangerBorder.png")
    print("wrote DangerFill.png, DangerBorder.png")


if __name__ == "__main__":
    main()
