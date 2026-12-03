# Roam level villains: the Evil Meowmeow's henchmen

![design sheet](images/roam-enemies/roam_enemies_design_sheet.png)

All three are felt Meowmeows from the same family as the miner cats (charcoal felt, dashed stitches,
triangle ears, glowing red or gold eyes), painted with Meshy image-to-image from `Miner/MinerGlare.png`
or `Miner/MinerEager.png`. They are art only: gameplay, colliders, sizes, speeds and timing stay as they are.

## Red Square: "Brawler Meowmeow" (built)

The Red Square rams the player, so it is drawn as a fighter rather than a block. It is a stocky,
wide-shouldered cat with big red felt boxing gloves, a red headband with flying tails, a scarred
cheek and a fang. A cream cut-paper margin keeps the charcoal felt readable on the dark mine floor.
The square's 1x1 box collider is unchanged; the figure is drawn about 1.5 world units across.

| Pose | When | Sprite |
| --- | --- | --- |
| Guard | asleep, standing, backing off after a hit | `Enemies/Brawler_Guard` |
| Walk | moving: tipped one way, Guard, tipped the other way, Guard, one picture per pose beat | `Brawler_Guard_w1/_w2` |
| Wind-up | hunting and within 1.8 units of the player: crouched, glove cocked back | `Brawler_Windup` |
| Punch | the frame a ram lands, held 0.3 s: glove thrust at the camera, paper speed strips | `Brawler_Punch` |
| Bonk | the ram was blocked (Mr. Hyde's block), or it is shoved by the pig's attack: dizzy, stars | `Brawler_Bonk` |
| (frozen) | Elsa's frost: holds whatever pose and facing it was caught in until it thaws, and the whole brawler turns ice-blue like the frozen miner cats (any patch freezes all of it); the frost patch draws over it | - |

`PaperBrawler` swaps the square's own root sprite and its flipX, so it faces the player. Hits change the
picture at once; every other change waits for the next stop-motion pose. HookHealth's hit blink and
FrostBody2D's frost keep working because they read that same renderer. The only gameplay-file edits
are read-only state getters (`RedSquare.Rammed / Recovering / LastRamBlocked / Target`,
`RedEnemy.BeingPushed`) and the line that adds the art component.

Regenerate the sprites with `python tools/art/make_brawler.py` from the Meshy sources in
`docs/images/roam-enemies/brawler_*.png`. Check them in game with
`tools/art_capture/capture.ps1 -Scenes "level_roam:brawler" -Frames 24`. The `brawler` capture
action puts the player three steps from the nearest Red Square and wakes it.

## Walking miners: Red Round and Gold Round ride mine carts (built)

![cart sheet](images/roam-enemies/cart_design_sheet.png)

A fixed miner works a winch over a timber shaft (`PaperMiners`). The walking hook holes used to get
that same shaft and winch dragged beside the old red disc, which read as a solid block, not as
something that moves. A shaft cannot walk, so the walkers are drawn as their own enemy: a felt
Meowmeow riding a **mine cart** with its winch on board. Wheels say "mobile" even while it stands.
(An earlier idea, a cat in a travelling burrow mound, was dropped for the same reason: a mound reads
as a hole that stays put.)

- **Red Round:** a red riveted cart tub with a red felt rim stitched in white, and the red-eyed cat
  with its red bandana.
- **Gold Round:** an ochre-gold tub heaped with nuggets, with a sack on the side, and a grey cat with
  gold-coin eyes.

| Pose | When | Sprite |
| --- | --- | --- |
| Roll | moving: ducked to the ears; the cart rocks +-3 degrees over bumps on the beat | `Cart{Red,Gold}_Lurk`, `_Lurk_w1/_w2` |
| Lurk | standing | `Cart*_Lurk` |
| Aim | the hook's telegraph (`SurvivalHookAI.Aiming`): up on the rim, glaring | `Cart*_Aim` |
| Reel | hook out (`Hook.IsBusy`): standing in the cart, straining on the twine | `Cart*_Reel` |
| Hit | while `HookHealth` blinks: X eyes / coins popping | `Cart*_Hit` |
| (frozen) | Elsa's frost: holds its pose and facing; the whole cart (cat, tub, wheels) turns ice-blue like the frozen miner cats; the dust ruts never frost | - |

`PaperMineCart` swaps the hole's own root sprite, flip and sorting order, and adds collider-free
children, so the hole's collider (fitted to the old disc), HP blink, frost, hook and every gameplay
value are unchanged.
- **Wheels:** the tub is painted without wheels. Two spoked wheels (`Miner/WinchReel`) are separate
  cut-outs behind the tub's lower corners, and they turn 40 degrees per pose in the direction of travel.
- **Ruts:** pale dust ruts (`Fx/Stitch`) are left in pairs every 0.3 units and fade over 1.4 s, so a
  cart's path shows even in a still frame.
- **Sorting:** the cat sits in front of its resting brass claw and behind its rope while the hook is
  out, with the shaft cats' orders (rope +7 / rope -2).
- **Facing:** it faces its target (the player, or the gold for a Gold Round).

`PaperMiners` now leaves walking holes alone. `RedRound` and `GoldRound` attach the art, and
`HookHealth.Blinking` is the only gameplay-file addition: a read-only getter.
Sprites: `python tools/art/make_cart.py` (sources `images/roam-enemies/cart_*.png`). Capture:
`level_roam:round` puts the player near a walking miner and, for review, spawns a Gold Round through
the loader's own `AddGoldRound`.

## Needle Meowmeow: the sprint-stab cat (look and prefab built, gameplay not written)

![needle sheet](images/roam-enemies/needle_design_sheet.png)

A lean, long-legged felt fencer cat in a red bandit mask. Its rapier is a giant steel sewing needle on
red thread, a weapon from the game's own felt-and-stitch world. It is drawn in side view, like the rhino
and penguin heroes, and its lean outline is the opposite of the stocky brawler's, so the two read
apart at a glance. Like the brawler, it has a cream cut-paper edge, but only on the solid body: thin
thread and the needle stay bare.

**Prefab:** `Assets/Prefabs/Enemy/NeedleMeowmeow.prefab`, built by
`Tools > Gold Miner > Art > Build Needle Meowmeow Prefab` (`Assets/Editor/Art/NeedleMeowmeowPrefab.cs`).
It is look only, with no collider, Rigidbody or gameplay script. The root holds `NeedleMeowmeowArt`:

| Child | What |
| --- | --- |
| Body | SpriteRenderer with the pose pictures, drawn at 0.75 (prowl about 1.45 units nose to needle tip). The only part that flips and tilts, so a physics root can be added later |
| Thread | world-space LineRenderer, twine texture, red: the thread the needle sews along a dash |
| Telegraph | the wind-up's red running stitch (Fx/Stitch) along the sprint path, made at runtime |

**How the gameplay script drives it** (it never moves the root):

| Call | Picture |
| --- | --- |
| `Aim(dir)` | faces the sprint (flipX); the dash and stab tilt toward it, up to 35 degrees |
| `SetPose(Prowl)` | stalking; bobs and leans on the shared stop-motion beat |
| `SetPose(Windup)` + `telegraphLength` | low sprinter's crouch; a red stitch line marches out along the path. Set the length to the sprint distance |
| `SetPose(Dash)` | flying horizontal lunge; red thread is sewn on the floor behind it |
| `SetPose(Stab)` | full fencing lunge with a star burst at the needle tip: the hit frame |
| `SetPose(Stuck)` | a miss: needle stuck in the floor, tangled thread, tugging. This is the player's opening |
| `SetPose(Hit)` | thrown back, X eyes, needle flying loose |

The sewn thread stays on the floor after the dash and fades over 1.2 s, in held steps. Attack poses
change on the frame they are set; the bob and the marching stitches wait for the beat. **Preview
Cycle** (Inspector) plays the whole attack in a loop for review. The capture action `world_map:needle`
films it.

Suggested gameplay hooks, for whoever writes it: telegraph about 0.9 s, dash about 0.35 s, stab
0.35 s, stuck about 0.9 s as the punish window. These are only the timings the art was reviewed at;
the real values are the gameplay owner's call. HookHealth will find the Body renderer for its hit blink.

Sprites: `python tools/art/make_needle.py` (sources `images/roam-enemies/needle_*.png`).

### Proposed job: the thread trapper (art built, gameplay for the gameplay owner)

Why it changed: the sprint-stab idea above is the boxer's job. `RedSquare` already stops, winds up with
a line showing its path, and rushes in a straight line (`square_rush`, about 0.4 s wind-up and 0.4 s
rush). A second "wind up, then dash" enemy would be the boxer holding a needle. The user picked a
different job for the Needle from three proposals: **it doesn't attack the hero; it changes the map.**

**The idea, for the gameplay owner to shape** (every rule and number here is a suggestion):

- The Needle runs between two solid things (rocks, walls), pushes a pin in at each end, and leaves a
  red thread strung tight between them. It keeps a few traps up at a time and re-strings when one goes.
- Walking into a thread snags the hero: a slow, a short stop, or a hit (the owner's choice).
- The hook snips a thread it crosses. The hook's job is the counter, so the trap stays fun, not a wall.
- The Needle itself is fragile and keeps away from the hero. Catching it while it strings (the dash) is
  the reward.
- How it differs: the Builder's walls block you, a thread lets you through at a cost, and the boxer and
  Launcher attack you. The Needle slowly turns the mine into a web you have to manage.

**What it looks like** (`ThreadTrapArt`, built): it must never read as the miners' hook aim (a thin red
*dashed* line on the floor) or a hook's twine. So the thread is a solid red sewing thread, as fine as the one drawn on the cat itself, hanging with a slight sag and raised to ankle
height (a soft shadow lies a little below it). It has a felt-headed sewing pin at each end (`Fx/Pin`) and
red wool knots along it (`Fx/Thread_Knot`) that jiggle on the stop-motion beat, so a still trap reads as
live.

![trap mock-up](images/roam-enemies/needle_trap_mockup.png)

| Call | Picture |
| --- | --- |
| `ThreadTrapArt.Begin(pin)` | the first pin goes in; the thread starts there |
| `trap.Pull(needle.NeedleEye)` | every frame while the cat runs (dash pose): the free end follows its needle's eye. Set `needle.stringing = true` while it strings, so its dash sews no trail of its own and the trap's is the only thread |
| `trap.Tie(pin)` | the second pin goes in (stab pose): the thread pulls tight and its knots appear |
| `trap.Snag(point)` | something walked into it: it twangs, bent toward the point, then settles (0.45 s) |
| `trap.Snip(point)` | cut: the two halves curl back to their pins with snipped ends (`Fx/Thread_End`), then the pins pop out lying down (`Fx/Pin_Fallen`), fade and it is gone (about 1 s; it destroys itself) |
| `trap.Clear()` | gone at once |

`trap.From`, `trap.To` and `trap.state` (Pulling, Tied, Snipped) are there for the gameplay script's
collision checks. The art has no collider; the thread is a straight line from `From` to `To`.
`NeedleMeowmeowArt.NeedleEye` gives the needle's eye in world space for the current pose.

Capture actions (art review, no gameplay): `world_map:needletrap` (mid-dash, pulling the thread),
`needletrap_tied`, `needletrap_snag`, `needletrap_snip`, `needletrap_pop`, each shot at a 3 s trigger
wait. Pieces: `python tools/art/make_needle_trap.py` (TapNow sheets
`images/roam-enemies/needle_trap_sheet_a.png` and `_b.png`).

## World map: the Burrow Bandit with a grapple (built)

The parked burrow design from the sheet above is now built, for the world map's two eye miners. They are
a different enemy from the level miners: their hooks stop at the first rock they touch
(`hook_wall_grace 0`), while level hooks fly over rocks. So they get their own look, and their hook says
why:

- **The cat** (`PaperMiners`, map mode): a charcoal felt Meowmeow with a red bandana in a torn-paper earth
  mound (`Burrow/Duck`, `Aim`, `Pull`; `Hurt` is cut for later). It ducks with glowing eyes while the hook
  rests, pops up glaring while it shoots, and strains while it reels in. There's no timber shaft, winch or
  rim cat. The mound takes the shaft frame's footprint (1.25x the rock-fitted miner size), and it tips on
  the shared beat. Frozen by Elsa, it turns ice-blue and holds its pose. The Pull painting's hemp rope was
  inpainted away (`tools/art/make_burrow.py`), since the chain comes out of the burrow.
- **The hook** (`PaperClaws`, map mode): a forged-iron four-prong grappling hook with a red felt wrap
  (`Fx/Grapple`). Its eye ring sits on the line's end, and it points along the shot. It's sized to the small burrow cat:
  0.85 of the claw's reach, where the brass claw is drawn 1.3x. The line is a light iron chain
  (`Tiles/Chain`, a seamless two-link tile, 0.11 wide against the twine's 0.19) instead of the two-ply
  twine. Both have a cream cut-paper edge so they read on the dark floor, and both are only lightly tinted
  toward the hook's colour. Iron that bites into rock is the hint that these hooks are stopped by rock.

Art only: hook speed, cooldown, colliders and the rock rule are unchanged (the map's timings are
`hook_extend`, `hook_retract` and `cooldown` in `Hub/world_map.json`, owned by gameplay).
Sprites: `python tools/art/make_burrow.py` and `python tools/art/make_grapple.py`
(sources `docs/images/roam-enemies/red_round_*.png`, `grapple_pieces.png`). Capture: `world_map:eyes`
stands the player on the eye gold nearest a miner, so it shoots.

## Survival: the Launcher and the Builder (built)

Butian's Survival update added two enemies (`Launcher`, `Builder`) and the missile (`Missile`, `EnemyFx`),
drawn as placeholder discs and squares. They are dressed by `PaperSurvivalFoes`. Each villain has its own
**body**, not just its own outfit, so the three Survival walkers read apart by shape at a glance:

| Enemy | Look | Poses |
| --- | --- | --- |
| Red Square (brawler) | stocky charcoal boxer | (above) |
| Launcher | tall, lanky grey tabby with big ears, purple cap and scarf, a long purple-and-orange striped cardboard mortar | walk (tube on its shoulder), aim (while the player is in its range), fire (held 0.3 s from its own launch flash: recoil, smoke, sparks), hit (dizzy, tube dropped, when shoved) |
| Builder | an **earth-magic wizard**: the same short, round, ball-shaped calico, in a pointed purple hat and mossy cape, with a staff holding a glowing amber felt orb | walk, cast (staff raised in a ring of floating earth runes while its wall-to-be shows), plant (staff struck into the ground, the floor cracking, for the last third of the wind-up and as the wall rises), hit (dizzy, staff dropped) |

The Builder was first a calico in a hard hat carrying a stone. The user found the stone it holds odd,
since its wall goes up far away (a few units ahead of the player), and suggested an earth wizard: magic
raises the wall where it stands. The wizard was designed with Midjourney v7 on TapNow (`wizard/mj_1..4`,
`mj_3` chosen) and posed with Nano Banana 2 (`wizard/wizard_sheet.png`). The painter turned the casting
staff into a flaming torch, which reads as a fire wizard, so `wizard_sheet_fixed.png` clears the flame and
sets the walk pose's felt orb in the staff. The four stone stages are `wizard/magic_stone.png`. TapNow
paints on an opaque white page, so `make_survival_foes.py` keys the page and grid out.

A first pass drew both on the brawler's stocky body in different outfits. The user pointed out they'd
look the same, so both were repainted with their own bodies. The Launcher's fire and hit poses were then
repainted again to match its thin top-row poses.

- **Missile:** a striped paper firework rocket (`Fx/Rocket`) turning along its arc over a soft shadow. The
  landing square is still exactly the blast square. It's sewn round at full size from the first moment with
  a bold red running stitch on a cream margin (`Fx/DangerBorder`, replacing the four ruler bars), so where
  it lands always shows. Inside, a red felt carpet with torn edges (`Fx/DangerFill`) **unrolls from the
  middle** over the missile's own flight (`Missile.born` / `flight`, read only), at a steady red, quick at
  first and easing into the stitches exactly as it lands: a countdown you can read. The square's own end
  blink still flashes it. A red felt target ring (`Fx/Target`) sits in the middle. (The user's call: a
  carpet that grows tells the time left better than a square that only gets redder.) The patch and stitch are generated, not painted
  (`python tools/art/make_danger_patch.py`). The blast is a layered torn-paper burst (`Fx/Blast`) over a
  cut-paper smoke puff (`Fx/Smoke`), following the game's own fade.
- **Its wall is conjured:** rune-carved magic stones (`Objects/MagicStone0..3`), not the map's rock, so they
  read as magic and temporary. While it casts, the wall-to-be is only the **stone's own glowing runes** on
  the floor (`Fx/StoneRunes`, lifted off `MagicStone0` by `make_survival_foes.py`: the carving and seams, no
  stone body). They **light up from the middle out** over the Builder's wind-up, in six held steps
  (`Fx/StoneRunes_0..5`: the sigil, then the glyph ring, then the seams to the edge), so the cast reads as
  progress and the runes reach the edge just as the stone rises (the user's idea). They pulse and lift a
  little on the beat with the Builder's own blink, and are never turned,
  so the stone that rises carries the same runes in the same place. Showing faint whole stones read as
  more stones than the wall had (the user's catch), and a painted neon rune circle didn't match the felt
  style. Each stone then grows up from its own base on exactly its planned spot, at the
  planned stone's size, in held steps with a dust puff. (A gameplay fix, at the user's request: `Builder.Build` used to check each spot just before raising
  its rock, so each new rock blocked its neighbour (spacing 0.70 < rock radius 0.31 + check radius 0.40),
  and a three-rock wall always lost its middle rock. It now decides the free spots before raising any.
  See `images/roam-enemies/wizard/why_two_stones.png`.) **Gold runes are the stones you get, black runes are spells that fail** (art only, the game's
  building is unchanged): every rune grows from the middle to the edge, but a spot that will fail grows in
  charred black, and fades out over a second at full size when the walls go up. A spot fails if someone,
  gold or a rock is on it (`Builder.Free`), or if another wizard's wall goes up first and would block it.
  Walls raised in the same instant block more than their drawn size: a rock made a moment ago still has
  its full-size collider (radius 0.47) until the next physics step, and it closes every pathfinder cell
  whose centre is within 0.57 of it. The prediction (`PaperSurvivalFoes.Contested`) uses exactly those
  numbers. Checked with ten wizards at once (`level_survival:builders`, which logs lit / black / risen
  counts): 6 gold and 4 black during the cast, then 6 stones and 4 failed spots. Earlier note:
  **The runes only promise what will rise:** every frame of the cast, each planned spot is
  checked with the Builder's own clear-spot test (`Builder.Free`, the one `Build` uses); a spot someone
  stands on, or gold or a rock occupies, has its runes go dark at once and come back if it clears. So the
  runes still lit when the wall goes up are exactly the stones that appear (the user's call: showing the
  whole plan promised stones the game then skipped). A planned spot that can't rise (the Builder skips
  a spot someone is standing on, and the whole wall fails if it's shoved mid-cast) has its runes fade out
  where they were shown, so the shining stones never outnumber the wall without a reason. Each risen
  stone then steps
  from whole (runes blazing) to cracked, broken and crumbling as its life runs out (`BuiltWall.life`, 10 s),
  then crumbles away in dust. The real rock stays underneath, hidden, for physics, pathing and frost;
  `PaperRocks` leaves these rocks to this layer (`PaperSurvivalFoes.DrawsWall`).
- **Walking:** both step on the shared stop-motion beat, pivoting at the feet. The Launcher rocks and lifts
  with a little squash, including its crouched walk while it aims and circles; the Builder waddles wide.
  There's a puff of dust at each footfall. The painted cat is a child drawing, so the enemy's own body and
  collider never tilt.

Read-only, like the brawler: sprites are swapped on the enemies' own renderers (HookHealth's blink and
frost read them), drawn 480 px at 256 px per unit like the brawler. The enemies repaint their tint each
frame, so the art sets plain felt (ice-blue when frozen) after them. A couple of private fields
(`Launcher.kickUntil`, `Builder.building`, `Builder.ghosts`) are read by reflection, so no gameplay file
changed. Sprites: `python tools/art/make_survival_foes.py` (sources
`docs/images/roam-enemies/launcher_sheet_lanky.png`, `launcher_fire_hit_lanky.png`,
`wizard/wizard_sheet_fixed.png`, `wizard/magic_stone.png`, `missile_fx_sheet.png`). Capture:
`level_survival:newfoes` brings one of each in at once; `level_survival:builder` brings only the wizard and
starts a wall beside the player, to watch a whole rise-and-crumble cycle.

