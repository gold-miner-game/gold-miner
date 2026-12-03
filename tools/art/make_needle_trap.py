"""The Needle Meowmeow's thread trap pieces, cut from two TapNow sheets (Nano Banana 2, in the felt icons'
style, with the needle's own steel and red thread as references).

Sources: docs/images/roam-enemies/needle_trap_sheet_a.png and _b.png, each a 2x2 sheet on a light grey page.
Output (Assets/Resources/Art/Fx):
    Pin.png            sheet b, top left: a sewing pin with a red felt head, standing. The picture is padded so
                       its middle is the head's middle: the thread ties on there, and the steel reaches down
                       below it as if pushed into the floor.
    Pin_Fallen.png     sheet b, top right: the same pin lying on its side (popped out after a snip)
    Thread_Knot.png    sheet a, bottom left: a red wool knot, the knots along a tied thread
    Thread_End.png     sheet b, bottom right: a snipped end of thread curling up
The page is keyed away: bright, neutral grey connected to the sheet's edges and its middle lines; the warm
cream cut-paper edge round each piece is kept.
Usage: python tools/art/make_needle_trap.py   (from the repo root)
"""
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SHEETS = ROOT / "docs/images/roam-enemies"
FX = ROOT / "Assets/Resources/Art/Fx"


def keyed(path):
    rgb = np.array(Image.open(path).convert("RGB")).astype(np.int16)
    h, w = rgb.shape[:2]
    lo, hi = rgb.min(axis=2), rgb.max(axis=2)
    page = (lo > 95) & (hi - lo < 16)            # neutral grey: the page and its soft shadows, not the warm cream edge
    page[:, w // 2 - 6:w // 2 + 6] = True
    page[h // 2 - 6:h // 2 + 6, :] = True
    count, labels = cv2.connectedComponents(page.astype(np.uint8), connectivity=4)
    edge = set(np.unique(np.concatenate([labels[0], labels[-1], labels[:, 0], labels[:, -1], labels[h // 2], labels[:, w // 2]])))
    edge.discard(0)
    alpha = np.where(np.isin(labels, list(edge)), 0, 255).astype(np.uint8)
    alpha = cv2.GaussianBlur(alpha, (3, 3), 0)
    alpha[alpha < 40] = 0
    return Image.fromarray(np.dstack([rgb.astype(np.uint8), alpha]), "RGBA")


def quarter(im, q):
    w, h = im.size
    x, y = (q % 2) * w // 2, (q // 2) * h // 2
    piece = im.crop((x, y, x + w // 2, y + h // 2))
    return piece.crop(piece.getbbox())


def square(piece, size, centre=None):
    """Pads the piece into a square with `centre` (piece pixels) in the middle, then scales it to size."""
    cx, cy = centre if centre else (piece.width / 2, piece.height / 2)
    half = int(max(cx, piece.width - cx, cy, piece.height - cy)) + 6
    sq = Image.new("RGBA", (half * 2, half * 2))
    sq.alpha_composite(piece, (int(half - cx), int(half - cy)))
    return sq.resize((size, size), Image.LANCZOS)


def main():
    a, b = keyed(SHEETS / "needle_trap_sheet_a.png"), keyed(SHEETS / "needle_trap_sheet_b.png")
    pin = quarter(b, 0)
    head = pin.width / 2, pin.width / 2             # the round head is the widest part, at the top
    square(pin, 256, head).save(FX / "Pin.png")
    square(quarter(b, 1), 256).save(FX / "Pin_Fallen.png")
    square(quarter(a, 2), 128).save(FX / "Thread_Knot.png")
    square(quarter(b, 3), 128).save(FX / "Thread_End.png")
    print("done")


if __name__ == "__main__":
    main()
