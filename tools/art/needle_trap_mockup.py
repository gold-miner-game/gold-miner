"""Mock-up: the Needle Meowmeow's thread traps, built only from the game's own pictures.
Background: an in-game roam capture. Thread: Tiles/Twine tinted the needle's red. Pins: the needle cut
from Needle_Prowl, with a head cut from the boxer's red felt glove. Knots: the same felt."""
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

REPO = str(__import__("pathlib").Path(__file__).resolve().parents[2]).replace("\\", "/") + "/"
ART = REPO + "Assets/Resources/Art/"
OUT = REPO + "docs/images/roam-enemies/needle_trap_mockup.png"
RED = (217, 31, 31)

bg = Image.open(REPO + "docs/images/roam-enemies/ingame_brawler_windup.png").convert("RGBA")

# --- pieces ---------------------------------------------------------------------------------
twine = Image.open(ART + "Tiles/Twine.png").convert("RGBA")
prowl = Image.open(ART + "Enemies/Needle_Prowl.png").convert("RGBA")
dash = Image.open(ART + "Enemies/Needle_Dash.png").convert("RGBA")
glove = Image.open(ART + "Enemies/Brawler_Guard.png").convert("RGBA")

# the needle: steel (grey, unsaturated) pixels of the prowl's rapier
a = np.array(prowl).astype(int)
box = (345, 210, 530, 305)
sub = a[box[1]:box[3], box[0]:box[2]].copy()
r, g, b, al = sub[..., 0], sub[..., 1], sub[..., 2], sub[..., 3]
steel = (al > 120) & (np.abs(r - g) < 18) & (np.abs(g - b) < 22) & (r > 70)
sub[..., 3] = np.where(steel, 255, 0)
needle = Image.fromarray(sub.astype(np.uint8), "RGBA")
needle = needle.crop(needle.getbbox())
# lay it pointing straight down (its tip is at the right, rising): measure and rotate
ang = math.degrees(math.atan2(225 - 290, 522 - 355))      # tip minus eye, image coords
needle = needle.rotate(ang + 90, expand=True, resample=Image.BICUBIC)   # point down
needle = needle.crop(needle.getbbox())

# red felt: the densest red patch of the boxer's glove
ga = np.array(glove).astype(int)
redm = (ga[..., 3] > 200) & (ga[..., 0] > 150) & (ga[..., 1] < 70) & (ga[..., 2] < 70)
best, at = -1, (0, 0)
for y in range(0, 480 - 40, 8):
    for x in range(0, 480 - 40, 8):
        s = redm[y:y + 40, x:x + 40].sum()
        if s > best:
            best, at = s, (x, y)
felt = glove.crop((at[0], at[1], at[0] + 40, at[1] + 40))


def felt_ball(d):
    ball = felt.resize((d, d), Image.LANCZOS)
    mask = Image.new("L", (d, d), 0)
    ImageDraw.Draw(mask).ellipse((0, 0, d - 1, d - 1), fill=255)
    out = Image.new("RGBA", (d, d))
    out.paste(ball, (0, 0), mask)
    # a darker rim and a small cream catch-light, like the felt buttons
    ImageDraw.Draw(out).ellipse((0, 0, d - 1, d - 1), outline=(110, 15, 15, 255), width=max(1, d // 10))
    hl = max(2, d // 5)
    ImageDraw.Draw(out).ellipse((d * 0.25, d * 0.2, d * 0.25 + hl, d * 0.2 + hl), fill=(245, 230, 205, 200))
    return out


def pin(at_xy, length=30):
    """A sewing pin pushed into the floor at at_xy (the point), head up. Returns the head centre."""
    k = length / needle.height
    n = needle.resize((max(3, int(needle.width * k)), length), Image.LANCZOS)
    n = n.rotate(-12, expand=True, resample=Image.BICUBIC)   # leaning a little, pushed in by hand
    x, y = at_xy
    shadow = Image.new("RGBA", bg.size)
    ImageDraw.Draw(shadow).ellipse((x - 9, y - 4, x + 9, y + 4), fill=(0, 0, 0, 110))
    bg.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(2)))
    top = (x - n.width // 2 - 4, y - n.height)
    bg.alpha_composite(n, top)
    head = felt_ball(22)
    hx, hy = top[0] + int(n.width * 0.3), top[1] + 2
    bg.alpha_composite(head, (hx - 11, hy - 11))
    return (hx, hy)


def thread(p, q, knots=True, width=8):
    """Red twine strung tight from p to q, raised: a soft shadow below on the floor."""
    length = int(math.dist(p, q))
    tile = twine.resize((int(twine.width * width / twine.height), width), Image.LANCZOS)
    strip = Image.new("RGBA", (length, width))
    for x in range(0, length, tile.width):
        strip.paste(tile, (x, 0))
    arr = np.array(strip).astype(float)
    lum = arr[..., :3].mean(axis=2, keepdims=True) / 255.0
    arr[..., :3] = np.clip(lum * 1.35, 0, 1) * np.array(RED)
    strip = Image.fromarray(arr.astype(np.uint8), "RGBA")
    angle = -math.degrees(math.atan2(q[1] - p[1], q[0] - p[0]))
    rot = strip.rotate(angle, expand=True, resample=Image.BICUBIC)
    cx, cy = (p[0] + q[0]) / 2, (p[1] + q[1]) / 2
    # shadow: the thread is at ankle height, so its shadow lies a little below it
    sh = Image.new("RGBA", rot.size, (0, 0, 0, 0))
    sh.putalpha(rot.getchannel("A").point(lambda v: v * 0.45))
    sh = sh.filter(ImageFilter.GaussianBlur(2.5))
    bg.alpha_composite(sh, (int(cx - rot.width / 2), int(cy - rot.height / 2 + 12)))
    bg.alpha_composite(rot, (int(cx - rot.width / 2), int(cy - rot.height / 2)))
    if knots:
        n = max(1, length // 120)
        for i in range(1, n + 1):
            t = i / (n + 1)
            kx, ky = p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t
            bg.alpha_composite(felt_ball(14), (int(kx - 7), int(ky - 7)))


# --- trap 1: a finished thread strung between two rock groups, next to a hook's red aim line ---
h1 = pin((384, 362))
h2 = pin((1112, 300))
thread(h1, h2)
bg.alpha_composite(felt_ball(22), (h1[0] - 11, h1[1] - 11))   # pin heads over the thread ends
bg.alpha_composite(felt_ball(22), (h2[0] - 11, h2[1] - 11))

# --- trap 2: being strung: the cat dashes from a pin toward the right rocks, thread unspooling ---
h3 = pin((800, 726))
d = dash.crop(dash.getbbox())
dw = 150
d = d.resize((dw, int(d.height * dw / d.width)), Image.LANCZOS)
cat_at = (985, 668)
# the needle's eye sits about two thirds along the cat, at its middle height
eye = (cat_at[0] + int(dw * 0.62), cat_at[1] + int(d.height * 0.55))
thread(h3, eye, knots=False)
bg.alpha_composite(felt_ball(22), (h3[0] - 11, h3[1] - 11))
bg.alpha_composite(d, cat_at)

bg.convert("RGB").save(OUT)
print("saved", OUT, "felt at", at)
