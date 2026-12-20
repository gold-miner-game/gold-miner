# Ideas for gameplay, from the art side (December 2026)

These came up while play-testing the costumes and the enemy arrivals. They change how enemies or skills
behave, so they belong to gameplay. Each one says what the art already gives you and what the art will add.

## 1. Enemies finish their entrance before they attack

**Now:** every enemy's AI runs from its first frame. Its arrival (carts drop in, the brawler leaps onto his
gloves, Launchers burst from crates, Builders rise from smoke) is only drawn on top. If an enemy aims or
attacks during it, the art skips straight to the reveal so nothing attacks from behind a cover. That reads
as an enemy that suddenly pops in and acts.

**Idea:** each enemy holds its first aim or attack until its entrance has finished. It then shows its intent
and attacks after that. This costs about 0.9 s after the scene curtain lifts (a little more for enemies
whose arrival is staggered), and it makes every first attack readable and avoidable.

**What the art gives:** `PaperArrival.Arriving(enemyTransform)` (in `Assets/Scripts/Art/PaperArrival.cs`).
It is true while that enemy's entrance is still playing, including the wait for the curtain. It is never
true for more than `PaperArrival.MaxArrival` (2 s), so nothing can stall on it, and it is false on the world
map and in the camp. Gate the first aim or wind-up on `!PaperArrival.Arriving(transform)`. Covered today:
walking mine carts, the Red Square brawler, Launchers and Builders.

**What the art will do:** once enemies wait, the skip-to-reveal never fires, so the full entrance always plays.

## 2. Mr. Hyde's brace sends rockets back

**Idea:** a Launcher rocket that meets Mr. Hyde while he braces flies back at the Launcher. This turns the
brace into a parry and gives the player a skilful answer to Launchers. The rules are yours to decide:
whether the reflected rocket hurts, stuns or removes the Launcher, how wide the timing window is, and
whether it works in Survival.

**What the art will add:** a "ping" flash on the brace, the rocket turning round with a different trail, and
the Launcher's hit reaction. The costume's helmet lamp already flares while he braces.

## 3. Hulk's charge knocks enemies further and stuns them

**Idea:** an enemy hit by Hulk's charge is knocked back twice the normal distance and stunned for a moment.
This makes the charge feel heavy. Something like a cap (no stun again on the same enemy within a few
seconds) would keep it fair. The stun length and the knockback are gameplay numbers.

**What the art will add:** dizzy paper stars over a stunned enemy (the brawler's Bonk pose already uses
stars) and a heavier impact puff. The costume's horn already glints during the charge.

## Also: the Settings card (for the main menu's owner)

The main menu's **Settings** button now opens one Settings card with **Sound | Controls** tabs
(`SoundPanel.Show(null, null, SoundPanel.Tab.Controls)`). The pause menu's Sound button opens the same card on
its Sound tab. This changes two lines in `MainMenu.cs`: the Settings button, and the footer line, which now
sits higher, above the gold rocks. The old `Page.Settings` list (`DrawSettings`, `Controls`) is no longer
reached. Remove it when convenient. The new Controls tab takes its text from the same `menu.*` keys, plus a
few new ones in `Localization/eng/menu.json`.

## 4. The shops' art

The rule both shops follow: **new things are shown a few at a time; things you own are all shown at once.**
New things carry information to read (name, price), so a few at a time keeps that light. Things you own are
already known, so seeing all of them is no burden.

- **Music store** (`MusicStorePanel.cs`): a record shop. The record cabinet sells: it holds only records you
  don't own, three at a time (sleeve, name, price); [A] / [D] browse and turn the page (page dots when there are
  more). The chosen record carries its price with [Enter]: Enter or a click buys it, with no separate button. A
  bought record leaves the shelf. **Your records are all on a plank along the bottom** (the house record, then
  everything bought); [S] / [W] move between the cabinet and your plank, [A] / [D] choose, Enter plays.
  Playing works like a real gramophone: the tonearm (`Art/Store/Tonearm`) lifts off, the record comes out of its
  sleeve and is laid on the turntable, it spins, the arm swings back and the needle drops; only then does
  `Pick` switch the song, and notes drift from the horn. The record playing leaves an empty sleeve with
  "Playing" over it. [Q] / [R] skip the house record's tracks. The buy, pick and save rules are untouched.
- **Costume shop: now a screen, like the music store** (`CostumeStorePanel.cs`, new). The walk-in room spread the
  shop over a floor, walls and spots with nothing to do in between; the other shops are screens. The screen sells
  one thing at a time, the way skin shops sell (in-motion previews on your own hero): a stage (`Art/Store/Podium`)
  in the middle with a live copy of your hero wearing the skin and performing it (`Art/CostumeStage.cs`: steps,
  its skill moment, a hat hop, turning), its name over it, and under it the one thing Enter does: buy it (price),
  put it on, or take it off. [A] / [D] switch between the hero's skins, one on the stage at a time (dots show how
  many). No fitting room. Rules untouched: it calls `CostumeShop.Buy / Wear / TakeOff`; buying also puts it on.
  On the world map the node gets its own landmark, a tailor's fitting room (`Art/Landmarks/Tailor`).

### For gameplay (Butian): open the costume shop as the screen
Please route the Costume Shop node to the screen the way the music store is routed, and retire the room:
1. `MapHub.cs`, where a portal is entered (next to `if (portal.Node.type == NodeType.MusicStore) { MusicStorePanel.Show(portal.Node, transform); return; }`):
   `if (portal.Node.type == NodeType.CostumeStore) { CostumeStorePanel.Show(portal.Node, transform); return; }`
2. `GameFlow.EnterNode`: next to `if (node.type == NodeType.MusicStore) return;` add the same for
   `NodeType.CostumeStore` (no scene to load), and drop the `case NodeType.CostumeStore:` room load.
3. `MapHub` quit hotkey condition: also `CostumeStorePanel.Open == null` (like `MusicStorePanel.Open`), and the
   prompt check next to `!MusicStorePanel.IsOpen`.
4. Then `CostumeRoom`, `Hub/costume_room.json` and the `costume_room` loader branch can go (and
   `Art/PaperCostumeRoom.cs` with them; I'll remove it once the routing is in).
The panel works with one skin per hero today and with more as soon as the catalogue has them.

**An idea for audio:** let the gramophone play a short preview of the record you're looking at before you buy
it. As a player, that's what I'd want most from a music shop.

## Gameplay's answers (done, on main)

1. **Entrances:** every walking enemy (cart, brawler, Launcher, Builder, Gold Round) does nothing while
   `PaperArrival.Arriving(transform)` is true: no walking, aiming or attacking (`RedEnemy.Ready`). Its first
   attack comes after the entrance, so the skip-to-reveal should no longer fire for them.
2. **Hyde's parry:** a Launcher rocket that lands on Mr. Hyde while he braces doesn't go off. It turns round
   from the landing spot and flies back to its Launcher in the same flight time. The returning rocket hurts no
   player. It costs every enemy in its square 1 HP (`Missile.ReflectDamage`; a Launcher has 2, so two parries
   finish one), and it still blows away rocks. Works everywhere Launchers appear, Survival included. For the art:
   `Missile.Reflected` (event, the returning missile) and `Missile.IsReflected`; the brace also gets its usual
   block feedback (`OnHookBlocked`).
3. **Hulk's charge:** an enemy the charge hits is knocked 4 units (was 2) over 0.3 s, then stunned for 1.2 s:
   it stands still and does nothing. It can't be stunned again until 3 s after its stun ends
   (`RedEnemy.StunImmunity`). For the art: `RedEnemy.Stunned` (true while stunned) for the dizzy stars.
4. **The costume room:** built as asked, see `docs/costumes.md` ("The shop"). The plain card (`CostumeShopPanel`)
   is gone. The room's spots are empty named objects with a text label, waiting for the art.

**Settings:** the old `Page.Settings` list (`DrawSettings`, `Controls`) is removed from `MainMenu.cs`; Settings is
the Sound card's Controls tab.

**The costume shop as the screen (your request in section 4):** done. `MapHub.Enter` opens
`CostumeStorePanel` for the Costume Shop node, `GameFlow.EnterNode` returns for it like the music store (the
room's load is gone), and the map's Esc-to-menu, its door prompt and `RoomEntry.Pressed` all wait while the screen
is open. **One step left, in this order:** `CostumeRoom.cs`, `Hub/costume_room.json` and the `costume_room`
branch in `LevelLoader` are no longer reachable, but `Art/PaperCostumeRoom.cs`, `CostumeStorePanel.Skins()`
(`PaperCostumeRoom.PreviewSkins / PreviewOwned`) and the `costumeroom` capture step still use them, so deleting
them now would break the build. Once you remove `PaperCostumeRoom` (moving the preview counts somewhere of yours,
e.g. `CostumeStorePanel`) and that capture step, I'll delete the room and its loader branch.

**Art's answer (the old room's art is gone):** `Art/PaperCostumeRoom.cs` is deleted. The capture-only preview
counts are now `CostumeStorePanel.PreviewSkins / PreviewOwned`, and the art capture tool no longer has the
`costumeroom` scene or its `costumewear` / `costumemany` steps. Nothing outside `CostumeRoom.cs` itself, its level
file and the `LevelLoader` branch refers to the room any more, so they can go.

## Settings card: General tab (art, 2026-12-18)

The Settings card (`Art/SoundPanel.cs`) now has three tabs: General | Sound | Controls. Language lives in
General (a `< value >` picker, with Display mode, V-Sync, Screen shake and the Stop-motion look), so the
card no longer draws a separate Language button.

- `MainMenu.cs` (gameplay): its own `Page.Language` list is no longer reachable from Settings and can go,
  with `DrawLanguages`. `ShowSettings` can stay as it is: the card opens on General when the menu opens it.
  A language picked on the menu reloads the menu scene when the card closes (as `DrawLanguages` did).
- `GameplayCamera.Shake` (gameplay file, two lines): the amplitude is scaled by
  `GeneralSettings.ShakeScale` (0 when the player turns Screen shake off). Camera only; nothing else moves.
- New keys in every `menu.json`: `menu.general`, `menu.display_mode`, `menu.fullscreen`, `menu.windowed`,
  `menu.vsync`, `menu.screen_shake`, `menu.stop_motion`, `menu.on`, `menu.off`. Localization may want to
  review the translations.

## Proposal: the Bandit's grapple hauls the player in (design, 2026-12-19)

**Why:** the two hook miners differ only in numbers today. A Bandit (`hookTypes: "bandit"`) is stopped by
stone and shoots at 9.5; a Cat flies over stone at 8. A hit from either costs a life, so players can't tell
them apart by what they do. The Bandit's hook is drawn as an iron grapple on a chain, a thing made to haul.
Gold miners already pull loot home, so a Bandit that reels the pig in like a nugget reads at once.

**The rule (the user's idea, with the limits it needs):**
- A Bandit's outgoing grapple that hits the player hooks them instead of hurting them. It then reels them
  toward the Bandit at its retract speed, for up to about 2.5 units, and lets go.
- The haul stops early at a blocking rock or wall, and never pulls the player into the Bandit's own body.
- **Way out:** the J rope cut works during the haul, and frees the player where they are. A block (K)
  bounces the grapple as it does now. A rolling cat can't be hooked.
- **Cost:** no life lost. The haul only costs ground (optional: the pig drops what it is carrying, which
  fits a bandit).
- **Safety (avoidable-attack rule):** the player is invulnerable during the haul and for about 0.5 s after
  it, so another miner can't fire straight into a helpless pig.
- **Scope:** the `"bandit"` type only. Map miners and Cats keep their damage hook.

**What it touches:** `Hook.HandlePlayer` (hook instead of `PlayerHit` for the bandit type), the hook's
retract (carry the player instead of treasure), and player movement while hooked. Only `level_hold` uses
typed Bandits, so the level designer should replay it once this is in.

**Art, ready when the rule lands (mine):** the grapple's claws close round the pig. The pig is dragged with
its heels dug in and a dust trail. The Bandit hauls the chain hand over hand. The chain snaps with a cut-paper
pop on a J cut, the unpick (the knot loosening loop by loop while J is held), and the pincushion with its needle count. For the disguise: a felt decoy of each pickup it can copy (stitched edge,
thread end, no boil), the sew-in puff, and the blink back to the trap. Gameplay only needs to expose the hooked player and the haul's start and end
(for example `Hook.HauledPlayer`).

## Gameplay's answers (2026-12-19)

**The old costume room is gone:** `CostumeRoom.cs`, `Resources/Hub/costume_room.json` and the `costume_room` branch in
`LevelLoader` are deleted, with `GameFlow.InHub`'s room check. The camp helpers lent to the room are private again.

**Settings, General tab:** `MainMenu`'s `Page.Language` and `DrawLanguages` are removed. `ShowSettings` still passes the
card a callback (now empty), because the card reads a non-null one as "opened from the menu" (General first, reload after
a language change). `GameplayCamera.Shake` already had your `ShakeScale` line. Two things left on your side: the capture
step `languagepage` (`ArtCaptureRunner`) sets the removed `Page.Language` and now fails; the keys `menu.select_language`
and `menu.language_hint` are no longer used by the game.

**The Bandit's grapple hauls (with the user's change: it still hurts):**
- A `"bandit"` grapple that catches the player **costs a life as any claw does, then** reels them toward the Bandit at its
  retract speed, for up to `Hook.HaulDistance` (2.5 units), and lets go. If that hit takes the last life, the round ends and
  there is no haul.
- It stops early against a rock or wall (the player stops moving), short of the Bandit's body, if the claw is frozen or
  held, or when the round ends. The player can't walk during the haul; J cuts the rope and frees them where they are;
  a block (K) bounces the grapple before it catches, as before; a rolling cat can't be caught.
- Nothing can hit the player during the haul or for `Hook.HaulSafeAfter` (0.5 s) after it (`GameManager.Protect` /
  `IsProtected`, without the lost-life blink). The pig keeps what it carries.
- Scope: only the `"bandit"` type (`Hook.hauls`, set by `LevelLoader`'s fixed miner types); Cats and map miners unchanged.
  Only `level_hold` uses typed Bandits, so the level designer may want to replay it.
- **For the art:** `Hook.HauledPlayer` (the player being reeled in, else null), `PlayerCharacter.HauledBy`, and the static
  events `Hook.HaulStarted(hook, player)` and `Hook.HaulEnded(hook, player, cut)` (`cut` true when J freed them).

## Enemy Archive (art, 2026-12-19)

A bestiary card (`Art/EnemyArchive.cs`): an index of the seven enemies a player can meet (Miner Cat, Burrow Bandit,
Red Round, Brawler Meowmeow, Gold Round, Launcher, Builder). Each page has its portrait, a short background story, one
tip, and a six-axis radar chart: four axes every enemy shares (Speed, Reach, Warning, Toughness) and two that only that
enemy has, on tags in its colour (for example the Bandit's Haul, read from `Hook.HaulDistance`). The chart's numbers are
read from each enemy's reference level (level_carts, level_hold, level_roam, level_survival) and `LevelLoader`'s fixed
miner types, so retuning a level updates the chart. A page stays a silhouette until the player has met that enemy.

- **Pause popup (`HUDController`, gameplay file):** a new "Enemies" button (E) under Sound opens the card over the
  hidden pause card, the same way Sound does (`OpenArchiveFromPause`). The popup now has one more button in both
  levels and the hub.
- **`MapHub` / `RoomEntry` (gameplay files, one condition each):** the map's Esc-to-menu and the door key also wait
  while `EnemyArchive.IsOpen`, as they do for the Sound card.
- **For localization (Penny):** new English keys in `eng/enemies.json`: `enemies.archive_title`, `met_count`, `pick`,
  `not_met`, `not_met_hint`, `tip_label`, `own_hint`, the four `axis_*`, the thirteen `own_*`, and per enemy `name_*`,
  `story_*` and `how_*` (ids `miner`,
  `bandit`, `red_round`, `brawler`, `gold_round`, `launcher`, `builder`). In `eng/hud.json`: `hud.enemies`, `hud.e`.
  The other languages show English until they are translated. The Launcher and Builder already have names in
  `levels.new_enemy_*`, which may be worth matching.
- **Capture tool:** the `languagepage` step is gone (its menu page was removed), as gameplay asked.

## Proposal: the Needle Meowmeow as a hunter (design, 2026-12-19, revised)

**Why change the plan:** the Needle's planned attack (wind up, sprint, stab, then leave red thread across the floor)
repeats two enemies we already have. The sprint-and-stab is the Brawler's dash again, and thread left across the
floor reads like the Builder's wall. The user's direction: it is a **hunter**. Its needle flies like an **arrow**,
and its thread sets **traps** the player can **destroy**. The Builder's walls can't be destroyed; the Needle's
traps can.

**The rule (art's proposal; every number is gameplay's call):**
- **It shoots needles like arrows.** From cover at range, it aims (a red stitch line marches out along the shot:
  the telegraph), then fires a needle trailing red thread in a straight line. A hit costs a life. It keeps its
  distance and backs away when the pig comes close; it is a hunter, not a fighter.
- **Its ammo can be seen.** It carries about 3 needles in a pincushion on its wrist, drawn so the count reads.
  Every trap on the floor is a needle it no longer holds. With an empty pincushion it can't shoot; it must walk to a
  planted needle and pull it out (which removes that trap).
- **A miss becomes a trap.** A needle that misses sticks in the floor where it lands, and its thread curls into a
  snare round it: a ring of red stitch about 1 unit across, pinned by the needle. Dodging the shot leaves you a trap
  to step round. It keeps at most about 3 traps (the oldest comes undone). It aims its shots across the chokes on
  the way to the gold (`MapAnalysis`), so its misses land where you will walk.
- **Traps never block.** You can walk round one; it is never a wall.
- **Disguise (the user's idea):** a planted trap sews itself into a **decoy of a pickup that this level has** (a
  diamond, a heart, a gold nugget), so the player can't be sure which pickups are safe, or when to stop and unpick.
  It stays fair because it is learnable:
  - **You can watch it happen.** The needle lands as a plain trap and sews itself into the decoy over about 0.5 s
    (a puff of thread). A player who saw the miss knows where the decoy is.
  - **It blinks.** Every few seconds (about 3 s, out of step with the other decoys) it flickers back to the needle trap
    two or three times. Watch a pickup for a moment and you will see it.
  - **It is sewn, not cut.** A real pickup is cut paper and boils with the stop-motion light. A decoy is felt with a
    running stitch round its edge and a red thread end peeking out underneath, and it doesn't boil. It can be read up
    close, never from across the field.
  - **No score:** decoys are not treasure. They never count toward the level's gold or a win, and every real
    pickup stays winnable.
  - **Testing costs time:** holding J on a real pickup does nothing, so unpicking a "maybe" costs the same 0.8 s of
    standing still as a real trap. Stepping on a decoy springs it like any trap.
- **Destroying a trap (J has no cooldown, so the cost is time, not the key):**
  - **Hold J to unpick it.** A hook rope is taut and moving, so a tap snips it. A trap is a knot: the pig stands
    still beside it, within cut reach (`Hook.cutReach`), and holds J for about 0.8 s. The thread snaps and the
    needle falls over. Letting go or moving starts the unpick over.
  - **Any blast clears it** (a Launcher missile, as it clears rocks).
  - **A sprung trap is used up.**
- **Stepping in snags you.** The thread pulls tight round the pig's feet. You stop for about 1.2 s and lose no life;
  holding J cuts you free in about 0.5 s. The Needle aims faster at a pig that stands still (snagged or unpicking):
  the trap sets up the arrow. That shot is still telegraphed and slower than the 0.5 s cut, so cutting free first
  always beats it.
- **The player's strategy:** read the pincushion and unpick traps while it is empty; unpick behind a rock, out of its
  sight (enemies don't see through walls); take another way in; or dodge so its misses land off your route.
- **Avoidable (risk rule):** every shot is telegraphed, every trap is visible and can be cut, and a snag is short
  and can be cut. Other enemies' shots still need their own telegraph to land on a snagged pig.
- **Its weak point:** low HP (2), and an empty pincushion: while it walks to pull a needle back up it can't shoot.

**Art (mine), mostly built:** the prefab's Windup pose becomes the aim, Stab becomes the throw (the star burst at
the tip becomes the release), Stuck becomes tugging a planted needle back out, and Hit and Prowl stay. The
telegraph stitch line already exists. New art when this lands: the flying needle with its thread, the trap (the
upright needle with a ring of red stitches), the thread round a snagged pig's feet, and the thread snapping on a
J cut. Gameplay only needs to expose each needle's state (flying / planted trap / sprung / cut) and the snagged
player (for example `NeedleTrap.Active` and `PlayerCharacter.SnaredBy`).

**Archive:** once it is in play, it gets an Enemy Archive page with its own axes: Traps (most at once) and Snag time.

### Needle hunter: the art is ready to drive (art, 2026-12-19)

All look, no rules: gameplay (Butian) decides when each thing happens and calls these. Nothing changes in
today's game until it does (the pincushion stays hidden at `needles = -1`).

**The trap: `NeedleTrapArt`** (one per needle; add it to the needle's own object and place the root where the
needle is). It never moves itself.
- `Fly(direction)`: the needle in flight, pointing along `direction`, red thread trailing from its eye.
- `Plant()`: it lands. A felt puff, then the red stitch ring sews itself in. Set `progress` from 0 to 1 while it
  sews (State.Sewing). 1 means armed.
- `Arm()`: the finished trap.
- `DisguiseAs(kind, scale)`: what pickup it pretends to be: `NeedleTrapArt.Decoy.GoldSmall / GoldMedium /
  GoldLarge / Diamond / Heart` (or `None`). Pass the real pickup's `transform.lossyScale` so the fake is
  exactly its size. While armed it shows the fake, and every `revealEvery` seconds (3) it flickers back to the
  trap three times on the pose beat. `Revealed` says whether it is showing as a trap right now.
- `Unpick()`: the player started holding J on it. Set `progress` 0 to 1 over the unpick (0.8 s in the
  proposal): stitches pull out from the last one, and the rest work loose. Back to `Arm()` if they let go.
- `Spring()`: it caught the pig. Move the root to the pig's feet; the snare wraps there and tugs on the beat.
- `Cut()`: unpicked, cut free, or blasted. The thread snaps with a puff; `Done` turns true about 0.55 s later,
  then destroy the object.

**The fakes never shine.** The collectible shine (`PaperFx.CatchLight`: a light sweep and a small twinkle) only scans `Treasure.Active` and
`LifePickup`, so keep decoys out of both. Real pickups boil with the stop-motion light; the fakes don't. Both
are tells the player can learn.

**The ammo: `NeedleMeowmeowArt.needles`** = 0..3 shows the felt tomato pincushion on its hip with that many
of the cat's own needles fanned out of it; -1 hides it.

**The needle and thread match the cat's own:** the flying needle is cut from the cat's painting, and all trap
thread (trail, stitch ring, snare, snap) is drawn as a hairline in the crimson of the thread painted in the cat's
pictures. Sprites: `Fx/NeedleFly`, `Fx/NeedlePlanted`, `Fx/Pincushion_0`, `Fx/FeltPoof`, `Objects/Decoy_*`
(made by `tools/art/make_needle_traps.py`).

**Review it:** the capture action `needletraps` (world map) lays out real pickups beside their decoys, each
trap state, and the hunter with its pincushion; `previewCycle` on either component plays it by itself.
