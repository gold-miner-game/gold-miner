"""Gameplay batch 1202 icons: cut the TapNow sheet into the max-health heart and the scoreboard rosettes.

Source: docs/images/batch-1202/heart_medals.png (TapNow, Nano Banana 2, in the felt icons' style): a red felt
heart with a stitched "+", and gold, silver and bronze felt award rosettes, on a light grey page.
Output (Assets/Resources/Art):
    Icons/life.png                the store's Life item, now "+1 max health" (replaces the plain heart; same file,
                                  so the store keeps its reference)
    UI/Medal_Gold, _Silver, _Bronze   the scoreboard's top three rows
The page is keyed away: neutral, bright grey connected to the sheet's edges and its middle lines; the warmer
cream cut-paper edge round each icon is kept.
Usage: python tools/art/make_batch_icons.py   (from the repo root)
"""
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "docs/images/batch-1202/heart_medals.png"
ART = ROOT / "Assets/Resources/Art"


def keyed():
    rgb = np.array(Image.open(SRC).convert("RGB")).astype(np.int16)
    h, w = rgb.shape[:2]
    lo, hi = rgb.min(axis=2), rgb.max(axis=2)
    page = (lo > 205) & (hi - lo < 12)          # bright and neutral: the page, not the warm cream edge
    page[:, w // 2 - 6:w // 2 + 6] = True
    page[h // 2 - 6:h // 2 + 6, :] = True
    count, labels = cv2.connectedComponents(page.astype(np.uint8), connectivity=4)
    edge = set(np.unique(np.concatenate([labels[0], labels[-1], labels[:, 0], labels[:, -1], labels[h // 2], labels[:, w // 2]])))
    edge.discard(0)
    alpha = np.where(np.isin(labels, list(edge)), 0, 255).astype(np.uint8)
    alpha = cv2.GaussianBlur(alpha, (3, 3), 0)
    alpha[alpha < 40] = 0
    return Image.fromarray(np.dstack([rgb.astype(np.uint8), alpha]), "RGBA")


def cut(im, box, size, out):
    piece = im.crop(box)
    piece = piece.crop(piece.getbbox())
    side = max(piece.size) + 8
    sq = Image.new("RGBA", (side, side))
    sq.alpha_composite(piece, ((side - piece.width) // 2, (side - piece.height) // 2))
    sq.resize((size, size), Image.LANCZOS).save(out)


def main():
    im = keyed()
    w, h = im.size
    cut(im, (0, 0, w // 2, h // 2), 256, ART / "Icons" / "life.png")
    cut(im, (w // 2, 0, w, h // 2), 128, ART / "UI" / "Medal_Gold.png")
    cut(im, (0, h // 2, w // 2, h), 128, ART / "UI" / "Medal_Silver.png")
    cut(im, (w // 2, h // 2, w, h), 128, ART / "UI" / "Medal_Bronze.png")
    print("done")


if __name__ == "__main__":
    main()
