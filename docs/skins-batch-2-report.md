# Skins batch 2: report

The 8 remaining sketches are now skins on `art/costumes` (one commit each, after a groundwork commit). Built solo
on 2026-12-16 following `docs/skin-making.md`. Every piece was cut from its sketch (`_claude_scratch/costumes/items_more.py`)
and placed by `calib_more.py`. No pieces were drawn with GPT.

Checked with captures (stand, walk, skill, hit) for each hero, `capture.ps1 -Hero N -Costume -CostumeId <id>`:
0 exceptions in every player log. The side-by-side images (sketch, then the game) are in
`E:\Create with code\_claude_scratch\skins2\<id>_compare.png`, and the shop's card pictures of all 12 skins are in `shop_cards.png`.
The costume shop screen (`world_map:costumepanel`) shows Mr. Hyde with 3 skins (3 dots). ChatGPT rechecked the comparisons:
it found the tank's own horns showing at the edges and the brawler's horn tip past its plaster. Both are fixed.
Its other notes were the heroes' own animation (ears flapping, the pupil moving, the plain beak's grey tongue), which look the same without a skin.

| Skin | Status | Side by side | Motion |
|---|---|---|---|
| Hulk: Brawler (`brawler`) | done | `skins2/brawler_compare.png` | headband hops off on a hit; its bolt flashes in the charge |
| Elsa: Princess (`princess`) | done | `skins2/princess_compare.png` | tiara hops on a hit and jolts back with her breath, its crystal glints; the eye sparkle rides on her own eye |
| Mr. Hyde: Knight (`knight`) | done | `skins2/knight_compare.png` | helmet hops on a hit; its steel glints while he braces |
| JK. Rolling: Storyteller (`storyteller`) | done | `skins2/storyteller_compare.png` | beret and feather hop on a hit; the star glints in the roll; all ride the roll |
| Hulk: Tank (`tank`) | done | `skins2/tank_compare.png` | brass plates rattle off on a hit; the armoured horn tip glints in the charge; his own eye shows when hurt |
| JK. Rolling: Tabby (`tabby`) | done | `skins2/tabby_compare.png` | the gold star glints in the roll; the whole body rolls |
| Mr. Hyde: Gentleman (`gentleman`) | done | `skins2/gentleman_compare.png` | top hat hops on a hit; the monocle flashes while he braces |
| Elsa: Ice Mage (`icemage`) | done | `skins2/icemage_compare.png` | the ice gem flares with her breath; her own eye shows when hurt |

On every skin with a redrawn eye, the hero's own eye shows while it is hurt. On the cats it also shows while tired after a roll,
because the tired eyes tell the player when the roll is ready again.

## Review on 2026-12-17

All 8 were checked again frame by frame against their sketches. One bug was found and fixed: **the Tank had no eye
while hurt.** Hulk's eye is a group ("Eye") of plain-named pieces (Middle, Left Cap, Right Cap), and only parts named
"Eye" came back, so just the catchlight showed. Eye parts are now found by their group too; his own squeezed eye now
shows (`skins2/v3_tank.png`). The run's hit pictures were shot 2.5 s after the hit, after every hop had landed, so this
was missed; re-shot at the hit moment, the hats, helmet and plates do fly off (`skins2/v2_*.png`). The dark sliver
under the Storyteller's ear while walking is the plain cat's own ear tip (`skins2/v3_plaincat.png`), not the skin.

## Each skin's own effect (2026-12-17)

The first run gave every new skin only the shared sparkle and hat hop. Each now has an effect of its own, made from
something it wears (cut out of its piece, turning about its own pivot; `PaperCostume.Role` Tail..Dangle):

| Skin | Its effect |
|---|---|
| Brawler | the breath puff is gone until he snorts: now and then, and every few beats in the charge, drifting off |
| Tabby | the tail moves like a real cat's: wrapped round her while she sits (the tip flicks now and then), laid out along the floor and then up behind her in a swaying question mark while she walks (either way), shooting straight up and bristling on a hit, wrapped tight in the roll. Earlier versions (a stiff swing, a jointed tip, a bend too small to see, a tail kept wrapped while walking) were dropped |
| Storyteller | the quill feather springs with each step, bends back in the roll, flails when the beret is knocked off |
| Knight | the red plume springs with his steps; while he braces, the shield grows over his whole body, his helmet peeking over |
| Tank | the two brass plates clatter out of step as he walks, shake in the charge, fly off on a hit |
| Gentleman | on a hit the monocle pops out and swings upside down from its chain, then pops back; he tips his top hat while bracing |
| Princess | the snowflake scarf flutters as she walks and blows back with her breath |
| Ice Mage | blue frost flakes drift down from her hood's icicles: a few now and then, a steady fall while she breathes |

Also fixed: the Tabby's stripes, star, mouth and tail stay on top of the cooldown's blue fill (before, she turned into a
plain blue blob while tired). The shop opens on the hero you picked even before your first battle of a session (it
showed Mr. Hyde), and its stage hop stays below the skin's name. The JK. Rolling skins were checked frame by frame
through the roll (`_claude_scratch/skins3/fxv_tabby.png`, `skins2/rv_storyteller.png`); every effect in
`_claude_scratch/skins3/fx_<skin>.png` (walk, skill, hit rows).

## What could not match, and why

- **Tabby, Gentleman, Ice Mage are whole redraws.** Their sketches change the body itself (stripes and taller ears,
  a two-tone face with the snout moved, a hood and a bigger beak). So the sketch's whole hero is the skin. The hero's own body
  is masked out, not made see-through: gameplay sets its colour every frame, and its shadow follows that colour.
  The blue digest/skill cooldown fill still rises over it, still in the plain body's shape.
- **Redrawn eyes don't blink or look around** (storyteller, tabby, gentleman, tank, ice mage). Their sketches move the eyes
  (the glasses need them), so the sketch's eyes are used.
- **Elsa's open beak in her breath doesn't show on the Ice Mage**, whose sketch redraws the beak. The breath itself still shows.
- **The tank's horns no longer turn red in the charge** (they are red armour already); the whole rhino still flashes red.
- **The brawler's plaster sits slightly further up and left than the sketch measures**, because the horn in game is a touch longer;
  it now covers the tip as the sketch shows.
- **Gentleman:** the part of his right ear under the top hat isn't in the sketch. It is filled as the ear's visible part
  continued, so a short ear shows when the hat hops off. His eyelid is the same pink as his face, so it reads faintly at game size.
- Hero ears still flap on their own when walking (knight, storyteller), where the sketch is a still picture.

## Suggested prices (not set: `costume_shop.json` is the shop owner's)

Skins without a row sell at the default 1,500. Suggested:

- 1,500: Brawler, Princess, Knight, Storyteller (items on the hero, like the first four)
- 2,000: Tank (armour plus a new eye)
- 2,500: Tabby, Gentleman, Ice Mage (whole redraws)

## Code added (art only, no gameplay)

`PaperCostume`: `cut` (mask a part out), `redrawBody`, `follow` (a mark riding on the hero's eye), `glintSize`, a glint on the face
when there is no hat; hiding a part now hides its pieces too; only eye parts come back when hurt. `PaperCostumeMotion`: a redrawn
body takes the body's tint changes (blocking blue), and redrawn eyes step aside for tired eyes. `capture.ps1 -CostumeId <id>`.
Names in all 15 languages (`costume.name_<id>`).
