# How we make a skin (and sell it)

What we learned building the first four skins (Mr. Hyde's Miner, JK. Rolling's Racer, Hulk's Viking, Elsa's Snow
Day) and the costume shop. Written so anyone, or a fresh Claude session, can build the next skin without help.

## 1. What a skin is here

- **A whole look, sold as one.** A skin is the hero dressed as a concept sketch: a hat, a scarf, blush, a new
  mouth... together. Never single items, never a gift for another hero.
- **Laid on the hero's own drawing, never replacing it.** The hero keeps its own parts, so it still blinks,
  turns, rolls and shows its skills. The skin's pieces are children of the hero's drawing, with no colliders
  and no bodies: gameplay never sees them.
- **It must match the approved sketch exactly.** Shape, size, place, colour, symmetry. Players compare the
  shop picture with the hero in the level; any difference reads as a bug.

## 2. Where the pieces come from

- **The sketches:** `_claude_scratch/character-options/ingame-options/<hero>_<letter>_<name>.png`, each the
  in-game hero (`.../ingame/<hero>.png`) redrawn wearing the skin, on the same 1024 frame. The sheet
  `ingame_options_sheet.jpg` shows all 12 looks.
- **Cut, don't redraw.** The pieces are cut out of the sketch itself (`_claude_scratch/costumes/items.py`): the
  difference between the sketch and the plain hero, inside a box per item, cleaned by colour. A redrawn piece
  never matches; a cut piece is the sketch.
- **Per-item colour rules** do most of the cleaning, for example: the bandana is "red felt only"; the miner's
  hat is "yellow felt only, not the ears"; the braid is "orange, not the jaw"; a mouth or happy eye is "the dark
  line only". Then open/close/fill the mask, keep the big blobs, feather the edge 0.8 px.
- **Pieces the sketch hides under something** (the cap behind the goggles) are filled with that piece's own
  median felt colour plus a little grain, never left as a hole.
- **Round things are made round** (each goggle is a clean disc): the cut leaves bites where other felt overlapped.

## 3. The roles: how each piece behaves

Every piece has a role (`PaperCostume.Role`), chosen by what the real thing would do:

| Role | Use it for | What it does |
|---|---|---|
| `Face` | blush, cheeks, a new mouth or snout, marks, stripes | sits still on the face |
| `Hat` | anything on the head | hops off the head when the hero is hit; hats can jolt in a skill |
| `Swing` | a braid, a scarf, a bandana, anything hanging | hangs from its top; a braid swings from one point, tied cloth (`flap = true`) flutters from a fixed top edge and never rotates |
| `Eye` | an eye the sketch redraws (Elsa's happy eye) | steps aside when hurt, so the hero's own flinching eye shows |
| `Visor` | goggles on a hat | rides on the hat, slides down over the eyes during the skill |
| `Tail` | a tail | drawn straight and laid along a middle line that can take any pose (`PaperCostume.SpineMesh`, `PaperCostumeMotion.PoseTail`). Pose it the way the animal would: wrapped while sitting (tip flicking), out behind and up while walking, straight up on a hit, wrapped in a roll; pass an in-between (laid along the floor) when it wraps or unwraps. Never swing it stiffly, cut it into jointed pieces, or keep it wrapped while she walks. Check zoomed game shots in both walking directions |
| `Puff` | breath, steam | unseen until a snort; often in the skill |
| `Plume` | a feather or plume on a hat | rides the hat, springs with steps, flails on a hit |
| `Shield` | a shield | comes up to `shieldTo` while bracing |
| `Rattle` | loose plates | clatter with steps, shake in the skill, fly off on a hit |
| `Dangle` | a monocle, a pendant | pops out on a hit and swings from its chain |

**Give every skin an effect of its own**, made from what it wears (a tail acts like a tail, a puff is a snort, not a
dress). The shared sparkle and hat hop are not enough. Cut the moving part into its own piece
(`_claude_scratch/skins3/split.py` prints its new place and pivot), and check it in the walk, skill and hit frames.
`snowFrom/snowTo` adds falling frost, `tipHat` a raised hat while bracing, `glintAt` a glint with no hat to ride on.

Extras on the costume: `hide` (the hero's own parts the sketch redraws, made see-through: Hyde's snout, Elsa's
eye), `lamp` (a hat lamp that blazes in the skill), `glint` (a sparkle point, Hulk's horn), `flap`.

## 4. Placing it on the hero

- Each piece's place is a share of the hero's outline box (`at`, `width`, `height` in `PaperCostume.All`), not
  pixels, so it fits every scale.
- **Measure it, don't eyeball it:** `calib.py` matches the sketch against a real game capture of the plain hero
  (`capture.ps1 -Hero N`), corrects for the camera easing (-7.2 / +8.1 px), and prints each piece's numbers.
- **Attach to the part that moves with the hero:** the cat's roll pivot (`Cat Roll Visuals`), the squirrel's
  `Head`, `Artwork`, `Frog Visuals`, else the root (`PaperCostume.DrawingOf`). A piece on the wrong parent
  stays still while the hero spins (the cat's first scarf did).
- **Symmetric things stay symmetric** about the hero's middle (the bandana is a true triangle on Hyde's centre).
- A piece the sketch drew partly behind the head (a pompom, a hat's back) must not be cut by the hero's own
  parts: check its sorting order.

### Batch 2 additions (when the sketch changes the hero itself)

- **A part gameplay colours every frame** (the body's tint, Hulk's charged horn) can't be hidden by alpha: `cut` masks it
  out with a SpriteMask of its own shape. Its colour cue and shadow keep working.
- **A sketch that changes the body** (stripes, a two-tone face, a hood): `redrawBody`. The first Face piece is the sketch's whole
  hero (its eyes felted over); it draws at the body's own order, so the cooldown fill still rises over it.
  It takes the body's tint changes. Tools: `items_more.py` (`body`, `minus`, `keephull`, `eyesfrom`, `hull`), `calib_more.py --plain`.
- **A sketch that moves the eyes** (glasses around them): the sketch's eyes as an `Eye` piece, the hero's own hidden. They step aside
  when hurt, and for the cat's tired eyes.
- **A mark on the hero's own eye** (a sparkle): `follow = "Eye"` rides it on the eye, so it looks where the eye looks.
- `hide` names hide their pieces too (Elsa's scarf is drawn by its caps). `glintSize` keeps a glint small on a wide hat.
- `capture.ps1 -CostumeId <id>` dresses the hero in that skin; `compare2.py` lays sketch and captures side by side.

## 5. Making it alive (motion)

`PaperCostumeMotion` runs on the stop-motion beat (8 pictures a second), never smooth tweening:
- hats hop off on a hit (a short hang, a squash on landing);
- hanging cloth stretches with speed and flutters each step, springs back when the hero stops;
- each hero's skill has its own beat, tied to what the skill does: Hyde's lamp blazes while he braces, the
  racer's goggles drop in the roll and the scarf streams, Hulk's braid flies back in the charge and his horn
  glints, Elsa's hat jolts back with her breath;
- an eye swap on a hit (a happy eye looks wrong when the hero gets hurt).
Keep the angles modest; the user preferred the first, smaller angles.

## 6. Checking it (every skin, every time)

Use the capture tool (`tools/art_capture/capture.ps1`), never guesses:
1. `-Costume -Hero N` on a level: **standing, walking, skill, hit** (`-Scenes 'level_01,level_01:skill,level_01:hit'`,
   with `-Video` for motion frames). The hit needs its own run with `-TriggerWait 0.05 -Frames 6`: the default
   wait (2.5 s) shoots after the hat has landed and the hurt eye has gone, so a missing hop or eye never shows.
2. Put the capture next to the sketch at the same size and compare piece by piece: shape, size, place, colour,
   symmetry, nothing cut off, nothing doubled (the hero's own part showing under a redrawn one).
3. Look for the glitches we hit before: an ear poking through a hat, half an eye, a smile cut in half, a nose
   too big, a cut pompom, a piece not turning with the hero, no eye at all while hurt (an eye that is a group of
   plain-named pieces, like Hulk's), and compare against the plain hero doing the same move before calling
   something the skin's fault (the cat's ears tip back and show a dark sliver on their own).
4. The portrait (`HeroPortraits.Get(champion, id)`) frames plain and dressed heroes the same, so the shop
   picture doesn't jump.
5. Have ChatGPT recheck the comparison images (`chatgpt.cmd`, Meshy key blanked) for what you missed.
6. 0 exceptions in the player log.

## 7. Adding a skin (the checklist)

1. Pick the sketch and list its items (hat, face marks, hanging things, redrawn parts).
2. Add the items and boxes to `items.py`, with a colour rule per item; run it; look at `onbase_<hero>.png`.
3. Name the pieces `Costumes/<Hero>_<id>_<Role>.png` (the first four predate this and use `<Hero>_<Role>`).
4. Run `calib.py` against a plain capture for the numbers; add a `new Costume(hero, id, pieces...)` to
   `PaperCostume.All` with `hide`, `lamp`, `glint`, `flap` as the sketch needs.
5. Add motion beats if the skill or the look calls for them.
6. **Shop text:** `costume.name_<id>` in all 15 languages under `Localization/*/costume.json`, and a row in
   `Resources/Costumes/costume_shop.json` (the shop's file: price; without a row it sells at the default).
7. Check (section 6). Fix until it matches.
8. Commit on the art branch; the user checks before it goes to main.

## 8. Selling it (the shop)

The costume shop is a screen (`CostumeStorePanel`), not a room: one stage in a paper theatre, the skin live on
the player's own hero (`CostumeStage`), performing its moves; `[A]` / `[D]` switch skins; Enter buys, puts on,
takes off. A skin not owned stands dimmed with its price on the stage's front band; an owned one is in full
colour, marked "Owned". New skins appear there by themselves once they are in `PaperCostume.All`.
What we learned about shop design: one thing in focus, the goods first, props only if they do the action, no
separate parts fighting for attention, and the user's ideas are references: find the goal behind them.
